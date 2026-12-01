using System.Collections.Concurrent;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Nightglass.Contracts;
using Nightglass.Engine;

namespace Nightglass.Server.Tests;

/// <summary>End to end over real SignalR (long polling through the in-memory test server).</summary>
public class HubTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private sealed class Client : IAsyncDisposable
    {
        public HubConnection Connection { get; }
        public ConcurrentQueue<PlayerView> Views { get; } = new();
        public PlayerView? Latest => Views.LastOrDefault();

        public Client(WebApplicationFactory<Program> factory)
        {
            var server = factory.Server;
            Connection = new HubConnectionBuilder()
                .WithUrl(new Uri(server.BaseAddress, HubSettings.Path), o =>
                {
                    o.Transports = HttpTransportType.LongPolling;
                    o.HttpMessageHandlerFactory = _ => server.CreateHandler();
                })
                .AddJsonProtocol(o => HubSettings.Configure(o.PayloadSerializerOptions))
                .Build();
            Connection.On<PlayerView>(nameof(IGameClient.View), v => Views.Enqueue(v));
        }

        public async Task<PlayerView> WaitFor(Func<PlayerView, bool> condition)
        {
            for (var i = 0; i < 100; i++)
            {
                if (Latest is { } v && condition(v)) return v;
                await Task.Delay(50);
            }
            throw new TimeoutException("Expected view never arrived.");
        }

        public ValueTask DisposeAsync() => Connection.DisposeAsync();
    }

    private async Task<Client> Connect()
    {
        var client = new Client(factory);
        await client.Connection.StartAsync();
        return client;
    }

    [Fact]
    public async Task Create_join_start_and_receive_private_views()
    {
        await using var ana = await Connect();
        await using var ben = await Connect();
        await using var cy = await Connect();

        var created = await ana.Connection.InvokeAsync<JoinResult>("CreateRoom", "Ana");
        Assert.True(created.Ok, created.Error);
        Assert.Matches("^[A-Z]{4}$", created.RoomCode!);

        Assert.True((await ben.Connection.InvokeAsync<JoinResult>("JoinRoom", created.RoomCode, "Ben")).Ok);
        Assert.True((await cy.Connection.InvokeAsync<JoinResult>("JoinRoom", created.RoomCode, "Cy")).Ok);
        Assert.False((await cy.Connection.InvokeAsync<JoinResult>("JoinRoom", "ZZZZ", "Cy")).Ok);

        await ana.WaitFor(v => v.Players.Count == 3);
        Assert.Null(await ana.Connection.InvokeAsync<string?>("StartGame"));

        // Everyone looks at their card first; the night starts once all three are ready.
        foreach (var c in new[] { ana, ben, cy })
        {
            var reveal = await c.WaitFor(v => v.Phase == RoomPhase.Reveal);
            Assert.NotNull(reveal.StartingRole);
            Assert.Null(reveal.Prompt);
            Assert.Null(await c.Connection.InvokeAsync<string?>("Ready"));
        }

        foreach (var c in new[] { ana, ben, cy })
        {
            var view = await c.WaitFor(v => v.Phase == RoomPhase.Night);
            Assert.NotNull(view.StartingRole);
            // Polymorphic events survive the trip, and only this seat's secrets arrive.
            var dealt = Assert.Single(view.Knowledge.OfType<RoleDealt>());
            Assert.Equal(view.YourSeat, dealt.Seat);
            Assert.Equal(view.StartingRole, dealt.Role);
            Assert.NotNull(view.Prompt);
        }

        Assert.Equal("Only the host can do that.", await ben.Connection.InvokeAsync<string?>("Pause"));
    }

    [Fact]
    public async Task Rejoin_with_token_after_reconnecting()
    {
        await using var ana = await Connect();
        var created = await ana.Connection.InvokeAsync<JoinResult>("CreateRoom", "Ana");
        await ana.Connection.StopAsync();

        await using var again = await Connect();
        var rejoined = await again.Connection.InvokeAsync<JoinResult>("Rejoin", created.RoomCode, created.Token);
        Assert.True(rejoined.Ok);
        Assert.Equal(created.PlayerId, rejoined.PlayerId);
        var view = await again.WaitFor(v => v.Players.Single().Connected);
        Assert.True(view.YouAreHost);
    }

    [Fact]
    public async Task Votes_travel_as_vote_choices()
    {
        await using var ana = await Connect();
        var created = await ana.Connection.InvokeAsync<JoinResult>("CreateRoom", "Ana");
        Assert.Null(await ana.Connection.InvokeAsync<string?>("AddBots", 2));
        Assert.Null(await ana.Connection.InvokeAsync<string?>("StartGame"));

        // It's night, so the vote is refused, but for the phase, which proves the VoteChoice deserialized.
        var error = await ana.Connection.InvokeAsync<string?>("SelectVote", VoteChoice.For(1));
        Assert.Equal("Voting is not open.", error);
        Assert.NotNull(created.Token);
    }

    [Fact]
    public async Task Tv_pairs_with_the_host_and_follows_their_rooms()
    {
        await using var tv = await Connect();
        var screens = new ConcurrentQueue<ScreenView>();
        var tables = new ConcurrentQueue<TableView>();
        tv.Connection.On<ScreenView>(nameof(IGameClient.Screen), screens.Enqueue);
        tv.Connection.On<TableView>(nameof(IGameClient.Table), tables.Enqueue);

        var first = await tv.Connection.InvokeAsync<ScreenView>("WatchScreen", (string?)null);
        Assert.Matches("^[0-9]{4}$", first.PairCode!);

        await using var host = await Connect();
        var room = await host.Connection.InvokeAsync<JoinResult>("CreateRoom", "Ana");
        const string key = "host-phone-secret-0123456789";
        Assert.NotNull(await host.Connection.InvokeAsync<string?>("PairScreen", "abcd", key));
        Assert.Null(await host.Connection.InvokeAsync<string?>("PairScreen", first.PairCode, key));

        async Task Until(Func<bool> condition)
        {
            for (var i = 0; i < 100 && !condition(); i++) await Task.Delay(50);
            Assert.True(condition());
        }
        await Until(() => screens.LastOrDefault()?.RoomCode == room.RoomCode);
        await Until(() => tables.LastOrDefault()?.RoomCode == room.RoomCode);
        var ownerId = screens.Last().OwnerId;
        Assert.NotNull(ownerId);

        // The host starts another room: the TV follows.
        await using var host2 = await Connect();
        var next = await host2.Connection.InvokeAsync<JoinResult>("CreateRoom", "Ana");
        Assert.Null(await host2.Connection.InvokeAsync<string?>("ShowOnScreens", key));
        await Until(() => tables.LastOrDefault()?.RoomCode == next.RoomCode);

        // A TV reloading with its saved owner id lands straight in the current room.
        await using var tvAgain = await Connect();
        var resumed = await tvAgain.Connection.InvokeAsync<ScreenView>("WatchScreen", ownerId);
        Assert.Equal(next.RoomCode, resumed.RoomCode);

        // A non-host can't redirect TVs.
        await using var guest = await Connect();
        await guest.Connection.InvokeAsync<JoinResult>("JoinRoom", next.RoomCode, "Ben");
        Assert.NotNull(await guest.Connection.InvokeAsync<string?>("ShowOnScreens", "guest-secret-key-0123456789"));
    }

    private static async Task Until(Func<bool> condition)
    {
        for (var i = 0; i < 100 && !condition(); i++) await Task.Delay(50);
        Assert.True(condition());
    }

    [Fact]
    public async Task Host_closing_the_room_sends_everyone_home_and_frees_tvs()
    {
        await using var host = await Connect();
        await using var guest = await Connect();
        await using var pairedTv = await Connect();
        await using var table = await Connect();
        var closed = new ConcurrentQueue<(string Who, string Reason)>();
        var screens = new ConcurrentQueue<ScreenView>();
        foreach (var (name, c) in new[] { ("host", host), ("guest", guest), ("pairedTv", pairedTv), ("table", table) })
            c.Connection.On<string>(nameof(IGameClient.RoomClosed), r => closed.Enqueue((name, r)));
        pairedTv.Connection.On<ScreenView>(nameof(IGameClient.Screen), screens.Enqueue);

        var room = await host.Connection.InvokeAsync<JoinResult>("CreateRoom", "Ana");
        var joined = await guest.Connection.InvokeAsync<JoinResult>("JoinRoom", room.RoomCode, "Ben");
        var pair = await pairedTv.Connection.InvokeAsync<ScreenView>("WatchScreen", (string?)null);
        const string key = "close-room-host-key-0123456789";
        Assert.Null(await host.Connection.InvokeAsync<string?>("PairScreen", pair.PairCode, key));
        Assert.Null(await table.Connection.InvokeAsync<string?>("WatchTable", room.RoomCode));
        await Until(() => screens.LastOrDefault()?.RoomCode == room.RoomCode);

        Assert.NotNull(await guest.Connection.InvokeAsync<string?>("CloseRoom"));
        Assert.Null(await host.Connection.InvokeAsync<string?>("CloseRoom"));

        await Until(() => closed.Count >= 3);
        Assert.Equal(["guest", "host", "table"], closed.Select(c => c.Who).Order());
        Assert.All(closed, c => Assert.Equal("The host closed the room.", c.Reason));
        await Until(() => screens.LastOrDefault() is { RoomCode: null, OwnerId: not null });

        // The code is gone, and the guest's saved seat no longer works.
        await using var late = await Connect();
        Assert.False((await late.Connection.InvokeAsync<JoinResult>("JoinRoom", room.RoomCode, "Cy")).Ok);
        Assert.False((await late.Connection.InvokeAsync<JoinResult>("Rejoin", room.RoomCode, joined.Token)).Ok);
        Assert.Null(factory.Services.GetRequiredService<Rooms.RoomManager>().Get(room.RoomCode));
    }

    [Fact]
    public async Task Room_closes_when_the_last_player_leaves()
    {
        await using var ana = await Connect();
        await using var table = await Connect();
        var closed = new ConcurrentQueue<string>();
        table.Connection.On<string>(nameof(IGameClient.RoomClosed), closed.Enqueue);

        var room = await ana.Connection.InvokeAsync<JoinResult>("CreateRoom", "Ana");
        Assert.Null(await table.Connection.InvokeAsync<string?>("WatchTable", room.RoomCode));
        Assert.Null(await ana.Connection.InvokeAsync<string?>("Leave"));

        await Until(() => !closed.IsEmpty);
        Assert.Equal("Everyone has left the room.", closed.Single());
        Assert.Null(factory.Services.GetRequiredService<Rooms.RoomManager>().Get(room.RoomCode));
    }

    [Fact]
    public async Task Qr_code_is_an_svg_of_the_join_link()
    {
        var http = factory.CreateClient();
        var ok = await http.GetAsync("/qr/ABCD.svg");
        ok.EnsureSuccessStatusCode();
        Assert.Equal("image/svg+xml", ok.Content.Headers.ContentType!.MediaType);
        Assert.Contains("<svg", await ok.Content.ReadAsStringAsync());
        Assert.Equal(System.Net.HttpStatusCode.NotFound, (await http.GetAsync("/qr/AB1.svg")).StatusCode);
    }

    [Fact]
    public async Task Health_endpoint_responds()
    {
        var response = await factory.CreateClient().GetAsync("/health");
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"status\":\"ok\"", body);
        Assert.Contains("\"version\":\"0.0.0-dev\"", body);
        Assert.NotNull(factory.Services.GetService<Rooms.RoomManager>());
    }
}
