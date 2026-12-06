using static Nightglass.Engine.RoleId;
using static Nightglass.Engine.Tests.TestKit;

namespace Nightglass.Engine.Tests;

/// <summary>The Mimic copying every possible role: when it acts, as what, and which team it ends on.</summary>
public class MimicMatrixTests
{
    public static TheoryData<RoleId> CopyableRoles() => new(Enum.GetValues<RoleId>().Where(r => r != Mimic));

    /// <summary>
    /// Five players: 0 = Mimic, 1 = the copied role, 2 = Werewolf (or Villager if the copied role is the Werewolf
    /// pair), 3–4 = Villagers, then a center of quiet cards.
    /// </summary>
    internal static RoleId[] DealFor(RoleId copied)
    {
        RoleId[] fillers = [Werewolf, Villager, Villager, Villager, Seer, Gravedigger, Hunter, Jester];
        var deal = new List<RoleId> { Mimic, copied };
        foreach (var f in fillers)
        {
            if (deal.Count == 8) break;
            if (deal.Count(r => r == f) >= Roles.Get(f).MaxCopies) continue;
            if (f == copied && copied is not (Werewolf or Villager)) continue;
            deal.Add(f);
        }
        return deal.ToArray();
    }

    /// <summary>A legal action for whoever is prompted at <paramref name="seat"/> (first options, no swap).</summary>
    internal static Command ActionFor(Game game, int seat)
    {
        var p = game.GetPrompt(seat)!;
        var others = Enumerable.Range(0, game.PlayerCount).Where(s => p.AllowSelf || s != seat).ToArray();
        return p.Kind switch
        {
            PromptKind.ChoosePlayers => new ChoosePlayers(seat, others.Skip(1).Take(p.Count).ToArray()),
            PromptKind.ChooseCenter => new ChooseCenter(seat, Enumerable.Range(0, p.Count).ToArray()),
            PromptKind.PickpocketDecide => new PickpocketDecide(seat, true),
            PromptKind.ChooseDirection => new TurnWind(seat, true),
            _ => new Acknowledge(seat),
        };
    }

    [Theory]
    [MemberData(nameof(CopyableRoles))]
    public void Mimic_becomes_the_copied_role_and_acts_in_its_step(RoleId copied)
    {
        var game = Deal(DealFor(copied));
        var copy = game.Ok(new ChoosePlayers(0, [1])).Single<MimicCopied>();
        Assert.Equal(copied, copy.Copied);
        Assert.Equal(copied, game.RoleAt(0));

        var def = Roles.Get(copied);
        var stepRole = Roles.StepOf(copied); // the Spy acts in the Werewolf step
        var actedAs = new List<RoleId>();
        while (game.Phase == Phase.Night)
        {
            game.Ok(new AdvanceNight());
            if (game.Phase != Phase.Night) break;
            var step = game.CurrentStepRole!.Value;

            // Originals first; for card movers the Mimic waits until they're done.
            if (step == stepRole && def.MovesCards)
                Assert.True(game.GetPrompt(0)!.IsDecoy);
            for (var guard = 0; guard < 10 && !game.IsStepComplete; guard++)
                for (var seat = 0; seat < game.PlayerCount; seat++)
                    if (game.GetPrompt(seat) is { IsDecoy: false } p)
                    {
                        if (seat == 0)
                        {
                            Assert.Equal(stepRole, step); // the Mimic only ever acts in the copied role's step
                            actedAs.Add(p.ActingAs!.Value);
                        }
                        game.Ok(ActionFor(game, seat));
                    }
        }

        if (stepRole is null) Assert.Empty(actedAs);
        else Assert.All(actedAs, a => Assert.Equal(copied, a));
        if (stepRole is not null) Assert.NotEmpty(actedAs);
        Assert.All(game.Events.OfType<CardViewed>().Where(v => v.Seat == 0), v => Assert.Equal(copied, v.ActingAs));
        Assert.All(game.Events.OfType<CardsSwapped>().Where(v => v.Seat == 0), v => Assert.Equal(copied, v.ActingAs));

        // Non-movers keep the Mimic card, so they end the night as the copied role and on its team.
        if (!def.MovesCards) Assert.Equal(copied, game.RoleAt(0));
    }

    [Theory]
    [MemberData(nameof(CopyableRoles))]
    public void Mimic_wins_with_the_copied_roles_team(RoleId copied)
    {
        var game = Deal(DealFor(copied));
        game.Ok(new ChoosePlayers(0, [1]));
        game.FinishNight(); // nobody else acts, so no cards move

        // Everyone votes for seat 2 (a Werewolf in every deal except when the pair is copied).
        var o = game.Vote(V(2), V(2), V(1), V(2), V(2));
        var expectedTeam = Roles.Get(copied).Team;
        var mimicWon = o.Winners.Contains(0);
        var copiedSeatWon = o.Winners.Contains(1);

        // The Mimic and the player it copied hold the same role, so they win or lose together
        // (Jester and Hunter excepted: those depend on who personally died).
        if (copied is not (Jester or Hunter)) Assert.Equal(copiedSeatWon, mimicWon);
        Assert.Equal(expectedTeam, WinResolver.TeamOf(o.FinalPlayerRoles[0]));
    }

    [Fact]
    public void Mimic_jester_wins_by_dying()
    {
        var game = Deal(DealFor(Jester));
        game.Ok(new ChoosePlayers(0, [1]));
        var o = game.Vote(V(1), V(0), V(0), V(0), V(0));
        Assert.Equal([0], o.Dead);
        Assert.Contains(0, o.Winners);
        Assert.DoesNotContain(1, o.Winners); // the real Jester lived
    }

    [Fact]
    public void Mimic_hunter_takes_their_target_down()
    {
        var game = Deal(DealFor(Hunter));
        game.Ok(new ChoosePlayers(0, [1]));
        var o = game.Vote(V(2), V(0), V(0), V(0), V(0)); // seat 2 is a Werewolf
        Assert.Equal([0, 2], o.Dead);
        Assert.Equal(DeathCause.Hunter, game.Events.OfType<PlayerDied>().Single(d => d.Seat == 2).Cause);
        Assert.Contains(0, o.Winners); // a Werewolf died
    }

    [Fact]
    public void Mimic_henchman_sees_the_wolves_and_wins_with_them()
    {
        var game = Deal(DealFor(Henchman));
        game.Ok(new ChoosePlayers(0, [1]));
        game.SkipTo(Henchman);
        var seen = game.Events.OfType<HenchmanSawWolves>().Select(h => h.Seat).Order().ToArray();
        Assert.Equal([0, 1], seen);
        var o = game.Vote(V(3), V(3), V(3), V(4), V(3));
        Assert.Contains(0, o.Winners);
    }

    [Fact]
    public void Mimic_sibling_wakes_with_the_sibling()
    {
        var game = Deal(DealFor(Sibling));
        game.Ok(new ChoosePlayers(0, [1]));
        game.SkipTo(Sibling);
        var woke = game.Events.OfType<SiblingsWoke>().ToList();
        Assert.Equal([1], woke.Single(w => w.Seat == 0).OtherSiblings);
        Assert.Equal([0], woke.Single(w => w.Seat == 1).OtherSiblings);
    }

    [Fact]
    public void Mimic_copying_a_werewolf_makes_the_wolves_a_pair_even_with_one_real_wolf()
    {
        // Only one real Werewolf among the players: without the Mimic it would wake alone and peek.
        var game = Deal(Mimic, Werewolf, Villager, Villager, Seer, Villager, Werewolf, Gravedigger);
        game.Ok(new ChoosePlayers(0, [1]));
        game.SkipTo(Werewolf);
        Assert.True(game.GetPrompt(1)!.Blind);
        Assert.True(game.GetPrompt(0)!.Blind);
    }
}
