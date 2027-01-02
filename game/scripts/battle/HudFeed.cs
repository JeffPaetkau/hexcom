using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Game.Fx;
using Hexcom.Game.Interface;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Minds;
using Hexcom.Rules.Grounds;
using Ui = Hexcom.Game.Interface;
using Side = Hexcom.Rules.Side;
using Soldier = Hexcom.Rules.Battles.Soldier;

namespace Hexcom.Game.Play;

/// <summary>
/// Says on the interface and on the ground what the squad knows and what the order under the cursor would come to. Reads the stage, which
/// holds only what the player's side was told, and the rules' own plans; there is no way from here to an enemy's truth.
/// </summary>
public sealed partial class HudFeed
{
    private readonly Stage _stage;
    private readonly Intent _intent;
    private readonly Survey _survey;
    private readonly Cast _cast;
    private readonly Field _field;
    private readonly Footing _footing;
    private readonly Marks _marks;
    private readonly BattleHud _hud;
    private readonly HashSet<string> _marked = new(), _fans = new(), _beacons = new();
    private (int, int, bool, HudPhase, bool, int) _shown = (-1, -1, false, HudPhase.Others, false, 0);

    public HudFeed(Stage stage, Intent intent, Survey survey, Cast cast, Field field, Marks marks, BattleHud hud, Footing footing)
    {
        _stage = stage;
        _intent = intent;
        _survey = survey;
        _cast = cast;
        _field = field;
        _footing = footing;
        _marks = marks;
        _hud = hud;
        hud.Locate = id => int.TryParse(id, out var i) && cast.Of(i) is { } a ? a.Figure.HeadTop : null;
    }

    /// <summary>Portraits by what a man has on, filled in as they are drawn.</summary>
    public Dictionary<Soldiers.SoldierLook, Texture2D> Portraits { get; } = new();

    public required Wardrobe Wardrobe { get; init; }

    /// <summary>His face, once we know what he is.</summary>
    public Texture2D? Portrait(int id, Side side, Role? role) => role is null ? null : Portraits.GetValueOrDefault(Wardrobe.Of(id, side, role));

    private static string Id(int id) => id.ToString();

    private Vector3 At(Hex hex) => _footing.At(hex);
    private Vector3 At(OwnState own) => _footing.At(own);
    private Vector3 At(Soldier soldier) => _footing.At(soldier);

    /// <summary>The last thing shown, for the pictures' notes.</summary>
    public HudState State { get; private set; } = new();

    /// <summary>Whether the picture has shown that somebody is down.</summary>
    public Func<int, bool> Lies { get; init; } = _ => true;

    /// <summary>Told as each part of the work is done, to find what is slow.</summary>
    public Action<string>? Lap { get; set; }

    /// <summary>Show how things stand, if anything has changed since last time.</summary>
    public void Refresh(HudPhase phase, bool force = false)
    {
        Rings();
        var now = (_stage.Version, _intent.Version, _intent.Open, phase, _hud.Ranging, _stage.Down.Count(Lies) + 100 * Fresh());
        if (now == _shown && !force) return;
        _shown = now;
        State = Build(phase);
        Lap?.Invoke("feed:build");
        using (Stalls.Of("hud.show")) _hud.Show(State);
        Lap?.Invoke("feed:show");
        Ground();
        Lap?.Invoke("feed:ground");
    }

    // ---- the interface ----

    private HudState Build(HudPhase phase)
    {
        using var part = Stalls.Of("feed.build");
        var open = _intent.Open;
        var me = open ? _survey.Active : null;
        var move = open && _intent.Mode == Mode.Move && MovePlanned() is { } planned ? planned : null;
        var plan = open ? Pointed() : null;
        var sights = Sights();
        if (me is not null) { LookWhoHalfSees(); LookWhoHasHisShot(); }

        return new HudState
        {
            Phase = phase,
            Round = _stage.Round,
            Preview = plan is { Allowed: true, Cost: > 0 } ? new ApPreview(plan.Cost + (Walk() is { Allowed: true } walk ? walk.Cost : 0), plan.BankAfter) : null,
            Turn = _stage.Turn == Side.Player ? HudSide.Ours : HudSide.Theirs, Team = Team(sights), Chosen = (_intent.Chosen ?? _stage.Active) is { } chosen ? Id(chosen) : null,
            Heads = Heads(me), CanAct = CanStill(), CanLeave = MayLeave(), Choice = open ? _intent.Offered : null, Hidden = _stage.Hidden, HiddenEndedBy = _stage.EndedBy,
            // In at a door it costs more than thrown, and one price is to stand everywhere.
            Actions = open ? _intent.Actions.Select(a => _intent.ThrowsIn is { } inside && a.Id == _intent.Selected ? a with { Cost = inside.Cost } : a).Select(Warned).ToList() : Array.Empty<ActionView>(),
            Selected = _intent.Selected,
            Blast = open && _intent is { Mode: Mode.Grenade, Selected: not ("smoke" or "gas") } ? Throwing() : null,
            Smoke = open && _intent is { Mode: Mode.Grenade, Selected: "smoke" } ? Smoking() : null,
            Gas = open && _intent is { Mode: Mode.Grenade, Selected: "gas" } ? Gassing() : null,
            Knife = open ? Knifing() : null,
            Moments = open ? Moments() : Array.Empty<MomentView>(),
            Target = open ? Aiming() : null,
            Hover = !open ? null : _intent.Mode == Mode.Move ? HoverOf(move) : _intent.ThrowsFrom is null ? null : HoverOf(MovePlanned()) is { } there ? there with { Throw = ThrownFrom(), Shot = null } : null,
            Enemies = _stage.Contacts.Where(c => _cast.Of(c.Subject) is { Showing: not Showing.Hidden }).Select(TagOf).ToList(),
            Squad = _stage.Own.Where(o => !o.Left).Select(o => TagOf(o, sights)).ToList(),
            Markers = Markers(), Overheard = _stage.Overheard,
            Reaction = _intent.Offer is { } offer ? Asking(offer) : null,
            Mission = Mission(),
            Range = open ? RangeOf() : null,
        };
    }

    private OrderPlan? MovePlanned()
        => _intent.Direct is null && _intent.Hover is { } hex && _survey.Active is { } me && hex != me.Hex && _survey.Reach is { } reach && reach.Contains(hex)
            ? _survey.Plan(new MoveOrder(hex, _survey.Gait))
            : null;

    /// <summary>The way to a place he cannot get to this turn, or why there is none. Null where nobody can stand.</summary>
    private OrderPlan? FarPlanned()
        => _intent.Direct is null && _intent.Hover is { } hex && _survey.Active is { } me && hex != me.Hex && _survey.Reach is { } reach && !reach.Contains(hex) && _survey.Report(hex, me.Stance).Standable
            ? _survey.Plan(new MoveOrder(hex, _survey.Gait))
            : null;

    /// <summary>The throw in hand: from where he stands, or from the place he might go to for it.</summary>
    private OrderPlan? Tossed()
        => _intent.ThrowsIn ?? (_intent.Landing is not { } at ? null : _intent.ThrowsFrom is { } hex ? _survey.ThrowFrom(hex, _intent.ThrowAt(at)) : _survey.Plan(_intent.ThrowAt(at)));

    /// <summary>The walk before that throw.</summary>
    private OrderPlan? Walk() => _intent.Mode == Mode.Grenade && _intent.ThrowsFrom is not null ? MovePlanned() : null;

    /// <summary>What becomes of the throw from there, in a line for the card. Of a place too far off the card says that already.</summary>
    private (string, bool)? ThrownFrom()
    {
        if (Tossed() is not { Far: null } toss) return null;
        if ((toss.Blast?.Landings ?? toss.Smoke?.Landings ?? toss.Gas?.Landings)?.Where(l => l.FallsShort).Sum(l => l.Chance) > 0.2) return ("The throw might clear from there", false);
        if (toss.Allowed) return (toss.Throw is { Leans: true } ? "The throw clears from there, leaning out" : "The throw clears from there", true);
        return (toss.Short > 0 ? $"{Survey.Short(toss.Short)} to throw from there" : $"No throw from there: {char.ToLowerInvariant(toss.Refusal![0])}{toss.Refusal[1..]}", false);
    }

    /// <summary>The plan of whatever a click or a confirmation would do now.</summary>
    private OrderPlan? Pointed()
    {
        if (_survey.Active is not { } me) return null;
        return _intent.Mode switch
        {
            Mode.Aim when _intent is { Target: { } t, FireMode: { } m } => _survey.Plan(_intent.ShotAt(me, t, m)),
            Mode.Knife when _intent.Target is { } prey => _survey.Plan(new KnifeOrder(prey)) is { Allowed: true } stab ? stab : _stage.Best(prey) is { } his && _survey.Beside(prey, his.Place) is { Count: > 0 } near ? near[0].Walk : null,
            Mode.Grenade => Tossed(),
            Mode.Overwatch or Mode.Ambush => _survey.Plan(_intent.Watch(me, _intent.Mode == Mode.Ambush)),
            Mode.Move => _intent.Direct is { } direct ? _survey.Plan(direct.Order) : MovePlanned(),
            _ => null,
        };
    }

    private static Mind? MindOf(Contact? contact) => contact?.Mind.Awareness switch
    {
        null => null, Rules.Battles.Awareness.Unaware => Mind.Unaware, Rules.Battles.Awareness.Suspicious => Mind.Suspicious, _ => Mind.Alerted,
    };

    private EnemyTag TagOf(Contact c)
    {
        var mind = MindOf(c);
        return new EnemyTag
        {
            Id = Id(c.Subject), At = _cast.Of(c.Subject)?.Figure.HeadTop ?? At(c.Place) + Vector3.Up * 1.9f, Feet = _cast.Of(c.Subject)?.Feet ?? At(c.Place),
            Knowledge = mind is not null ? Knowledge.Mind : c.Mind.Activity is not null ? Knowledge.Doing : c.Mind.Role is not null ? Knowledge.Hostile : Knowledge.Shape,
            Name = _stage.NameOf(c.Subject), Doing = c.Mind.Activity is { } a ? Words.Of(a) : null, Mind = mind,
            Sureness = mind switch { Mind.Suspicious => 0.35f, Mind.Searching => 0.6f, Mind.Alerted => 0.85f, Mind.KnowsWhere => 1f, _ => 0f },
            Health = Share(c.Subject), Hp = _stage.HealthOf(c.Subject)?.Left, HpMax = _stage.HealthOf(c.Subject)?.Most, Awareness = AwarenessOf(c), ShotLeft = _shotLeft.GetValueOrDefault(c.Subject),
            Noticed = c.Mind.ThinksOf is { } who ? Id(who) : null,
            SeenByActive = _cast.Of(c.Subject)?.Showing is not (Showing.Outline or Showing.Hidden),
        };
    }

    /// <summary>How much of him was left when he was last in view.</summary>
    private float? Share(int subject) => _stage.HealthOf(subject) is { } seen ? Mathf.Clamp((float)seen.Left / seen.Most, 0.05f, 1f) : null;

    /// <summary>He lies in wait with the pistol. What he will shoot with out of turn is what he has in his hands.</summary>
    private static bool WithPistol(OwnState o) => (o.Held ?? o.GoesOn?.Arc) is not null && o.Sidearm is { } second && ReferenceEquals(o.Weapon, second);

    /// <summary>He has had the shots out of turn that the rules give him between two turns of his own.</summary>
    private bool ShotOut(OwnState o) => _survey.ShotsBetweenTurns is > 0 and var most && _stage.Active != o.Id && _stage.ShotsOut(o.Id) >= most;

    private SquadTag TagOf(OwnState o, Dictionary<int, (Notice Notice, List<string> By, string? Words)> sights)
    {
        var (notice, by, _) = sights.TryGetValue(o.Id, out var s) ? s : (Notice.Hidden, new List<string>(), (string?)null);
        return new SquadTag
        {
            Id = Id(o.Id), At = _cast.Of(o.Id)?.Figure.HeadTop ?? At(o) + Vector3.Up * 1.9f, Feet = _cast.Of(o.Id)?.Feet ?? At(o), Name = o.Name, Hp = o.Hp, HpMax = o.HpMax,
            Active = _stage.Active == o.Id, Down = o.Down, Notice = notice, By = by,
            Overwatch = o.Held is { Ambush: false }, AmbushSet = o.Held is { Ambush: true }, WithPistol = WithPistol(o), CarryingCore = o.CarriesCore, ShotOut = ShotOut(o),
        };
    }

    /// <summary>
    /// For each of ours, whether he is noticed as far as the squad can tell: from what we can read in the minds of those we see, and
    /// otherwise from whether one of them has him in front of him.
    /// </summary>
    private Dictionary<int, (Notice Notice, List<string> By, string? Words)> Sights()
    {
        var known = _stage.Contacts.Where(c => c.InView && c.Rung >= Rung.Alerted).ToList();
        var result = new Dictionary<int, (Notice, List<string>, string?)>();
        foreach (var own in _stage.Own.Where(o => o.InPlay))
        {
            var worst = _stage.UnderFire(own.Id) ? Notice.Noticed : Notice.Hidden;
            string? words = worst != Notice.Noticed ? null : _stage.SawShooter(own.Id) ? "Just shot at" : "Shot at from somewhere";
            var by = new List<string>();
            foreach (var c in known)
            {
                var notice = Notice.Hidden;
                if (c.Mind.ThinksOf == own.Id)
                    notice = c.Mind.Awareness == Rules.Battles.Awareness.Alerted ? Notice.Noticed : c.Mind.Awareness == Rules.Battles.Awareness.Suspicious ? Notice.Suspected : notice;
                else if (_stage.ContactOf(own.Id, c.Subject) is { InView: true } && c.Heading is { } heading
                    && Bearing.Apart(heading, Bearings.From(At(c.Place), At(own))) <= 60)
                    // Only the one he is surest of can be read in him. A man on his guard may well have seen this one too.
                    notice = c.Mind.Awareness == Rules.Battles.Awareness.Alerted ? Notice.Suspected : Notice.Exposed;
                if (notice == Notice.Hidden) continue;
                by.Add(Id(c.Subject));

                // Said plainly only of what can be read in him; otherwise it is a question.
                var sure = c.Mind.ThinksOf == own.Id || notice == Notice.Exposed && c.Mind.Awareness == Rules.Battles.Awareness.Unaware;
                if (notice > worst || notice == worst && sure) (worst, words) = (notice, sure ? null : "Being watched?");
            }
            result[own.Id] = (worst, by, words);
        }
        return result;
    }

    /// <summary>Whom of ours it may hit, by name: "May hit Reyes, 35%". A share under one in a hundred is not worth a line.</summary>
    private static string? MatesOf(ShotPlan? shot)
    {
        var those = shot?.Risks.Where(r => r.Chance >= 0.01).Take(2).Select(r => $"{r.Name} {r.Chance * 100:0}%").ToList();
        return those is { Count: > 0 } ? "May hit " + string.Join(", ", those) : null;
    }

    /// <summary>One round and a pane before him: it hits nobody.</summary>
    private static bool OnlyGlass(ShotPlan? shot) => shot is { BreaksGlass: true, Rounds.Count: 0 };

    private TargetView? Aiming()
    {
        if (_intent is not { Mode: Mode.Aim, FireMode: { } mode } || _survey.Active is not { } me) return null;
        if (_intent.Target is not { } id || _stage.Best(id) is not { } contact) return null;

        var targets = _intent.Targets();
        var plan = _survey.Plan(_intent.ShotAt(me, id, mode));
        var shot = plan.Shot;
        var w = _intent.Pistol && me.Sidearm is { } second ? second : me.Main;
        var reasons = new List<ChanceReason>();
        if (shot is not null)
        {
            reasons.AddRange(shot.Terms.Select(t => new ChanceReason(t.Label, t.Points)));
            if (!ReferenceEquals(me.Weapon, w)) reasons.Add(new ChanceReason(_intent.Pistol ? "Drawing it is in the price" : "Taking the rifle back is in the price"));
        }
        // Whom of ours it may hit has a line of its own, and so has the glass.
        if (plan.Warning is { } warning && !OnlyGlass(shot) && !(MatesOf(shot) is not null && warning.StartsWith("May hit "))) reasons.Add(new ChanceReason(char.ToUpperInvariant(warning[0]) + warning[1..]));

        if (shot?.Through is { } through) reasons.Add(new ChanceReason($"{char.ToUpperInvariant(through[0])}{through[1..]}: half the damage"));
        var (least, most) = shot is null ? ((int)Math.Round(w.Damage * (1 - w.Spread)), (int)Math.Round(w.Damage * (1 + w.Spread))) : (shot.Least, shot.Most);

        var gives = new List<GivesAway>();
        if (w.Family == Rules.Battles.WeaponFamily.Kinetic) gives.Add(new GivesAway(GiveawayKind.Noise, w.Loudness >= 200 ? "Heard by everyone" : $"Heard out to {w.Loudness:0} m", true));
        else
        {
            gives.Add(new GivesAway(GiveawayKind.Light, "The beam points back at you", true));
            gives.Add(new GivesAway(GiveawayKind.Quiet, $"Heard only within {w.Loudness:0} m", false));
        }
        if (Warned(plan) is { } warned) gives.Add(warned);

        return new TargetView
        {
            Id = Id(id), Name = _stage.NameOf(id), Flanked = shot is { Flanked: true }, Mode = _intent.Pistol ? $"{w.Name}, {mode.Name.ToLowerInvariant()}" : mode.Rounds > 1 ? "Burst" : $"{mode.Name} shot",
            Back = Back(plan), Mates = MatesOf(shot), MatesGrave = shot?.Risk > 0.1, InTime = plan.InTime, Drops = shot is { Unsuspecting: true } ? "One hit is enough: he is off his guard" : null, NotAtOnce = NotAtOnce(w, mode, shot, id),
            Heard = w.Silenced ? (float)w.Loudness : null, Stir = w.Silenced ? StirOf(plan, id, $"heard {w.Loudness:0} m, no flash", _survey.Active is { } shooter ? At(shooter.Hex) : default, w.Loudness) : null,
            Cost = plan.Cost, Chance = (float)(shot?.Chance ?? 0), Rounds = mode.Rounds > 1 && shot is not null ? shot.Rounds.Select(r => (float)r).ToList() : Array.Empty<float>(), Reasons = reasons.Take(7).ToList(),
            DamageMin = least, DamageMax = most,
            HitsToDrop = Hits(most, id), HitsToDropAtWorst = Hits(least, id),
            Hp = _stage.HealthOf(id)?.Left, HpMax = _stage.HealthOf(id)?.Most,
            WhyNot = shot is { StoppedBy: Stopper.EnergyFence } ? "The energy fence stops it" : OnlyGlass(shot) ? "Only breaks the glass" : null,
            GivesAway = gives, Refusal = plan.Refusal, Index = targets.ToList().IndexOf(id) + 1, Count = targets.Count,
        };
    }

    /// <summary>Why one hit of a silenced weapon will not do, when it would if something were otherwise: that line missing is not noticed, and the shot counted on.</summary>
    private string? NotAtOnce(Firearm w, FireMode mode, ShotPlan? shot, int id)
    {
        if (!w.Silenced || shot is null or { Unsuspecting: true } || Hits(shot.Least, id) <= 1) return null;
        var mind = _stage.Best(id)?.Mind;
        return mind?.Awareness is not null and not Rules.Battles.Awareness.Unaware || mind?.Alertness is >= Alertness.Alert ? "He is on his guard: one hit will not do"
            : shot.Range > _survey.Quiet.DeadlyMetres ? $"Too far off: one hit does only within {_survey.Quiet.DeadlyMetres:0} m"
            : mode != w.Modes[^1] ? $"One hit does only if it is {w.Modes[^1].Name.ToLowerInvariant()}" : "One hit will not do";
    }

    /// <summary>The hit points of an ordinary man, which is what a stranger is taken for.</summary>
    private int Ordinary => _stage.Own.Any(o => o.Title is not null) ? OutpostRoster.Trainee.HitPoints : OutpostRoster.Guard.HitPoints;

    private int Hits(double damage, int id) => Math.Max(1, (int)Math.Ceiling((_stage.HealthOf(id)?.Left ?? Ordinary) / damage));

    /// <summary>For something thrown: who would be warned. Who could fire at him for it stands at the top of the card.</summary>
    private IReadOnlyList<GivesAway> Given(OrderPlan plan) => Warned(plan) is { } warned ? new[] { warned } : Array.Empty<GivesAway>();

    private GivesAway? Warned(OrderPlan plan)
    {
        var would = plan.Witnesses.Count(x => x.After > x.Before && Certain(x));
        var might = plan.Witnesses.Count(x => x.After > x.Before && !Certain(x));
        if (would == 0 && might > 0) return new GivesAway(GiveawayKind.Noise, might == 1 ? "One might be warned" : $"{might} might be warned", true);
        return would == 0 ? null : new GivesAway(GiveawayKind.Noise, would == 1 ? "One we know of would be warned" : $"{would} we know of would be warned", true);
    }

    /// <summary>What a grenade at the cursor may do, to ours as well.</summary>
    private BlastView? Throwing()
    {
        if (Tossed() is not { } plan) return null;
        var walk = Walk() is { Allowed: true } way ? way.Cost : (int?)null;
        if (plan.Blast is not { } blast) return new BlastView { In = AtDoor(plan), Cost = plan.Cost, Elsewhere = _intent.ThrowsFrom is not null, Refusal = plan.Far is { } far ? $"Too far to go by {(far.Short == 1 ? "1 point" : $"{far.Short} points")}" : plan.Refusal ?? "He cannot throw there" };
        return new BlastView
        {
            Elsewhere = _intent.ThrowsFrom is not null, Walk = walk,
            Leaning = plan.Throw is { Leans: true },
            Cost = plan.Cost, Refusal = plan.Refusal, Warning = plan.Warning, FallsShort = (float)blast.Landings.Where(l => l.FallsShort).Sum(l => l.Chance),
            Caught = blast.Victims.Select(v => new BlastCatch(_stage.NameOf(v.Soldier),
                _stage.IsOurs(v.Soldier), v.Least, v.Most, (float)v.Chance, (float)v.DownChance, !_stage.IsOurs(v.Soldier) && _stage.Best(v.Soldier) is null or { InView: false }) { SeenAgo = Ago(v.Soldier) }).ToList(),
            GivesAway = Given(plan), Back = Back(plan), In = AtDoor(plan),
        };
    }

    /// <summary>How long ago he was last known to be where he is drawn; null when he is there to be seen.</summary>
    private int? Ago(int id) => _stage.Best(id) is { InView: false } c ? c.RoundsOld : null;

    /// <summary>Whom smoke at the cursor would hide from whom, as far as the squad knows where they are.</summary>
    private SmokeView? Smoking()
    {
        if (Tossed() is not { } plan) return null;
        var walk = Walk() is { Allowed: true } way ? way.Cost : (int?)null;
        if (plan.Smoke is not { } smoke) return new SmokeView { In = AtDoor(plan), Cost = plan.Cost, Elsewhere = _intent.ThrowsFrom is not null, Refusal = plan.Far is { } far ? $"Too far to go by {(far.Short == 1 ? "1 point" : $"{far.Short} points")}" : plan.Refusal ?? "He cannot throw there" };
        return new SmokeView
        {
            Elsewhere = _intent.ThrowsFrom is not null, Walk = walk,
            Leaning = plan.Throw is { Leans: true },
            Cost = plan.Cost, Refusal = plan.Refusal, ThinsRound = smoke.ThinsRound, GoneRound = smoke.GoneRound, FallsShort = (float)smoke.Landings.Where(l => l.FallsShort).Sum(l => l.Chance),
            Cuts = smoke.Cuts.Select(c => new SmokeCut(_stage.NameOf(c.Own), _stage.NameOf(c.Enemy),
                (float)c.Before, (float)c.After, c.Hidden, _stage.Best(c.Enemy) is null or { InView: false }) { SeenAgo = Ago(c.Enemy) }).ToList(),
            GivesAway = Given(plan), Back = Back(plan), In = AtDoor(plan),
        };
    }

    /// <summary>How far what is known of somebody carries: whether it may be said which way he looks, and from where.</summary>
    private enum Known
    {
        /// <summary>Heard, or something moved there: neither who, nor exactly where, nor which way he faces. No line and no figure may come of it.</summary>
        Stranger,

        /// <summary>Made out, but a while ago: he was there and looked that way.</summary>
        Earlier,

        /// <summary>Made out and in sight, or seen this very round.</summary>
        Firm,
    }

    private Known How(Contact c)
        => !c.Identified && _stage.RoleOf(c.Subject) is null || c is { InView: false, How: not (LearnedBy.Sight or LearnedBy.Told) } ? Known.Stranger
            : c.InView || c is { How: LearnedBy.Sight, RoundsOld: 0 } ? Known.Firm : Known.Earlier;

    /// <summary>Whether that lay in front of him when he was last made out.</summary>
    private bool Faced(Contact c, Hex hex) => c.Heading is { } way && (Bearing.Of(c.Place, hex) is not { } to || Bearing.Apart(way, to) <= _survey.FrontArc / 2);

    private Known How(int enemy) => _stage.Best(enemy) is { } c ? How(c) : _stage.RoleOf(enemy) is null ? Known.Stranger : Known.Earlier;

    private HexView? HoverOf(OrderPlan? move)
    {
        if (_intent.Hover is not { } hex || _survey.Active is not { } me || _intent.HoverUnit is not null) return null;
        if (_intent.Direct is { } far1 && _survey.Plan(far1.Order) is { First: { } first } goes)
        {
            // The walk with all that can happen on it, and what he does at its end.
            var ends = _survey.Report(first.At, _survey.Stands).Lines.Where(l => l.OfMe > 0.02 && l.Watching && How(l.Enemy) == Known.Firm).Select(l => l.Enemy.Subject).ToList();
            var then = ((GoToOrder)far1.Order).Then;
            return new HexView { At = At(hex), Cost = goes.Cost, Does = far1.Name, Thing = CornersOf(then), Way = $"{first.Cost} to go there, {goes.Cost - first.Cost} for the {(then is DoorOrder ? "door" : "work")}",
                Note = then is UseOrder { PlaceId: { } core } && _field.Site.Places.Any(p => p.Id == core && p.Kind == Rules.Sites.PlaceKind.Objective) ? Intent.Laden : goes.IntoGas ? null : goes.Warning,
                Runs = goes.Running, Risks = Risks(me, goes, first.At, ends) };
        }
        if (_intent.Direct is { } direct)
        {
            var does = _survey.Plan(direct.Order);
            var shoots = Back(does) ?? InSights(does);
            return new HexView { At = At(hex), Cost = does.Cost, Does = direct.Name, Thing = CornersOf(direct.Order),
                Gain = direct.Order is UseOrder { PlaceId: { } spot } && _field.Site.Places.Any(p => p.Id == spot && p.Kind == Rules.Sites.PlaceKind.Power) ? Intent.Dark : null,
                Note = does.Warning is not null && direct.Order is UseOrder { PlaceId: { } used } && _field.Site.Places.Any(p => p.Id == used && p.Kind == Rules.Sites.PlaceKind.Power) ? Intent.ComeToLook(_survey.ReliefAfterPower) : does.Warning ?? (direct.Order is UseOrder { PlaceId: var taken } && (taken is null || _field.Site.Places.Any(p => p.Id == taken && p.Kind == Rules.Sites.PlaceKind.Objective)) ? Intent.Laden : null), Risks = (does.Silences ? new Danger[] { Silence } : ComesOut(does) is { } gasses ? new[] { gasses } : Array.Empty<Danger>()).Concat(new[] { shoots }.OfType<Danger>()).Concat(AtTheDoor(does, shoots?.Who.ToHashSet()).Select(w => new Danger(w))).ToList() };
        }
        var report = _survey.Report(hex, _survey.Stands);
        var lines = report.Lines.Where(l => How(l.Enemy) != Known.Stranger).ToList();
        var somebody = report.Lines.Any(l => l.OfMe > 0.02 && (l.MayWatch || l.Watching) && How(l.Enemy) == Known.Stranger) ? new[] { new PerhapsSeen(Somebody) } : Array.Empty<PerhapsSeen>();
        var far = FarPlanned();
        // Where he stands already, a card is worth its room only if there is somebody to have cover from.
        if (move is null && far is null && (!report.Standable || lines.Count + somebody.Length == 0 && _survey.WayOut(hex) is null)) return null;

        var here = hex == me.Hex;
        var looking = lines.Where(l => l.OfMe > 0.02 && (l.Watching || l.MayWatch)).ToList();
        var watchers = looking.Where(l => l.Watching && How(l.Enemy) == Known.Firm).Select(l => l.Enemy.Subject).ToList();
        var once = looking.Where(l => !watchers.Contains(l.Enemy.Subject)).ToList();
        // He looked this way when last seen, or another and may have turned since.
        var perhaps = once.Select(l => new PerhapsSeen(_stage.NameOf(l.Enemy.Subject) + (Faced(l.Enemy, hex) ? StillLooks : " sees him if he looks this way"), Id(l.Enemy.Subject))).ToList();
        if (!here && move is { Allowed: true }) perhaps.AddRange(Perhaps(move, watchers.Concat(once.Select(l => l.Enemy.Subject)).ToList()));
        perhaps.AddRange(somebody);
        // Who is named for the colour of the hex is not said to be perhaps looking besides.
        var named = here ? new HashSet<string>() : _survey.NoticedBy(hex).Select(n => Id(n.Guard)).ToHashSet();
        var risks = here || move is not { Allowed: true } ? [] : Risks(me, move, hex, watchers);
        named.UnionWith(risks.SelectMany(r => r.Who));
        return new HexView
        {
            At = report.Spot.ToVector(), Cost = here ? null : move?.Cost, Strides = move?.Move is { } way ? Metres(way) : 0, Left = here ? null : move?.ApAfter, StillFires = !here && move is { Allowed: true } after && StillFires(me, after.ApAfter), Banked = here ? null : move?.BankAfter,
            BeforeDoor = !here && lines.Count > 0 && move is { Allowed: true } && _field.CoverOf(hex).BeforeDoor,
            Exit = Leaving && _survey.WayOut(hex) is not null && (here ? me.Ap : move is { Allowed: true } ? move.ApAfter : (int?)null) is { } then1 ? Out(then1, _survey.ToLeave(me.Id)) : null,
            Watchers = watchers.Select(Id).ToList(), Risks = risks, Perhaps = perhaps.Where(p => !named.Contains(p.Id ?? "")).ToList(),
            Thing = here || move is not { Allowed: true, Door: { } through } ? Array.Empty<Vector3>() : CornersOf(new DoorOrder(through.DoorId)),
            Leans = here || move is { Allowed: true, Move: { } } ? Leans(hex, _survey.Stands) : null,
            Shot = here || move is not { Allowed: true, Move: { } } ? null : From(move.Move.Shots.Where(s => How(s.Enemy) != Known.Stranger).ToList()),
            WhyNot = far is null ? null : far.Far is { } way2 ? $"Too far by {(way2.Short == 1 ? "1 point" : $"{way2.Short} points")}" : far.Refusal,
            Way = far?.Far?.By is { } by ? $"The way goes {by}" : null,
            Note = here ? null : move?.Refusal ?? (move is { IntoGas: true } ? null : move?.Warning),
            Runs = here || move is not { Allowed: true } ? null : move.Running,
        };
    }

    private (string, bool) Out(int left, int leaving)
        => left >= leaving ? ($"Out from here: {leaving} AP, {left - leaving} left after it", true) : ($"Too few left to leave: {leaving} AP, he would have {left}", false);

    /// <summary>Whether he could look past something there with little of himself showing: worth knowing before he goes, and nothing in the picture tells it.</summary>
    private string? Leans(Hex hex, Stance stance)
    {
        var (own, heads) = (_field.Stand(hex), _field.LeansFrom(hex, stance));
        if (heads.Count == 0) return null;
        return heads.Any(h => Math.Sqrt((h.X - own.X) * (h.X - own.X) + (h.Z - own.Z) * (h.Z - own.Z)) > 0.3) ? "Can lean out round the corner" : "Can look over the top";
    }

    /// <summary>The best shot he would have from there, or why there is none though he would see somebody.</summary>
    private ShotFrom? From(IReadOnlyList<ShotAfter> shots)
    {
        if (shots.Count == 0) return null;
        var best = shots[0];
        var who = _stage.Called(best.Enemy);
        if (best.StoppedBy == Stopper.EnergyFence) return new ShotFrom(0, who, $"No shot at {who}: the energy fence stops it");
        if (best.Refusal is { } no) return new ShotFrom(0, who, $"No shot at {who}: {char.ToLowerInvariant(no[0])}{no[1..]}");
        if (!best.Affordable) return new ShotFrom(0, who, $"A line to {who}, but no points left to shoot");
        if (best is { StoppedBy: Stopper.Glass, Chance: < 0.005 }) return new ShotFrom(0, who, $"Glass before {who}: a shot only breaks it");
        if (best.Chance < 0.005) return null;
        var notes = new List<string>();
        if (best.StoppedBy == Stopper.Glass) notes.Add("glass first");
        if (best.RoundsOld > 0) notes.Add(best.RoundsOld == 1 ? "seen a round ago" : $"seen {best.RoundsOld} rounds ago");
        else if (!best.InView) notes.Add("if still there");
        if (best.Leaning) notes.Add("leaning out");
        notes.Add(best.Mode.Name.ToLowerInvariant());
        return new ShotFrom((float)best.Chance, who, string.Join(", ", notes));
    }

    /// <summary>Who has him in his sights while he does it or once it is done, the likeliest first. Said only of those who could hit him.</summary>
    private Danger? InSights(OrderPlan plan, bool move = false)
    {
        // On a move what he could do out of turn has a line of its own: here it is what comes in their turn, where he stands then.
        var those = plan.Threats.Where(t => How(t.Enemy) != Known.Stranger && (move ? t.Chance : Math.Max(t.Chance, t.OnTheWay)) >= 0.05).OrderByDescending(t => move ? t.Chance : Math.Max(t.Chance, t.OnTheWay)).ToList();
        if (those.Count == 0) return null;
        var first = those[0];
        var odds = $"{those.Max(t => move ? t.Chance : Math.Max(t.Chance, t.OnTheWay)) * 100:0}%";
        var who = Playback.Capital(_stage.Called(first.Enemy)) + (those.Count > 1 ? $" and {those.Count - 1} more" : "");
        var seen = those.Any(t => t.InView);
        // On a move this stands beside "in sight of": that is who looks that way, this is who knows of him already and could hit him.
        var ids = Ids(those.Select(t => t.Enemy));
        if (move) return new Danger($"{who} {(seen ? "can" : "might")} hit him there in their turn, {odds}") { Who = ids };
        return new Danger($"{who} {(those.Count > 1 ? seen ? "have" : "may have" : seen ? "has" : "may have")} him in {(those.Count > 1 ? "their" : "his")} sights, {odds}") { Who = ids };
    }

    /// <summary>The corners round the thing an order is about, for its outline.</summary>
    private Vector3[] CornersOf(Order order)
        => (order switch
        {
            DoorOrder { DoorId: var id } => Crate.OfDoor(_field.Site, id, At),
            WindowOrder { PaneId: var id } => Crate.OfPane(_field.Site, id, At),
            UseOrder { PlaceId: { } id } => Crate.OfPlace(_field.Site, id, At),
            _ => null,
        })?.Corners ?? Array.Empty<Vector3>();

    /// <summary>The chance from which a hit that puts him down is said in red.</summary>
    private const double Kills = 0.10;

    /// <summary>
    /// Who could answer it with his shot out of turn, the worst first. It is said of everybody who still has that shot, since whether he is waiting to nobody can know.
    /// </summary>
    private Danger? Back(OrderPlan plan) => Answers(plan) ?? MayAnswer(plan);

    /// <summary>
    /// Who may still fire, and nobody of ours can tell: he was out of sight while he spent his turn, or is no longer where he was. No figure goes with it, for it would be half a guess.
    /// </summary>
    private Danger? MayAnswer(OrderPlan plan, IReadOnlyList<string>? but = null)
    {
        var those = plan.Back.Where(b => !b.IfHeNotices && b.May == FiresBack.Perhaps && (b.Near is not null || b.Chance >= 0.05) && (plan.Move is not { Steps.Count: > 0 } way || _survey.EndsBefore(b, way)) && but?.Contains(Id(b.Enemy)) != true).OrderBy(b => How(b.Enemy) == Known.Stranger).DistinctBy(b => b.Enemy).ToList();
        if (those.Count == 0) return null;
        var known = How(those[0].Enemy) != Known.Stranger;
        var who = known ? Playback.Capital(_stage.Called(those[0].Enemy)) : "Somebody heard near him";
        return new Danger($"{who}{(those.Count > 1 ? $" and {those.Count - 1} more" : "")} may still fire", DangerLevel.Grave) { Who = Ids(those.Where(b => How(b.Enemy) != Known.Stranger).Select(b => b.Enemy)) };
    }

    private Danger? Answers(OrderPlan plan)
    {
        var those = plan.Back.Where(b => !b.IfHeNotices && b.May == FiresBack.Yes && How(b.Enemy) != Known.Stranger && b.Chance >= 0.05).ToList();
        if (those.Count == 0) return null;
        var first = those[0];
        var who = Playback.Capital(_stage.Called(first.Enemy)) + (those.Count > 1 ? $" and {those.Count - 1} more" : "");
        var words = $"{who} {(first.InView && !first.IfLooking ? "can" : "might")} {(plan.Move is null ? "shoot back" : "fire on the way")}{(first.IfLooking ? " if he looks" : "")}, {first.Chance * 100:0}%";
        return new Danger(words, those.Any(b => b.DownChance >= Kills) ? DangerLevel.Deadly : DangerLevel.Grave) { Who = Ids(those.Select(b => b.Enemy)) };
    }

    /// <summary>Gas behind a door that would be opened. It costs whoever opens half his turn, and nothing else on the card weighs so much.</summary>
    private Danger? ComesOut(OrderPlan plan)
    {
        if (plan.Door?.Gas is not { } gas || plan.Order is ThrowInOrder) return null;
        var others = gas.Others.Select(id => _stage.NameOf(id)).ToList();
        var mates = others.Count < 2 ? string.Concat(others) : $"{string.Join(", ", others.SkipLast(1))} and {others[^1]}";
        return gas.ReachesHim ? new Danger($"Gas behind it: half his points gone{(others.Count > 0 ? $", and {mates} {(others.Count > 1 ? "breathe" : "breathes")} it" : "")}", DangerLevel.Deadly)
            : others.Count > 0 ? new Danger($"Gas behind it: {mates} would breathe it", DangerLevel.Deadly) : new Danger("Gas behind it: it comes out");
    }

    /// <summary>What opening a door lets in: a line for somebody known, or a room nobody has looked into.</summary>
    private List<string> AtTheDoor(OrderPlan plan, IReadOnlySet<string>? named = null)
    {
        var words = new List<string>();
        if (plan.Door is not { } door) return words;
        var those = door.Lines.Where(t => t.Chance >= 0.05 && How(t.Enemy) != Known.Stranger && named?.Contains(Id(t.Enemy)) != true).ToList();
        if (those.Count > 0)
            words.Add($"An open door {(those.Any(t => t.InView) ? "gives" : "may give")} {_stage.Called(those[0].Enemy)}{(those.Count > 1 ? $" and {those.Count - 1} more" : "")} a shot at him, {those.Max(t => t.Chance) * 100:0}%");
        if (door.Unseen) words.Add(plan.Move is null ? Unlooked : "Nobody has looked behind the door yet");
        return words;
    }

    private static IReadOnlyList<string> Ids(IEnumerable<int> who) => who.Select(Id).ToList();

    private const string Unlooked = "Nobody has looked in there yet";

    private ActionView Warned(ActionView action)
    {
        if (action.Refusal is not null || _intent.OrderOf(action.Id) is not { } order || _survey.Plan(order) is not { Allowed: true } plan) return action;
        // A perhaps is for the card of the order he points at: as a sign on half the row it would be on all of it, and read by nobody.
        var danger = (ComesOut(plan) ?? Answers(plan) ?? InSights(plan))?.Words ?? AtTheDoor(plan).FirstOrDefault();
        if (plan.Silences) (danger, action) = danger is null ? (Silence, action) : (danger, action with { Detail = $"{Silence}. {Intent.Laden}." });
        return danger is null ? action : action with { Danger = danger };
    }

    /// <summary>What lifting the core brings with it: nobody should have to learn it by doing it.</summary>
    private const string Silence = "Lifting it silences the relay: they will know";

    private const string StillLooks = " sees him if he still looks this way", Somebody = "Somebody there might see you";

    private bool Certain(Witness w) => !w.IfLooking && !w.FromMemory && How(w.Enemy) == Known.Firm;

    /// <summary>Who might notice, if he is where he was or has turned round since.</summary>
    private List<PerhapsSeen> Perhaps(OrderPlan move, List<int> atTheEnd)
        => move.Witnesses.Where(w => w.Sees && !Certain(w) && How(w.Enemy) != Known.Stranger && !atTheEnd.Contains(w.Enemy)).OrderBy(w => w.FromMemory).ThenByDescending(w => w.After)
            .Select(w => new PerhapsSeen(_stage.NameOf(w.Enemy)
                + (w.IfLooking && w.FromMemory ? " sees him if still there and looking" : w.IfLooking ? " sees him if he looks this way" : StillLooks), Id(w.Enemy))).ToList();

    /// <summary>An order runs to its end, so what it may run into is said beforehand: who would notice him on the way, and whether he could still answer.</summary>
    private List<Danger> Risks(Soldier me, OrderPlan move, Hex hex, List<int> atTheEnd)
    {
        var risks = new List<Danger>();
        if (move is { IntoGas: true, Warning: { } gas }) risks.Add(new Danger(gas, DangerLevel.Deadly));
        if (ComesOut(move) is { } gasses) risks.Add(gasses);
        var all = move.Witnesses.Where(w => w.Sees && Certain(w) && !atTheEnd.Contains(w.Enemy)).Select(w => w.Enemy).ToList();
        // Steps he only passes within earshot of are heard no less than the last one.
        var ears = move.Witnesses.Where(w => w is { Hears: true, Sees: false } && How(w.Enemy) != Known.Stranger).ToList();
        // One man is said once, by the worst he could do: the same of him in his own turn, or through the door, is no second danger.
        var back = Answers(move);
        if (back is not null) risks.Add(back);
        if (InSights(move, true) is { } danger && !(back is not null && danger.Who.All(back.Who.Contains))) risks.Add(danger);
        if (MayAnswer(move, risks.SelectMany(r => r.Who).ToList()) is { } perhaps) { risks.Add(perhaps); back ??= perhaps; }
        risks.AddRange(AtTheDoor(move, risks.SelectMany(r => r.Who).ToHashSet()).Select(w => new Danger(w)));
        if (move.Door is not { Unseen: true } && _survey.EndsBlind(move)) risks.Add(Unlooked);
        // Why the hex is yellow or red, and by whom.
        var marked = _survey.NoticedBy(hex, move.Move?.Gait).Where(n => How(n.Guard) != Known.Stranger).ToList();
        // Who finds him on the way and fires does not grow suspicious at its end.
        if (back is not null) marked.RemoveAll(n => n.Notice == Rules.Battles.NoticeLevel.Suspicious && back.Who.Contains(Id(n.Guard)));
        bool Said(int id) => marked.Any(n => n.Guard == id && n.Notice != Rules.Battles.NoticeLevel.Nothing) || move.Back.Any(t => t.Enemy == id && !t.IfHeNotices);
        all.RemoveAll(Said);
        ears.RemoveAll(w => Said(w.Enemy) || all.Contains(w.Enemy));
        // Nothing of him now, but he does not go on looking where he looks. What is known of his beat is said as it is, and the rest only of a place within his reach.
        foreach (var n in marked.Where(n => n.Notice == Rules.Battles.NoticeLevel.Nothing && (n.Next || n.Turned) && !all.Contains(n.Guard) && ears.All(w => w.Enemy != n.Guard)).OrderByDescending(n => n.Next).Take(1))
            risks.Add(new Danger($"{Playback.Capital(_stage.Called(n.Guard))} {(n.Next ? "turns this way next" : "may turn round")}", DangerLevel.Noticed) { Who = new[] { Id(n.Guard) } });
        foreach (var group in marked.Where(n => n.Notice != Rules.Battles.NoticeLevel.Nothing).GroupBy(n => (n.Notice, n.ByEar)).OrderByDescending(g => g.Key.Notice).ThenBy(g => g.Key.ByEar)) risks.Add(Why(group.Key.Notice, group.Key.ByEar, group.ToList()));
        if (ears.Count > 0)
            risks.Add(new Danger($"Heard on the way by {_stage.Called(ears[0].Enemy)}{More(ears.Count)}{(ears.Any(w => !w.FromMemory) ? "" : ", if still there")}", DangerLevel.Noticed) { Who = Ids(ears.Select(w => w.Enemy)) });
        if (all.Count > 0) risks.Add(new Danger(all.Count == 1 ? $"{Playback.Capital(_stage.Called(all[0]))} would notice on the way" : $"{all.Count} would notice on the way", DangerLevel.Noticed) { Who = Ids(all) });
        if (Survey.Band(me, move.BankAfter) == ReachBand.Spent && risks.Count < 2) risks.Add(new Danger(Little, DangerLevel.Minor));
        return risks;
    }

    /// <summary>What a guard makes of him there: whether he hears or sees him is the difference between going slower and going round.</summary>
    private Danger Why(Rules.Battles.NoticeLevel notice, bool byEar, List<Noticed> by)
    {
        var who = _stage.Called(by[0].Guard) + (by.Count > 1 ? $" and {by.Count - 1} more" : "");
        var still = by.Any(n => n.InView) ? "" : ", if still there";
        if (notice == Rules.Battles.NoticeLevel.Alerted) return new Danger($"{Playback.Capital(who)} would see him{still}", DangerLevel.Found) { Who = Ids(by.Select(n => n.Guard)) };
        return new Danger(byEar ? $"Heard by {who}{still}" : $"{Playback.Capital(who)} would grow suspicious{still}", DangerLevel.Noticed) { Who = Ids(by.Select(n => n.Guard)) };
    }

    private const string Little = "Too little left to react";

    private static int Metres(MovePlan way)
    {
        var metres = 0.0;
        for (var i = 1; i < way.Steps.Count; i++) metres += way.Steps[i].Spot.DistanceTo(way.Steps[i - 1].Spot);
        return Math.Max(1, (int)Math.Round(metres));
    }

    // ---- markers ----

    private readonly Dictionary<int, (Hex At, ulong Since)> _thinks = new();

    private int Fresh() => _thinks.Values.Count(t => Time.GetTicksMsec() - t.Since < 4000);

    /// <summary>Where he takes one of ours to be is news when it changes, and for a few seconds; afterwards it is there for whoever points at him or at the place.</summary>
    private bool Told(int who, Hex where)
    {
        if (!_thinks.TryGetValue(who, out var was) || was.At != where) _thinks[who] = was = (where, Time.GetTicksMsec());
        return Time.GetTicksMsec() - was.Since < 4000 || _intent.HoverUnit == who || _intent.Hover is { } hover && hover.DistanceTo(where) <= 1;
    }

    private IReadOnlyList<MarkerView> Markers()
    {
        var list = new List<MarkerView>();
        foreach (var c in _stage.Contacts)
        {
            // Where he is right about it his own tag says so; it is where he is wrong that is worth a mark.
            if (c.Mind.ThinksAt is { } thinks && Cast.Drawn(c) && Told(c.Subject, thinks) && !_stage.Own.Any(o => o.InPlay && o.Hex.DistanceTo(thinks) <= 1))
                list.Add(new MarkerView
                {
                    Id = $"thinks-{c.Subject}", Kind = MarkerKind.ThinksHere, At = At(thinks), Label = c.Mind.Role is null ? "He" : _stage.NameOf(c.Subject), Whose = Id(c.Subject),
                });

            if (Cast.Drawn(c) || c.Rung == Rung.Unaware || _cast.Of(c.Subject) is { Showing: not Showing.Hidden }) continue;
            var kind = KindOf(c);
            if (kind == MarkerKind.LastSeen)
            {
                list.Add(Absent(c));
                continue;
            }
            list.Add(new MarkerView
            {
                Id = $"contact-{c.Subject}", Kind = kind, At = At(c.Place), Radius = Mathf.Max((float)c.Blur, Vague), Age = c.RoundsOld, Freshness = Fresh(c),
                Label = kind == MarkerKind.Sound ? "Heard" : "Movement",
            });
        }
        if (_stage.Mission is { ReliefHere: false, ReliefRound: not null, ReliefBy.At: var by } && by.ToVector() is var road)
            list.Add(new MarkerView { Id = "relief", Kind = MarkerKind.Relief, At = new Vector3(road.X, (float)_field.GroundAt(road.X, road.Y), road.Y), Label = "Relief" });

        // A stranger may be heard right beside where a known man was last seen, so that figure does not answer for the noise.
        foreach (var n in _stage.Noises.Where(n => !list.Any(m => m.Kind != MarkerKind.LastSeen && At(n.Place).DistanceTo(m.At) < 4f)))
            list.Add(new MarkerView
            {
                Id = $"noise-{n.Key}", Kind = MarkerKind.Sound, At = At(n.Place), Radius = (float)n.Blur, Label = Words.Label(n.Noise), Age = _stage.Round - n.Round,
                Freshness = _stage.Round == n.Round ? 1f : 0.5f,
            });

        if (_stage.Mission is { } m)
        {
            if (m.CoreAt is { } core && m.Core is CoreState.InPlace or CoreState.Dropped)
                list.Add(new MarkerView { Id = "core", Kind = MarkerKind.Objective, At = At(m.CoreAt!.Value) + Vector3.Up * 1.2f, Label = "Data core" });
            foreach (var exit in m.Exits)
            {
                var way = _ways.FirstOrDefault(w => w.Exit.Id == exit.Id);
                if (!Shown(exit, m) && way?.OrderedClosed is null) continue;
                // Whoever has been seen there is worse than who has only been told to go.
                var note = way is { Manned: true } ? "one of them was there" : way?.OrderedClosed is { } told ? $"they were sent here, R{told}" : null;
                list.Add(new MarkerView
                {
                    Id = exit.Id, Kind = MarkerKind.Exit, At = At(exit.At.Hex()), OnGround = Near(exit), Note = note,
                    Label = (exit.Name ?? "Way out") + (way is not null && m.Core is CoreState.Carried or CoreState.Out ? $", {way.Metres:0} m" : ""),
                });
            }
        }
        return list;
    }

    /// <summary>
    /// The one sign for a man the squad has recognised and does not see, wherever the news of him came from: the same id for as long as the raid lasts,
    /// so that he moves and pales and is never two men. His stance and the way he faced are left out, since both are only as good as the news.
    /// </summary>
    private MarkerView Absent(Contact c) => new()
    {
        Id = $"known-{c.Subject}", Kind = MarkerKind.LastSeen, Crouched = c.StanceKnown && c.Stance == Stance.Crouching, At = At(c.Place), Radius = (float)c.Blur, Age = c.RoundsOld, Label = _stage.NameOf(c.Subject),
        Freshness = Mathf.Max(0.1f, Mathf.Pow(0.82f, c.RoundsOld)),
        // As he was when last seen: beside news of any other kind it would pass for how he is.
        Health = c.How == LearnedBy.Sight ? Share(c.Subject) : null,
        News = c.How switch { LearnedBy.Sound => "heard", LearnedBy.Flash or LearnedBy.BeingShot => "fired", LearnedBy.Sight => "seen", _ => "reported" },
    };

    /// <summary>The least ring round somebody not made out, in metres: about there, and never that very hex.</summary>
    private const float Vague = 1.8f;

    private MarkerKind KindOf(Contact c)
        => _stage.RoleOf(c.Subject) is not null ? MarkerKind.LastSeen
            : c.How is LearnedBy.Sound or LearnedBy.Flash or LearnedBy.BeingShot ? MarkerKind.Sound : MarkerKind.Movement;

    private static float Fresh(Contact c) => Mathf.Clamp(1f - c.RoundsOld * 0.22f, 0.15f, 1f);

    /// <summary>Whether anybody of ours is about to need to know where it begins.</summary>
    private bool Near(Rules.Sites.Place exit) => _stage.Own.Any(o => o.InPlay && _survey.Outside(exit, _field.Stand(o.Hex).Plan) <= 20);

    private bool Shown(Rules.Sites.Place exit, MissionState m) => _survey.WayOutMatters(exit, m, _stage.Round, _stage.Own.Where(o => o.InPlay).Select(o => o.Hex));

    /// <summary>The nearest way out for whoever has the core, or for the squad while nobody has.</summary>
    private string? Exit(MissionState m)
    {
        if (m.Core == CoreState.Carried && _stage.OwnOf(m.Carrier) is { InPlay: true } carrier)
        {
            if (_survey.WayOut(carrier.Hex) is not null) return $"{carrier.Name} has it and is at the way out: he can leave";
            if (_ways.Count > 0 && _ways[0] is var way)
                return $"{carrier.Name} has it. Nearest way out: {Towards(carrier, way)}";
        }

        var who = (m.Core == CoreState.Carried ? _stage.OwnOf(m.Carrier) : null) ?? _stage.OwnOf(_stage.Active ?? _stage.Viewer);
        if (who is not { InPlay: true }) who = _stage.Own.FirstOrDefault(o => o.InPlay);
        if (who is null || m.Exits.Count == 0) return null;
        // As one walks, or not at all: as the crow flies it has led people to the wrong one.
        return m.Core is CoreState.Carried or CoreState.Out
            ? _survey.WayOut(who.Hex) is not null ? $"{who.Name} is at the way out: he can leave" : _ways.Count > 0 ? $"Nearest way out for {who.Name}: {Towards(who, _ways[0])}" : null
            : $"Then out by any of the {(m.Exits.Count == 3 ? "three" : m.Exits.Count)} exits";
    }

    private string Towards(OwnState who, WayOut way)
        => $"{(way.Exit.Name is { } name ? char.ToLowerInvariant(name[0]) + name[1..] + ", " : "")}{Bearings.Words(Bearings.From(At(who), new Vector3((float)way.Exit.At.X, 0, (float)way.Exit.At.Z)))}, {way.Metres:0} m, {Turns(who, way)}{(way.OrderedClosed is not null ? ", but they were sent there" : "")}";

    /// <summary>In how many turns he is out, walking: this one counts with what he has left of it.</summary>
    private string Turns(OwnState who, WayOut way)
    {
        var more = way.Cost + _survey.ToLeave(who.Id) - who.Ap;
        return more <= 0 ? "this turn" : $"{1 + (more + Soldier.FullTurn - 1) / Soldier.FullTurn} turns";
    }

    /// <summary>Who stands where he can leave and has the points, once the core is ours: to end the turn there is most likely a slip.</summary>
    private string? MayLeave()
        => _stage.Turn != Side.Player || _stage.Mission is not { Core: CoreState.Carried or CoreState.Out } ? null
            : _stage.Own.FirstOrDefault(o => o is { InPlay: true, Acted: false } && o.Ap >= _survey.ToLeave(o.Id) && _survey.WayOut(o.Hex) is not null)?.Name;

    private MissionView? Mission()
    {
        if (_stage.Mission is not { } m) return null;
        return new MissionView
        {
            Title = "Relay station Kestrel",
            Objective = m.Core switch
            {
                CoreState.Carried => "Get the core out",
                CoreState.Dropped => "Pick the core up again",
                CoreState.Out => "The core is out. Bring the others home",
                _ => "Take the data core from the command block",
            },
            Next = Exit(m), NextCounts = m.Core == CoreState.Carried,
            AlarmRaised = m.AlarmRaised,
            ReliefFrom = m.ReliefHere || m.ReliefRound is null || m.ReliefBy is null ? null : Playback.By(m.ReliefBy.Name)[2..],
            ReliefIn = m.ReliefHere ? 0 : m.ReliefRound is { } r ? Math.Max(0, r - _stage.Round) : null,
        };
    }

    // ---- a reaction ----

    private ReactionView Asking(ReactionOffer offer)
    {
        var reactor = _stage.OwnOf(offer.Reactor)!;
        var mover = _stage.Best(offer.Subject);
        var options = offer.Options.Select((o, i) => (o, i)).Where(x => x.o.Action != ReactionAction.Hold).OrderBy(x => x.o.Lands).Take(5).ToList();
        var now = _intent.OfferedAt;
        var last = Math.Max(1, offer.Options.Max(o => o.Lands) - now);
        return new ReactionView
        {
            ReactorId = Id(offer.Reactor), ReactorName = reactor.Name, ReactorRole = Words.Of(reactor.Role, reactor.Title), ReactorPortrait = Portrait(offer.Reactor, Side.Player, reactor.Role),
            OneShot = _survey.ShotsBetweenTurns == 1 && offer.Options.Any(o => o.Action == ReactionAction.Fire),
            Bank = Math.Max(reactor.Bank, offer.Purse), Why = offer.Purse < reactor.Bank ? $"{offer.Kind}: {offer.Purse} AP at most" : offer.Kind.ToString(), MoverId = Id(offer.Subject),
            MoverName = _stage.NameOf(offer.Subject), MoverDoing = offer.Stretches.Count > 0 ? "is on the move" : "is about to act",
            MoveTicks = Math.Max(last, offer.Stretches.Count > 0 ? offer.Stretches.Max(t => t.To) - now : 0),
            Spans = offer.Stretches.Where(t => t.To > now).Select(t => new MoveSpan(Math.Max(0, t.From - now), t.To - now, t.Exposure > 0.7 ? Ui.Exposure.Open : t.Exposure > 0.05 ? Ui.Exposure.Partly : Ui.Exposure.Hidden,
                t.Exposure > 0.7 ? "In the open" : t.Exposure > 0.05 ? "Partly covered" : "Out of sight")).ToList(),
            Options = options.Select(x => new Ui.ReactionOption
            {
                Id = x.i.ToString(), Name = NameOf(x.o), Cost = x.o.Cost, Starts = Math.Max(0, x.o.Starts - now), Lands = Math.Max(0, x.o.Lands - now), Chance = (float?)(x.o.Shot?.Chance ?? x.o.Knife?.Chance),
                Kind = x.o.Action switch
                {
                    ReactionAction.Knife => ActionKind.Knife, ReactionAction.Fire when x.o.Shot is { Weapon.Silenced: true } => ActionKind.Pistol,
                    ReactionAction.Crouch => ActionKind.Crouch, ReactionAction.Call => ActionKind.CallIn,
                    _ => x.o.Shot?.Mode.Name switch { "Snap" => ActionKind.SnapShot, "Aimed" => ActionKind.AimedShot, "Burst" => ActionKind.Burst, _ => ActionKind.StandardShot },
                },
                Outcome = OutcomeOf(x.o), Suggested = Equals(x.o, offer.Suggested),
                Verdict = x.o.Shot is not { } s ? Ui.Verdict.Neutral : s.Chance >= 0.55 ? Ui.Verdict.Good : s.Chance >= 0.25 ? Ui.Verdict.Doubtful : Ui.Verdict.Bad,
                LandsAt = At(x.o.CatchesAt),
            }).ToList(),
        };
    }

    private static string OutcomeOf(Rules.Battles.ReactionOption o) => o.Action switch
    {
        ReactionAction.Fire => o.Shot is { } s ? OutcomeOf(o, s) : "",
        ReactionAction.Crouch => "Harder to hit",
        ReactionAction.Call => "The others learn where he is", ReactionAction.Knife => o.Knife is { Sure: true } ? "He has no idea" : "If it fails he cries out", _ => "",
    };

    private static string OutcomeOf(Rules.Battles.ReactionOption o, ShotPlan s)
    {
        if (s.Unsuspecting && s.DownChance > 0.95 * s.Chance) return "Off his guard: a hit puts him down";
        if (s.Through is { } through) return $"{char.ToUpperInvariant(through[0])}{through[1..]}: half the damage";
        if (o.MayHold) return "Held if he stops out of sight";
        if (s.Exposure <= 0.02) return "He is out of sight by then";
        var behind = s.Behind == Rules.Grounds.Cover.None ? null : Rules.Grounds.CoverWords.Name(s.Behind).ToLowerInvariant();
        if (o.IfHeStops) return behind is null ? "If he stops short" : $"If he stops short: {behind}";
        return behind is null ? "In the open" : $"Behind {behind} by then";
    }

    private static string NameOf(Rules.Battles.ReactionOption o) => o.Action switch
    {
        ReactionAction.Knife => "The knife",
        ReactionAction.Fire => o.Shot is { } s ? s.Weapon.Silenced ? $"Pistol, {s.Mode.Name.ToLowerInvariant()}" : s.Mode.Rounds > 1 ? s.Mode.Name : $"{s.Mode.Name} shot" : "Fire",
        ReactionAction.Crouch => "Get down", ReactionAction.Call => "Call it in", _ => "Hold",
    };

    // ---- the ground ----

    private void Ground()
    {
        using var part = Stalls.Of("feed.ground");
        var me = _intent.Open ? _survey.Active : null;
        Grid(me);
        Lap?.Invoke("ground:grid");
        Range(me);
        Lap?.Invoke("ground:range");
        Fans(me);
        Lap?.Invoke("ground:fans");
        Contacts();
        Lap?.Invoke("ground:contacts");
        Beacons();
        Lap?.Invoke("ground:beacons");

        if (_intent.Offer is { } offer) Window(offer); else { _marks.HideSightLines(); _marks.HideGhost(); }
        if (me is not null && _intent.Mode == Mode.Grenade) Lob(me);
        else
        {
            _marks.HideThrow();
            _marks.HideSmoke("aim");
        }
    }

    // ---- how far he can shoot and see ----

    /// <summary>By itself when he is about to shoot or to wait for somebody, otherwise when it is asked for.</summary>
    private bool RangeWanted => _hud.Ranging || _intent.Mode is Mode.Overwatch or Mode.Ambush;

    private bool Waiting => _intent.Mode is Mode.Overwatch or Mode.Ambush;

    /// <summary>The shot the range is shown for: the one he aims, or the one he would lie in wait for.</summary>
    private FireMode RangeMode(Soldier me) => (_intent.Mode == Mode.Aim ? _intent.FireMode : Waiting ? _intent.Awaited(me) : null) ?? Intent.Usual(me);

    /// <summary>The end of the move being pointed at, which is what has to be decided, or where he is.</summary>
    private Hex RangeFrom(Soldier me) => _intent.Mode == Mode.Move && MovePlanned() is { Allowed: true } && _intent.HoverUnit is null ? _intent.Hover!.Value : me.Hex;

    private void Range(Soldier? me)
    {
        using var part = Stalls.Of("feed.range");
        if (me is null || !RangeWanted)
        {
            _marks.HideRange();
            return;
        }
        var waiting = Waiting;
        _marks.TurnRange(At(me), waiting ? (float)_intent.ArcBearing(me) : 0f, waiting ? (float)_intent.Arc : 360f);
        _survey.ShowRange(_marks, RangeFrom(me), me.Stance, RangeMode(me), waiting, _intent.WatchesWithPistol);
    }

    /// <summary>How near a man who suspects nothing has to come for one round of the pistol to be enough, if the shot he waits for is the one that does it.</summary>
    private double? Deadly(Soldier me) => Waiting && _intent.WatchesWithPistol && me.Sidearm is { Silenced: true } pistol && _intent.Awaited(me) == pistol.Modes[^1] ? _survey.Quiet.DeadlyMetres : null;

    private static (Color, string)[] RangeBands => new[]
    {
        (Marks.ShotGood, $"{Marks.GoodChance * 100:0}% and up"), (Marks.ShotPoor, $"{Marks.PoorChance * 100:0}% and up"), (Marks.ShotHardly, "Hardly any"), (Marks.InSight, "Only sees"),
    };

    private RangeView? RangeOf()
    {
        if (_survey.Active is not { } me || !RangeWanted) return null;
        var mode = RangeMode(me);
        var shot = _intent.WatchesWithPistol ? $"Pistol, {mode.Name.ToLowerInvariant()}," : mode.Rounds > 1 ? mode.Name : $"{mode.Name} shot";
        return new RangeView($"{shot} {(RangeFrom(me) == me.Hex ? "from here" : "from the end of the move")}{(Deadly(me) is { } metres ? $"; the inner arc, {metres:0} m: deadly" : "")}", RangeBands);
    }

    /// <summary>
    /// Draws everything an order needs once behind the briefing: the first time costs several frames, and the player's first turn is no
    /// place for them. Only while the referee is idle; <see cref="Rehearsed"/> puts it away.
    /// </summary>
    public void Rehearse(Soldier me, Reach reach)
    {
        // Letters are cut the first time they are drawn at a size, so the whole interface goes behind the briefing once.
        _hud.Rehearsing = true;
        var far = reach.All.OrderByDescending(r => r.Cost).First();
        var state = Build(HudPhase.Orders);
        _hud.Show(state with
        {
            Actions = Enum.GetValues<ActionKind>().Take(10).Select((k, i) => new ActionView { Id = $"{k}", Kind = k, Name = $"{k} shot", Cost = 8 + 7 * i, Badge = "x3", Detail = "The quick brown fox jumps over the lazy dog, 0123456789 %." }).ToList(),
            Selected = $"{ActionKind.Grenade}", Preview = new ApPreview(38, 41),
            Hover = new HexView { At = At(far.Hex), Cost = far.Cost, Strides = 12, Banked = 27, Risks = new Danger[] { "Too little left to react" } },
            Smoke = new SmokeView { Cost = 30, ThinsRound = 5, GoneRound = 6 },
        });
        Grid(me);
        var side = new CoverSide(On(far.Hex), 0, 4, true);
        _marks.ShowGrid(_view with
        {
            Pointer = new GridPointer(On(far.Hex)), Path = [new GridStep(On(me.Hex)), new GridStep(On(far.Hex), StepBy.Vault, 1f)], Cover = [side, side with { Side = 1, Quarters = 2 }],
            Zones = [new NoticedHex(On(far.Hex), Fx.NoticeLevel.Alerted)], Aim = new AimLine(Eye(me), At(far.Hex) + Vector3.Up, false, At(far.Hex)), Blast = new BlastArea(At(far.Hex), 2f, [On(far.Hex)]),
            Units = [new GridUnit(On(me.Hex), UnitKind.Chosen), new GridUnit(On(far.Hex), UnitKind.Theirs)],
        });
        _marks.ShowGhost(At(far.Hex), 0f, true);
        _marks.ShowSightLines(new[] { new SightLine(Eye(me), At(far.Hex) + Vector3.Up, SightKind.Clear) });
        // Among the arcs that are up, so the first look at the ground clears it away even if the battle begins before this is over.
        _marks.ShowOverwatch("rehearsed", At(me), _survey.Fan(At(me), 0f, 90f));
        _fans.Add("rehearsed");
        _marks.ShowThrow(Eye(me), At(far.Hex), 4f, true);
        _marks.ShowLandings(new[] { (At(far.Hex), 1f, false) });
        _marks.ShowSmoke("aim", At(far.Hex), 3f, (_, _) => true);
        _survey.WarmRange(_marks, me);
        foreach (var kind in Enum.GetValues<ContactMark>())
        {
            _marks.ShowContact($"rehearsed-{kind}", kind, At(far.Hex), 1f, 1f);
            _marked.Add($"rehearsed-{kind}");
        }
        _marks.Ripple(At(far.Hex), 4f, MarkSide.Theirs);
        _marks.ShowBeacon("rehearsed", BeaconKind.Exit, At(far.Hex), 1f);
    }

    public void Rehearsed()
    {
        _hud.Rehearsing = false;
        _marks.HideThrow();
        _marks.HideSmoke("aim");
        _marks.HideBeacon("rehearsed");
        foreach (var kind in Enum.GetValues<ContactMark>())
        {
            _marks.HideContact($"rehearsed-{kind}");
            _marked.Remove($"rehearsed-{kind}");
        }
        _marks.HideOverwatch("rehearsed");
        _fans.Remove("rehearsed");
        _shown = default;
        using (Stalls.Of("hud.show")) _hud.Show(State);
        _marks.HideRange();
        _marks.HideGhost();
        _marks.ShowGrid(_view = new GridView());
        _marks.HideSightLines();
    }

    /// <summary>From where it leaves his hand to where it comes down, or to what stops it.</summary>
    private void ArcOf(OrderPlan plan, Vector3 rules, Vector3 to, float blast, float peak)
        => _marks.ShowThrow(plan.Allowed && _survey.Active is { } me ? Playback.LetsGo(rules, to, me.Stance == Stance.Crouching) : rules, to, blast, plan.Allowed, peak, plan.Stopped?.At.ToVector(), true);

    private Vector3 Eye(Soldier me) => At(me) + Vector3.Up * (me.Stance == Stance.Crouching ? 1.1f : 1.65f);

    private void Lob(Soldier me)
    {
        using var part = Stalls.Of("feed.lob");
        if ((_intent.ThrowsIn?.Order is ThrowInOrder { At: var inside } ? At(inside) : _intent.Landing) is not { } at || Tossed() is not { } plan)
        {
            _marks.HideThrow();
            _marks.HideSmoke("aim");
            return;
        }
        var from = _intent.ThrowsFrom ?? me.Hex;
        // Refused, it is the usual throw from where he would stand that is drawn: the one the reason is about.
        var hand = plan.Throw?.From.ToVector() ?? At(from) + Vector3.Up * (float)Body.EyeHeight(Stance.Standing);
        var peak = (float)(plan.Throw?.Peak ?? plan.Stopped?.Peak ?? Fx.Lob.Usual);
        if (_intent.Selected == "gas")
        {
            // Its doors are drawn by the screen.
            if (plan is { Allowed: true, Gas: { } fills }) _marks.ShowGas("aim", fills.Cloud.Centre.ToVector(), (float)fills.Cloud.Radius, (x, z) => fills.Cloud.Over(new Rules.Sites.Point(x, z)), fills.Thin);
            else _marks.HideSmoke("aim");
            _marks.ShowLandings(plan is { Allowed: true, Gas.Landings: { } falls } ? falls.Select(l => (At(l.At), (float)l.Chance, l.FallsShort)).ToList() : null, harmless: true);
            ArcOf(plan, hand, plan.Gas is { } g ? g.Cloud.Centre.ToVector() : at, 0f, peak);
            return;
        }
        _marks.ShowLandings(plan is { Allowed: true, Blast.Landings: { } landings } ? landings.Select(l => (At(l.At), (float)l.Chance, l.FallsShort)).ToList() : null);
        if (_intent.Selected == "smoke")
        {
            if (plan is { Allowed: true, Smoke: { Cloud: { } cloud } smoke })
            {
                _marks.ShowLandings(smoke.Landings.Select(l => (At(l.At), (float)l.Chance, l.FallsShort)).ToList(), harmless: true);
                _marks.ShowSmoke("aim", cloud.Centre.ToVector(), (float)cloud.Radius, (x, z) => cloud.Over(new Rules.Sites.Point(x, z)));
            }
            else _marks.HideSmoke("aim");
            ArcOf(plan, hand, plan.Smoke is { } s ? s.Cloud.Centre.ToVector() : at, 0f, peak);
            return;
        }
        _marks.HideSmoke("aim");
        ArcOf(plan, hand, plan.Blast is { } b ? At(b.At) : at, 0f, peak);
    }

    private void Window(ReactionOffer offer)
    {
        var reactor = _cast.Of(offer.Reactor);
        var option = _intent.PointedReaction is { } id && int.TryParse(id, out var i) && i < offer.Options.Count ? offer.Options[i] : offer.Suggested;
        if (reactor is null) return;
        var to = option.Action == ReactionAction.Fire ? At(option.CatchesAt) + Vector3.Up * 1.2f : _cast.Of(offer.Subject)?.Chest ?? At(option.CatchesAt) + Vector3.Up;
        _marks.ShowSightLines(new[] { new SightLine(reactor.Chest + Vector3.Up * 0.35f, to, option.Shot is { Exposure: < 0.05 } ? SightKind.Blocked : SightKind.Clear) });
        if (option.Action == ReactionAction.Fire) _marks.ShowGhost(At(option.CatchesAt), _cast.Of(offer.Subject)?.Bearing ?? 0f);
        else _marks.HideGhost();
    }

    private void Fans(Soldier? me)
    {
        using var part = Stalls.Of("feed.fans");
        var wanted = new HashSet<string>();
        // Every arc at once hides the ground, so one is shown when he is pointed at or asked, and all while another is being chosen.
        var choosing = me is not null && _intent.Mode is Mode.Overwatch or Mode.Ambush;
        foreach (var own in _stage.Own.Where(o => o.InPlay && o.Held is not null && (choosing || _intent.HoverUnit == o.Id || _intent.Offer?.Reactor == o.Id)))
        {
            var id = $"held-{own.Id}";
            wanted.Add(id);
            if (_fans.Contains(id)) continue;
            _marks.ShowOverwatch(id, At(own), _survey.Fan(At(own), (float)own.Held!.Bearing, (float)own.Held.Degrees), weight: 0.35f);
        }
        if (me is not null && _intent.Mode is Mode.Overwatch or Mode.Ambush)
        {
            wanted.Add("planned");
            _marks.ShowOverwatch("planned", At(me!), _survey.Fan(At(me), (float)_intent.ArcBearing(me), (float)_intent.Arc));
            if (Deadly(me) is { } near)
            {
                wanted.Add("deadly");
                _marks.ShowOverwatch("deadly", At(me), _survey.Fan(At(me), (float)_intent.ArcBearing(me), (float)_intent.Arc, (float)near));
            }
        }
        foreach (var gone in _fans.Except(wanted).ToList()) _marks.HideOverwatch(gone);
        _fans.Clear();
        _fans.UnionWith(wanted);
    }

    private void Contacts()
    {
        using var part = Stalls.Of("feed.contacts");
        var wanted = new HashSet<string>();
        foreach (var marker in State.Markers)
        {
            var kind = marker.Kind switch
            {
                MarkerKind.LastSeen => ContactMark.LastSeen, MarkerKind.Movement => ContactMark.Movement, MarkerKind.Sound => ContactMark.Sound,
                MarkerKind.ThinksHere => ContactMark.Believed, _ => (ContactMark?)null,
            };
            if (kind is not { } k) continue;
            wanted.Add(marker.Id);
            _marks.ShowContact(marker.Id, k, marker.At, marker.Radius, marker.Freshness, crouched: marker.Crouched);
        }
        foreach (var gone in _marked.Except(wanted).ToList()) _marks.HideContact(gone);
        _marked.Clear();
        _marked.UnionWith(wanted);
    }

    private void Beacons()
    {
        if (_stage.Mission is not { } m) return;
        var wanted = new HashSet<string>();
        if (m.Core is CoreState.InPlace or CoreState.Dropped && m.CoreAt is { } core)
        {
            wanted.Add("core");
            _marks.ShowBeacon("core", BeaconKind.Objective, At(core), 1.2f);
        }
        foreach (var exit in m.Exits.Where(e => Shown(e, m)))
        {
            wanted.Add(exit.Id);
            WayOut(exit);
        }
        foreach (var gone in _beacons.Except(wanted).ToList()) { _marks.HideBeacon(gone); _marks.HideSmoke(gone); }
        _beacons.Clear();
        _beacons.UnionWith(wanted);
    }

    /// <summary>Each way out painted once beforehand, one at a time: some thirty milliseconds each, and all of them are wanted in the frame in which the core is taken.</summary>
    public IEnumerable<Action> WaysOut() => _stage.Mission is not { } m ? [] : m.Exits.Where(e => !_beacons.Contains(e.Id)).Select(e => (Action)(() => { WayOut(e); _marks.HideSmoke(e.Id); })).ToList();

    private void WayOut(Rules.Sites.Place exit)
    {
        var hexes = _survey.LeavesBy(exit);
        var heights = hexes.Select(h => At(h).Y).DefaultIfEmpty(0).ToList();
        _marks.ShowWayOut(exit.Id, At(exit.At.Hex()), hexes, _survey.Standable, heights.Min(), heights.Max());
    }
}
