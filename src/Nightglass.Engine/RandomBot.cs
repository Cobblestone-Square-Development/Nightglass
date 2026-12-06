namespace Nightglass.Engine;

/// <summary>Takes random legal actions. Used by simulation tests and the server's dev mode to fill seats.</summary>
public static class RandomBot
{
    public static Command? NightAction(Game game, int seat, Rng rng)
    {
        var prompt = game.GetPrompt(seat);
        if (prompt is null || prompt.IsDecoy) return null;
        if (prompt.CanPass && rng.Next(5) == 0) return new Pass(seat);

        return prompt.Kind switch
        {
            PromptKind.ChoosePlayers => new ChoosePlayers(seat, Pick(
                Enumerable.Range(0, game.PlayerCount).Where(s => prompt.AllowSelf || s != seat).ToList(), prompt.Count, rng)),
            PromptKind.ChooseCenter => new ChooseCenter(seat, Pick(
                Enumerable.Range(0, SetupRules.CenterCards).ToList(), prompt.Count, rng)),
            PromptKind.PickpocketDecide => new PickpocketDecide(seat, rng.Next(2) == 0),
            PromptKind.Acknowledge => new Acknowledge(seat),
            PromptKind.ChooseDirection => new TurnWind(seat, rng.Next(2) == 0),
            _ => null,
        };
    }

    public static VoteChoice Vote(Game game, int seat, Rng rng)
    {
        var roll = rng.Next(game.PlayerCount);
        if (roll == seat) return VoteChoice.NoOne;
        return VoteChoice.For(roll);
    }

    /// <summary>Play a whole game with every seat a bot. Returns the finished game.</summary>
    public static Game PlayRandomGame(GameSetup setup, ulong seed, ulong botSeed)
    {
        var game = Game.Create(setup, seed);
        var rng = new Rng(botSeed);

        while (game.Phase == Phase.Night)
        {
            var progressed = true;
            while (progressed)
            {
                progressed = false;
                for (var seat = 0; seat < game.PlayerCount; seat++)
                {
                    if (NightAction(game, seat, rng) is not { } cmd) continue;
                    Require(game.Execute(cmd), cmd);
                    progressed = true;
                }
            }
            // Occasionally simulate a stalled player to exercise forced advances.
            Command advance = game.IsStepComplete && rng.Next(10) != 0 ? new AdvanceNight() : new ForceAdvanceNight();
            Require(game.Execute(advance), advance);
        }

        Require(game.Execute(new StartVoting()), new StartVoting());
        for (var seat = 0; seat < game.PlayerCount; seat++)
        {
            if (rng.Next(8) == 0) continue; // never votes: abstains when the timer closes
            Require(game.Execute(new SelectVote(seat, Vote(game, seat, rng))), null);
            if (rng.Next(4) != 0) Require(game.Execute(new LockVote(seat)), null);
        }
        if (game.Phase == Phase.Voting) Require(game.Execute(new CloseVoting()), new CloseVoting());
        return game;
    }

    private static int[] Pick(List<int> options, int count, Rng rng)
    {
        rng.Shuffle(options);
        return options.Take(count).ToArray();
    }

    private static void Require(CommandResult result, Command? cmd)
    {
        if (result is CommandResult.Rejected r)
            throw new InvalidOperationException($"Bot command {cmd} rejected: {r.Reason}");
    }
}
