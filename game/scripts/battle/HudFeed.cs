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
    private object? _reachShown;
    private IReadOnlyList<Barrier>? _barriers;
    private int _barriersOf = -1;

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

    /// <summary>Show how things stand, if anything has changed since last time.</summary>
    /// <summary>Told as each part of the work is done, to find what is slow.</summary>
    public Action<string>? Lap { get; set; }

    public void Refresh(HudPhase phase, bool force = false)
    {
        var now = (_stage.Version, _intent.Version, _intent.Open, phase, _hud.Ranging, _stage.Down.Count(Lies));
        if (now == _shown && !force) return;
        _shown = now;
        State = Build(phase);
        State = State with { Step = StepOf(State.Hover) };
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
        var own = _stage.OwnOf(_stage.Active ?? _stage.Viewer);
        var move = open && _intent.Mode == Mode.Move && MovePlanned() is { } planned ? planned : null;
        var plan = open ? Pointed() : null;
        var sights = Sights();

        return new HudState
        {
            Phase = phase,
            Round = _stage.Round,
            Soldier = own is null ? null : SoldierOf(own, sights),
            Preview = plan is { Allowed: true, Cost: > 0, Order: not StrideOrder } ? new ApPreview(plan.Cost + (Walk() is { Allowed: true } walk ? walk.Cost : 0), plan.BankAfter) : null,
            Order = Slots(), UnknownsMayAct = !_survey.StripComplete,
            // In at a door it costs more than thrown, and one price is to stand everywhere.
            Actions = open ? _intent.Actions.Select(a => _intent.ThrowsIn is { } inside && a.Id == _intent.Selected ? a with { Cost = inside.Cost } : a).Select(Warned).ToList() : Array.Empty<ActionView>(),
            Selected = _intent.Selected,
            EndTurnBanks = me is null ? null : _survey.Plan(new EndTurnOrder()).BankAfter, EndTurnKeeps = me is not null && _survey.Plan(new EndTurnOrder()).Keeps is not null,
            EndTurnKeepsWhat = me is null ? null : _survey.Plan(new EndTurnOrder()).Keeps is { } kept ? (kept.Ambush ? "ambush" : "overwatch") + (ReferenceEquals(me.Weapon, me.Sidearm) ? ", pistol," : "") : null,
            EndTurnDanger = open ? TooLate() : null,
            Blast = open && _intent is { Mode: Mode.Grenade, Selected: not ("smoke" or "gas") } ? Throwing() : null,
            Lands = open ? Lands() : null,
            Smoke = open && _intent is { Mode: Mode.Grenade, Selected: "smoke" } ? Smoking() : null,
            Gas = open && _intent is { Mode: Mode.Grenade, Selected: "gas" } ? Gassing() : null,
            Knife = open ? Knifing() : null,
            Moments = open ? Moments() : Array.Empty<MomentView>(),
            Target = open ? Aiming() : null,
            Hover = !open ? null : _intent.Mode == Mode.Move ? HoverOf(move) : _intent.ThrowsFrom is null ? null : HoverOf(MovePlanned()) is { } there ? there with { Throw = ThrownFrom(), Shot = null } : null,
            // Whom only a mate sees, while one sees with somebody else: his mark, by radio, and no body.
            Enemies = _stage.Contacts.Where(c => _cast.Of(c.Subject) is { } a && (a.Showing != Showing.Hidden || _cast.Eyes is not null && c.InView)).Select(TagOf).ToList(),
            Squad = _stage.Own.Where(o => !o.Left && o.Id != _cast.Eyes).Select(o => TagOf(o, sights)).ToList(),
            Markers = Markers(),
            Quarters = Quarters(),
            Reaction = _intent.Offer is { } offer ? Asking(offer) : null,
            Mission = Mission(),
            Range = open ? RangeOf() : null,
        };
    }

    private OrderPlan? MovePlanned()
        => _intent.Next is { } step ? _intent.Direct is null && _intent.HoverUnit is null ? step.Plan : null
            : _intent.Direct is null && _intent.Hover is { } hex && _survey.Active is { } me && hex != me.Hex && _survey.Reach is { } reach && reach.Contains(hex)
            ? _survey.Plan(new MoveOrder(hex, _survey.Gait))
            : null;

    /// <summary>The way to a place he cannot get to this turn, or why there is none. Null where nobody can stand.</summary>
    private OrderPlan? FarPlanned()
        => _intent.Next is null && _intent.Direct is null && _intent.Hover is { } hex && _survey.Active is { } me && hex != me.Hex && _survey.Reach is { } reach && !reach.Contains(hex) && _survey.Report(hex, me.Stance).Standable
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

    /// <summary>What a stride costs each of ours on his feet and creeping, kept because the rules may only be asked while they are idle.</summary>
    private readonly Dictionary<int, (double Walking, double Creeping)> _strides = new();

    private double StrideOf(OwnState o)
    {
        if (_intent.Open && _survey.Active is { } me) _strides[me.Id] = (_survey.StrideOf(me, _survey.Gait == Gait.Run ? Gait.Run : Gait.Walk), _survey.StrideOf(me, Gait.Crouched));
        var (walking, creeping) = _strides.TryGetValue(o.Id, out var known) ? known : (6.5, 9.0);
        return o.Stance == Stance.Crouching ? creeping : walking;
    }

    private SoldierView SoldierOf(OwnState o, Dictionary<int, (Notice Notice, List<string> By, string? Words)> sights)
    {
        var w = o.Main;
        return new SoldierView
        {
            Id = Id(o.Id), Name = o.Name, Role = Words.Of(o.Role, o.Title), Portrait = Portrait(o.Id, Side.Player, o.Role),
            // While orders open during a walk the picture is behind the battle: what he has to spend is what the battle says.
            Ap = _intent.Open && _survey.Active is { } me && me.Id == o.Id ? me.Ap : o.Ap, ApMax = Soldier.FullTurn, Hp = o.Hp, HpMax = o.HpMax,
            Stance = o.Stance == Stance.Crouching ? HudStance.Crouching : HudStance.Standing, StrideCost = StrideOf(o), TiredBy = _intent.Open && _survey.Active is { } he && he.Id == o.Id ? he.TiredBy : 0, TiresBy = _intent.Open && _survey.Active is { } him && him.Id == o.Id ? _survey.TiresBy(him) : 0,
            Weapon = new WeaponView
            {
                Name = w.Name, Family = w.Family == Rules.Battles.WeaponFamily.Energy ? Ui.WeaponFamily.Energy : Ui.WeaponFamily.Kinetic,
                Rounds = o.MainLoaded, Magazine = w.Magazine, Heat = w.HeatLimit > 0 ? (float)o.Heat / w.HeatLimit : 0f,
                ShotsUntilHot = w.HeatPerRound > 0 ? Math.Max(0, (w.HeatLimit - o.Heat) / w.HeatPerRound) : null,
            },
            Grenades = o.Grenades > 0 ? o.Grenades : null, Smokes = o.Smokes > 0 ? o.Smokes : null, Gases = o.Gases > 0 ? o.Gases : null,
            Pistol = o.Sidearm is { } second ? new WeaponView { Name = second.Name, Rounds = o.SidearmLoaded, Magazine = second.Magazine, Spare = o.SidearmMagazines } : null,
            Overwatch = o.Held is { Ambush: false }, OverwatchArc = o.Held is { Ambush: false } arc ? (int)arc.Degrees : null, AmbushSet = o.Held is { Ambush: true }, WithPistol = WithPistol(o),
            CarryingCore = o.CarriesCore, Notice = sights.TryGetValue(o.Id, out var s) ? s.Notice : Notice.Hidden, NoticeWords = s.Words,
        };
    }

    private IReadOnlyList<TurnSlot> Slots()
    {
        var strip = _stage.Strip;
        var ahead = strip.Where(s => s.Active || !s.Acted).ToList();
        var next = strip.Where(s => s.Acted && !s.Active).ToList();
        var slots = new List<TurnSlot>();
        foreach (var (entry, starts) in ahead.Select(s => (s, false)).Concat(next.Select((s, i) => (s, i == 0))))
        {
            // Once he is dead nothing is held of him, and he would stand there as somebody never found.
            var gone = _stage.Down.Contains(entry.Soldier) || _stage.LeftOrder.Contains(entry.Key);
            if (gone && _slotted.FirstOrDefault(s => s.Key == Id(entry.Key)) is { } fallen)
            {
                slots.Add(fallen with { StartsRound = starts, Acting = false, Down = Lies(entry.Soldier) });
                continue;
            }
            var own = _stage.OwnOf(entry.Soldier);
            var mind = own is null ? MindOf(_stage.Best(entry.Soldier)) : null;
            slots.Add(new TurnSlot
            {
                Unfound = entry.Unfound, Down = gone && Lies(entry.Soldier), Key = Id(entry.Key), Id = Id(entry.Soldier), Name = own?.Name ?? (entry.Role is null ? "Unknown" : _stage.NameOf(entry.Soldier)), Role = entry.Role is { } role ? Words.Of(role, own?.Title) : "",
                Side = entry.Side == Side.Player ? HudSide.Ours : HudSide.Theirs, Portrait = entry.Unfound ? null : Portrait(entry.Soldier, entry.Side, entry.Role),
                ShapeOnly = entry.Side == Side.Hostile && entry.Role is null && !entry.Unfound, Mark = own is null && entry.Role is not null ? _stage.MarkOf(entry.Soldier) : null, Mind = mind, StartsRound = starts, Acting = entry.Active, Holding = own?.Held is not null,
            });
        }
        return Mourned(slots);
    }

    private static Mind? MindOf(Contact? contact) => contact?.Mind.Noticed switch
    {
        null => null, Rung.Unaware => Mind.Unaware, Rung.Suspicious => Mind.Suspicious, Rung.Searching => Mind.Searching, Rung.Alerted => Mind.Alerted, _ => Mind.KnowsWhere,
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
            Health = Share(c.Subject),
            Noticed = c.Mind.ThinksOf is { } who ? Id(who) : null,
            SeenByActive = _cast.Of(c.Subject)?.Showing is not (Showing.Outline or Showing.Hidden),
        };
    }

    /// <summary>How much of him was left when he was last in view.</summary>
    private float? Share(int subject) => _stage.HealthOf(subject) is { } seen ? Mathf.Clamp((float)seen.Left / seen.Most, 0.05f, 1f) : null;

    /// <summary>He lies in wait with the pistol. What he will shoot with out of turn is what he has in his hands.</summary>
    private static bool WithPistol(OwnState o) => o.Held is not null && o.Sidearm is { } second && ReferenceEquals(o.Weapon, second);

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
                    notice = c.Mind.Noticed is Rung.Alerted or Rung.Engaged ? Notice.Noticed : c.Mind.Noticed is Rung.Suspicious or Rung.Searching ? Notice.Suspected : notice;
                else if (_stage.ContactOf(own.Id, c.Subject) is { InView: true } && c.Heading is { } heading
                    && Bearing.Apart(heading, Bearings.From(At(c.Place), At(own))) <= 60)
                    // Only the one he is surest of can be read in him. A man on his guard may well have seen this one too.
                    notice = c.Mind.Noticed >= Rung.Searching || c.Mind.Alertness == Alertness.Combat ? Notice.Suspected : Notice.Exposed;
                if (notice == Notice.Hidden) continue;
                by.Add(Id(c.Subject));

                // Said plainly only of what can be read in him; otherwise it is a question.
                var sure = c.Mind.ThinksOf == own.Id || notice == Notice.Exposed && c.Mind.Noticed == Rung.Unaware;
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
            if (shot.Range <= _survey.Adjacent) reasons.Add(new ChanceReason("Close enough to touch"));
            else reasons.Add(new ChanceReason($"Range {shot.Range:0} m{(shot.Range > w.Optimal ? ", far for this weapon" : "")}"));
            reasons.Add(new ChanceReason(shot.AtLeaning ? "Only his head and shoulder show" : shot.Exposure >= 0.95 ? "In the open" : $"{shot.Exposure * 100:0}% of him exposed"));
            if (shot.Covered >= 0.05) reasons.Add(new ChanceReason($"{shot.Covered * 100:0}% of that is behind somebody"));
            if (shot.LeansTo is not null) reasons.Add(new ChanceReason("Leaning out"));
            if (contact.Stance == Stance.Crouching) reasons.Add(new ChanceReason("Crouching"));
            if (mode.Rounds == 1) reasons.Add(new ChanceReason(mode.Aim > 1.1 ? "Aimed, steadier" : mode.Aim < 0.9 ? "Snap, wilder" : "Unhurried"));
            if (shot.Worse is { } worse) reasons.Add(new ChanceReason(worse));
            if (shot.BreaksGlass) reasons.Add(new ChanceReason("Through glass"));
            if (!ReferenceEquals(me.Weapon, w)) reasons.Add(new ChanceReason(_intent.Pistol ? "Drawing it is in the price" : "Taking the rifle back is in the price"));
        }
        // Whom of ours it may hit has a line of its own.
        if (plan.Warning is { } warning && !(MatesOf(shot) is not null && warning.StartsWith("May hit "))) reasons.Add(new ChanceReason(char.ToUpperInvariant(warning[0]) + warning[1..]));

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
            Id = Id(id), Name = _stage.NameOf(id), Mode = _intent.Pistol ? $"{w.Name}, {mode.Name.ToLowerInvariant()}" : mode.Rounds > 1 ? "Burst" : $"{mode.Name} shot",
            Mates = MatesOf(shot), MatesGrave = shot?.Risk > 0.1, InTime = plan.InTime, Drops = shot is { Unsuspecting: true } ? "One hit is enough: he is off his guard" : null,
            Heard = w.Silenced ? (float)w.Loudness : null, Stir = w.Silenced ? StirOf(plan, id, $"heard {w.Loudness:0} m, no flash") : null,
            Cost = plan.Cost, Chance = (float)(shot?.Chance ?? 0), Rounds = mode.Rounds > 1 && shot is not null ? shot.Rounds.Select(r => (float)r).ToList() : Array.Empty<float>(), Reasons = reasons.Take(6).ToList(),
            DamageMin = (int)Math.Round(w.Damage * (1 - w.Spread)), DamageMax = (int)Math.Round(w.Damage * (1 + w.Spread)),
            HitsToDrop = Hits(w.Damage * (1 + w.Spread), id), HitsToDropAtWorst = Hits(w.Damage * (1 - w.Spread), id),
            Hp = _stage.HealthOf(id)?.Left, HpMax = _stage.HealthOf(id)?.Most,
            WhyNot = shot is { StoppedBy: Stopper.EnergyFence } ? "The energy fence stops it" : null,
            GivesAway = gives, Refusal = plan.Refusal, Index = targets.ToList().IndexOf(id) + 1, Count = targets.Count,
        };
    }

    /// <summary>The hit points of an ordinary man, which is what a stranger is taken for.</summary>
    private int Ordinary => _stage.Own.Any(o => o.Title is not null) ? OutpostRoster.Trainee.HitPoints : OutpostRoster.Guard.HitPoints;

    private int Hits(double damage, int id) => Math.Max(1, (int)Math.Ceiling((_stage.HealthOf(id)?.Left ?? Ordinary) / damage));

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
            GivesAway = Warned(plan) is { } warned ? new[] { warned } : Array.Empty<GivesAway>(), In = AtDoor(plan),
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
            GivesAway = Warned(plan) is { } warned ? new[] { warned } : Array.Empty<GivesAway>(), In = AtDoor(plan),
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
        if (_intent.Direct is { } direct)
        {
            var does = _survey.Plan(direct.Order);
            return new HexView { At = At(hex), Cost = does.Cost, Does = direct.Name, Thing = CornersOf(direct.Order),
                Gain = direct.Order is UseOrder { PlaceId: { } spot } && _field.Site.Places.Any(p => p.Id == spot && p.Kind == Rules.Sites.PlaceKind.Power) ? Intent.Dark : null,
                Note = does.Warning is not null && direct.Order is UseOrder { PlaceId: { } used } && _field.Site.Places.Any(p => p.Id == used && p.Kind == Rules.Sites.PlaceKind.Power) ? Intent.ComeToLook(_survey.ReliefAfterPower) : does.Warning, Risks = (InSights(does) is { } danger ? new[] { danger } : Array.Empty<string>()).Concat(AtTheDoor(does)).ToList() };
        }
        var report = _survey.Report(hex, me.Stance);
        var lines = report.Lines.Where(l => How(l.Enemy) != Known.Stranger).ToList();
        var somebody = report.Lines.Any(l => l.OfMe > 0.02 && (l.MayWatch || l.Watching) && How(l.Enemy) == Known.Stranger) ? new[] { new PerhapsSeen(Somebody) } : Array.Empty<PerhapsSeen>();
        var far = FarPlanned();
        // Where he stands already, a card is worth its room only if there is somebody to have cover from.
        if (move is null && far is null && (!report.Standable || lines.Count + somebody.Length == 0 && _survey.WayOut(hex) is null)) return null;

        var covered = lines.Count(l => l.OfMe < 0.6);
        var worst = lines.Count == 0 ? 0 : lines.Max(l => l.OfMe);
        // Whoever is the most dangerous decides the word: no card may call it full cover where somebody can hit him.
        var hit = move?.Threats.Where(t => How(t.Enemy) != Known.Stranger).Select(t => t.Chance).DefaultIfEmpty(0).Max() ?? 0;
        var here = hex == me.Hex;
        var looking = lines.Where(l => l.OfMe > 0.02 && (l.Watching || l.MayWatch)).ToList();
        var watchers = looking.Where(l => l.Watching && How(l.Enemy) == Known.Firm).Select(l => l.Enemy.Subject).ToList();
        var once = looking.Where(l => !watchers.Contains(l.Enemy.Subject)).ToList();
        // He looked this way when last seen, or another and may have turned since.
        var perhaps = once.Select(l => new PerhapsSeen(_stage.NameOf(l.Enemy.Subject) + (Faced(l.Enemy, hex) ? StillLooks : " sees him if he looks this way"), Id(l.Enemy.Subject))).ToList();
        if (!here && move is { Allowed: true }) perhaps.AddRange(Perhaps(move, watchers.Concat(once.Select(l => l.Enemy.Subject)).ToList()));
        perhaps.AddRange(somebody);
        return new HexView
        {
            At = report.Spot.ToVector(), Cost = here ? null : move?.Cost, Strides = move?.Move is { } way ? Metres(way) : 0, Banked = here ? null : move?.BankAfter,
            KnownEnemies = lines.Count, CoveredFrom = covered,
            Cover = lines.Count == 0 || worst >= 0.85 ? CoverGrade.None : worst >= 0.15 || hit >= 0.05 ? CoverGrade.Low : CoverGrade.High,
            SeenBy = watchers.Count, Watchers = watchers.Select(Id).ToList(), Risks = here || move is not { Allowed: true } ? Array.Empty<string>() : Risks(me, move, watchers), Perhaps = perhaps,
            Thing = here || move is not { Allowed: true, Door: { } through } ? Array.Empty<Vector3>() : CornersOf(new DoorOrder(through.DoorId)),
            Leans = here || move is { Allowed: true, Move: { } } ? Leans(hex, me.Stance) : null,
            Shot = here || move is not { Allowed: true, Move: { } } ? null : From(move.Move.Shots.Where(s => How(s.Enemy) != Known.Stranger).ToList()),
            WhyNot = _intent.Next?.Plan is { Far.Short: var few } ? Survey.Short(few) : far is null ? null : far.Far is { } way2 ? $"Too far by {(way2.Short == 1 ? "1 point" : $"{way2.Short} points")}" : far.Refusal,
            Way = far?.Far?.By is { } by ? $"The way goes {by}" : null,
            Note = here ? null : _intent.Next?.Asks ?? (_intent.Next?.Plan.Far is null ? move?.Refusal : null) ?? move?.Warning,
            Tires = here || move is not { Allowed: true, TiresBy: > 0 and var less } || _intent.Next is not null ? null : $"Long run: {less} AP fewer next turn",
            Gain = (here || move is { Allowed: true }) && _survey.WayOut(hex) is not null ? "Can leave from here" : null,
        };
    }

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
    private string? InSights(OrderPlan plan, bool move = false)
    {
        var those = plan.Threats.Where(t => How(t.Enemy) != Known.Stranger && Math.Max(t.Chance, t.OnTheWay) >= 0.05).ToList();
        if (those.Count == 0) return null;
        var first = those[0];
        var odds = $"{those.Max(t => Math.Max(t.Chance, t.OnTheWay)) * 100:0}%";
        var who = Playback.Capital(_stage.Called(first.Enemy)) + (those.Count > 1 ? $" and {those.Count - 1} more" : "");
        var seen = those.Any(t => t.InView);
        // On a move this stands beside "in sight of": that is who looks that way, this is who knows of him already and could hit him.
        if (move) return $"{who} {(seen ? "can" : "might")} hit him {(first.Chance >= 0.05 && first.Chance >= first.OnTheWay - 0.02 ? "there" : "on the way")}, {odds}";
        return $"{who} {(those.Count > 1 ? seen ? "have" : "may have" : seen ? "has" : "may have")} him in {(those.Count > 1 ? "their" : "his")} sights, {odds}";
    }

    /// <summary>The corners round the thing an order is about, for its outline.</summary>
    private Vector3[] CornersOf(Order order)
        => (order switch
        {
            DoorOrder { DoorId: var id } => Crate.OfDoor(_field.Site, id, At),
            UseOrder { PlaceId: { } id } => Crate.OfPlace(_field.Site, id, At),
            _ => null,
        })?.Corners ?? Array.Empty<Vector3>();

    /// <summary>Who does not know of him yet, but would notice him on the way and is awake enough to fire. Never that he is on overwatch: nobody can know that.</summary>
    private string? CouldFire(OrderPlan move)
    {
        var those = move.CouldFire.Where(t => How(t.Enemy) != Known.Stranger && Math.Max(t.Chance, t.OnTheWay) >= 0.05).ToList();
        if (those.Count == 0) return null;
        var first = those[0];
        var who = Playback.Capital(_stage.Called(first.Enemy)) + (those.Count > 1 ? $" and {those.Count - 1} more" : "");
        var only = !those.All(t => t.IfLooking) ? "" : those.Count > 1 ? " if they look" : " if he looks";
        return $"{who} {(those.Any(t => t.InView) ? "could" : "might")} fire on the way{only}, {those.Max(t => Math.Max(t.Chance, t.OnTheWay)) * 100:0}%";
    }

    /// <summary>What opening a door lets in: a line for somebody known, or a room nobody has looked into.</summary>
    private List<string> AtTheDoor(OrderPlan plan)
    {
        var words = new List<string>();
        if (plan.Door is not { } door) return words;
        var those = door.Lines.Where(t => t.Chance >= 0.05 && How(t.Enemy) != Known.Stranger).ToList();
        if (those.Count > 0)
            words.Add($"An open door {(those.Any(t => t.InView) ? "gives" : "may give")} {_stage.Called(those[0].Enemy)}{(those.Count > 1 ? $" and {those.Count - 1} more" : "")} a shot at him, {those.Max(t => t.Chance) * 100:0}%");
        if (door.Unseen) words.Add(plan.Move is null ? "Nobody has looked in there" : "Nobody has looked behind the door");
        return words;
    }

    private ActionView Warned(ActionView action)
        => action.Refusal is null && _intent.OrderOf(action.Id) is { } order && _survey.Plan(order) is { Allowed: true } plan && (InSights(plan) ?? AtTheDoor(plan).FirstOrDefault()) is { } danger ? action with { Danger = danger } : action;

    private const string StillLooks = " sees him if he still looks this way", Somebody = "Somebody there might see you";

    private bool Certain(Witness w) => !w.IfLooking && !w.FromMemory && How(w.Enemy) == Known.Firm;

    /// <summary>Who might notice, if he is where he was or has turned round since.</summary>
    private List<PerhapsSeen> Perhaps(OrderPlan move, List<int> atTheEnd)
        => move.Witnesses.Where(w => w.Sees && !Certain(w) && How(w.Enemy) != Known.Stranger && !atTheEnd.Contains(w.Enemy)).OrderBy(w => w.FromMemory).ThenByDescending(w => w.After)
            .Select(w => new PerhapsSeen(_stage.NameOf(w.Enemy)
                + (w.IfLooking && w.FromMemory ? " sees him if still there and looking" : w.IfLooking ? " sees him if he looks this way" : StillLooks), Id(w.Enemy))).ToList();

    /// <summary>An order runs to its end, so what it may run into is said beforehand: who would notice him on the way, and whether he could still answer.</summary>
    private List<string> Risks(Soldier me, OrderPlan move, List<int> atTheEnd)
    {
        var risks = new List<string>();
        var all = move.Witnesses.Where(w => w.Sees && Certain(w) && !atTheEnd.Contains(w.Enemy)).Select(w => w.Enemy).ToList();
        if (InSights(move, true) is { } danger) risks.Add(danger);
        if (CouldFire(move) is { } fire) risks.Add(fire);
        risks.AddRange(AtTheDoor(move));
        all.RemoveAll(id => move.CouldFire.Any(t => t.Enemy == id));
        if (all.Count > 0 && risks.Count < 3) risks.Add(all.Count == 1 ? $"{Playback.Capital(_stage.Called(all[0]))} would notice on the way" : $"{all.Count} would notice on the way");
        if (Survey.Band(me, move.BankAfter) == ReachBand.Spent && risks.Count < 2) risks.Add(Little);
        return risks;
    }

    private const string Little = "Too little left to react";

    private static int Metres(MovePlan way)
    {
        var metres = 0.0;
        for (var i = 1; i < way.Steps.Count; i++) metres += way.Steps[i].Spot.DistanceTo(way.Steps[i - 1].Spot);
        return Math.Max(1, (int)Math.Round(metres));
    }

    // ---- markers ----

    private IReadOnlyList<MarkerView> Markers()
    {
        var list = new List<MarkerView>();
        foreach (var c in _stage.Contacts)
        {
            // Where he is right about it his own tag says so; it is where he is wrong that is worth a mark.
            if (c.Mind.ThinksAt is { } thinks && Cast.Drawn(c) && !_stage.Own.Any(o => o.InPlay && o.Hex.DistanceTo(thinks) <= 1))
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

        // Nobody has him in mind any more, but he kept a post there and nobody has seen it empty.
        list.AddRange(_stage.Faded.Where(c => _cast.Of(c.Subject) is not { Showing: not Showing.Hidden }).Select(Absent));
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
            foreach (var exit in m.Exits.Where(e => Shown(e, m)))
                list.Add(new MarkerView { Id = exit.Id, Kind = MarkerKind.Exit, At = At(exit.At.Hex()), OnGround = Near(exit), Label = exit.Name ?? "Way out" });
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
        var who = (m.Core == CoreState.Carried ? _stage.OwnOf(m.Carrier) : null) ?? _stage.OwnOf(_stage.Active ?? _stage.Viewer);
        if (who is not { InPlay: true }) who = _stage.Own.FirstOrDefault(o => o.InPlay);
        if (who is null || m.Exits.Count == 0) return null;
        var from = At(who);
        Vector3 Of(Rules.Sites.Place x) => new((float)x.At.X, from.Y, (float)x.At.Z);
        var exit = m.Exits.MinBy(x => from.DistanceTo(Of(x)))!;
        return m.Core is CoreState.Carried or CoreState.Out
            ? _survey.WayOut(who.Hex) is not null ? $"{who.Name} is at the way out: he can leave" : $"Nearest way out: {Bearings.Words(Bearings.From(from, Of(exit)))}, {from.DistanceTo(Of(exit)):0} m"
            : $"Then out by any of the {(m.Exits.Count == 3 ? "three" : m.Exits.Count)} exits";
    }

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
            Next = Exit(m),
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
                    ReactionAction.Turn => ActionKind.Turn, ReactionAction.Crouch => ActionKind.Crouch, ReactionAction.Call => ActionKind.CallIn,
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
        ReactionAction.Fire => o.Shot is not { } s ? "" : s.Unsuspecting && s.DownChance > 0.95 * s.Chance ? "Off his guard: a hit puts him down" : s.Exposure > 0.75 ? "Catches him in the open" : s.Exposure > 0.35 ? "He is partly covered by then"
            : s.Exposure > 0.02 ? "Little of him shows by then" : "He is out of sight by then",
        ReactionAction.Turn => "Faces him, ready for his next move", ReactionAction.Crouch => "Harder to hit",
        ReactionAction.Call => "The others learn where he is", ReactionAction.Knife => o.Knife is { Sure: true } ? "He has no idea" : "If it fails he cries out", _ => "",
    };

    private static string NameOf(Rules.Battles.ReactionOption o) => o.Action switch
    {
        ReactionAction.Knife => "The knife",
        ReactionAction.Fire => o.Shot is { } s ? s.Weapon.Silenced ? $"Pistol, {s.Mode.Name.ToLowerInvariant()}" : s.Mode.Rounds > 1 ? s.Mode.Name : $"{s.Mode.Name} shot" : "Fire",
        ReactionAction.Turn => "Turn to face", ReactionAction.Crouch => "Get down", ReactionAction.Call => "Call it in", _ => "Hold",
    };

    // ---- the ground ----

    private void Ground()
    {
        using var part = Stalls.Of("feed.ground");
        var me = _intent.Open ? _survey.Active : null;
        // Both at once would be read as one: while the range is up the way to go is left to the path and the figure at its end.
        var going = _intent.Mode == Mode.Move || _intent.Pinned is not null;
        if (me is null || !going || _hud.Ranging)
        {
            if (_reachShown is not null) _marks.HideReach();
            _reachShown = null;
        }
        if (me is null || !going)
        {
            _marks.HidePath();
            _marks.HideGhost();
        }
        if (me is null || _intent.Mode != Mode.Move) _marks.HideFar();

        if (_stage.OwnOf(_stage.Active) is { InPlay: true } active && _cast.Of(active.Id) is { } actor) _marks.ShowActive(actor.Feet);
        else _marks.HideActive();

        Lap?.Invoke("ground:man");
        Range(me);
        Lap?.Invoke("ground:range");
        Fans(me);
        Lap?.Invoke("ground:fans");
        Contacts();
        Lap?.Invoke("ground:contacts");
        Beacons();
        Lap?.Invoke("ground:beacons");

        if (me is null)
        {
            _marks.HideCursor();
            PutAway();
            _marks.HideNoise();
            if (_intent.Offer is { } offer) Window(offer);
            else _marks.HideSightLines();
            return;
        }

        switch (_intent.Mode)
        {
            case Mode.Move:
                PutAway();
                Moving(me);
                break;
            case Mode.Aim:
                PutAway();
                AimLine(me);
                break;
            case Mode.Knife:
                PutAway();
                WayTo(me, _survey.Plan(new KnifeOrder(_intent.Target ?? -1)) is { Allowed: false } && _stage.Best(_intent.Target ?? -1) is { } prey && _survey.Beside(prey.Subject, prey.Place) is { Count: > 0 } near ? near[0].Walk : null);
                _marks.HideCursor();
                _marks.HideSightLines();
                break;
            case Mode.Grenade:
                Lob(me);
                break;
            default:
                _marks.HideCursor();
                _marks.HideSightLines();
                break;
        }
    }

    // ---- how far he can shoot and see ----

    /// <summary>By itself when he is about to shoot or to wait for somebody, otherwise when it is asked for.</summary>
    private bool RangeWanted => _hud.Ranging || _intent.Mode is Mode.Overwatch or Mode.Ambush or Mode.Aim;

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

    private void PutAway()
    {
        _marks.HideThrow();
        _marks.HideSmoke("aim");
    }

    private List<ReachCell> Cells(Soldier me, Reach reach) => reach.All.Select(r => new ReachCell(At(r.Hex), r.Cost, Survey.Band(me, r.BankAfter))).ToList();

    /// <summary>
    /// Draws everything an order needs once behind the briefing: the first time costs several frames, and the player's first turn is no
    /// place for them. Only while the referee is idle; <see cref="Rehearsed"/> puts it away.
    /// </summary>
    public void Rehearse(Soldier me, Reach reach)
    {
        // Letters are cut the first time they are drawn at a size, so the whole interface goes behind the briefing once.
        var far = reach.All.OrderByDescending(r => r.Cost).First();
        var state = Build(HudPhase.Orders);
        _hud.Show(state with
        {
            Actions = Enum.GetValues<ActionKind>().Take(10).Select((k, i) => new ActionView { Id = $"{k}", Kind = k, Name = $"{k} shot", Cost = 8 + 7 * i, Badge = "x3", Detail = "The quick brown fox jumps over the lazy dog, 0123456789 %." }).ToList(),
            Selected = $"{ActionKind.Grenade}", Preview = new ApPreview(38, 41), EndTurnBanks = 70,
            Hover = new HexView { At = At(far.Hex), Cost = far.Cost, Strides = 12, Banked = 27, KnownEnemies = 2, CoveredFrom = 1, Cover = CoverGrade.Low, SeenBy = 1, Risks = new[] { "Too little left to react" } },
            Smoke = new SmokeView { Cost = 30, ThinsRound = 5, GoneRound = 6 },
        });
        _barriers = _survey.Barriers();
        _barriersOf = _field.Version;
        _marks.ShowReach(Cells(me, reach), _barriers, At(me));
        _marks.ShowPath(new List<PathStop> { new(At(me), ReachBand.Aimed), new(At(far.Hex), ReachBand.Snap) });
        _marks.ShowGhost(At(far.Hex), 0f, true);
        _marks.ShowCursor(At(far.Hex), CursorKind.Move);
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
        _marks.ShowNoise(At(far.Hex), 6f);
        _marks.Ripple(At(far.Hex), 4f, MarkSide.Theirs);
        _marks.ShowBeacon("rehearsed", BeaconKind.Exit, At(far.Hex), 1f);
    }

    public void Rehearsed()
    {
        PutAway();
        _marks.HideNoise();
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
        _marks.HideReach();
        _marks.HidePath();
        _marks.HideGhost();
        _marks.HideCursor();
        _marks.HideSightLines();
    }

    private void Reachable(Soldier me)
    {
        if (!_hud.Ranging && _survey.Reach is { } reach && !ReferenceEquals(reach, _reachShown))
        {
            _reachShown = reach;
            if (_barriersOf != _field.Version) (_barriers, _barriersOf) = (_survey.Barriers(), _field.Version);
            var cells = Cells(me, reach);

            // Where a friend stands cannot be walked to, and a hole in the light round his boots says nothing worth knowing.
            foreach (var friend in _stage.Own.Where(o => o.InPlay && o.Id != me.Id && !reach.Contains(o.Hex)))
            {
                Reached? near = null;
                for (var d = 0; d < 6; d++)
                    if (reach.At(friend.Hex.Neighbour(d)) is { } r && (near is null || r.Cost < near.Value.Cost)) near = r;
                if (near is { } n) cells.Add(new ReachCell(At(friend), n.Cost, Survey.Band(me, n.BankAfter)));
            }
            _marks.ShowReach(cells, _barriers!, At(me));
        }
    }

    /// <summary>The way to go and how he would stand at its end.</summary>
    private void WayTo(Soldier me, OrderPlan? plan)
    {
        if (plan is { Allowed: true, Move: { } way } && _survey.Reach is { } reach)
        {
            _marks.ShowPath(way.Steps.Select(s => new PathStop(s.Spot.ToVector(), Survey.Band(me, reach.At(s.Hex)?.BankAfter ?? 0))).ToList());
            _marks.ShowGhost(way.Steps[^1].Spot.ToVector(), (float)way.EndFacing, me.Stance == Stance.Crouching);
        }
        else
        {
            _marks.HidePath();
            _marks.HideGhost();
        }
    }

    private void Moving(Soldier me)
    {
        using var part = Stalls.Of("feed.moving");
        if (!_intent.Keyed) Reachable(me);
        else if (_reachShown is not null) { _marks.HideReach(); _reachShown = null; }
        if (_intent.HoverUnit is null && FarPlanned() is { Far: { } far }) _marks.ShowFar(far.Steps.Select(s => s.Spot.ToVector()).ToList(), far.Turning is { } turn ? At(turn) : null);
        else _marks.HideFar();

        if (_intent.HoverUnit is { } unit && _cast.Of(unit) is { } pointed)
        {
            _marks.HidePath();
            _marks.HideGhost();
            _marks.HideNoise();
            _marks.ShowCursor(pointed.Feet, _stage.IsOurs(unit) ? CursorKind.Neutral : CursorKind.Attack);
            if (!_stage.IsOurs(unit) && How(unit) != Known.Stranger) _marks.ShowSightLines(new[] { new SightLine(Eye(me), pointed.Chest, How(unit) == Known.Firm ? SightKind.Clear : SightKind.Partly) });
            else _marks.HideSightLines();
            return;
        }

        if (_intent.Hover is not { } hex)
        {
            _marks.HideCursor();
            _marks.HidePath();
            _marks.HideGhost();
            _marks.HideSightLines();
            _marks.HideNoise();
            return;
        }

        var plan = MovePlanned();
        var useful = _intent.HoverDoor is not null || _intent.HoverPlace is not null;
        // Walked by hand he goes to no hex, and none is shown.
        if (_intent.Next is { Free: true } && _intent.Direct is null)
        {
            _marks.HideCursor();
            _marks.HidePath();
            _marks.HideGhost();
            _marks.HideNoise();
        }
        else
        {
            _marks.ShowCursor(At(hex), _intent.Next is not null && State.Hover is { } card && (card.Risks.Any(k => k != Little) || card.SeenBy > 0) ? CursorKind.Attack : plan is { Allowed: true } ? CursorKind.Move : useful || hex == me.Hex ? CursorKind.Neutral : CursorKind.Refused);
        WayTo(me, plan);
        }

        var lines = _survey.Report(hex, me.Stance).Lines.Where(l => How(l.Enemy) != Known.Stranger).ToList();
        // Unbroken from whoever would see him there now; broken from one who would only if he looks that way, or still does.
        if (lines.Count == 0) _marks.HideSightLines();
        else
            _marks.ShowSightLines(lines.Where(l => l.OfMe > 0.02 || l.OfHim > 0.02).Select(l => new SightLine(l.Eye.ToVector(), l.Body.ToVector(),
                l.OfMe <= 0.02 ? SightKind.Blocked : l.Watching && How(l.Enemy) == Known.Firm ? SightKind.Clear : SightKind.Partly, MarkSide.Theirs)).ToList());
    }

    private Vector3 Eye(Soldier me) => At(me) + Vector3.Up * (me.Stance == Stance.Crouching ? 1.1f : 1.65f);

    private void AimLine(Soldier me)
    {
        using var part = Stalls.Of("feed.aim");
        if (_intent.Target is not { } id || _cast.Of(id) is not { } target)
        {
            _marks.HideCursor();
            _marks.HideSightLines();
            return;
        }
        var shot = _survey.Plan(new FireOrder(id, _intent.FireMode!.Name)).Shot;
        _marks.ShowCursor(target.Feet, CursorKind.Attack);
        _marks.ShowSightLines(new[] { new SightLine(shot?.LeansTo?.ToVector() ?? Eye(me), target.Chest, shot is null || shot.Exposure < 0.02 ? SightKind.Blocked : shot.Exposure < 0.8 ? SightKind.Partly : SightKind.Clear) });
    }

    private void Lob(Soldier me)
    {
        using var part = Stalls.Of("feed.lob");
        _marks.HideSightLines();
        if ((_intent.ThrowsIn?.Order is ThrowInOrder { At: var inside } ? At(inside) : _intent.Landing) is not { } at || Tossed() is not { } plan)
        {
            PutAway();
            _marks.HideCursor();
            return;
        }
        var from = _intent.ThrowsFrom ?? me.Hex;
        if (_intent.Pinned is not null)
        {
            Reachable(me);
            WayTo(me, Walk());
        }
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
            _marks.ShowCursor(At(Hex.At(at.X, at.Z)), plan.Allowed ? CursorKind.Neutral : CursorKind.Refused);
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
            _marks.ShowCursor(At(Hex.At(at.X, at.Z)), plan.Allowed ? CursorKind.Neutral : CursorKind.Refused);
            return;
        }
        _marks.HideSmoke("aim");
        ArcOf(plan, hand, plan.Blast is { } b ? At(b.At) : at, (float)(plan.Blast?.Radius ?? 4), peak);
        _marks.ShowCursor(At(Hex.At(at.X, at.Z)), plan.Allowed ? CursorKind.Attack : CursorKind.Refused);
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
            var ground = _survey.GroundOf(exit);
            // Asked for every spot of a picture of forty metres, and for all the ways out in the one frame in which the core is taken: so by squares and not all through.
            var near = new Lazy<Func<double, double, bool>>(() =>
            {
                var squares = ground.ToLookup(o => ((int)Math.Floor(o.X), (int)Math.Floor(o.Z)));
                return (x, z) =>
                {
                    int across = (int)Math.Floor(x), along = (int)Math.Floor(z);
                    var at = new Rules.Sites.Point(x, z);
                    for (var i = -1; i <= 1; i++)
                        for (var j = -1; j <= 1; j++)
                            foreach (var o in squares[(across + i, along + j)])
                                if (o.DistanceTo(at) < 0.95) return true;
                    return false;
                };
            });
            // As far as anybody has to see it: beyond that there is nothing but the edge of the map. Rounded, since the hexes are nobody's business.
            var reach = Math.Min(ground.Select(o => o.DistanceTo(exit.At)).DefaultIfEmpty(0).Max() + 1, 20);
            _marks.ShowWayOut(exit.Id, At(exit.At.Hex()), (float)reach, (x, z) => near.Value(x, z));
        }
        foreach (var gone in _beacons.Except(wanted).ToList()) { _marks.HideBeacon(gone); _marks.HideSmoke(gone); }
        _beacons.Clear();
        _beacons.UnionWith(wanted);
    }
}
