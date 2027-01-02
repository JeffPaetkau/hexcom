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

    /// <summary>Who half sees each of ours, as last asked: between two orders nobody may ask the rules.</summary>
    private readonly Dictionary<int, string?> _half = new();
    private readonly Dictionary<int, IReadOnlyList<string>> _halfBy = new();

    /// <summary>"Sentry 1 half sees him", of one of ours who stands at the edge of what a guard takes in. Nothing of a guard nobody has found.</summary>
    private void LookWhoHalfSees()
    {
        foreach (var own in _stage.Own.Where(o => o.InPlay))
        {
            var by = _survey.HalfSeen(own.Id).Where(n => How(n.Guard) != Known.Stranger).OrderByDescending(n => n.InView).ToList();
            _halfBy[own.Id] = Ids(by.Select(n => n.Guard));
            _half[own.Id] = by.Count == 0 ? null : by.Count > 1 ? $"{Playback.Capital(_stage.Called(by[0].Guard))} and {by.Count - 1} more half see him"
                : by[0].InView ? $"{Playback.Capital(_stage.Called(by[0].Guard))} half sees him" : $"{Playback.Capital(_stage.Called(by[0].Guard))} half sees him if still there";
        }
    }

    /// <summary>Who of theirs still has his shot out of turn, as last asked. Of one who suspects nothing it is not said: he has nobody to fire at.</summary>
    private readonly Dictionary<int, ShotLeft> _shotLeft = new();

    private void LookWhoHasHisShot()
    {
        foreach (var c in _stage.Contacts) _shotLeft[c.Subject] = How(c) != Known.Stranger && c.Mind.Awareness is not Rules.Battles.Awareness.Unaware && _survey.MayFireBack(c.Subject) is { } may
            ? may switch { FiresBack.Yes => ShotLeft.Yes, FiresBack.Perhaps => ShotLeft.Perhaps, _ => ShotLeft.No } : ShotLeft.No;
        _looksNext.Clear();
        foreach (var c in _stage.Contacts.Where(c => c.InView && How(c) != Known.Stranger)) if (_survey.LooksNext(c.Subject) is { } way) _looksNext[c.Subject] = Godot.Mathf.Round((float)way);
        // The voice itself sets it as it is played; a raid taken up again has not played it.
        _stage.Overheard = _survey.LastOverheard() is { } heard ? Words.Overheard(heard) : null;
        // For whoever has the core; before that for whoever is up, and only because of what is known of them.
        _ways = _stage.Mission is not { } m || m is { Core: CoreState.InPlace, AlarmRaised: false } ? Array.Empty<WayOut>()
            : ((m.Core == CoreState.Carried ? m.Carrier : null) ?? _stage.Active ?? _stage.Viewer) is { } who && _stage.OwnOf(who) is { InPlay: true } ? _survey.WaysOut(who) : _ways;
    }

    /// <summary>Where those in view turn to next, as last asked.</summary>
    private readonly Dictionary<int, float> _looksNext = new();

    /// <summary>The ways out, the nearest first, as last asked: it is a way to be found, and not for every picture.</summary>
    private IReadOnlyList<WayOut> _ways = Array.Empty<WayOut>();

    private string? HalfSeen(OwnState o)
        => !_stage.Hidden ? null : _half.GetValueOrDefault(o.Id)
            ?? (_stage.Contacts.FirstOrDefault(c => c is { InView: true, Mind.Awareness: Rules.Battles.Awareness.Suspicious } && c.Mind.ThinksOf == o.Id) is { } one ? $"{Playback.Capital(_stage.Called(one.Subject))} suspects him" : null);

    private IReadOnlyList<MemberView> Team(Dictionary<int, (Notice Notice, List<string> By, string? Words)> sights)
        => _stage.Own.OrderBy(o => o.Id).Select(o => new MemberView
        {
            Id = Id(o.Id), Name = o.Name, Role = Words.Of(o.Role, o.Title), Portrait = Portrait(o.Id, Side.Player, o.Role),
            Hp = o.Hp, HpMax = o.HpMax, Ap = _intent.Open && _survey.Active is { } me && me.Id == o.Id ? me.Ap : o.Ap, ApMax = Soldier.FullTurn,
            CanAct = CanAct(o), Seen = sights.TryGetValue(o.Id, out var s) && s.Notice == Notice.Noticed, HalfSeen = HalfSeen(o), HalfSeenBy = HalfSeen(o) is null ? Array.Empty<string>() : _halfBy.GetValueOrDefault(o.Id) ?? Array.Empty<string>(),
            Note = o.Held is null && o.GoesOn is { } again ? $"Goes on {(again.Arc.Ambush ? "in ambush" : "watching")} when the turn ends: {again.Cost} AP" : null,
            Holds = (o.Held ?? o.GoesOn?.Arc) is not { } held ? Hold.None : held.Ambush ? Hold.Ambush : Hold.Overwatch, WithPistol = WithPistol(o),
            Core = o.CarriesCore, Down = o.Down, Away = o.Left, Crouching = o.Stance == Stance.Crouching,
            Weapon = WeaponOf(o), Pistol = PistolOf(o),
            Grenades = o.Grenades > 0 ? o.Grenades : null, Smokes = o.Smokes > 0 ? o.Smokes : null, Gases = o.Gases > 0 ? o.Gases : null,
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
        return (chance, chance is null ? plan.Refusal is { } no ? char.ToUpperInvariant(no[0]) + no[1..] : OnlyGlass(plan.Shot) ? "A shot only breaks the glass" : "No line to him" : null, chance is not null && plan.Shot!.Flanked);
    }

    /// <summary>What can be read in somebody in sight; nothing of anybody else.</summary>
    private static Ui.Awareness? AwarenessOf(Contact c) => !c.InView ? null : c.Mind.Awareness switch
    {
        null => null, Rules.Battles.Awareness.Unaware => Ui.Awareness.Unaware, Rules.Battles.Awareness.Suspicious => Ui.Awareness.Suspicious, _ => Ui.Awareness.Alerted,
    };

    /// <summary>Whether so many points are enough for a standard shot.</summary>
    private static bool StillFires(Soldier me, int left) => left >= me.Stats.Costs.Shot(Intent.Usual(me).Ap);
}
