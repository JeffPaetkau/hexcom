using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Game.Fx;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using NoticeLevel = Hexcom.Rules.Battles.NoticeLevel;
using Soldier = Hexcom.Rules.Battles.Soldier;

namespace Hexcom.Game.Play;

/// <summary>
/// Answers to "what if" for the soldier whose turn it is, asked of the rules once and kept until something changes: the cursor asks
/// again every frame. Only to be asked while the referee is idle.
/// </summary>
public sealed class Survey
{
    private const float ArcReach = 26f, EyeHeight = 1.3f;

    private readonly SideView _view;
    private readonly Dictionary<Order, OrderPlan> _plans = new();
    private readonly Dictionary<(Hex, ThrowOrder), OrderPlan> _throws = new();
    private readonly Dictionary<(string, GrenadeKind), OrderPlan> _throwsIn = new();
    private readonly Dictionary<(Hex, Stance), HexReport> _reports = new();
    private readonly Dictionary<Gait, Reach> _reaches = new();
    private List<Barrier> _tall = new();
    private int _tallOf = -1;

    /// <summary>Made while the battle has not begun: what is asked of the ground itself is asked now, for later the rules may be thinking on it on their own thread.</summary>
    public Survey(SideView view)
    {
        _view = view;
        Standable = view.Field.Standable().ToHashSet();
        _toLeave = view.Own.ToDictionary(s => s.Id, s => s.Stats.Costs.Handle(view.Rules.Prices.Leave));
        foreach (var hex in Standable) if (view.ExitAt(hex) is { } exit) _exits[hex] = exit;
        _outs = _exits.GroupBy(e => e.Value.Id).ToDictionary(e => e.Key, e => e.Select(o => view.Field.Stand(o.Key).Plan).ToList());
    }

    public Soldier? Active => _view.Active;

    /// <summary>The slowest answer so far, milliseconds, for the performance check.</summary>
    public double Slowest { get; private set; }

    public string SlowestWas { get; private set; } = "";

    /// <summary>
    /// Work out what will be asked first, on the referee's own thread before the player gets the order: the whole reach costs more than a frame.
    /// </summary>
    public void Prepare()
    {
        _ahead = true;
        _aheadBy = System.Environment.CurrentManagedThreadId;
        try { Foresee(); }
        finally { (_ahead, _aheadBy) = (false, 0); }
    }

    /// <summary>Whether the referee is at work: then the battle and all this belong to his thread.</summary>
    public Func<bool>? Taken { get; set; }

    private volatile int _aheadBy;
    private readonly HashSet<string> _outOfTurn = new();

    /// <summary>Asked from the picture while the referee works, it can find the tables half written and falls over once in many raids. So it is said every time, and the checks fail by it.</summary>
    private void InTurn(string what)
    {
        if (Taken?.Invoke() != true || _aheadBy == System.Environment.CurrentManagedThreadId || !_outOfTurn.Add(what)) return;
        Godot.GD.PushError($"{what} was asked while the referee was at work: {System.Environment.StackTrace.Split('\n').Skip(3).Take(4).Aggregate("", (all, line) => all + line.Trim() + " ")}");
    }

    /// <summary>He walks on by a key held down, and another step will follow: only what that needs is worked out ahead. Set from the picture's thread.</summary>
    public bool Underway { get => _underway; set => _underway = value; }

    private volatile bool _underway;

    /// <summary>Nobody waits for what is asked ahead, so it does not count among the slow answers.</summary>
    private bool _ahead;

    private void Foresee()
    {
        Forget();
        _for = _view.LogLength;
        if (Active is not { } me) return;
        // Of a walk by hand the next piece is waited for, and nobody asks how far he could go meanwhile.
        if (_underway) return;
        _ = Reach;
        _ = Noticed;
        Report(me.Hex, me.Stance);
        Plan(new EndTurnOrder());
        foreach (var order in OnTheBar(me)) Plan(order);
        // The first place out of reach costs several milliseconds after every order, and all others nothing. Nobody points at one while he walks by a key.
        if (!Underway) foreach (var place in _view.Field.Site.Places)
            if (place.At.Hex() is var far && !Reach!.Contains(far) && _view.Field.CanStand(far))
            {
                Plan(new MoveOrder(far, Gait));
                break;
            }
        foreach (var contact in _view.ContactsOf(me.Id))
            if (contact.InView && contact.Rung >= Rung.Alerted)
            {
                foreach (var mode in me.Main.Modes) Plan(Intent.Rifle(me, contact.Subject, mode));
                Beside(contact.Subject, contact.Place);
            }
    }

    /// <summary>What the row of buttons asks about whatever the cursor is on.</summary>
    private static IEnumerable<Order> OnTheBar(Soldier me)
    {
        yield return new OverwatchOrder(me.Facing, Intent.FirstArc);
        yield return new ArmAmbushOrder(me.Facing, Intent.FirstArc);
        if (me.Grenades > 0) yield return new ThrowOrder(me.Hex);
        if (me.Smokes > 0) yield return new ThrowOrder(me.Hex, GrenadeKind.Smoke);
        if (me.Gases > 0) yield return new ThrowOrder(me.Hex, GrenadeKind.Gas);
        yield return new ReadyWeaponOrder();
        yield return new StanceOrder(me.Stance == Stance.Standing ? Stance.Crouching : Stance.Standing);
        yield return new CallOrder();
        yield return new LeaveOrder();
        yield return new UseOrder();
    }

    private int _for = -1;

    /// <summary>Forget everything unless it was worked out for how things stand now.</summary>
    public void Refresh()
    {
        if (_for == _view.LogLength) return;
        Forget();
        _for = _view.LogLength;
    }

    /// <summary>Something happened: forget everything.</summary>
    public void Forget()
    {
        _plans.Clear();
        _blind.Clear();
        _throws.Clear();
        _throwsIn.Clear();
        _peaks.Clear();
        _reports.Clear();
        _noticed.Clear();
        _reaches.Clear();
    }

    /// <summary>At what pace he goes as he is: crouching he sneaks, and there is no other way; standing he walks or runs as he was last told to.</summary>
    public Gait Going => GoingAs(Active?.Stance ?? Stance.Standing);

    private Gait GoingAs(Stance stance) => stance == Stance.Crouching ? Gait.Crouched : Active is { } me && !BoundToWalk(me) ? _upright.GetValueOrDefault(me.Id, Gait.Walk) : Gait.Walk;

    /// <summary>He has the core. What he was told before, he goes by again once he is rid of it.</summary>
    public bool BoundToWalk(Soldier me) => _view.Quickest(me) != Gait.Run;

    /// <summary>Walk or run, for each of ours as last chosen. It outlasts his getting down and up again.</summary>
    private readonly Dictionary<int, Gait> _upright = new();

    public void SetPace(Gait pace)
    {
        if (Active is { } me && pace != Gait.Crouched) _upright[me.Id] = pace;
    }

    /// <summary>
    /// What is asked about ways is answered as if he had got down, or up, already, at what that costs: for the ground to show it while the button for it is pointed at. He is
    /// not to be sent anywhere meanwhile.
    /// </summary>
    public bool Foreshows { get; set; }

    /// <summary>For a picture: at this pace, however he stands.</summary>
    public Gait? Pretends { get; set; }

    /// <summary>How he holds himself for what is shown.</summary>
    public Stance Stands => (Active?.Stance ?? Stance.Standing) is var now && !Foreshows ? now : now == Stance.Standing ? Stance.Crouching : Stance.Standing;

    /// <summary>The pace of what is shown, which is <see cref="Going"/> unless <see cref="Foreshows"/>.</summary>
    public Gait Gait => Pretends ?? GoingAs(Stands);

    /// <summary>How often a man may fire out of turn before his own next turn; 0 for as often as he can pay for.</summary>
    public double FrontArc => _view.Rules.Noticing.FrontArc;

    public int ShotsBetweenTurns => _view.Rules.Reactions.ShotsBetweenTurns;

    /// <summary>Within this distance nobody misses.</summary>
    public double Adjacent => _view.Rules.Shooting.Adjacent;

    /// <inheritdoc cref="SideView.Surest"/>
    public FireMode Surest(Soldier soldier, Firearm weapon, int? target) => _view.Surest(soldier, weapon, target);

    private readonly Dictionary<Gait, IReadOnlyDictionary<Hex, NoticeLevel>> _noticed = new();

    /// <summary>Where a guard the squad has found would notice him, of the places he can reach at the pace he goes. Nothing once somebody is alerted: then it is cover that matters.</summary>
    public IReadOnlyDictionary<Hex, NoticeLevel> Noticed
        => Reach is not { } reach ? NoHexes : _noticed.TryGetValue(Gait, out var marks) ? marks
            : _noticed[Gait] = _view.Hidden && _view.Contacts.Count > 0 ? Timed("noticed", () => _view.NoticeMarks(reach.All.Select(r => r.Hex), Gait)) : NoHexes;

    private static readonly Dictionary<Hex, NoticeLevel> NoHexes = new();

    /// <summary>Who colours that hex, and whether by ear: nothing where the ground says nothing.</summary>
    public IReadOnlyList<Noticed> NoticedBy(Hex hex, Gait? gait = null) => _view.Hidden ? _view.NoticesAhead(hex, gait ?? Gait) : Noticed.ContainsKey(hex) ? _view.Notices(hex, gait ?? Gait) : Array.Empty<Noticed>();

    /// <summary>Who of theirs has half an eye on one of ours where he stands. Nobody once somebody is alerted.</summary>
    public IReadOnlyList<Noticed> HalfSeen(int soldier) => _view.Hidden ? _view.NoticesHim(soldier).Where(n => n.Notice == NoticeLevel.Suspicious).ToList() : Array.Empty<Noticed>();

    /// <summary>Whether one of theirs still has his shot out of turn, as far as the squad can know.</summary>
    public FiresBack? MayFireBack(int enemy) => _view.MayFireBack(enemy);

    /// <summary>
    /// Whether a shot that is only perhaps there is worth a word on a move: when he would have a line to where it ends. Most ways out of a place somebody once looked at begin in his line,
    /// and said of all of them it would be believed of none.
    /// </summary>
    public bool EndsBefore(ShotBack perhaps, MovePlan way)
    {
        var end = way.Steps[^1].Where.Hex;
        return perhaps.Near is not null ? perhaps.At == end : Report(end, way.Gait == Gait.Crouched ? Stance.Crouching : Stance.Standing).Lines.Any(l => l.Enemy.Subject == perhaps.Enemy && l.OfMe > 0.02);
    }

    /// <summary>Where a guard looks next, compass degrees, if ours have watched his beat for long enough to know.</summary>
    public double? LooksNext(int enemy) => _view.LooksNext(enemy);

    /// <summary>What was overheard in their last turn, or null.</summary>
    public OrdersHeard? LastOverheard() => _view.EventsFrom(0).OfType<OrdersHeard>().LastOrDefault() is { Orders.Count: > 0 } heard && heard.Round >= _view.Round - 1 ? heard : null;

    /// <summary>The ways out for one of ours by how far it is to walk, and what is known of them.</summary>
    public IReadOnlyList<WayOut> WaysOut(int soldier) => _view.WaysOut(soldier);

    /// <summary>Its way ends before a room nobody of ours has looked into.</summary>
    public bool EndsBlind(OrderPlan move)
    {
        if (_blind.TryGetValue(move.Order, out var blind)) return blind;
        return _blind[move.Order] = Timed("blind", () => _view.EndsBlind(move));
    }

    private readonly Dictionary<Order, bool> _blind = new();

    public Reach? Reach => Active is not { } a ? null : _reaches.TryGetValue(Gait, out var known) ? known : _reaches[Gait] = Timed("reach", () => _view.Reach(a, Gait));

    /// <summary>Out to that side to look: past a corner, or to the gap of the door before him.</summary>
    public OrderPlan Peek(Hand side) => Told(_view.Peek(side));

    /// <summary>The best place behind a door for what he has in his hand. Many places are tried for it, so it is asked once and kept like the rest.</summary>
    public OrderPlan ThrowIn(string door, GrenadeKind kind)
        => _throwsIn.TryGetValue((door, kind), out var plan) ? plan : _throwsIn[(door, kind)] = Told(Timed("throw in", () => _view.BestThrowIn(door, kind)));

    /// <summary>What he has in his hand, in at a shut door to a place behind it. Only if the place is behind that door.</summary>
    public OrderPlan? ThrowIn(string door, Hex at, GrenadeKind kind) => _view.Behind(door, at) ? Plan(new ThrowInOrder(door, at, kind)) : null;

    /// <summary>The unbroken windows he stands before, so that he could break one and climb through.</summary>
    public IReadOnlyList<Wall> Panes()
    {
        if (Active is not { } me) return Array.Empty<Wall>();
        var feet = _view.Field.Stand(me.Hex).Plan;
        return _view.Field.Site.Walls.Where(w => w.Matter == Matter.Glass && !_view.Field.IsBroken(w.Id) && _view.Field.ToTouch(w.Id, me.Hex) <= _view.Rules.Mission.Reach && Plan(new WindowOrder(w.Id, Gait)).Move is not null)
            .OrderBy(w => _view.Field.ToDoor(w.Id, feet)).ToList();
    }

    private readonly Dictionary<Hex, IReadOnlyList<double>> _peaks = new();

    /// <summary>How high he can throw to a place, the flattest first; none if nothing gets there.</summary>
    public IReadOnlyList<double> ThrowPeaks(Hex at)
        => _peaks.TryGetValue(at, out var goes) ? goes : _peaks[at] = Timed("throw peaks", () => _view.ThrowPeaks(at));

    public double ThrowReach => _view.Rules.Grenades.Reach;

    /// <summary>
    /// What leaving costs one of ours once he is there. Worked out once for the whole raid and not asked as a plan: the words on the screen want it at any moment, and while the next orders are
    /// being prepared on another thread the plans are not to be touched.
    /// </summary>
    public int ToLeave(int soldier) => _toLeave[soldier];

    private readonly IReadOnlyDictionary<int, int> _toLeave;

    /// <summary>Going to where he can do that, and doing it: one order, at the pace he goes at. Null where it is not to be had, or not this turn.</summary>
    public OrderPlan? GoesTo(Order then, Hex? at = null) => !Foreshows && Plan(new GoToOrder(then, Going, at)) is { Allowed: true, First: not null } plan ? plan : null;

    /// <summary>The shut doors he can reach from where he stands, the nearest first.</summary>
    public IReadOnlyList<Door> ShutDoors()
    {
        if (Active is not { } me) return Array.Empty<Door>();
        var feet = _view.Field.Stand(me.Hex).Plan;
        return _view.Field.Site.Doors.Where(d => !_view.Field.IsOpen(d.Id) && _view.Field.ToTouch(d.Id, me.Hex) <= _view.Rules.Mission.Reach).OrderBy(d => _view.Field.ToDoor(d.Id, feet)).ToList();
    }

    public OrderPlan Plan(Order order)
    {
        InTurn(order.GetType().Name);
        return _plans.TryGetValue(order, out var plan) ? plan : _plans[order] = Told(Timed(order.GetType().Name, () => _view.Plan(order)));
    }

    // ---- the quiet ways

    public QuietRules Quiet => _view.Rules.Quiet;

    /// <summary>How far off somebody going at that pace is heard, metres.</summary>
    public double HeardAt(Gait pace) => _view.Rules.Noise.Of(pace);

    /// <summary>Whoever in view could still be stopped at something.</summary>
    public IReadOnlyList<Pressing> Pressing => _view.Pressing;

    public int KnifeCost(Soldier me) => me.Stats.Costs.Handle(Quiet.KnifeAp);

    /// <summary>
    /// The places beside somebody that he can walk to now, the best first: those where the man would not notice him on the way or there, as far as the squad can
    /// tell, and of them the nearest.
    /// </summary>
    public IReadOnlyList<(Hex At, OrderPlan Walk, bool Unseen)> Beside(int target, Hex at)
    {
        if (Active is not { } me || Reach is not { } reach) return Array.Empty<(Hex, OrderPlan, bool)>();
        return Enumerable.Range(0, 6).Select(at.Neighbour).Where(h => h != me.Hex && reach.Contains(h)).Select(h => (At: h, Walk: Plan(new MoveOrder(h, Gait)))).Where(p => p.Walk.Allowed)
            .Select(p => (p.At, p.Walk, Unseen: !p.Walk.Witnesses.Any(w => w.Enemy == target && w.After > w.Before))).OrderByDescending(p => p.Unseen).ThenBy(p => p.Walk.Cost).ToList();
    }

    /// <summary>A throw from a hex he could walk to, standing there as he stands now.</summary>
    public OrderPlan ThrowFrom(Hex hex, ThrowOrder toss)
        => _throws.TryGetValue((hex, toss), out var plan) ? plan
            : _throws[(hex, toss)] = Told(Timed("throw from there", () => _view.ThrowFrom(Active!, hex, Active!.Stance, toss.At, toss.Kind)));

    /// <summary>Where only points are lacking it is said how many. A way too far says so itself.</summary>
    private static OrderPlan Told(OrderPlan plan) => plan is { Allowed: false, Far: null, Short: > 0, Order: not LeaveOrder } ? plan with { Refusal = Short(plan.Short) } : plan;

    /// <summary>Which way out one can leave by from there, or null. The one place that is asked, for the area on the ground as for the words, so that they never differ.</summary>
    public Rules.Sites.Place? WayOut(Hex hex) => _exits.GetValueOrDefault(hex);

    private readonly Dictionary<Hex, Rules.Sites.Place> _exits = new();

    private readonly Dictionary<string, List<Rules.Sites.Point>> _outs;

    public HashSet<Hex> Standable { get; }

    /// <summary>The very hexes one can leave from by a way out: the ground is drawn round these and the order is given on these.</summary>
    public HashSet<Hex> LeavesBy(Rules.Sites.Place exit) => _exits.Where(e => e.Value.Id == exit.Id).Select(e => e.Key).ToHashSet();

    /// <summary>All the ground a way out covers, by the middles of its hexes. It is the same for the whole raid.</summary>
    public IReadOnlyList<Rules.Sites.Point> GroundOf(Rules.Sites.Place exit) => _outs.TryGetValue(exit.Id, out var ground) ? ground : Array.Empty<Rules.Sites.Point>();

    /// <summary>How far that is outside a way out, in metres; about 0 inside.</summary>
    public double Outside(Rules.Sites.Place exit, Rules.Sites.Point at) => GroundOf(exit) is { Count: > 0 } ground ? ground.Min(o => o.DistanceTo(at)) : double.MaxValue;

    /// <summary>
    /// Whether the way out is anybody's business yet: once we have what we came for, or when one of ours comes near it. Not in the first round, since they
    /// begin beside one.
    /// </summary>
    public bool WayOutMatters(Rules.Sites.Place exit, MissionState mission, int round, IEnumerable<Hex> own)
        => mission.Core is CoreState.Carried or CoreState.Out || round > 1 && own.Any(o => Outside(exit, _view.Field.Stand(o).Plan) <= 20);

    public static string Short(int points) => points == 1 ? "1 point short" : $"{points} points short";

    public HexReport Report(Hex hex, Stance stance)
        => _reports.TryGetValue((hex, stance), out var report) ? report : _reports[(hex, stance)] = Timed("report", () => _view.Report(hex, stance));

    private T Timed<T>(string what, Func<T> ask)
    {
        InTurn(what);
        using var part = Stalls.Of("survey." + what);
        var start = System.Diagnostics.Stopwatch.GetTimestamp();
        var answer = ask();
        var took = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        if (!_ahead && took > Slowest) (Slowest, SlowestWas) = (took, what);
        return answer;
    }

    /// <summary>What could still be fired out of turn with so much in the bank.</summary>
    public static ReachBand Band(Soldier soldier, int bank)
    {
        var modes = soldier.Weapon.Modes;
        var snap = modes.Min(m => soldier.Stats.Costs.Shot(m.Ap));
        var aimed = modes.Where(m => m.Rounds == 1).Max(m => soldier.Stats.Costs.Shot(m.Ap));
        return bank >= aimed ? ReachBand.Aimed : bank >= snap ? ReachBand.Snap : ReachBand.Spent;
    }

    /// <summary>The outline of an arc on the ground, cut off where a wall or something taller than a crouching man stands in it.</summary>
    public Func<IReadOnlyList<Vector2>> Fan(Vector3 apex, float bearing, float degrees, float reach = ArcReach)
    {
        if (_tallOf != _view.Field.Version) (_tall, _tallOf) = (Tall(_view.Field.Site).ToList(), _view.Field.Version);
        var tall = _tall;
        return () => Marks.Arc(apex, bearing, degrees, reach, tall);
    }

    private Lazy<RangeGround>? _ranges;
    private string _rangesOf = "";

    /// <summary>
    /// How far he can shoot and see from a place, on the ground. The questions are put here, while the referee is idle, and worked out on another thread.
    /// </summary>
    /// <param name="nextTurn">For shots out of turn, when those of this turn no longer spoil his aim.</param>
    /// <param name="sidearm">With his second weapon.</param>
    public void ShowRange(Marks marks, Hex from, Stance stance, FireMode? mode, bool nextTurn, bool sidearm)
    {
        if (Active is { } me) ShowRange(marks, me, from, stance, mode, nextTurn, sidearm);
    }

    /// <summary>Once behind the briefing: laying the ground out is the slow part.</summary>
    public void WarmRange(Marks marks, Soldier one)
    {
        marks.ReadyRange();
        ShowRange(marks, one, one.Hex, one.Stance, null, false, false);
    }

    private void ShowRange(Marks marks, Soldier me, Hex from, Stance stance, FireMode? mode, bool nextTurn, bool sidearm)
    {
        var question = _view.AskRange(me, from, stance, mode, nextTurn, me.Sidearm is null ? null : sidearm);

        // Smoke comes and goes without moving a wall, so the ground is made anew only when a door or a fence has changed.
        var field = _view.Field;
        var open = $"{_view.Mission.PowerCut} {string.Join(' ', field.Site.Doors.Where(d => field.IsOpen(d.Id)).Select(d => d.Id))}";
        if (_ranges is null || open != _rangesOf)
        {
            var blinds = Tall(field.Site).ToList();
            if (!_view.Mission.PowerCut) blinds.AddRange(field.Site.Walls.Where(w => w.Matter == Matter.Field).Select(w => new Barrier(w.A.ToVector(), w.B.ToVector(), (float)w.Thickness)));
            _ranges = new Lazy<RangeGround>(() => new RangeGround(_view.Ranges.Places.Select(p => p.Spot.ToVector()).ToList(), blinds));
            _rangesOf = open;
        }
        var ground = _ranges;
        marks.ShowRange(question, () => ground.Value, () => _view.Ranges.Answer(question) is var a ? new RangeValues(a.Chance, a.Seen) : default);
    }

    private IEnumerable<Barrier> Tall(Site site)
    {
        foreach (var wall in site.Walls)
            if (wall.Foot < 0.5 && wall.Height > EyeHeight && wall.Matter is Matter.Solid or Matter.Light) yield return new Barrier(wall.A.ToVector(), wall.B.ToVector(), (float)wall.Thickness);
        foreach (var door in site.Doors)
            if (!_view.Field.IsOpen(door.Id)) yield return new Barrier(door.A.ToVector(), door.B.ToVector(), 0.1f);
        foreach (var prop in site.Props)
            if (prop.Height > EyeHeight)
                foreach (var side in Barrier.Box(prop.Centre.ToVector(), (float)prop.Width, (float)prop.Depth, (float)prop.TurnDegrees)) yield return side;
    }

    /// <summary>What nobody walks through, for the marks on the ground to stop at.</summary>
    public int ReliefAfterPower => _view.Rules.Mission.ReliefAfterPower;

    public IReadOnlyList<Barrier> Barriers()
    {
        using var part = Stalls.Of("survey.barriers");
        var site = _view.Field.Site;
        var barriers = new List<Barrier>();
        foreach (var wall in site.Walls)
            if (wall.Foot < 0.5 && !(wall.Matter == Matter.Field && _view.Mission.PowerCut)) barriers.Add(new Barrier(wall.A.ToVector(), wall.B.ToVector(), (float)wall.Thickness));
        foreach (var prop in site.Props)
            barriers.AddRange(Barrier.Box(prop.Centre.ToVector(), (float)prop.Width, (float)prop.Depth, (float)prop.TurnDegrees));
        return barriers;
    }
}
