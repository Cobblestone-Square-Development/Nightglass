namespace Nightglass.Server.Rooms;

public sealed class RoomOptions
{
    public int NightStepSeconds { get; set; } = 8;
    /// <summary>After this long the host gets a "skip" button for a stalled step.</summary>
    public int NightStepOverdueSeconds { get; set; } = 25;
    public int VoteSeconds { get; set; } = 15;
    public int MinDaySeconds { get; set; } = 300;
    public int MaxDaySeconds { get; set; } = 1800;
    public int HostGraceSeconds { get; set; } = 60;
    /// <summary>A room closes this long after the last player's phone disconnected (TVs don't count).</summary>
    public TimeSpan IdleExpiry { get; set; } = TimeSpan.FromHours(2);
    public int MaxMembers { get; set; } = 20;
    public int MaxNameLength { get; set; } = 20;
    public bool AllowBots { get; set; }
    public TimeSpan BotDelay { get; set; } = TimeSpan.FromSeconds(1.5);
    /// <summary>A dealt game waits on the card screen (RoomPhase.Reveal) until every player taps Continue.</summary>
    public bool WaitForReady { get; set; } = true;

    /// <summary>5:00, plus 0:30 per player above 5.</summary>
    public int DefaultDaySeconds(int players) => Math.Max(MinDaySeconds, 300 + 30 * Math.Max(0, players - 5));
}
