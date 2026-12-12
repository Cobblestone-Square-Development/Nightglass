using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;
using Nightglass.Contracts;
using Nightglass.Engine;
using Nightglass.Server.Rooms;
using Nightglass.Web.Pages;
using Nightglass.Web.Services;

namespace Nightglass.Web.Tests;

/// <summary>
/// A <see cref="GameClient"/> wired straight to a real server <see cref="Room"/>: every tap the UI sends is
/// executed by the real room/engine, and the resulting view is pushed back, all without a network.
/// </summary>
public sealed class RoomClient(Room room, string playerId, NavigationManager nav, IJSRuntime js)
    : GameClient(nav, new Storage(js), js), IDisposable
{
    // Never connects, so there's nothing to tear down (the DI container disposes synchronously).
    public void Dispose() { }

    public List<string> Calls { get; } = [];

    protected override bool IsConnected => true;
    public string PlayerId => playerId;

    /// <summary>When true this client is the shared table screen, not a player's phone.</summary>
    public bool AsTable { get; set; }

    public void Sync()
    {
        if (AsTable) AcceptTable(room.TableViewNow());
        else if (room.HasMember(playerId)) Accept(room.ViewFor(playerId));
    }

    /// <summary>Background calls (announcing to paired TVs), recorded rather than sent.</summary>
    public List<string> Background { get; } = [];

    protected override Task<string?> Send(string method, params object?[] args)
    {
        Background.Add(method);
        return Task.FromResult<string?>(null);
    }

    /// <summary>Pretend to be a TV that the server says is in this state.</summary>
    public void ShowScreen(ScreenView view, bool withTable)
    {
        AcceptScreen(view);
        if (withTable) AcceptTable(room.TableViewNow());
    }

    /// <summary>Pretend the server says this room has closed.</summary>
    public void ShowRoomClosed(string reason) => AcceptRoomClosed(reason);

    public override Task<string?> WatchScreen() => Task.FromResult<string?>(null);

    public override Task<string?> WatchTable(string code)
    {
        AsTable = true;
        Sync();
        return Task.FromResult<string?>(null);
    }

    public override Task<bool> Do(string method, params object?[] args)
    {
        Calls.Add(method);
        var me = playerId;
        var error = method switch
        {
            HubMethods.ChoosePlayers => room.Act(me, s => new ChoosePlayers(s, (int[])args[0]!)),
            HubMethods.ChooseCenter => room.Act(me, s => new ChooseCenter(s, (int[])args[0]!)),
            HubMethods.PickpocketDecide => room.Act(me, s => new PickpocketDecide(s, (bool)args[0]!)),
            HubMethods.Acknowledge => room.Act(me, s => new Acknowledge(s)),
            HubMethods.Pass => room.Act(me, s => new Pass(s)),
            HubMethods.SelectVote => room.Act(me, s => new SelectVote(s, (VoteChoice)args[0]!)),
            HubMethods.LockVote => room.Act(me, s => new LockVote(s)),
            HubMethods.StartVotingNow => room.StartVotingNow(me),
            HubMethods.ForceStep => room.ForceStep(me),
            HubMethods.Ready => room.Ready(me),
            HubMethods.Suspect => room.Act(me, s => new NameSuspect(s, (int)args[0]!)),
            HubMethods.SetMode => room.SetMode(me, (GameMode)args[0]!),
            HubMethods.StartGame => room.StartGame(me),
            HubMethods.ReturnToLobby => room.ReturnToLobby(me),
            HubMethods.Pause => room.Pause(me),
            HubMethods.Unpause => room.Resume(me),
            HubMethods.SetRoster => room.SetRoster(me, (RoleId[]?)args[0]),
            HubMethods.SetPreset => room.SetPreset(me, (string)args[0]!),
            HubMethods.SetDaySeconds => room.SetDaySeconds(me, (int?)args[0]),
            HubMethods.AddBots => room.AddBots(me, (int)args[0]!),
            HubMethods.CloseRoom => room.Close(me).Error,
            HubMethods.Leave => room.Leave(me),
            _ => throw new NotSupportedException($"Test client doesn't support {method}."),
        };
        Sync();
        if (error is not null) ReportError(error);
        return Task.FromResult(error is null);
    }
}

/// <summary>
/// A table of players with a known deal. "Me" is rendered through the real <see cref="RoomPage"/>;
/// everyone else is driven directly through the room.
/// </summary>
public sealed class Table : BunitContext
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 1, 1, 21, 0, 0, TimeSpan.Zero));
    private readonly RoomOptions _options = new() { AllowBots = true };

    public Room Room { get; }
    public string[] Ids { get; }
    public string[] Names { get; }
    public int Me { get; }
    public RoomClient Client => (RoomClient)Services.GetRequiredService<GameClient>();
    public string Host => Ids[0];

    /// <param name="me">Which seat the rendered phone belongs to.</param>
    /// <param name="deal">Players' cards in seat order, then the 3 center cards.</param>
    public Table(int me, params RoleId[] deal)
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Room = new Room("TEST", _time, _options);
        Names = Enumerable.Range(0, deal.Length - SetupRules.CenterCards).Select(i => $"P{i}").ToArray();
        Ids = Names.Select(n => Room.Join(n, $"conn-{n}").PlayerId!).ToArray();
        Me = me;

        Room.GameFactory = (setup, seed) => Game.CreateWithDeal(setup, deal, seed);
        Assert.Null(Room.SetRoster(Host, deal));

        Services.AddSingleton<UiState>();
        Services.AddSingleton<TimeProvider>(_time);
        var playerId = Ids[me];
        Services.AddSingleton(sp => new Storage(sp.GetRequiredService<IJSRuntime>()));
        Services.AddSingleton<GameClient>(sp =>
            new RoomClient(Room, playerId, sp.GetRequiredService<NavigationManager>(), sp.GetRequiredService<IJSRuntime>()));
    }

    /// <param name="ready">Everyone taps Continue on the card screen, so the night starts (CardFirstUiTests covers that screen).</param>
    public void Start(bool ready = true)
    {
        Assert.Null(Room.StartGame(Host));
        if (ready)
            foreach (var id in Ids) Assert.Null(Room.Ready(id));
        Client.Sync();
    }

    public IRenderedComponent<RoomPage> Render()
    {
        Client.Sync();
        return Render<RoomPage>(p => p.Add(x => x.Code, "TEST"));
    }

    /// <summary>The table screen. At the results it first plays the build-up after the vote by itself; unless
    /// <paramref name="buildUp"/>, it's skipped straight to the results.</summary>
    public IRenderedComponent<TablePage> RenderTable(bool buildUp = false)
    {
        Client.AsTable = true;
        Client.Sync();
        var cut = Render<TablePage>(p => p.Add(x => x.Code, "TEST"));
        if (!buildUp && cut.FindAll(".reveal-show [aria-label='Skip to the table']") is [var skip, ..]) skip.Click();
        return cut;
    }

    public PlayerView View => Room.ViewFor(Ids[Me]);

    /// <summary>Let time pass (the server ticker runs every 250ms).</summary>
    public void Advance(double seconds)
    {
        for (var t = 0.0; t < seconds; t += 0.25)
        {
            _time.Advance(TimeSpan.FromMilliseconds(250));
            Room.Tick();
        }
        // Let anything a screen had waiting on the clock finish before the next view arrives.
        Renderer.Dispatcher.InvokeAsync(() => { }).GetAwaiter().GetResult();
        Client.Sync();
    }

    /// <summary>Skip night steps (as the host would) until <paramref name="role"/>'s step.</summary>
    public void SkipTo(RoleId role)
    {
        for (var i = 0; i < 30 && View.Step?.Role != role; i++)
        {
            Advance(_options.NightStepSeconds + 0.5);
            if (View.Step?.Role != role && View.Phase == RoomPhase.Night) Room.ForceStep(Host);
            Client.Sync();
        }
        Assert.Equal(role, View.Step?.Role);
    }

    /// <summary>Finish the night: everyone else's steps are forced.</summary>
    public void ToDay()
    {
        for (var i = 0; i < 30 && View.Phase == RoomPhase.Night; i++)
        {
            Advance(_options.NightStepSeconds + 0.5);
            if (View.Phase == RoomPhase.Night) Room.ForceStep(Host);
        }
        Client.Sync();
        Assert.Equal(RoomPhase.Day, View.Phase);
    }

    /// <summary>Another player acts directly through the room.</summary>
    public void Act(int seat, Func<int, PlayerCommand> make)
    {
        Assert.Null(Room.Act(Ids[seat], make));
        Client.Sync();
    }
}
