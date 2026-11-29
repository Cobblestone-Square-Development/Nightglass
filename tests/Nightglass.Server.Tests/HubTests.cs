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
    public async Task Health_endpoint_responds()
    {
        var response = await factory.CreateClient().GetAsync("/health");
        response.EnsureSuccessStatusCode();
        Assert.NotNull(factory.Services.GetService<Rooms.RoomManager>());
    }
}
