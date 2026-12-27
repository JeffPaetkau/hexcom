using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Game.Soldiers;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Minds;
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
        var troopers = 0;
        _looks = roster.Select(r => r switch
        {
            { Side: Side.Hostile, Relief: true } => SoldierLook.Enemy(r.Name.StartsWith("Sgt.", StringComparison.Ordinal) ? SoldierRole.Sergeant : SoldierRole.Relief),
            { Side: Side.Hostile, Role: Role.Trooper } => SoldierLook.Enemy(SoldierRole.Trooper) with { Variant = troopers++ },
            _ => Plain(r.Side, r.Role),
        }).Zip(roster, (look, r) => Kind(r.Weapon) is { } gun && gun != look.WeaponOrDefault ? look with { Weapon = gun } : look).ToArray();
    }

    /// <summary>What a weapon of the rules looks like, whoever holds it.</summary>
    private static WeaponKind? Kind(Firearm w)
        => w == Armoury.ServiceRifle || w == Armoury.GuardRifle ? WeaponKind.KineticRifle
            : w == Armoury.Carbine ? WeaponKind.EnergyCarbine
            : w == Armoury.Smg ? WeaponKind.Smg
            : w == Armoury.AutoRifle || w.Name == OutpostRoster.Heavy.Name ? WeaponKind.AutoRifle
            : w == Armoury.LongRifle ? WeaponKind.MarksmanRifle
            : w == Armoury.GuardBeam ? WeaponKind.EnergyRifle : null;

    /// <summary>Every look there is in this battle, once.</summary>
    public IEnumerable<SoldierLook> All => _looks.Distinct();

    public IEnumerable<SoldierLook> Theirs => All.Where(l => l.Faction == Faction.Enemy);

    public SoldierLook Of(int id, Side side, Role? known) => known is null ? Plain(side, Role.Sentry) : _looks[id];

    /// <summary>How a role is dressed when nothing more is to be said of the man.</summary>
    public static SoldierLook Plain(Side side, Role role)
        => new(side == Side.Player ? Faction.Squad : Faction.Enemy, Enum.TryParse<SoldierRole>(role.ToString(), out var r) ? r : SoldierRole.Sentry);
}
