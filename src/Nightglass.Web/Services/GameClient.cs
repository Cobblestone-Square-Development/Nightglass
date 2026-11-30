using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.JSInterop;
using Nightglass.Contracts;

namespace Nightglass.Web.Services;

public enum LinkState { Offline, Connecting, Online, Reconnecting }

/// <summary>
/// The app's single connection to the server. Keeps the latest <see cref="PlayerView"/>, reconnects forever
/// (phones lock and sleep), and re-binds to the player's seat with the stored token after every reconnect.
/// </summary>
public class GameClient(NavigationManager nav, Storage storage, IJSRuntime js) : IAsyncDisposable
{
    private sealed class ForeverRetry : IRetryPolicy
    {
        private static readonly TimeSpan[] Delays = [TimeSpan.Zero, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5)];
        public TimeSpan? NextRetryDelay(RetryContext context) => Delays[Math.Min(context.PreviousRetryCount, Delays.Length - 1)];
    }

    private HubConnection? _hub;
    private readonly SemaphoreSlim _startLock = new(1, 1);
    private DotNetObjectReference<GameClient>? _jsRef;

    public PlayerView? View { get; private set; }
    public TableView? Table { get; private set; }
    /// <summary>Set when this device is a TV at /tv.</summary>
    public ScreenView? Screen { get; private set; }
    public LinkState State { get; private set; } = LinkState.Offline;
    public string? KickedReason { get; private set; }
    /// <summary>Set when the room this phone or table screen was in has closed.</summary>
    public string? ClosedReason { get; private set; }
    public Session? Session { get; private set; }

    /// <summary>Server clock minus local clock, so countdowns agree across phones.</summary>
    public long ClockOffsetMs { get; private set; }
    public long ServerNowMs => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + ClockOffsetMs;

    public event Action? Changed;
    public event Action<string>? Error;

    // ── Connection ───────────────────────────────────────────────────────

    private async Task<HubConnection> Hub()
    {
        if (_hub is { State: HubConnectionState.Connected }) return _hub;
        await _startLock.WaitAsync();
        try
        {
            if (_hub is null)
            {
                _hub = new HubConnectionBuilder()
                    .WithUrl(nav.ToAbsoluteUri(HubSettings.Path))
                    .WithAutomaticReconnect(new ForeverRetry())
                    .AddJsonProtocol(o => HubSettings.Configure(o.PayloadSerializerOptions))
                    .Build();
                _hub.On<PlayerView>(nameof(IGameClient.View), OnView);
                _hub.On<TableView>(nameof(IGameClient.Table), OnTable);
                _hub.On<ScreenView>(nameof(IGameClient.Screen), OnScreen);
                _hub.On<string>(nameof(IGameClient.Kicked), OnKicked);
                _hub.On<string>(nameof(IGameClient.RoomClosed), OnRoomClosed);
                _hub.Reconnecting += _ => { SetState(LinkState.Reconnecting); return Task.CompletedTask; };
                _hub.Reconnected += async _ => { SetState(LinkState.Online); await Rebind(); };
                _hub.Closed += async _ => { SetState(LinkState.Offline); await RestartLoop(); };

                _jsRef = DotNetObjectReference.Create(this);
                await js.InvokeVoidAsync("nightglass.onVisible", _jsRef);
            }
            if (_hub.State == HubConnectionState.Disconnected)
            {
                SetState(LinkState.Connecting);
                await _hub.StartAsync();
                SetState(LinkState.Online);
            }
            return _hub;
        }
        finally
        {
            _startLock.Release();
        }
    }

    private async Task RestartLoop()
    {
        for (var attempt = 0; _hub is { State: HubConnectionState.Disconnected }; attempt++)
        {
            await Task.Delay(TimeSpan.FromSeconds(Math.Min(10, 1 + attempt)));
            try
            {
                await Hub();
                await Rebind();
                return;
            }
            catch
            {
                // keep trying
            }
        }
    }

    /// <summary>Called from JS when the page becomes visible again (phone unlocked).</summary>
    [JSInvokable]
    public async Task OnVisible()
    {
        if (_hub is { State: HubConnectionState.Disconnected })
        {
            try
            {
                await Hub();
                await Rebind();
            }
            catch
            {
                // RestartLoop will keep going
            }
        }
    }

    private async Task Rebind()
    {
        _announcedRoom = null; // the server may have restarted and forgotten which room our TVs follow
        if (_screenMode)
            await WatchScreen();
        else if (Table is not null && _tableCode is { } code)
            await WatchTable(code);
        else if (Session is { } s)
            await Rejoin(s.Code);
    }

    private void SetState(LinkState state)
    {
        State = state;
        Changed?.Invoke();
    }

    /// <summary>Accept a new view (from the server, or from a test double).</summary>
    protected void Accept(PlayerView view) => OnView(view);

    protected void AcceptTable(TableView view) => OnTable(view);

    protected void ReportError(string error) => Error?.Invoke(error);

    private void OnView(PlayerView view)
    {
        ClockOffsetMs = view.ServerNowMs - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        View = view;
        Changed?.Invoke();
        if (view.YouAreHost && view.RoomCode != _announcedRoom)
        {
            _announcedRoom = view.RoomCode;
            _ = AnnounceToScreens();
        }
    }

    // ── TVs ──────────────────────────────────────────────────────────────

    private string? _announcedRoom;
    private bool _screenMode;

    /// <summary>Tell TVs paired to this phone to show the room it's hosting (harmless if there are none).</summary>
    private async Task AnnounceToScreens()
    {
        try
        {
            await Send(HubMethods.ShowOnScreens, await storage.OwnerKey());
        }
        catch
        {
            // best effort; retried after the next reconnect
        }
    }

    /// <summary>Invoke without surfacing errors to the UI.</summary>
    protected virtual async Task<string?> Send(string method, params object?[] args) =>
        await (await Hub()).InvokeCoreAsync<string?>(method, args);

    /// <summary>On the TV: connect as a screen, remembering any earlier pairing.</summary>
    public virtual async Task<string?> WatchScreen()
    {
        _screenMode = true;
        try
        {
            var hub = await Hub();
            OnScreen(await hub.InvokeAsync<ScreenView>(HubMethods.WatchScreen, await storage.LoadScreenOwner()));
            return null;
        }
        catch (Exception e)
        {
            return $"Can't reach the server ({e.Message}).";
        }
    }

    /// <summary>On the TV: forget the pairing and show a fresh code.</summary>
    public async Task ForgetScreen()
    {
        await storage.SaveScreenOwner(null);
        Table = null;
        await WatchScreen();
    }

    /// <summary>On the host's phone: pair with the TV showing <paramref name="code"/>.</summary>
    public async Task<bool> PairScreen(string code) =>
        await Do(HubMethods.PairScreen, code.Trim(), await storage.OwnerKey());

    /// <summary>On the host's phone: unpair every TV, including ones that are switched off right now.</summary>
    public async Task<bool> UnpairScreens()
    {
        if (!await Do(HubMethods.UnpairScreens, await storage.OwnerKey())) return false;
        await storage.RotateOwnerKey();
        _announcedRoom = null;
        return true;
    }

    protected void AcceptScreen(ScreenView view) => OnScreen(view);

    private async void OnScreen(ScreenView view)
    {
        Screen = view;
        if (view.RoomCode is null || view.RoomCode != Table?.RoomCode) Table = null;
        Changed?.Invoke();
        try
        {
            if (view.OwnerId != await storage.LoadScreenOwner()) await storage.SaveScreenOwner(view.OwnerId);
        }
        catch
        {
            // storage unavailable (private mode): pairing just won't survive a reload
        }
    }

    private void OnTable(TableView view)
    {
        ClockOffsetMs = view.ServerNowMs - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        Table = view;
        Changed?.Invoke();
    }

    private async void OnKicked(string reason)
    {
        KickedReason = reason;
        View = null;
        Session = null;
        await storage.ClearSession();
        Changed?.Invoke();
    }

    protected void AcceptRoomClosed(string reason) => OnRoomClosed(reason);

    private async void OnRoomClosed(string reason)
    {
        ClosedReason = reason;
        View = null;
        Table = null;
        _tableCode = null;
        var hadSession = Session is not null;
        Session = null;
        Changed?.Invoke();
        if (hadSession) await storage.ClearSession();
    }

    // ── Joining ──────────────────────────────────────────────────────────

    public Task<JoinResult> CreateRoom(string name) => Join(h => h.InvokeAsync<JoinResult>(HubMethods.CreateRoom, name));

    public Task<JoinResult> JoinRoom(string code, string name) =>
        Join(h => h.InvokeAsync<JoinResult>(HubMethods.JoinRoom, code.Trim().ToUpperInvariant(), name));

    /// <summary>Rejoin a room with the stored token. Returns false if there's no usable session for it.</summary>
    public async Task<bool> Rejoin(string code)
    {
        var session = Session ?? await storage.LoadSession();
        if (session is null || !string.Equals(session.Code, code, StringComparison.OrdinalIgnoreCase)) return false;
        var result = await Join(h => h.InvokeAsync<JoinResult>(HubMethods.Rejoin, session.Code, session.Token));
        if (!result.Ok) await storage.ClearSession();
        return result.Ok;
    }

    public async Task<Session?> StoredSession() => Session ?? await storage.LoadSession();

    private string? _tableCode;

    public virtual async Task<string?> WatchTable(string code)
    {
        _tableCode = code;
        ClosedReason = null;
        try
        {
            var hub = await Hub();
            return await hub.InvokeAsync<string?>(HubMethods.WatchTable, code);
        }
        catch (Exception e)
        {
            return $"Can't reach the server ({e.Message}).";
        }
    }

    /// <summary>Host only: end the room for everyone. On success this phone forgets the room too.</summary>
    public virtual async Task<bool> CloseRoom()
    {
        if (!await Do(HubMethods.CloseRoom)) return false;
        Session = null;
        View = null;
        ClosedReason = null;
        await storage.ClearSession();
        Changed?.Invoke();
        return true;
    }

    /// <summary>Whether the server connection is up right now.</summary>
    protected virtual bool IsConnected => _hub is { State: HubConnectionState.Connected };

    public async Task Leave()
    {
        if (IsConnected) await Do(HubMethods.Leave);
        Session = null;
        View = null;
        await storage.ClearSession();
        if (_hub is not null) await _hub.StopAsync();
        Changed?.Invoke();
    }

    private async Task<JoinResult> Join(Func<HubConnection, Task<JoinResult>> call)
    {
        try
        {
            var hub = await Hub();
            var result = await call(hub);
            if (result is { Ok: true, RoomCode: { } code, PlayerId: { } id, Token: { } token })
            {
                KickedReason = null;
                ClosedReason = null;
                Session = new Session(code, id, token);
                await storage.SaveSession(Session);
            }
            return result;
        }
        catch (Exception e)
        {
            return JoinResult.Fail($"Can't reach the server ({e.Message}).");
        }
    }

    // ── Actions ──────────────────────────────────────────────────────────

    /// <summary>Invoke a hub method that returns null or an error; errors are raised on <see cref="Error"/>.</summary>
    public virtual async Task<bool> Do(string method, params object?[] args)
    {
        string? error;
        try
        {
            var hub = await Hub();
            error = await hub.InvokeCoreAsync<string?>(method, args);
        }
        catch (Exception e)
        {
            error = $"Connection problem: {e.Message}";
        }
        if (error is not null) Error?.Invoke(error);
        return error is null;
    }

    public async ValueTask DisposeAsync()
    {
        if (_hub is not null) await _hub.DisposeAsync();
        _jsRef?.Dispose();
    }
}

public sealed record Session(string Code, string PlayerId, string Token);
