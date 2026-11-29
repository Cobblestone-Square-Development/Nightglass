using Nightglass.Contracts;
using Nightglass.Engine;

namespace Nightglass.Web.Services;

/// <summary>The data drawn onto the shareable results image (drawn client-side on a canvas; nothing is uploaded).</summary>
public sealed record ShareCard(string Title, string Verdict, string Deaths, IReadOnlyList<ShareRow> Rows, IReadOnlyList<ShareRole> Center, string Date)
{
    public static ShareCard From(ResultInfo result, PlayerView view)
    {
        var names = view.SeatNames;
        var rows = result.Table.Select(r => new ShareRow(
            r.Name, Role(r.Starting), Role(r.Final), r.Died, r.Won,
            r.Vote.Kind switch
            {
                VoteKind.Player => names[r.Vote.Seat],
                VoteKind.NoOne => "No one",
                _ => "—",
            })).ToList();
        var deaths = result.Deaths.Count == 0 ? "Nobody died." : Text.List(result.Deaths.Select(d => names[d.Seat])) + " died.";
        return new ShareCard($"Nightglass · Round {view.Round}", Text.Winners(result.Outcome.WinningTeams), deaths, rows,
            result.Outcome.FinalCenterRoles.Select(Role).ToList(), DateTime.Now.ToString("d MMMM yyyy"));
    }

    private static ShareRole Role(RoleId role) => new(Text.Name(role), Roles.Get(role).Team.ToString().ToLowerInvariant());
}

public sealed record ShareRow(string Name, ShareRole Starting, ShareRole Final, bool Died, bool Won, string Vote);

public sealed record ShareRole(string Name, string Team);
