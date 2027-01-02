using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Game.Interface;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Minds;
using Side = Hexcom.Rules.Side;
using Soldier = Hexcom.Rules.Battles.Soldier;
using Ui = Hexcom.Game.Interface;

namespace Hexcom.Game.Play;

// The squad at the lower left, the row of heads and what else the screen says of the turn.
public sealed partial class HudFeed
{
    /// <summary>With fewer points than this nobody does anything worth stopping for: two strides, no more.</summary>
    public const int Least = 15;

    /// <summary>Whether one of ours still has something to do this turn.</summary>
    public static bool CanAct(OwnState o) => o is { InPlay: true, Acted: false } && o.Ap >= Least;

    private int CanStill() => _stage.Turn == Side.Player ? _stage.Own.Count(CanAct) : 0;

    private IReadOnlyList<MemberView> Team(Dictionary<int, (Notice Notice, List<string> By, string? Words)> sights)
        => _stage.Own.OrderBy(o => o.Id).Select(o => new MemberView
        {
            Id = Id(o.Id), Name = o.Name, Role = Words.Of(o.Role, o.Title), Portrait = Portrait(o.Id, Side.Player, o.Role),
            Hp = o.Hp, HpMax = o.HpMax, Ap = _intent.Open && _survey.Active is { } me && me.Id == o.Id ? me.Ap : o.Ap, ApMax = Soldier.FullTurn,
            CanAct = CanAct(o), Seen = sights.TryGetValue(o.Id, out var s) && s.Notice == Notice.Noticed,
            Holds = o.Held is not { } held ? Hold.None : held.Ambush ? Hold.Ambush : Hold.Overwatch, WithPistol = WithPistol(o),
            Core = o.CarriesCore, Down = o.Down, Away = o.Left, Crouching = o.Stance == Stance.Crouching,
            Weapon = WeaponOf(o), Pistol = PistolOf(o),
            Grenades = o.Grenades > 0 ? o.Grenades : null, Smokes = o.Smokes > 0 ? o.Smokes : null, Gases = o.Gases > 0 ? o.Gases : null,
            Note = _intent.Open && _survey.Active is { } him && him.Id == o.Id && _survey.TiresBy(him) is > 0 and var less ? $"Long run: {less} AP fewer next turn" : null,
        }).ToList();

    private static WeaponView WeaponOf(OwnState o) => new()
    {
        Name = o.Main.Name, Family = o.Main.Family == Rules.Battles.WeaponFamily.Energy ? Ui.WeaponFamily.Energy : Ui.WeaponFamily.Kinetic,
        Rounds = o.MainLoaded, Magazine = o.Main.Magazine, Heat = o.Main.HeatLimit > 0 ? (float)o.Heat / o.Main.HeatLimit : 0f,
        ShotsUntilHot = o.Main.HeatPerRound > 0 ? Math.Max(0, (o.Main.HeatLimit - o.Heat) / o.Main.HeatPerRound) : null,
    };

    private static WeaponView? PistolOf(OwnState o)
        => o.Sidearm is { } second ? new WeaponView { Name = second.Name, Rounds = o.SidearmLoaded, Magazine = second.Magazine, Spare = o.SidearmMagazines } : null;

    // ---- the heads ----

    /// <summary>In the order they came into sight, so that a head stays where it is as long as he does.</summary>
    private readonly List<int> _inSight = new();

    /// <summary>What was last said of each: between two orders nobody may ask the rules, and the row stays as it was.</summary>
    private readonly Dictionary<int, (float? Chance, string? WhyNot, bool Flanked)> _odds = new();

    private IReadOnlyList<HeadView> Heads(Soldier? me)
    {
        var seen = _stage.Contacts.Where(Cast.Drawn).ToDictionary(c => c.Subject);
        _inSight.RemoveAll(id => !seen.ContainsKey(id));
        _inSight.AddRange(seen.Keys.Where(id => !_inSight.Contains(id)).Order().ToList());
        if (me is not null)
        {
            _odds.Clear();
            foreach (var id in _inSight) _odds[id] = OddsOf(me, id);
        }
        return _inSight.Select(id =>
        {
            var (chance, why, flanked) = _odds.GetValueOrDefault(id);
            return new HeadView { Id = Id(id), Name = _stage.NameOf(id), Portrait = Portrait(id, Side.Hostile, _stage.RoleOf(id)), Chance = chance, WhyNot = why, Flanked = flanked, Awareness = AwarenessOf(seen[id]) };
        }).ToList();
    }

    private (float?, string?, bool) OddsOf(Soldier me, int id)
    {
        var plan = _survey.Plan(_intent.ShotAt(me, id, _intent.FireMode ?? Intent.Usual(me)));
        var chance = plan is { Allowed: true, Shot.Chance: > 0.005 and var hits } ? (float)hits : (float?)null;
        return (chance, chance is null ? plan.Refusal is { } no ? char.ToUpperInvariant(no[0]) + no[1..] : "No line to him" : null, chance is not null && plan.Shot!.Flanked);
    }

    /// <summary>What can be read in somebody in sight; nothing of anybody else.</summary>
    private static Awareness? AwarenessOf(Contact c) => !c.InView ? null : c.Mind.Noticed switch
    {
        null => null, Rung.Unaware => Awareness.Unaware, Rung.Suspicious or Rung.Searching => Awareness.Suspicious, _ => Awareness.Alerted,
    };

    /// <summary>Nobody of theirs knows of us, as far as the squad can tell.</summary>
    private bool Unseen() => _stage.Mission is not { AlarmRaised: true } && !_stage.Fighting && !_stage.Contacts.Any(c => c.Mind.Noticed >= Rung.Alerted);

    /// <summary>Whether so many points are enough for a standard shot.</summary>
    private static bool StillFires(Soldier me, int left) => left >= me.Stats.Costs.Shot(Intent.Usual(me).Ap);
}
