using Nightglass.Contracts;
using Nightglass.Engine;

namespace Nightglass.Web.Services;

/// <summary>App-wide UI state that isn't game state: which role panel is open, and night results not yet read.</summary>
public sealed class UiState
{
    public RoleId? InspectedRole { get; private set; }
    public event Action? Changed;

    /// <summary>
    /// What this phone's own night action revealed: knowledge events with Since &lt; Sequence &lt;= Until, from the given
    /// round and step. The server moves on as soon as the step's minimum time is up, which can be the moment after you
    /// act, so the result is kept on screen until the player taps "Got it" (see <see cref="ReadResults"/>).
    /// </summary>
    public sealed record UnreadResults(int Round, int StepIndex, int Since, int Until)
    {
        public bool Has(GameEvent e) => e.Sequence > Since && e.Sequence <= Until && e is not RoleDealt;
    }

    public UnreadResults? Unread { get; private set; }

    public void Inspect(RoleId role)
    {
        InspectedRole = role;
        Changed?.Invoke();
    }

    public void Close()
    {
        InspectedRole = null;
        Changed?.Invoke();
    }

    /// <summary>The player sent a real night action; anything they learn from here on in this step is theirs to read.</summary>
    public void Acted(int round, int stepIndex, int knowledgeSeq)
    {
        // A two-part action (the Pickpocket's look, then decide) keeps the start of the first part.
        if (Unread is { } u && u.Round == round && u.StepIndex == stepIndex) return;
        Unread = new UnreadResults(round, stepIndex, knowledgeSeq, knowledgeSeq);
    }

    /// <summary>Extend the unread window while the acting step is still on screen.</summary>
    public void Saw(int round, int stepIndex, int knowledgeSeq)
    {
        if (Unread is { } u && u.Round == round && u.StepIndex == stepIndex && knowledgeSeq > u.Until)
            Unread = u with { Until = knowledgeSeq };
    }

    public void ReadResults() => Unread = null;

    /// <summary>
    /// What this phone's action revealed in an earlier step (or the last step, once it's day), if the game moved on
    /// before the player tapped "Got it".
    /// </summary>
    public List<string> HeldLines(PlayerView view) =>
        Unread is { } u && u.Round == view.Round && u.StepIndex != view.Step?.Index
            ? Text.DescribeAll(view.Knowledge.Where(u.Has), view.SeatNames, view.YourSeat)
            : [];
}
