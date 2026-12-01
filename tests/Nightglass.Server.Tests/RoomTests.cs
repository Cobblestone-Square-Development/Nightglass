using Microsoft.Extensions.Time.Testing;
using Nightglass.Contracts;
using Nightglass.Engine;
using Nightglass.Server.Rooms;

namespace Nightglass.Server.Tests;

public class RoomTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 1, 1, 20, 0, 0, TimeSpan.Zero));
    private readonly RoomOptions _options = new() { AllowBots = true };
    private readonly Room _room;

    public RoomTests() => _room = new Room("TEST", _time, _options);

    private string Join(string name, string? conn = null)
    {
        var result = _room.Join(name, conn ?? $"conn-{name}");
        Assert.True(result.Ok, result.Error);
        return result.PlayerId!;
    }

    private static void Ok(string? error) => Assert.Null(error);

    private (string Host, string B, string C) ThreeHumans() => (Join("Ana"), Join("Ben"), Join("Cy"));

    private void Advance(double seconds)
    {
        // Step in small increments, like the real ticker.
        for (var t = 0.0; t < seconds; t += 0.25)
        {
            _time.Advance(TimeSpan.FromMilliseconds(250));
            _room.Tick();
        }
    }

    /// <summary>Any legal action for a human whose phone shows a real prompt.</summary>
    private void ActIfPrompted(string playerId)
    {
        var view = _room.ViewFor(playerId);
        if (view.Prompt is not { IsDecoy: false } p || view.YourSeat is not { } me) return;
        var seats = Enumerable.Range(0, view.SeatNames.Count).Where(s => p.AllowSelf || s != me).ToArray();
        Ok(_room.Act(playerId, seat => p.Kind switch
        {
            PromptKind.ChoosePlayers => new ChoosePlayers(seat, seats.Take(p.Count).ToArray()),
            PromptKind.ChooseCenter => new ChooseCenter(seat, Enumerable.Range(0, p.Count).ToArray()),
            PromptKind.PickpocketDecide => new PickpocketDecide(seat, false),
            _ => new Acknowledge(seat),
        }));
    }

    private void PlayToDay(string host, params string[] humans)
    {
        for (var i = 0; i < 500 && _room.ViewFor(host).Phase == RoomPhase.Night; i++)
        {
            foreach (var h in humans.Prepend(host)) ActIfPrompted(h);
            Advance(0.5);
        }
        Assert.Equal(RoomPhase.Day, _room.ViewFor(host).Phase);
    }

    private void PlayToResults(string host, params string[] humans)
    {
        for (var i = 0; i < 2000 && _room.ViewFor(host).Phase != RoomPhase.Results; i++)
        {
            var phase = _room.ViewFor(host).Phase;
            foreach (var h in humans) ActIfPrompted(h);
            if (phase == RoomPhase.Day) Ok(_room.StartVotingNow(host));
            if (phase == RoomPhase.Voting)
                foreach (var h in humans)
                {
                    var v = _room.ViewFor(h);
                    if (v.YourVoteLocked) continue;
                    Ok(_room.Act(h, seat => new SelectVote(seat, VoteChoice.NoOne)));
                    Ok(_room.Act(h, seat => new LockVote(seat)));
                }
            Advance(0.5);
        }
        Assert.Equal(RoomPhase.Results, _room.ViewFor(host).Phase);
    }

    // ── Membership ───────────────────────────────────────────────────────

    [Fact]
    public void First_joiner_is_host_and_names_are_unique()
    {
        var host = Join("Ana");
        Assert.True(_room.ViewFor(host).YouAreHost);
        Assert.False(_room.Join("ana", "x").Ok);
        Assert.False(_room.Join("  ", "y").Ok);
        Assert.False(_room.Join(new string('x', 21), "z").Ok);
    }

    [Fact]
    public void Rejoining_with_the_token_restores_the_same_player()
    {
        var first = _room.Join("Ana", "c1");
        _room.Disconnect("c1");
        Assert.False(_room.ViewFor(first.PlayerId!).Players[0].Connected);

        var again = _room.Resume(first.Token!, "c2");
        Assert.True(again.Ok);
        Assert.Equal(first.PlayerId, again.PlayerId);
        Assert.True(_room.ViewFor(first.PlayerId!).Players[0].Connected);
        Assert.False(_room.Resume("not-a-token", "c3").Ok);
    }

    [Fact]
    public void Only_the_host_can_run_the_game()
    {
        var (_, b, _) = ThreeHumans();
        Assert.Contains("host", _room.StartGame(b));
        Assert.Contains("host", _room.SetRoster(b, null));
        Assert.Contains("host", _room.SetPreset(b, "moonrise"));
        Assert.Contains("host", _room.Pause(b));
    }

    [Fact]
    public void Host_passes_to_a_present_player_after_the_grace_period()
    {
        var host = _room.Join("Ana", "h").PlayerId!;
        var b = Join("Ben");
        _room.Disconnect("h");
        Advance(_options.HostGraceSeconds - 5);
        Assert.True(_room.ViewFor(host).YouAreHost);
        Advance(10);
        Assert.True(_room.ViewFor(b).YouAreHost);
    }

    // ── Setup ────────────────────────────────────────────────────────────

    [Fact]
    public void Auto_roster_follows_the_preset_for_the_player_count()
    {
        var (host, _, _) = ThreeHumans();
        var view = _room.ViewFor(host);
        Assert.True(view.RosterIsAuto);
        Assert.Equal(Presets.ForPlayers(3)!.Roster, view.Roster);
        Join("Dee");
        Assert.Equal(Presets.ForPlayers(4)!.Roster, _room.ViewFor(host).Roster);
    }

    [Fact]
    public void Classic_is_the_default_preset()
    {
        var (host, _, _) = ThreeHumans();
        Assert.Equal(Presets.DefaultId, _room.ViewFor(host).PresetId);
    }

    [Fact]
    public void A_chosen_preset_follows_the_player_count()
    {
        var (host, b, _) = ThreeHumans();
        Ok(_room.SetPreset(host, "witching-hour"));
        Assert.Equal("witching-hour", _room.ViewFor(b).PresetId);
        Assert.True(_room.ViewFor(b).RosterIsAuto);
        Assert.Equal(Presets.WitchingHour.For(3)!.Roster, _room.ViewFor(host).Roster);
        Join("Dee");
        Assert.Equal(Presets.WitchingHour.For(4)!.Roster, _room.ViewFor(host).Roster);
        Assert.Empty(_room.ViewFor(host).SetupIssues);
    }

    [Fact]
    public void A_custom_roster_clears_the_preset_and_a_preset_replaces_it_again()
    {
        var (host, _, _) = ThreeHumans();
        Ok(_room.SetPreset(host, "moonrise"));
        var custom = Presets.Moonrise.For(3)!.Roster.ToArray();
        custom[^1] = RoleId.Villager;
        Ok(_room.SetRoster(host, custom));
        Assert.Null(_room.ViewFor(host).PresetId);
        Assert.False(_room.ViewFor(host).RosterIsAuto);
        Assert.Equal(custom, _room.ViewFor(host).Roster);

        Ok(_room.SetPreset(host, "classic"));
        Assert.Equal(Presets.ForPlayers(3)!.Roster, _room.ViewFor(host).Roster);
    }

    [Fact]
    public void Unknown_presets_are_rejected_and_presets_stay_between_rounds()
    {
        var (host, _, _) = ThreeHumans();
        Assert.Equal("Unknown preset.", _room.SetPreset(host, "nope"));
        Ok(_room.SetPreset(host, "moonrise"));
        Ok(_room.StartGame(host));
        Assert.NotNull(_room.SetPreset(host, "classic")); // not mid-game
        Assert.Equal("moonrise", _room.ViewFor(host).PresetId);
    }

    [Fact]
    public void Custom_roster_with_errors_cannot_start()
    {
        var (host, _, _) = ThreeHumans();
        Ok(_room.SetRoster(host, [RoleId.Werewolf, RoleId.Seer]));
        Assert.Contains(_room.ViewFor(host).SetupIssues, i => i.Severity == IssueSeverity.Error);
        Assert.NotNull(_room.StartGame(host));
    }

    [Fact]
    public void Day_length_defaults_by_player_count_and_has_a_floor()
    {
        var (host, _, _) = ThreeHumans();
        Assert.Equal(300, _room.ViewFor(host).Settings.DaySeconds);
        Assert.Equal(450, _options.DefaultDaySeconds(10));
        Assert.NotNull(_room.SetDaySeconds(host, 120));
        Ok(_room.SetDaySeconds(host, 600));
        Assert.Equal(600, _room.ViewFor(host).Settings.DaySeconds);
        Assert.False(_room.ViewFor(host).Settings.DaySecondsIsDefault);
    }

    [Fact]
    public void Seats_can_be_reordered_in_the_lobby()
    {
        var (host, b, c) = ThreeHumans();
        Ok(_room.MoveSeat(host, c, 0));
        Assert.Equal(["Cy", "Ana", "Ben"], _room.ViewFor(host).Players.Select(p => p.Name));
        Ok(_room.StartGame(host));
        Assert.Equal(0, _room.ViewFor(c).YourSeat);
        Assert.NotNull(_room.MoveSeat(host, b, 0));
    }

    // ── Game flow ────────────────────────────────────────────────────────

    [Fact]
    public void Each_phone_sees_only_its_own_role_and_knowledge()
    {
        var (host, b, c) = ThreeHumans();
        Ok(_room.StartGame(host));
        foreach (var id in new[] { host, b, c })
        {
            var view = _room.ViewFor(id);
            Assert.NotNull(view.StartingRole);
            Assert.All(view.Knowledge, e => Assert.Contains(view.YourSeat!.Value, e.Visibility.Seats));
            Assert.Null(view.Result);
        }
        var table = _room.TableViewNow();
        Assert.Equal(RoomPhase.Night, table.Phase);
        Assert.Null(table.Result);
    }

    [Fact]
    public void Night_step_never_ends_before_its_minimum_time()
    {
        var (host, b, c) = ThreeHumans();
        Ok(_room.StartGame(host));
        var firstStep = _room.ViewFor(host).Step!;
        foreach (var id in new[] { host, b, c }) ActIfPrompted(id);
        Advance(_options.NightStepSeconds - 1);
        Assert.Equal(firstStep.Index, _room.ViewFor(host).Step!.Index);
        Advance(2);
        Assert.NotEqual(firstStep.Index, _room.ViewFor(host).Step?.Index);
    }

    [Fact]
    public void Stalled_step_becomes_overdue_and_host_can_force_it_only_after_the_minimum()
    {
        var (host, _, _) = ThreeHumans();
        Ok(_room.StartGame(host));
        // Nobody acts. Steps for center-only roles still advance on their own; the first step
        // with a real actor stalls, goes overdue, and the host forces it.
        while (_room.ViewFor(host).Step is { } step)
        {
            Assert.NotNull(_room.ForceStep(host)); // never before the minimum time
            Advance(_options.NightStepSeconds + 0.5);
            if (_room.ViewFor(host).Step?.Index != step.Index) continue;

            Assert.False(_room.ViewFor(host).Step!.Overdue);
            Advance(_options.NightStepOverdueSeconds - _options.NightStepSeconds);
            Assert.True(_room.ViewFor(host).Step!.Overdue);
            Ok(_room.ForceStep(host));
            Assert.NotEqual(step.Index, _room.ViewFor(host).Step?.Index);
            return;
        }
        Assert.Fail("With 3 players at least one has a night role, so some step must stall.");
    }

    [Fact]
    public void Full_game_with_bots_reaches_results_and_scores()
    {
        var host = Join("Ana");
        Ok(_room.AddBots(host, 4));
        Ok(_room.StartGame(host));
        PlayToResults(host, host);

        var view = _room.ViewFor(host);
        Assert.NotNull(view.Result);
        Assert.Equal(5, view.Result!.Table.Count);
        Assert.Equal(5, view.Result.KnewBySeat.Count);
        Assert.All(view.Players, p => Assert.Equal(1, p.Played));
        Assert.Equal(view.Result.Outcome.Winners.Count, view.Players.Sum(p => p.Wins));
        Assert.NotNull(_room.TableViewNow().Result);
    }

    [Fact]
    public void Day_timer_opens_the_vote_and_vote_timer_closes_it()
    {
        var host = Join("Ana");
        Ok(_room.AddBots(host, 2));
        Ok(_room.StartGame(host));
        for (var i = 0; i < 500 && _room.ViewFor(host).Phase == RoomPhase.Night; i++)
        {
            ActIfPrompted(host);
            Advance(0.5);
        }
        Assert.Equal(RoomPhase.Day, _room.ViewFor(host).Phase);
        Assert.NotNull(_room.ViewFor(host).Countdown!.DeadlineMs);

        Advance(_options.DefaultDaySeconds(3) - 2);
        Assert.Equal(RoomPhase.Day, _room.ViewFor(host).Phase);
        Advance(3);
        Assert.Equal(RoomPhase.Voting, _room.ViewFor(host).Phase);

        // The host never votes: the 15s timer closes the vote anyway (host abstains).
        Advance(_options.VoteSeconds + 1);
        var view = _room.ViewFor(host);
        Assert.Equal(RoomPhase.Results, view.Phase);
        Assert.Equal(VoteKind.Abstain, view.Result!.Table[view.YourSeat!.Value].Vote.Kind);
    }

    [Fact]
    public void Pause_freezes_the_day_timer()
    {
        var host = Join("Ana");
        Ok(_room.AddBots(host, 2));
        Ok(_room.StartGame(host));
        for (var i = 0; i < 500 && _room.ViewFor(host).Phase == RoomPhase.Night; i++)
        {
            ActIfPrompted(host);
            Advance(0.5);
        }
        Advance(100);
        Ok(_room.Pause(host));
        var paused = _room.ViewFor(host);
        Assert.True(paused.Paused);
        Assert.Null(paused.Countdown!.DeadlineMs);
        var remaining = paused.Countdown.PausedRemainingMs!.Value;
        Assert.InRange(remaining, 199_000, 201_000);

        Advance(3600);
        Assert.Equal(RoomPhase.Day, _room.ViewFor(host).Phase);
        Assert.NotNull(_room.Act(host, seat => new SelectVote(seat, VoteChoice.NoOne)));

        Ok(_room.Resume(host));
        var deadline = _room.ViewFor(host).Countdown!.DeadlineMs!.Value;
        Assert.Equal(_time.GetUtcNow().ToUnixTimeMilliseconds() + remaining, deadline);
    }

    [Fact]
    public void Calling_the_vote_while_paused_gives_the_full_vote_time_once_resumed()
    {
        var host = Join("Ana");
        Ok(_room.AddBots(host, 2));
        Ok(_room.StartGame(host));
        for (var i = 0; i < 500 && _room.ViewFor(host).Phase == RoomPhase.Night; i++)
        {
            ActIfPrompted(host);
            Advance(0.5);
        }
        Advance(100);
        Ok(_room.Pause(host));
        Advance(30);
        Ok(_room.StartVotingNow(host));

        var paused = _room.ViewFor(host);
        Assert.Equal(RoomPhase.Voting, paused.Phase);
        Assert.Equal(_options.VoteSeconds * 1000L, paused.Countdown!.PausedRemainingMs);

        Advance(60);
        Ok(_room.Resume(host));
        var deadline = _room.ViewFor(host).Countdown!.DeadlineMs!.Value;
        Assert.Equal(_time.GetUtcNow().ToUnixTimeMilliseconds() + _options.VoteSeconds * 1000L, deadline);
    }

    [Fact]
    public void Choosing_a_vote_only_updates_the_voters_own_view()
    {
        var (host, b, c) = ThreeHumans();
        Ok(_room.StartGame(host));
        PlayToDay(host, b, c);
        Ok(_room.StartVotingNow(host));

        Ok(_room.Act(b, seat => new SelectVote(seat, VoteChoice.NoOne)));
        var snapshot = _room.SnapshotFor(b);
        var (connections, view) = Assert.Single(snapshot.Players);
        Assert.Equal(["conn-Ben"], connections);
        Assert.Equal(VoteChoice.NoOne, view.YourVote);
        Assert.Null(snapshot.Table);
    }

    [Fact]
    public void Joining_mid_game_waits_and_can_be_handed_a_seat()
    {
        var (host, b, _) = ThreeHumans();
        Ok(_room.StartGame(host));
        var late = Join("Dee");
        var lateView = _room.ViewFor(late);
        Assert.Null(lateView.YourSeat);
        Assert.True(lateView.Players.Single(p => p.Id == late).Waiting);

        var (error, kicked) = _room.Kick(host, b);
        Assert.Null(error);
        Assert.Equal(["conn-Ben"], kicked);
        Ok(_room.HandSeat(host, 1, late));
        Assert.Equal(1, _room.ViewFor(late).YourSeat);
        Assert.NotNull(_room.ViewFor(late).StartingRole);
    }

    [Fact]
    public void Waiting_players_join_the_ring_after_the_game()
    {
        var host = Join("Ana");
        Ok(_room.AddBots(host, 2));
        Ok(_room.StartGame(host));
        var late = Join("Dee");
        PlayToResults(host, host);
        Assert.False(_room.ViewFor(late).Players.Single(p => p.Id == late).Waiting);
        Ok(_room.StartGame(host));
        Assert.NotNull(_room.ViewFor(late).YourSeat);
        Assert.Equal(2, _room.ViewFor(host).Round);
    }

    [Fact]
    public void Return_to_lobby_abandons_without_scoring()
    {
        var (host, _, _) = ThreeHumans();
        Ok(_room.StartGame(host));
        Ok(_room.ReturnToLobby(host));
        var view = _room.ViewFor(host);
        Assert.Equal(RoomPhase.Lobby, view.Phase);
        Assert.All(view.Players, p => Assert.Equal(0, p.Played));
    }

    [Fact]
    public void Leaving_removes_you_between_games_but_not_mid_game()
    {
        var (host, b, c) = ThreeHumans();
        Ok(_room.Leave(c));
        Assert.Equal(2, _room.ViewFor(host).Players.Count);
        Ok(_room.Leave(host));
        Assert.True(_room.ViewFor(b).YouAreHost);

        Join("Dee");
        Join("Eve");
        Ok(_room.StartGame(b));
        Assert.NotNull(_room.Leave(b));
    }

    [Fact]
    public void Bots_are_refused_unless_enabled()
    {
        var room = new Room("NOPE", _time, new RoomOptions { AllowBots = false });
        var host = room.Join("Ana", "c").PlayerId!;
        Assert.NotNull(room.AddBots(host, 2));
    }
}
