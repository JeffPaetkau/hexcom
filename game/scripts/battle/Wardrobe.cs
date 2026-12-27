using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Game.Soldiers;
using Hexcom.Rules.Battles;
using Side = Hexcom.Rules.Side;

namespace Hexcom.Game.Play;

/// <summary>
/// What everybody has on, by his number in the battle. The roster says it of the enemy too, so <see cref="Of"/> is told what we know of a man:
/// until we have made out what he is, he looks like any guard.
/// </summary>
public sealed class Wardrobe
{
    private readonly SoldierLook[] _looks;

    public Wardrobe(IReadOnlyList<RosterEntry> roster)
    {
        // The how-manieth of his kind he is: his kit and face go by it.
        var alike = new Dictionary<SoldierLook, int>();
        _looks = roster.Select(r => Dress(r)).Select(look =>
        {
            var n = alike.GetValueOrDefault(look);
            alike[look] = n + 1;
            return look with { Variant = n };
        }).ToArray();
    }

    private static SoldierLook Dress(RosterEntry r) => r switch
    {
        { Side: Side.Hostile, Relief: true } => SoldierLook.Enemy(r.Name.StartsWith("Sgt.", StringComparison.Ordinal) ? SoldierRole.Sergeant : SoldierRole.Relief),
        _ => Plain(r.Side, r.Role),
    };

    /// <summary>Every look there is in this battle, once.</summary>
    public IEnumerable<SoldierLook> All => _looks.Distinct();

    public IEnumerable<SoldierLook> Theirs => All.Where(l => l.Faction == Faction.Enemy);

    public SoldierLook Of(int id, Side side, Role? known) => known is null ? Plain(side, Role.Sentry) : _looks[id];

    /// <summary>How a role is dressed when nothing more is to be said of the man.</summary>
    public static SoldierLook Plain(Side side, Role role)
        => new(side == Side.Player ? Faction.Squad : Faction.Enemy, Enum.TryParse<SoldierRole>(role.ToString(), out var r) ? r : SoldierRole.Sentry);
}
