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
    public LinkState State { get; private set; } = LinkState.Offline;
    public string? KickedReason { get; private set; }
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
                _hub.On<string>(nameof(IGameClient.Kicked), OnKicked);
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
        if (Table is not null && _tableCode is { } code)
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

    protected void ReportError(string error) => Error?.Invoke(error);

    private void OnView(PlayerView view)
    {
        ClockOffsetMs = view.ServerNowMs - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        View = view;
        Changed?.Invoke();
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

    public async Task<string?> WatchTable(string code)
    {
        _tableCode = code;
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

    public async Task Leave()
    {
        if (_hub is { State: HubConnectionState.Connected }) await Do(HubMethods.Leave);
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
