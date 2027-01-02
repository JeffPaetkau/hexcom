using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Game.Fx;
using Hexcom.Game.Interface;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using ReactionOption = Hexcom.Rules.Battles.ReactionOption;
using Soldier = Hexcom.Rules.Battles.Soldier;

namespace Hexcom.Game.Play;

/// <summary>What the cursor means at the moment.</summary>
public enum Mode { Move, Aim, Overwatch, Ambush, Grenade, Knife }

/// <summary>
/// Turns the mouse, the keys and the action bar into orders. It never changes the battle itself: an order goes to the referee, and
/// what may be ordered comes from the rules' own plan of it.
/// </summary>
public sealed partial class Intent : Node
{
    private static readonly double[] Arcs = { 60, 90, 120, 180 };

    private readonly Referee _referee;
    private readonly Stage _stage;
    private readonly Survey _survey;
    private readonly Cast _cast;
    private readonly TacticalCamera _camera;
    private readonly SiteView _site;
    private readonly BattleHud _hud;
    private readonly Field _field;
    private readonly Footing _footing;

    public Intent(Referee referee, Stage stage, Survey survey, Cast cast, TacticalCamera camera, SiteView site, BattleHud hud, Footing footing)
    {
        Name = "Intent";
        _referee = referee;
        _stage = stage;
        _survey = survey;
        _cast = cast;
        _camera = camera;
        _site = site;
        _hud = hud;
        _field = referee.View.Field;
        _footing = footing;

        hud.ActionChosen += Choose;
        hud.Confirmed += Confirm;
        hud.Cancelled += Cancel;
        hud.EndTurnPressed += EndTurn;
        hud.NextTarget += StepTarget;
        hud.UnitClicked += OnUnit;
        hud.UnitHovered += OnHover;
        hud.ReactionAnswered += Answer;
        hud.ReactionPointedAt += OnReaction;
        hud.SoldierChosen += OnChosen;
        hud.SoldierCentred += OnChosen;
        hud.TargetChosen += OnTarget;
    }

    /// <summary>The interface outlives the battle: whoever is done with it must not go on hearing it.</summary>
    public override void _ExitTree()
    {
        _hud.ActionChosen -= Choose;
        _hud.Confirmed -= Confirm;
        _hud.Cancelled -= Cancel;
        _hud.EndTurnPressed -= EndTurn;
        _hud.NextTarget -= StepTarget;
        _hud.UnitClicked -= OnUnit;
        _hud.UnitHovered -= OnHover;
        _hud.ReactionAnswered -= Answer;
        _hud.ReactionPointedAt -= OnReaction;
        _hud.SoldierChosen -= OnChosen;
        _hud.SoldierCentred -= OnChosen;
        _hud.TargetChosen -= OnTarget;
    }

    private void OnChosen(string id) { if (int.TryParse(id, out var unit)) ChooseSoldier(unit); }

    private void OnTarget(string id) { if (int.TryParse(id, out var unit)) ClickUnit(unit); }

    private void OnUnit(string id)
    {
        // With an arc or a throw in hand a tag on the map is only in the way: what is drawn on the ground behind it is meant.
        if (Open && Mode is Mode.Overwatch or Mode.Ambush or Mode.Grenade && Cursor is not null) Confirm();
        else if (!int.TryParse(id, out var unit)) return;
        else ClickUnit(unit);
    }

    private void OnHover(string? id) => PointedUnit = int.TryParse(id, out var unit) ? unit : null;

    private void OnReaction(string? id)
    {
        PointedReaction = id;
        Version++;
    }

    /// <summary>Orders are being taken: it is our soldier's turn and nothing is still being played.</summary>
    public bool Open { get; private set; }

    /// <summary>Where a hex is on the ground.</summary>
    public Vector3 PlaceOf(Hex hex) => _footing.At(hex);

    /// <summary>A window is waiting for the player's answer.</summary>
    public ReactionOffer? Offer { get; private set; }

    public Mode Mode { get; private set; }

    /// <summary>The action chosen on the bar, or null for the default, moving.</summary>
    public string? Selected { get; private set; }

    public int? Target { get; private set; }

    public FireMode? FireMode { get; private set; }

    /// <summary>The throw of whichever kind he has in hand.</summary>
    public ThrowOrder ThrowAt(Vector3 at) => new(Hex.At(at.X, at.Z), InHand);

    private GrenadeKind InHand => Selected switch { "smoke" => GrenadeKind.Smoke, "gas" => GrenadeKind.Gas, _ => GrenadeKind.Frag };

    /// <summary>
    /// Before a shut door what he has in his hand goes in there, and the door is pulled shut after it: open, throw and shut in one order. That comes first; the
    /// same key again makes an ordinary throw of it. Null when there is no such door, or an ordinary throw is wanted.
    /// </summary>
    public OrderPlan? ThrowsIn { get; private set; }

    private bool _ordinary;

    /// <summary>
    /// The door under the cursor, and then it is also said why it cannot be done there; else the one behind which he points, whichever way he faces; else the
    /// nearest before him where it can.
    /// </summary>
    private OrderPlan? AtTheDoor()
    {
        if (!Open || Mode != Mode.Grenade || _ordinary || Pinned is not null || Me is not { } me) return null;
        var doors = _survey.ShutDoors();
        if (doors.Count == 0) return null;
        if (HoverDoor is { } meant && doors.Any(d => d.Id == meant)) return _survey.ThrowIn(meant, InHand);
        if (Cursor is { } point && ThrowAt(point) is var toss && _survey.Plan(toss).Throw is null)
        {
            // He has not got to hit on a hex that can be thrown to: the room is meant, and what lands best in it is found for him.
            foreach (var door in doors)
                if (_survey.ThrowIn(door.Id, toss.At, InHand) is { Throw: not null } there) return there;
            foreach (var door in doors)
                if (_survey.ThrowIn(door.Id, toss.At, InHand) is not null && ((door.A.ToVector() + door.B.ToVector()) / 2).DistanceTo(new Vector2(point.X, point.Z)) < RoomDeep) return _survey.ThrowIn(door.Id, InHand);
        }

        var feet = _footing.At(me);
        foreach (var door in doors)
        {
            var middle = (door.A.ToVector() + door.B.ToVector()) / 2;
            if (Math.Abs(Bearings.Difference((float)me.Facing, Bearings.From(feet, new Vector3(middle.X, feet.Y, middle.Y)))) > 60) continue;
            // Only points are lacking: that is said, for with an ordinary throw it would be the same.
            if (_survey.ThrowIn(door.Id, InHand) is var plan && (plan.Allowed || plan.Throw is not null)) return plan;
        }
        return null;
    }

    /// <summary>As far behind a door as this he may point and still mean the room there.</summary>
    private const float RoomDeep = 9f;

    public const double FirstArc = 90;

    public double Arc { get; private set; } = FirstArc;

    /// <summary>The hex under the cursor, eased on to the nearest one he can reach.</summary>
    public Hex? Hover { get; private set; }

    /// <summary>Where the cursor meets the ground.</summary>
    public Vector3? Cursor { get; private set; }

    /// <summary>
    /// With something to throw in hand and Shift held: where it is to land, kept there while the cursor looks for a place to throw it from. A click then
    /// sends him to that place.
    /// </summary>
    public Vector3? Pinned { get; private set; }

    /// <summary>The same for captures, which have no keys.</summary>
    public Vector3? PinAt { get; set; }

    /// <summary>Where the thing in his hand is to land.</summary>
    public Vector3? Landing => Pinned ?? Cursor;

    /// <summary>The place he might throw from instead of where he stands.</summary>
    public Hex? ThrowsFrom => Pinned is not null && Hover is { } hex && hex != Me?.Hex ? hex : null;

    public string? HoverDoor { get; private set; }

    /// <summary>For a picture, with <see cref="CursorAt"/>: the door that is pointed at.</summary>
    public string? DoorAt { get; set; }

    /// <summary>The unbroken window he points at, or through, and stands before.</summary>
    public string? HoverPane { get; private set; }

    public Place? HoverPlace { get; private set; }

    /// <summary>Somebody under the cursor on the map or on the interface.</summary>
    public int? HoverUnit { get; private set; }

    private int? PointedUnit { get; set; }

    public string? PointedReaction { get; private set; }

    /// <summary>A place to treat as under the cursor: for a bot and for captures.</summary>
    public Vector3? CursorAt { get; set; }

    /// <summary>The mouse is a person's. Off for a bot, whose cursor nobody should jog.</summary>
    public bool Hands { get; set; } = true;

    public int Version { get; private set; }

    /// <summary>The bar, worked out afresh when the state changes.</summary>
    public IReadOnlyList<ActionView> Actions { get; private set; } = Array.Empty<ActionView>();

    private Soldier? Me => _survey.Active;

    // ---- opening and shutting ----

    public void Reopen()
    {
        _survey.Refresh();
        Offer = null;
        PointedReaction = null;
        Open = Me is not null;
        if (Me is { } up) Chosen = up.Id;
        SetMode(Mode.Move, null);
        Relist();
        // He went there to throw it.
        var (whose, what) = _inHand;
        _inHand = default;
        if (what is not null && whose == Me?.Id && Actions.Any(a => a.Id == what && a.Refusal is null)) Choose(what);
    }

    private (int Whose, string? What) _inHand;

    /// <summary>Where on the mover's own clock the question was put.</summary>
    public int OfferedAt { get; private set; }

    public void Ask(ReactionOffer offer, int tick)
    {
        OfferedAt = tick;
        Offer = offer;
        PointedReaction = null;
        Version++;
    }

    public void Shut()
    {
        if (!Open && Offer is null) return;
        Open = false;
        Offer = null;
        Offered = null;
        Mode = Mode.Move;
        Selected = null;
        Target = null;
        Version++;
    }

    private void SetMode(Mode mode, string? selected)
    {
        var pistol = WatchesWithPistol;
        Mode = mode;
        Selected = selected;
        (_ordinary, ThrowsIn) = (false, null);
        if (mode is not (Mode.Aim or Mode.Knife)) (Target, FireMode) = (null, null);
        // Overwatch and ambush stand on the bar with the weapon they would be with.
        if (WatchesWithPistol != pistol) Relist();
        Version++;
    }

    // ---- orders ----

    public event Action<Order>? Given;

    public event Action? Answered;

    public bool Give(Order order)
    {
        if (!Open || _referee.Busy) return false;
        // What is shown is how far he would get once he is down, or up: no order changes that by itself.
        if (order is MoveOrder && _survey.Foreshows)
        {
            Refuse(_survey.Stands == Stance.Crouching ? "He has to crouch first" : "He has to stand up first");
            return false;
        }
        _survey.Foreshows = false;
        var plan = _survey.Plan(order);
        if (!plan.Allowed)
        {
            Refuse(plan.Refusal!);
            return false;
        }
        Sound.Instance?.Play(Cue.Tick);
        Shut();
        _referee.Submit(order);
        Given?.Invoke(order);
        return true;
    }

    private void Refuse(string why)
    {
        var at = Cursor ?? (Me is { } me ? _footing.At(me) : Vector3.Zero);
        _hud.Pop(at + Vector3.Up * 0.5f, why.Length > 0 ? char.ToUpperInvariant(why[0]) + why[1..] : why, PopKind.Note);
    }

    public void EndTurn() => Give(new EndTurnOrder());

    private void Answer(string? id)
    {
        if (Offer is not { } offer || _referee.Busy) return;
        var answer = id is not null && int.TryParse(id, out var i) && i >= 0 && i < offer.Options.Count
            ? offer.Options[i]
            : offer.Options.FirstOrDefault(o => o.Action == ReactionAction.Hold) ?? offer.Suggested;
        AnswerWith(answer);
    }

    public void AnswerWith(ReactionOption answer)
    {
        if (Offer is not { } offer) return;
        Shut();
        _referee.Answer(offer.Reactor, answer);
        Answered?.Invoke();
    }

    // ---- the bar ----

    /// <summary>All of theirs in the squad's sight, whoever he can hit first and best chance first.</summary>
    public IReadOnlyList<int> Targets()
    {
        if (Me is not { } me) return Array.Empty<int>();
        var mode = FireMode ?? Usual(me);
        return _stage.Contacts
            .Where(Cast.Drawn)
            .Select(c => (c.Subject, Chance: _survey.Plan(ShotAt(me, c.Subject, mode)) is { Allowed: true, Shot: { } shot } ? shot.Chance : -1))
            .OrderByDescending(t => t.Chance)
            .Select(t => t.Subject)
            .ToList();
    }

    internal static FireMode Usual(Soldier me) => me.Main.Mode("Standard") ?? me.Main.Modes[0];

    public void Choose(string id)
    {
        if (!Open || Me is not { } me || MeantBy(id)) return;
        if (Actions.FirstOrDefault(a => a.Id == id) is not { } action) return;
        if (id == "pace") { if (action.Refusal is { } fixedTo) Refuse(fixedTo); else SetPace(Pace == Gait.Run ? Gait.Walk : Gait.Run); return; }
        // A shot that cannot be taken still opens the panel, which says why, so long as there is somebody to aim at.
        var kind = id.Split(':')[0];
        if (action.Refusal is { } refusal && (kind is not ("fire" or "pistol") || Targets().Count == 0) && (kind != "knife" || KnifeTargets().Count == 0))
        {
            Refuse(refusal);
            return;
        }

        if (kind == "fire")
        {
            // Choosing the mode already chosen backs out of it.
            if (Selected == id)
            {
                Cancel();
                return;
            }
            FireMode = me.Main.Mode(id[5..]);
            var targets = Targets();
            var keep = Target is { } t && targets.Contains(t) ? Target : targets.Cast<int?>().FirstOrDefault();
            Mode = Mode.Aim;
            Selected = id;
            Aim(keep);
            return;
        }

        switch (kind)
        {
            case "pistol":
                TakePistol(me);
                break;
            case "knife":
                TakeKnife();
                break;
            case "overwatch" or "ambush":
                var mode = kind == "overwatch" ? Mode.Overwatch : Mode.Ambush;
                if (Mode is not (Mode.Overwatch or Mode.Ambush)) _watchesWithPistol = Pistol;
                if (Mode == mode) Arc = Arcs[(Array.IndexOf(Arcs, Arc) + 1) % Arcs.Length];
                SetMode(mode, id);
                break;
            case "grenade" or "smoke" or "gas":
                if (Mode != Mode.Grenade || Selected != id)
                {
                    SetMode(Mode.Grenade, id);
                    ThrowsIn = AtTheDoor();
                }
                else if (ThrowsIn is null) Cancel();
                else
                {
                    (_ordinary, ThrowsIn) = (true, null);
                    Version++;
                }
                break;
            case "stance":
                Give(Changed(me));
                break;
            case "ready":
                Give(new ReadyWeaponOrder());
                break;
            case "use":
                Give(new UseOrder());
                break;
            case "leave":
                Give(new LeaveOrder());
                break;
            case "door":
                Give(new DoorOrder(id[5..]));
                break;
            case "pane":
                Give(new WindowOrder(id[5..], Pace));
                break;
            case "call":
                Give(new CallOrder());
                break;
            case "spring":
                if (Targets() is { Count: > 0 } prey) Give(new SpringAmbushOrder(prey[0]));
                break;
        }
    }

    /// <summary>Line up on somebody, with the camera on him.</summary>
    public void Aim(int? target)
    {
        Target = target;
        Version++;
        Relist();
        if (target is { } id && _cast.Of(id) is { } actor) Aimed?.Invoke(actor);
    }

    public event Action<Actor>? Aimed;

    private void StepTarget(int by)
    {
        if (!Open)
        {
            StepSoldier(by);
            return;
        }
        if (Mode == Mode.Knife)
        {
            NextToKnife(by);
            return;
        }
        if (Mode != Mode.Aim || Me is not { } me)
        {
            StepSoldier(by);
            return;
        }
        var targets = Targets();
        if (targets.Count == 0)
        {
            Refuse("nobody in sight to aim at");
            return;
        }
        // Whom he cannot hit he aims at only when nobody else is there, or when he is clicked.
        if (targets.Where(t => _survey.Plan(ShotAt(me, t, FireMode ?? Usual(me))).Allowed).ToList() is { Count: > 0 } open) targets = open;
        var at = Target is { } t ? targets.ToList().IndexOf(t) : -1;
        Aim(targets[(at + by + targets.Count) % targets.Count]);
    }

    public void Confirm()
    {
        if (!Open || Me is not { } me) return;
        switch (Mode)
        {
            case Mode.Aim when Target is { } target && FireMode is { } mode:
                Give(ShotAt(me, target, mode));
                break;
            case Mode.Knife when Target is { } prey:
                Stab(me, prey);
                break;
            case Mode.Overwatch:
                Give(Watch(me, false));
                break;
            case Mode.Ambush:
                Give(Watch(me, true));
                break;
            case Mode.Grenade when ThrowsIn is { } inside:
                Give(inside.Order);
                break;
            case Mode.Grenade when ThrowsFrom is { } hex:
                var hand = (me.Id, Selected);
                if (Give(new MoveOrder(hex, _survey.Gait))) _inHand = hand;
                break;
            case Mode.Grenade when Landing is { } at:
                Give(ThrowAt(at));
                break;
        }
    }

    public double ArcBearing(Soldier me)
    {
        var from = _footing.At(me);
        return Cursor is { } at ? Math.Round(Bearings.From(from, at, (float)me.Facing)) : me.Facing;
    }

    public void Cancel()
    {
        if (Offered is not null) { Offered = null; Version++; return; }
        if (!Open || Mode == Mode.Move) return;
        SetMode(Mode.Move, null);
        Relist();
    }

    private void Relist()
    {
        Actions = Me is { } me && Open ? List(me).ToList() : Array.Empty<ActionView>();
        Version++;
    }

    private IEnumerable<ActionView> List(Soldier me)
    {
        var targets = Targets();
        var best = Target ?? targets.Cast<int?>().FirstOrDefault();
        foreach (var mode in me.Main.Modes)
        {
            var plan = best is { } t ? _survey.Plan(Rifle(me, t, mode)) : null;
            yield return new ActionView
            {
                Id = $"fire:{mode.Name}",
                Kind = mode.Rounds > 1 ? ActionKind.Burst : mode.Name switch { "Snap" => ActionKind.SnapShot, "Aimed" => ActionKind.AimedShot, _ => ActionKind.StandardShot },
                Name = mode.Rounds > 1 ? "Burst" : $"{mode.Name} shot",
                Cost = plan?.Cost ?? me.Stats.Costs.Shot(mode.Ap),
                Chance = plan is { Allowed: true, Shot: { } shot } ? (float)shot.Chance : null,
                Refusal = plan is null ? Unloaded(me) ?? "Nobody in his view to shoot at" : plan.Refusal,
                Detail = mode.Rounds > 1 ? $"{mode.Rounds} rounds, each less sure." : mode.Name switch
                {
                    "Snap" => "Quick and wild.", "Aimed" => "Slow and sure.", _ => "The ordinary shot.",
                },
                Badge = mode.Rounds > 1 ? $"x{mode.Rounds}" : null,
            };
        }

        foreach (var quiet in Quietly(me, best)) yield return quiet;

        var (with, watch, trap) = (WatchesWithPistol ? ", pistol" : "", _survey.Plan(Watch(me, false)), _survey.Plan(Watch(me, true)));
        yield return new ActionView
        {
            Id = "overwatch", Kind = ActionKind.Overwatch, Name = "Overwatch" + with, Cost = watch.Cost > 0 ? watch.Cost : null, Refusal = watch.Refusal,
            Detail = "He waits, covering an arc: in their turn whoever moves in it can be shot on the spot. Press again for a wider or narrower arc. He goes on with it every turn, at the same price, until he is told anything else.",
            Badge = Mode == Mode.Overwatch ? $"{Arc:0}°" : null,
        };

        var lying = _stage.Own.Any(o => o.Held is { Ambush: true } && o.InPlay);
        // The next of ours can still join them; the signal is for one who lies there himself, or can no longer.
        if (lying && targets.Count > 0 && (me.Held is { Ambush: true } || trap.Refusal is not null))
            yield return new ActionView
            {
                Id = "spring", Kind = ActionKind.Ambush, Name = "Spring ambush", Refusal = _survey.Plan(new SpringAmbushOrder(targets[0])).Refusal,
                Detail = "Give the signal: all the others lying in wait who can see him fire at once. He himself can still shoot after it.",
            };
        else
            yield return new ActionView
            {
                Id = "ambush", Kind = ActionKind.Ambush, Name = "Ambush" + with, Cost = trap.Cost > 0 ? trap.Cost : null, Refusal = trap.Refusal,
                Detail = "He lies in wait: nobody fires until one of you gives the signal or somebody walks into an arc. He goes on with it every turn, at the same price, until he is told anything else.",
                Badge = Mode == Mode.Ambush ? $"{Arc:0}°" : null,
            };

        yield return PaceOf(me);

        if (Handy(me) is { } handy) yield return handy;

        var (frag, smoke) = (_survey.Plan(new ThrowOrder(me.Hex)).Cost, _survey.Plan(new ThrowOrder(me.Hex, GrenadeKind.Smoke)).Cost);
        if (me.Grenades > 0)
            yield return new ActionView
            {
                Id = "grenade", Kind = ActionKind.Grenade, Name = "Grenade", Badge = me.Grenades.ToString(), Cost = frag, Refusal = Short(me, frag),
                Detail = "Throw a grenade: everybody near where it lands is hurt, behind cover or not.",
            };

        if (me.Smokes > 0)
            yield return new ActionView
            {
                Id = "smoke", Kind = ActionKind.Smoke, Name = "Smoke", Badge = me.Smokes.ToString(), Cost = smoke, Refusal = Short(me, smoke),
                Detail = "Throw smoke: nobody sees through it, they or we, for three rounds. Rounds still go through.",
            };

        if (me.Gases > 0)
        {
            var gas = _survey.Plan(new ThrowOrder(me.Hex, GrenadeKind.Gas)).Cost;
            yield return new ActionView
            {
                Id = "gas", Kind = ActionKind.Gas, Name = "Gas", Badge = me.Gases.ToString(), Cost = gas, Refusal = Short(me, gas),
                Detail = "Fills a room: nobody in it calls or aims, and whoever stays in it is out cold. Ours too.",
            };
        }

        var ready = _survey.Plan(new ReadyWeaponOrder());
        var kinetic = me.Weapon.Family == Rules.Battles.WeaponFamily.Kinetic;
        yield return new ActionView
        {
            Id = "ready", Kind = kinetic ? ActionKind.Reload : ActionKind.Cool, Name = kinetic ? "Reload" : "Vent heat", Cost = ready.Allowed ? ready.Cost : null, Refusal = ready.Refusal,
            Detail = kinetic ? "Change the magazine." : "Let the cell cool so it does not lock.",
        };

        yield return StanceOf(me);

        var call = _survey.Plan(new CallOrder());
        yield return new ActionView { Id = "call", Kind = ActionKind.CallIn, Name = "Radio", Cost = call.Cost, Refusal = call.Refusal, Detail = "Tell the others where everybody he knows of is." };
    }

    /// <summary>What an action on the bar would do as things stand, or null where that depends on what is pointed at next.</summary>
    public Order? OrderOf(string id)
    {
        if (Me is not { } me) return null;
        var (kind, what) = id.Split(':', 2) is [var k, var w] ? (k, w) : (id, "");
        return kind switch
        {
            "ready" => new ReadyWeaponOrder(),
            "stance" => Changed(me),
            "use" => new UseOrder(),
            "door" => new DoorOrder(what),
            "pane" => new WindowOrder(what, Pace),
            "call" => new CallOrder(),
            "grenade" => new ThrowOrder(me.Hex),
            _ => null,
        };
    }

    /// <summary>A throw depends on where to, and nothing is pointed at yet: before that only the points can stand in its way.</summary>
    private static string? Short(Soldier me, int cost) => cost > me.Ap ? Survey.Short(cost - me.Ap) : null;

    private static string? Unloaded(Soldier me)
        => me.Main.Magazine > 0 && me.LoadedIn(me.Main) == 0 ? "The magazine is empty" : null;

    /// <summary>What cutting the power is good for, and what it brings.</summary>
    public const string Dark = "Kills the alarm, the lamps and the energy fence";
    public static string ComeToLook(int rounds) => $"They come to look in {rounds} rounds";

    /// <summary>The thing within reach, if there is one: the way out, the core, a panel, a door.</summary>
    private ActionView? Handy(Soldier me)
        => InReach(me) ?? (_stage.Mission is { } m && m.Exits.Any(e => _survey.WayOutMatters(e, m, _stage.Round, new[] { me.Hex }) && _survey.Outside(e, _field.Stand(me.Hex).Plan) <= 15) && _survey.Plan(new LeaveOrder()) is { Allowed: false } no
            // Shown before it can be done, or nobody would know that it is done with a key, nor what is wanting.
            ? StepShort(me, no.Cost) ?? new ActionView { Id = "leave", Kind = ActionKind.Leave, Name = "Leave", Cost = no.Cost > 0 ? no.Cost : null, Refusal = no.Refusal, Detail = me.CarriesCore ? "Get out with the core." : "Get out. He does not come back." }
            : null);

    /// <summary>He stands right before the ground he could leave from. That is said on the button itself: from above it looks as if he were there.</summary>
    private ActionView? StepShort(Soldier me, int leaving)
    {
        if (_survey.WayOut(me.Hex) is not null) return null;
        var step = Enumerable.Range(0, 6).Select(me.Hex.Neighbour).Where(h => _survey.WayOut(h) is not null).Select(h => _survey.Plan(new MoveOrder(h, Pace)))
            .Where(p => p.Allowed || p.Far is not null).Select(p => (int?)(p.Far is { } far ? far.Cost : p.Cost)).Min();
        return step is not { } there ? null : new ActionView
        {
            Id = "leave", Kind = ActionKind.Leave, Name = "Leave", Word = "1 step short", Cost = there + leaving,
            Refusal = $"One step short: {there} AP to go there, {leaving} to leave{(there + leaving > me.Ap ? $"; he has {me.Ap}" : "")}",
        };
    }

    private const string ThroughGlass = "Break the window and climb through";

    private ActionView? InReach(Soldier me)
    {
        var leave = _survey.Plan(new LeaveOrder());
        if (leave.Allowed) return new ActionView { Id = "leave", Kind = ActionKind.Leave, Name = "Leave", Cost = leave.Cost, Detail = me.CarriesCore ? "Get out with the core." : "Get out. He does not come back." };

        var use = _survey.Plan(new UseOrder());
        if (use.Allowed)
        {
            var here = _footing.At(me);
            var core = _stage.Mission is { Core: CoreState.InPlace or CoreState.Dropped, CoreAt: { } at } && at.DistanceTo(me.Hex) <= 2;
            var power = !core && _site.Site.Places.Where(p => p.Kind is PlaceKind.Power or PlaceKind.Alarm)
                .OrderBy(p => p.At.ToVector().DistanceTo(new Vector2(here.X, here.Z))).FirstOrDefault() is { Kind: PlaceKind.Power };
            return new ActionView
            {
                Id = "use", Kind = core ? ActionKind.TakeCore : ActionKind.Use, Name = use.WorkLeft > 0 ? "Work at the core" : core ? "Take the core" : power ? "Cut the power" : "Cut the alarm", Cost = use.Cost,
                Detail = use.WorkLeft is > 0 and var left ? $"It is not free yet: {left} points of work left after this, for him or another. What is done stays done. {Laden}." : core ? $"{Laden}." : power ? $"{Dark}{(use.Warning is null ? "" : $". {ComeToLook(_survey.ReliefAfterPower)}")}." : "Shut the alarm off. The relief may already be on its way.",
            };
        }

        var from = _field.Stand(me.Hex).Plan;
        foreach (var door in _site.Site.Doors.Where(d => _field.ToTouch(d.Id, me.Hex) <= _referee.View.Rules.Mission.Reach).OrderBy(d => _field.ToDoor(d.Id, from)))
        {
            var plan = _survey.Plan(new DoorOrder(door.Id));
            if (!plan.Allowed) continue;
            var open = _field.IsOpen(door.Id);
            var locked = _field.IsLocked(door.Id);
            return new ActionView { Id = $"door:{door.Id}", Kind = ActionKind.Door, Name = open ? "Shut door" : locked ? "Kick door in" : "Open door", Cost = plan.Cost, Detail = plan.Warning };
        }
        foreach (var pane in _survey.Panes())
            if (_survey.Plan(new WindowOrder(pane.Id, Pace)) is { Allowed: true } through)
                return new ActionView { Id = $"pane:{pane.Id}", Kind = ActionKind.Window, Name = ThroughGlass, Cost = through.Cost, Detail = through.Warning };
        return null;
    }

    // ---- the cursor ----

    public override void _Process(double delta)
    {
        using var part = Stalls.Of("intent");
        Point();
        _cast.Light(HoverUnit);
        _site.HoverDoor(Me is { Lean: not null } ? null : Open && Mode == Mode.Move ? HoverDoor : ThrowsIn?.Order is ThrowInOrder { DoorId: var inAt } ? inAt : null);
        _site.HoverPlace(Open && Mode == Mode.Move ? HoverPlace?.Id : null);
    }

    /// <summary>The place on the ground, or on a deck, that a point of the screen shows. What stands on it is not in the way.</summary>
    public Vector3? Meant(Vector2 screen)
    {
        var (origin, way) = (_camera.Lens.ProjectRayOrigin(screen), _camera.Lens.ProjectRayNormal(screen));
        return OnDeck(origin, way) ?? (_camera.GroundUnder(screen) is { } rough ? Exactly(origin, way, rough) : null);
    }

    /// <summary>The camera goes by the rules' grid of heights, which cuts the edge of a bank; the ground as it is drawn is looked for close to what that says.</summary>
    private Vector3 Exactly(Vector3 origin, Vector3 way, Vector3 rough)
    {
        float Above(float at) { var p = origin + way * at; return p.Y - _site.FloorOrGround(p.X, p.Z); }
        var about = origin.DistanceTo(rough);
        for (float at = Math.Max(0, about - 1f), last = at; at < about + 1f; last = at, at += 0.1f)
        {
            if (Above(at) > 0.001f) continue;
            for (var i = 0; i < 6; i++) { var mid = (last + at) / 2; if (Above(mid) > 0.001f) last = mid; else at = mid; }
            return origin + way * at;
        }
        return rough;
    }

    /// <summary>What a guard the squad has found would make of him there.</summary>
    public Rules.Battles.NoticeLevel NoticedAt(Hex hex) => _survey.Noticed.GetValueOrDefault(hex, Rules.Battles.NoticeLevel.Nothing);

    /// <summary>Whether he can get there now.</summary>
    public bool Reaches(Hex hex) => _survey.Reach?.Contains(hex) == true;

    private void Point()
    {
        // The camera is away looking at somebody the card names: what lies under the cursor meanwhile is not meant.
        if (_hud.Glancing && Open) return;
        Foreshow();
        var before = (Hover, HoverUnit, HoverDoor, HoverPane, HoverPlace?.Id, Mode is Mode.Move ? null : Cursor, Pinned, ThrowsIn);
        // The way stays shown while he is asked about it.
        if (Offered is not null) return;
        Hover = null;
        HoverUnit = null;
        HoverDoor = null;
        HoverPane = null;
        HoverPlace = null;

        if (CursorAt is { } given)
        {
            Cursor = given;
            HoverDoor = DoorAt;
            HoverUnit = _cast.Near(given)?.Id;
            Settle(given);
        }
        else if (Hands && !_camera.Dragging && !_hud.CursorOnInterface && !_hud.PageOpen)
        {
            var mouse = _mouse;
            var origin = _camera.Lens.ProjectRayOrigin(mouse);
            var direction = _camera.Lens.ProjectRayNormal(mouse);
            Cursor = Meant(mouse);
            HoverUnit = _cast.Under(origin, direction)?.Id;
            if (Cursor is { } at)
            {
                HoverDoor = DoorUnder(origin, direction, origin.DistanceTo(at) + 0.5f);
                Settle(at);
                // The thing itself, and not only the ground at its foot: only what he can use from where he stands, for the rest is in the way of the ground.
                _onThing = PlaceUnder(origin, direction) is { } thing && (HoverPlace = thing) is not null;
                if (Open && Mode == Mode.Move && HoverDoor is null) HoverPane = _survey.Panes().FirstOrDefault(p => Crosses(p.A, p.B, p.Foot, p.Top, origin, direction) < origin.DistanceTo(at) + 0.5f)?.Id;
            }
        }
        else Cursor = null;

        // The foot of its wall means the window as well, and so does the ground right behind it, unless he can walk there.
        if (Open && Mode == Mode.Move && HoverPane is null && HoverDoor is null && Cursor is { } behind && Hex.At(behind.X, behind.Z) is var far)
            HoverPane = _survey.Panes().FirstOrDefault(p => Plan.DistanceTo(p.A, p.B, new(behind.X, behind.Z)) < 0.35 || !Reaches(far) && _survey.Plan(new WindowOrder(p.Id, Pace)).Move?.Steps[^1].Hex == far)?.Id;

        if (!Open || Mode != Mode.Grenade) Pinned = null;
        else if (PinAt is { } pin) Pinned = pin;
        else if (!Hands || !_hud.Elsewhere) Pinned = null;
        else Pinned ??= Cursor;

        _oursUnder = HoverUnit is { } body && _stage.IsOurs(body) ? body : null;
        // One of ours is pointed at by his feet or his tag. Past his shoulder it is the ground behind him that is meant, and then the way
        // there is shown: nothing may be ordered by a click that was not on the screen before it.
        if (HoverUnit is { } mate && _stage.OwnOf(mate) is { } own && (Cursor is not { } ground || Hex.At(ground.X, ground.Z) != own.Hex))
            HoverUnit = Cursor is { } foot ? _stage.Own.FirstOrDefault(o => o.InPlay && o.Hex == Hex.At(foot.X, foot.Z))?.Id : null;
        // The name of one of ours over the ground does not hide it: a right click sends somebody there, a left one still takes him.
        if (PointedUnit is { } pointed && (!_stage.IsOurs(pointed) || _hud.CursorOnInterface)) HoverUnit = pointed;
        // A thing he can use comes before any of ours who stands or whose tag hangs before it; and his own tag never hides the ground from him.
        if (HoverUnit is { } self && _stage.IsOurs(self) && (Direct is not null || self == Me?.Id && Hover is { } past && past != Me.Hex)) HoverUnit = null;
        if (Mode == Mode.Move && HoverUnit is { } ours && _stage.IsOurs(ours)) (Hover, HoverDoor, HoverPane, HoverPlace) = (null, null, null, null);
        ThrowsIn = AtTheDoor();
        if (before != (Hover, HoverUnit, HoverDoor, HoverPane, HoverPlace?.Id, Mode is Mode.Move ? null : Cursor, Pinned, ThrowsIn)) Version++;
    }

    /// <summary>The hex meant: the one under the cursor, or the nearest he can reach when that one is a crate or a wall.</summary>
    private void Settle(Vector3 at)
    {
        var hex = Hex.At(at.X, at.Z);
        foreach (var place in _site.Site.Places)
            if (place.Kind is PlaceKind.Objective or PlaceKind.Alarm or PlaceKind.Power && new Vector2(at.X, at.Z).DistanceTo(place.At.ToVector()) < 1.1f) HoverPlace = place;

        Hover = hex;
        if (!Open || _referee.Busy || _survey.Reach is not { } reach || reach.Contains(hex) || (Me is { } me && me.Hex == hex)) return;
        var nearest = 0.95f;
        for (var d = 0; d < 6; d++)
        {
            var next = hex.Neighbour(d);
            if (!reach.Contains(next)) continue;
            var (x, z) = next.Centre;
            var away = new Vector2(at.X - (float)x, at.Z - (float)z).Length();
            if (away >= nearest) continue;
            nearest = away;
            Hover = next;
        }
    }

    private Vector3? OnDeck(Vector3 origin, Vector3 direction)
    {
        foreach (var deck in _site.Site.Decks)
        {
            var height = _site.GroundAt((float)deck.Centre.X, (float)deck.Centre.Z) + (float)deck.Height;
            if (direction.Y >= -1e-4f || origin.Y <= height) continue;
            var at = origin + direction * ((height - origin.Y) / direction.Y);
            var (along, across) = Plan.ToLocal(deck.Centre, deck.TurnDegrees, new Rules.Sites.Point(at.X, at.Z));
            if (Math.Abs(along) <= deck.Width / 2 && Math.Abs(across) <= deck.Depth / 2) return at;
        }
        return null;
    }

    private Rules.Sites.Place? PlaceUnder(Vector3 origin, Vector3 direction)
        => !Open || _referee.Busy || Mode != Mode.Move ? null : _site.Site.Places
            .Where(p => p.Kind is PlaceKind.Objective or PlaceKind.Alarm or PlaceKind.Power && Crate.OfPlace(_site.Site, p.Id, _footing.At)?.Met(origin, direction) is not null)
            .FirstOrDefault(p => _survey.Plan(new UseOrder(p.Id)).Allowed || _survey.GoesTo(new UseOrder(p.Id)) is not null);

    /// <summary>It is the thing itself that is pointed at, and not the ground at its foot.</summary>
    private bool _onThing;

    /// <summary>
    /// The door pointed at. One that stands open is its frame and its leaves slid aside, and not the gap: through that one sees the floor behind, and it is the floor
    /// that is meant. To shut it there is its button as well.
    /// </summary>
    /// <param name="limit">How far along the look a door still counts, which is a little past the ground under the cursor.</param>
    private string? DoorUnder(Vector3 origin, Vector3 direction, float limit)
    {
        string? found = null;
        foreach (var door in _site.Site.Doors)
        {
            var away = Mode == Mode.Move && _field.IsOpen(door.Id) ? Frame(door) : Crosses(door.A, door.B, 0, door.Height, origin, direction);
            if (away >= limit) continue;
            limit = away;
            found = door.Id;
        }
        return found;

        float Frame(Rules.Sites.Door door)
        {
            const double post = 0.16, slid = 0.6, low = 1.35;
            var wide = Math.Max(0.01, door.A.DistanceTo(door.B));
            Rules.Sites.Point At(double along) => new(door.A.X + (door.B.X - door.A.X) * along / wide, door.A.Z + (door.B.Z - door.A.Z) * along / wide);
            var posts = Math.Min(Crosses(At(-post), At(post), 0, door.Height, origin, direction), Crosses(At(wide - post), At(wide + post), 0, door.Height, origin, direction));
            posts = Math.Min(posts, Crosses(door.A, door.B, door.Height - post, door.Height, origin, direction));
            // The leaves stand in the line of the wall: only where they are met before the ground.
            var leaves = Math.Min(Crosses(At(-slid), door.A, 0, low, origin, direction), Crosses(door.B, At(wide + slid), 0, low, origin, direction));
            return leaves < limit - 0.5f ? Math.Min(posts, leaves) : posts;
        }
    }

    /// <summary>How far along a look from the eye something upright between two points is met, or further than anything.</summary>
    private float Crosses(Rules.Sites.Point from, Rules.Sites.Point to, double foot, double top, Vector3 origin, Vector3 direction)
    {
        Vector2 a = from.ToVector(), b = to.ToVector();
        var ground = _site.GroundAt((a.X + b.X) / 2f, (a.Y + b.Y) / 2f);
        Vector3 one = new(a.X, ground + (float)foot, a.Y), other = new(b.X, ground + (float)foot, b.Y), up = Vector3.Up * (float)(top - foot);
        var hit = Geometry3D.RayIntersectsTriangle(origin, direction, one, other, other + up);
        if (hit.VariantType != Variant.Type.Vector3) hit = Geometry3D.RayIntersectsTriangle(origin, direction, one, other + up, one + up);
        return hit.VariantType == Variant.Type.Vector3 ? origin.DistanceTo(hit.AsVector3()) : float.MaxValue;
    }

    // ---- the buttons ----

    // Kept from the events rather than asked of the system, so that made-up events work the same as a hand.
    private Vector2 _mouse = new(-1f, -1f);

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouse mouse) _mouse = mouse.Position;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Hands || _camera.Dragging) return;
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true, DoubleClick: true } when HoverUnit is null && Mode == Mode.Move:
                _camera.Home();
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }:
                Click();
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }:
                RightClick();
                break;
        }
    }


    private void ClickUnit(int id)
    {
        if (_stage.IsOurs(id))
        {
            ChooseSoldier(id);
            return;
        }
        if (!Open)
            return;
        if (Mode == Mode.Knife && KnifeTargets().Contains(id))
        {
            if (Target == id) Confirm(); else Aim(id);
        }
        else if (Targets().Contains(id)) ClickEnemy(id);
    }

    private void ClickEnemy(int id)
    {
        if (Mode == Mode.Aim && Target == id) Confirm();
        else if (Mode == Mode.Aim) Aim(id);
        else
        {
            FireMode = Usual(Me!);
            Mode = Mode.Aim;
            Selected = $"fire:{FireMode.Name}";
            Aim(id);
        }
    }

    /// <summary>What a click would do to the thing pointed at, if he can reach it from where he stands: open that door, take the core. The card says so.</summary>
    public (Order Order, string Name)? Direct
    {
        get
        {
            if (!Open || Mode != Mode.Move) return null;
            if (HoverPlace is { } place && _survey.Plan(new UseOrder(place.Id)).Allowed) return (new UseOrder(place.Id), Actions.FirstOrDefault(a => a.Id == "use")?.Name ?? "Use it");
            if (HoverDoor is { } door && Actions.FirstOrDefault(a => a.Id == $"door:{door}") is { } handy && _survey.Plan(new DoorOrder(door)).Allowed) return (new DoorOrder(door), handy.Name);
            if (HoverPane is { } pane && _survey.Plan(new WindowOrder(pane, Pace)) is { Allowed: true } through) return (through.Order, ThroughGlass);
            // Further off: he goes there first. Only for what is pointed at itself, for the ground beside it is there to walk on, and not to shut a door he means to go through.
            if (HoverPlace is { } thing && _onThing && _survey.GoesTo(new UseOrder(thing.Id)) is { } fetch)
                return (fetch.Order, thing.Kind switch { PlaceKind.Objective => "Go, take the core", PlaceKind.Power => "Go, cut the power", _ => "Go, cut the alarm" });
            if (HoverDoor is { } there && !_field.IsOpen(there) && _survey.GoesTo(new DoorOrder(there)) is { } opens) return (opens.Order, _field.IsLocked(there) ? "Go, kick door in" : "Go, open door");
            return null;
        }
    }

    public void Click()
    {
        if (!Open || Me is not { } me) return;

        if (Mode is Mode.Overwatch or Mode.Ambush or Mode.Grenade)
        {
            Confirm();
            return;
        }

        if (HoverUnit is { } unit && !_stage.IsOurs(unit))
        {
            ClickUnit(unit);
            return;
        }

        // A click on the ground while aiming is more likely a slip than an order to run out into it.
        if (Mode is Mode.Aim or Mode.Knife) return;

        if ((HoverUnit ?? _oursUnder) is { } ours) ClickUnit(ours);
    }
}
