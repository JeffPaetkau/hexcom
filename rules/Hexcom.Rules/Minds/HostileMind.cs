using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Minds;

/// <summary>
/// The people of the outpost. Each decides from his own contacts, what has been said to him and what he heard; what they do together goes
/// through <see cref="Net"/>, which knows only what was passed on. One instance plays one battle.
/// </summary>
/// <remarks>
/// A soldier is in one mood at a time (<see cref="Mood"/>) and may have an errand from the net (<see cref="Errand"/>). An enemy in his own
/// sights comes first, then the errand, then whatever is on his mind, then his night's routine. Every order comes with a reason in words,
/// which is declared for the player to read and kept in the <see cref="Trace"/>.
/// </remarks>
public sealed partial class HostileMind : IMind
{
    private readonly int _seed;
    private readonly Dictionary<int, Head> _heads = new();
    private Lay _lay = null!;
    private Fighter _fighter = null!;
    private Mover _mover = null!;
    private Landmarks _marks = null!;
    private Net _net = null!;

    /// <summary>What they know of each other and have told each other, for the tests.</summary>
    internal Net Talk => _net;
    private int _heardTo;
    private int _round;

    public HostileMind(int seed = 1, MindModel? model = null)
    {
        _seed = seed;
        Model = model ?? MindModel.Normal;
    }

    public MindModel Model { get; }

    /// <summary>Everything they thought, for reading afterwards.</summary>
    public Trace Trace { get; } = new();

    // ---- the interface ----

    /// <summary>
    /// Learns the ground before the first turn: about a third of a second, best spent behind a loading screen. It happens by itself on the
    /// first turn otherwise.
    /// </summary>
    public void Prepare(SideView view)
    {
        Wake(view);
        foreach (var head in _heads.Values) _lay.Flood(head.Home);
        foreach (var (_, panel) in _net.Panels) _lay.Flood(panel);
        if (_net.Core is { } core) _lay.Flood(core);
        _net.LearnWaysOut();
    }

    public Order Decide(SideView view, Soldier me)
    {
        Wake(view);
        Listen(view);
        _net.Who = me.Id;
        var head = _heads[me.Id];
        if (head.Round != view.Round) NewTurn(view, me, head);

        // The reason was declared last time; now do it.
        if (head.Pending is { } ready)
        {
            head.Pending = null;
            Trace.Think(view, me, head.Mood.ToString(), ready.Order, ready.Reason, ready.Detail);
            return ready.Order;
        }

        // Stopped on his way by somebody he had not seen: that was not the move he meant to make.
        if (head.Bound is { } bound && bound != me.Hex) head.Moves = Math.Max(0, head.Moves - 1);
        head.Bound = null;

        var act = ++head.Orders > 12 ? new Act(new EndTurnOrder(), me.Activity, me.Reason) : Next(view, me, head);
        if (act.Order is EndTurnOrder or OverwatchOrder or StanceOrder { Stance: Stance.Crouching } && head.Orders <= 20 && NotLikeThis(view, me, head) is { } better) act = better;
        if (act is { Order: MoveOrder into, Activity: not Activity.CallingIn } && RunsOntoThem(view, me, into)) act = ShortOfThem(view, me, head, act, into);
        if (act.Order is MoveOrder goes) head.Bound = goes.To;
        if ((head.Said != (act.Activity, act.Reason) && act.Reason.Length > 0) || me.LooksNext != act.Looks)
        {
            head.Said = (act.Activity, act.Reason);
            head.Pending = (act.Order, act.Activity, act.Reason, act.Detail);
            return new DeclareOrder(act.Activity, act.Reason.Length > 0 ? act.Reason : me.Reason, act.Looks);
        }

        Trace.Think(view, me, head.Mood.ToString(), act.Order, act.Reason, act.Detail);
        return act.Order;
    }

    // ---- setting up ----

    private void Wake(SideView view)
    {
        _round = view.Round;
        if (_net is null)
        {
            _lay = new Lay(view.Field);
            _fighter = new Fighter(_lay, Model) { Theirs = view.UsualWeapon };
            _mover = new Mover(_lay, _fighter);
            _marks = new Landmarks(view.Field);
            _net = new Net(Model, _lay, _fighter, _marks, Trace, _seed)
            {
                Mover = _mover,
                DutyOf = id => _heads.TryGetValue(id, out var h) ? h.Duty : Role.Trooper,
                HomeOf = id => _heads.TryGetValue(id, out var h) ? h.Home : default,
                Core = view.Field.Site.Places.Where(p => p.Kind == PlaceKind.Objective).Select(p => view.Field.Nearest(p.At)).FirstOrDefault(),
                Panels = view.Field.Site.Places.Where(p => p.Kind == PlaceKind.Alarm).Select(p => (p.Id, _lay.Near(p.At)))
                    .Where(p => p.Item2 is not null).Select(p => (p.Id, p.Item2!.Value)).ToList(),
            };
        }

        _mover.Dread = h => _net.Bloodied(h, _round);
        _fighter.Deadly = way => _net.Deadly(way, _round);

        foreach (var s in view.Own)
        {
            if (_heads.ContainsKey(s.Id)) continue;
            var places = view.Field.Site.Places;
            var post = places.FirstOrDefault(p => p.Id == s.Assignment.PlaceId);
            var head = new Head(s.Id, _seed)
            {
                Home = s.Hex,
                Duty = s.Role,
                HomeFacing = post?.FacingDegrees ?? s.Facing,
                Route = s.Assignment.Route is { } r ? places.Where(p => p.Kind == PlaceKind.Patrol && p.Group == r).ToList() : Array.Empty<Place>(),
            };
            if (head.Route.Count > 0) head.Stop = NearestStop(head.Route, s.Hex);
            if (s.Role == Role.Trooper && s.Alertness == Alertness.Relaxed) head.KitLeft = Model.KitRounds;
            _heads[s.Id] = head;
        }
    }

    private static int NearestStop(IReadOnlyList<Place> route, Hex from)
        => Enumerable.Range(0, route.Count).OrderBy(i => route[i].At.DistanceTo(from.Point())).First();

    /// <summary>Goes through what has happened since last time, giving each man only what reached him.</summary>
    private void Listen(SideView view)
    {
        var upTo = view.LogLength;
        foreach (var e in view.EventsFrom(_heardTo))
        {
            switch (e)
            {
                case WordPassed { Topic: not Topic.Contacts } n:
                    Spread(view, n);
                    break;
                case WordPassed w when w.Channel != Channel.Siren:
                    var known = view.ContactsOf(w.Caller).FirstOrDefault(c => c.Subject == w.About);
                    // What he passes on may be a round or two old already, and saying it again does not make it new.
                    _net.Told(view.Round, view.Round - (known?.RoundsOld ?? 0) - (known?.How == LearnedBy.Body ? 3 : 0), w.Caller, w.About, w.Place, known?.Blur ?? 3, known?.Certainty ?? 55,
                        known is { How: LearnedBy.Sight or LearnedBy.BeingShot }, known?.Heading, w.Reached, w.Channel == Channel.Radio);
                    break;
                case NoiseHeard n when n.Noise is NoiseKind.Shot or NoiseKind.Blast:
                    var near = new List<int>();
                    foreach (var id in n.Listeners)
                    {
                        if (!_heads.TryGetValue(id, out var h) || view.Own.FirstOrDefault(s => s.Id == id) is not { } ears) continue;
                        var far = _lay.Metres(ears.Hex, n.Place) * (view.Field.BuildingAt(ears.Hex) == view.Field.BuildingAt(n.Place) ? 1 : 1.5);
                        if (!n.Friendly && _lay.Metres(ears.Hex, n.Place) < Model.NextDoor) h.CloseBy = (n.Place, view.Round);
                        if (far <= Model.FarShot || h.Duty == Role.Officer) near.Add(id);
                        else if (h.Heard is not { } before || view.Round > before.Round)
                        {
                            // All a far-off man has is a direction, and he is some way out even in that.
                            var out_ = 0.3 * far;
                            var at = n.Place.Point();
                            h.Heard = (new Point(at.X + (h.Luck.NextDouble() - 0.5) * out_, at.Z + (h.Luck.NextDouble() - 0.5) * out_).Hex(), out_, view.Round);
                            h.HeardSince = h.Heard is { } b && view.Round - b.Round <= 3 && h.HeardSince > 0 ? h.HeardSince : view.Round;
                        }
                    }

                    _net.HeardFight(view.Round, n.Place, n.Blur, near);
                    break;
                case NoiseHeard { Noise: NoiseKind.Pop, Friendly: false } pop:
                    // Smoke does not come out of nowhere. Whoever hears it knows that there is somebody behind it.
                    _net.HeardFight(view.Round, pop.Place, 5, pop.Listeners.Where(_heads.ContainsKey));
                    break;
                case AlarmRaised:
                    _net.Everyone(view.Round, view.Own.Where(s => s.InPlay).Select(s => s.Id));
                    break;
                case ReliefArrived r:
                    _net.Everyone(view.Round, r.Soldiers, withPlaces: true);
                    foreach (var id in r.Soldiers.Where(_heads.ContainsKey)) _heads[id].Dismounts = true;
                    break;
                case Hurt h when _heads.ContainsKey(h.Soldier):
                    var hit = view.Own.First(s => s.Id == h.Soldier).Hex;
                    _net.ShotOver(hit, view.Round, 34, Witnesses(view, hit));
                    break;
                case ShotGlimpsed g:
                    var struck = new Point(g.End.X, g.End.Z).Hex();
                    _net.ShotOver(struck, view.Round, 12, Witnesses(view, struck));
                    break;
                case RelaySilent silent:
                    _net.CoreMissed(silent.Noticed, view.Round, onAir: false);
                    Trace.Settle(view, $"the relay falls silent: {string.Join(", ", view.Own.Where(o => silent.Noticed.Contains(o.Id)).Select(o => o.Name))} notice that the core is out");
                    break;
                case SmokeGrew:
                    _net.Smoke();
                    break;
                case WentDown d:
                    if (_heads.ContainsKey(d.Soldier))
                    {
                        var place = view.Own.First(o => o.Id == d.Soldier).Hex;
                        var saw = view.Own.Where(s => s.InPlay && view.SawFall(s.Id, d.Soldier)).Select(s => s.Id).ToHashSet();
                        if (saw.Count > 0) _net.Stir();
                        _net.Fell(d.Soldier, place, view.Round, saw);
                        foreach (var id in saw.Where(id => _lay.Metres(view.Own.First(s => s.Id == id).Hex, place) < Model.NextDoor)) _heads[id].CloseBy = (place, view.Round);
                    }
                    else
                    {
                        var witnesses = _net.PlaceOf(d.Soldier) is { } there ? Witnesses(view, there) : new HashSet<int>();
                        if (d.By is { } by) witnesses.Add(by);
                        _net.Gone(d.Soldier, witnesses);
                    }

                    break;
            }
        }

        _heardTo = upTo;
    }

    /// <summary>What was said that is not about where somebody is.</summary>
    private void Spread(SideView view, WordPassed word)
    {
        var knowers = word.Reached.Append(word.Caller).ToList();
        var radio = word.Channel == Channel.Radio;
        switch (word.Topic)
        {
            case Topic.CoreGone:
                _net.CoreMissed(knowers, view.Round, radio);
                break;
            case Topic.ManDown when view.Own.Where(s => s.Down).OrderBy(s => _lay.Metres(s.Hex, word.Place)).FirstOrDefault() is { } man:
                _net.Fell(man.Id, word.Place, view.Round, knowers, radio);
                break;
            case Topic.Shooting:
                _net.HeardFight(view.Round, _lay.Near(word.Place.Point(), 6) ?? word.Place, _heads.TryGetValue(word.Caller, out var h) && h.Heard is { } heard ? heard.Blur : 13, knowers, radio);
                break;
            case Topic.Orders:
                _net.Ordered(word.Caller, word.Place, view.Round, word.Reached);
                break;
            case Topic.RollCall:
                CountThem(view, word);
                break;
            case Topic.GoAndSee:
                SetOut(view, word);
                break;
        }
    }

    /// <summary>
    /// Those still on their feet who saw something happen there: with their eyes that way, by the rules' own measure.
    /// </summary>
    private static HashSet<int> Witnesses(SideView view, Hex hex)
        => view.Own.Where(s => s.InPlay && (s.Hex == hex || view.LooksOn(s.Id, hex))).Select(s => s.Id).ToHashSet();

    /// <summary>
    /// As far as he knows the other is on his feet. That a comrade is down he knows when he has seen it, found him or been told, and not before: until
    /// then he waits for him, goes to relieve him, and finds him.
    /// </summary>
    private bool UpForAllHeKnows(Soldier me, Soldier other) => !other.Waiting && !other.Left && (other.InPlay || !_net.KnowsDown(me.Id, other.Id));

    private void NewTurn(SideView view, Soldier me, Head head)
    {
        head.Round = view.Round;
        head.Orders = head.Moves = 0;
        head.Bound = null;
        head.StartAp = me.Ap;
        if (_lay.Metres(head.WasAt, me.Hex) > 2.5) head.Busy = view.Round - 1;
        head.WasAt = me.Hex;
        head.Glance = view.Round % 3 == me.Id % 3 ? head.Luck.Next(-50, 50) : 0;
        head.Called = head.Pottered = head.Closed = false;
        head.Pending = null;
        head.Futile.Clear();
        if (me.Shaken) _net.Shaken(me.Id, view.Round);
        Look(view, me, head);
        MissTheCore(view, me);
        if (view.ContactsOf(me.Id).FirstOrDefault(c => c.How == LearnedBy.Sign || (c.How == LearnedBy.Sight && c.Rung >= Rung.Searching)) is { } sign) _net.FirstSign(me.Id, sign.Place);
        // He has come upon one of theirs lying there, and tells himself what that means.
        foreach (var man in view.Own.Where(s => s.Down && !_net.KnowsDown(me.Id, s.Id) && view.SawFall(me.Id, s.Id))) _net.Fell(man.Id, man.Hex, view.Round, new[] { me.Id });
        Relieve(view, me, head);
    }

    // ---- the ladder of what comes first ----

    /// <param name="Looks">Which way he will look at the end of his next turn, if nothing disturbs him. Only his habits at a post settle that.</param>
    private readonly record struct Act(Order Order, Activity Activity, string Reason, string Detail = "", double? Looks = null);

    private Act Next(SideView view, Soldier me, Head head)
    {
        var contacts = view.ContactsOf(me.Id).Where(c => c.Rung >= Rung.Suspicious).ToList();
        Weigh(view, me, head, contacts);
        var threats = contacts.Select(Threat.From).ToList();
        var errand = _net.For(view, me) ?? _net.Smoked(view, me) ?? _net.Darkened(view, me);
        Pace(Paced(view, me, head, contacts, errand));

        if (SquadBot.OutOfGas(view, me) is { } air) return new Act(air, Activity.FallingBack, "choking, getting out of the gas");
        if (me.Coughs) return End(Activity.TakingCover, "cannot get his breath");
        if (view.Pressing.Any(p => p.Soldier == me.Id && p.Kind == PressingKind.AtTheAlarm)) return End(Activity.CallingIn, "holding the alarm down");
        if (Stab(view, me, contacts) is { } stab) return stab;
        if (head.Dismounts && Dismount(view, me, head, threats) is { } down) return down;
        if (!contacts.Any(c => c.InView && c.Rung >= Rung.Alerted) || me.Ap >= 65)
            if (News(view, me, head) is { } news) return news;
        if (head.Mood == Mood.Fighting) return Fight(view, me, head, contacts, threats, errand);
        // What he has noticed himself goes before anything he was told, as long as he does not know what it is.
        if (head.Mood == Mood.Suspicious && errand is null or { Job: not Job.Alarm }) return LookAt(view, me, head, contacts);
        if (errand is not null) return Run(view, me, head, contacts, threats, errand);
        if (head.Heard is { } h && view.Round - h.Round <= 2 && head.Mood is Mood.Routine or Mood.Guarding or Mood.Suspicious && head.Duty != Role.Officer) return FarOff(view, me, head, h.Place);
        if (head.Mood is Mood.Routine or Mood.Guarding && GoAndSee(view, me, head) is { } there) return there;
        return head.Mood switch
        {
            Mood.Suspicious => LookAt(view, me, head, contacts),
            Mood.Searching => LookFor(view, me, head, contacts, threats),
            _ => Routine(view, me, head),
        };
    }

    /// <summary>
    /// On his round he walks, and looking for somebody too, for he wants to see and hear. He runs to give the alarm, as long as he is a good way off, and in a fight when they have him
    /// in sight anyway or he has to get out of their fire. Otherwise he goes under cover and at a walk: a run is quick, but it is heard, and no careful shot comes after it.
    /// </summary>
    private Gait Paced(SideView view, Soldier me, Head head, List<Contact> contacts, Errand? errand)
    {
        if (errand is { Job: Job.Alarm } || errand is { Job: Job.GuardCore } && _net.Smoked(view, me) is not null) return Gait.Run;
        var fight = head.Mood == Mood.Fighting || (errand is { Job: Job.CutOff } && _net.KnowsCoreGone(me.Id)) || (errand is not null && (view.Mission.AlarmRaised || me.Alertness == Alertness.Combat)) || contacts.Any(c => c.InView && c.Rung >= Rung.Alerted);
        if (!fight && errand is { Job: Job.Search or Job.Cover, Trouble: { } at } && _lay.Metres(me.Hex, at) > (me.Shaken ? Model.CreepsUpFrom : Model.RunsUpTo)) return Gait.Run;
        if (!fight) return Gait.Walk;
        if (errand is { } e && (_lay.Walk(me.Hex, e.Where) ?? 99) < Model.WalksUnder) return Gait.Walk;
        var seen = contacts.Any(c => c.InView);
        var underFire = contacts.Any(c => c.How == LearnedBy.BeingShot && c.RoundsOld <= 1) || head.CloseBy is { } bang && view.Round - bang.Round <= 1;
        var farOff = (errand?.Trouble ?? head.Trail?.Place) is not { } where || _lay.Metres(me.Hex, where) > Model.CreepsUpFrom;
        return seen || underFire || farOff ? Gait.Run : Gait.Walk;
    }

    private void Pace(Gait gait) => _mover.Pace = _fighter.Pace = gait;

    /// <summary>One of them is right beside him and does not know it, or has his back to him: no shot is as good as that.</summary>
    private static Act? Stab(SideView view, Soldier me, List<Contact> contacts)
    {
        foreach (var c in contacts.Where(c => c.InView && c.Place.DistanceTo(me.Hex) == 1))
            if (view.Plan(new KnifeOrder(c.Subject)) is { Allowed: true, Knife.Chance: > 0.7 } stab) return new Act(stab.Order, Activity.Fighting, "right behind him, with the knife");
        return null;
    }

    /// <summary>Settles what mood he is in, from what he holds on anybody.</summary>
    private void Weigh(SideView view, Soldier me, Head head, List<Contact> contacts)
    {
        var round = view.Round;
        void Be(Mood mood)
        {
            if (head.Mood == mood) return;
            head.Mood = mood;
            head.MoodSince = round;
        }

        var fresh = contacts.Where(c => c.Rung >= Rung.Alerted && c.How != LearnedBy.Told && (c.InView || c.RoundsOld <= 1)).ToList();
        var shotAt = contacts.Any(c => c.How == LearnedBy.BeingShot && c.RoundsOld <= 1);
        if (fresh.Count > 0 || shotAt)
        {
            var on = fresh.Concat(contacts).OrderByDescending(c => c.InView).ThenBy(c => c.RoundsOld).ThenByDescending(c => c.Certainty).First();
            head.Trail = (on.Subject, on.Place, on.Blur, round - on.RoundsOld);
            Be(Mood.Fighting);
            return;
        }

        // Whoever thinks it was nothing goes about his business.
        if (me.Alertness < Alertness.Alert)
        {
            head.Trail = null;
            if (head.Mood != Mood.Routine || me.Alertness == Alertness.Wary) Be(Mood.Guarding);
            return;
        }

        // Something more than what he already thought nothing of. What he was told and what shooting he heard is for whoever gives the orders, until he is alerted.
        var on2 = contacts.Where(c => !Forgotten(head, c, round) && c.RoundsOld <= Model.SearchRounds
                && (me.Alertness == Alertness.Combat || c.How != LearnedBy.Told && !(c.How == LearnedBy.Sound && _net.HeardFightBy(me.Id, c.Place, c.Blur)))
                // Shooting a long way off is a direction and not a man.
                && !(c.How == LearnedBy.Sound && c.Certainty < 50 && _lay.Metres(c.Place, me.Hex) > 22 && head.Heard is not null)
                // Somebody else's half-seen shape on the far side of the place is not his to stare at.
                && (c.How != LearnedBy.Told || c.Rung >= Rung.Searching || _lay.Metres(c.Place, me.Hex) < 25))
            .OrderByDescending(c => c.Certainty - c.RoundsOld * 8).FirstOrDefault();
        if (on2 is not null)
        {
            head.Trail = (on2.Subject, on2.Place, on2.Blur, round - on2.RoundsOld);
            Be(me.Alertness == Alertness.Combat ? Mood.Searching : Mood.Suspicious);
            return;
        }

        if (head.Mood is Mood.Fighting or Mood.Searching && head.Trail is { } t && round - t.Round <= Model.SearchRounds)
        {
            Be(Mood.Searching);
            return;
        }

        if (head.Mood != Mood.Routine || me.Alertness >= Alertness.Wary) Be(Mood.Guarding);
    }

    private bool Forgotten(Head head, Contact c, int round)
        => head.Dismissed.TryGetValue(c.Subject, out var d) && !c.InView
           && c.Certainty <= d.Certainty + 6 && (_lay.Metres(c.Place, d.Place) < 5 || c.RoundsOld >= round - d.Round);

    /// <summary>
    /// Whether the core is gone is only known to somebody who can see the stand it was on. The others go on guarding an empty room until he
    /// has told them, and if he is stopped before that, until one of them looks for himself.
    /// </summary>
    private void MissTheCore(SideView view, Soldier me)
    {
        if (_net.KnowsCoreGone(me.Id) || _net.Core is not { } core || view.Mission.Core == CoreState.InPlace) return;
        if (_lay.Metres(me.Hex, core) > 14 || _lay.Exposure(me.Hex, me.Stance, core, Stance.Standing) < 0.2) return;
        if (Bearing.Of(me.Hex, core) is { } b && Bearing.Apart(b, me.Facing) > 90) return;
        _net.CoreMissed(new[] { me.Id }, view.Round, onAir: false);
        Trace.Settle(view, $"{me.Name} sees that the core is gone");
    }

    /// <summary>Marks the ground he can see properly from here as looked at.</summary>
    private void Look(SideView view, Soldier me, Head head)
    {
        if (head.Mood is not (Mood.Searching or Mood.Fighting) && !_net.Knows(me.Id)) return;
        var from = me.Hex.Point();
        _net.Clear(Lay.Around(me.Hex, 15).Where(h => _lay.Field.CanStand(h) && _lay.HasCover(h)
            && (Bearing.Of(from, h.Point()) is not { } b || Bearing.Apart(b, me.Facing) <= 70)
            && _lay.Exposure(me.Hex, me.Stance, h, Stance.Crouching) > 0.35), view.Round, Mates(view, me).Where(m => _lay.Metres(m.Hex, me.Hex) < 12).Select(m => m.Id).Append(me.Id).ToList());
    }

    // ---- small tools ----

    private IReadOnlyList<Soldier> Mates(SideView view, Soldier me) => view.Own.Where(s => s.InPlay && s.Id != me.Id).ToList();

    private static bool Can(SideView view, Order order) => view.Plan(order).Allowed;

    private double Towards(Soldier me, Hex hex) => Bearing.Of(me.Hex, hex) ?? me.Facing;

    /// <summary>Turns that way, or if he is as good as looking there already, stops for this turn.</summary>
    private static Act Face(SideView view, Soldier me, double bearing, Activity activity, string reason)
        => Bearing.Apart(me.Facing, bearing) > 10 && Can(view, new TurnOrder(bearing)) ? new Act(new TurnOrder(bearing), activity, reason) : End(activity, reason);

    private static Act End(Activity activity, string reason, string detail = "") => new(new EndTurnOrder(), activity, reason, detail);

    /// <summary>Gets down behind something, fills his magazine, points himself the right way and stops for this turn.</summary>
    private Act Settle(SideView view, Soldier me, Head head, IReadOnlyList<Threat> threats, double bearing, Activity activity, string reason, bool hold, double width = 90, Stance? stance = null)
    {
        if (!head.Closed)
        {
            head.Closed = true;
            var low = Fighter.RoundsReady(me) * 2 <= (me.Weapon.Magazine > 0 ? me.Weapon.Magazine : 4);
            if (low && !threats.Any(t => t.Shootable) && Can(view, new ReadyWeaponOrder())) return Again(head, new ReadyWeaponOrder(), activity, reason);
        }

        var want = stance ?? (threats.Count > 0 && _fighter.Danger(me.Hex, Stance.Crouching, threats) < _fighter.Danger(me.Hex, Stance.Standing, threats) - 0.7
            ? Stance.Crouching
            : threats.Count > 0 && _lay.HasCover(me.Hex) && !hold ? Stance.Crouching : me.Stance);
        // Down behind a wall he watches the wall.
        if (hold && want == Stance.Crouching && (double)me.HitPoints / me.Stats.HitPoints >= Model.FallBackAt && threats.Where(t => t.Fresh).OrderByDescending(t => t.Credence).Cast<Threat?>().FirstOrDefault() is { } there
            && _lay.Exposure(me.Hex, Stance.Crouching, there.At, Stance.Standing) < 0.1 && _lay.Exposure(me.Hex, Stance.Standing, there.At, Stance.Standing) > 0.2) want = Stance.Standing;
        if (want != me.Stance && Can(view, new StanceOrder(want))) return new Act(new StanceOrder(want), activity, reason);

        // There is nothing to see in the middle of a cloud. Somebody will come out at one side of it.
        if (hold && !threats.Any(t => t.Shootable) && Screen.Edge(view.Field, me, bearing) is { } edge)
        {
            (bearing, width) = (edge, Math.Min(width, 90));
            if (!reason.Contains("smoke", StringComparison.Ordinal)) reason += ", watching the edge of the smoke";
        }

        if (hold && Fighter.RoundsReady(me) > 0)
        {
            var arc = new OverwatchOrder(bearing, width);
            var plan = view.Plan(arc);
            if (plan.Allowed && plan.BankAfter >= me.Stats.Costs.Shot(me.Weapon.Modes[0].Ap)) return new Act(arc, activity, reason);
        }

        if (Bearing.Apart(me.Facing, bearing) > 12 && Can(view, new TurnOrder(bearing))) return new Act(new TurnOrder(bearing), activity, reason);
        return End(activity, reason);
    }

    private static Act Again(Head head, Order order, Activity activity, string reason)
    {
        head.Closed = false;
        return new Act(order, activity, reason);
    }

    /// <summary>Tells the side about the one he is surest of, if that is news.</summary>
    private Act? CallIn(SideView view, Soldier me, Head head, Contact c)
    {
        // Whoever is near enough hears it from him first: it takes no time, and wakes them as no handset does.
        if (head.ShoutedAt != view.Round && me.Alertness == Alertness.Combat && Mates(view, me).Any(m => m.Alertness < Alertness.Combat && _lay.Metres(m.Hex, me.Hex) <= RuleBook.Default.Talk.ShoutMetres))
        {
            head.ShoutedAt = view.Round;
            var shout = new CallOrder(Channel.Shout);
            if (Can(view, shout)) return new Act(shout, Activity.CallingIn, $"shouting: somebody {_marks.Of(c.Place)}");
        }

        if (head.Called || !_net.Stale(c.Subject, c.Place, view.Round, me.Id)) return null;
        head.Called = true;
        var order = new CallOrder(Channel.Radio);
        if (!Can(view, order)) return null;
        return new Act(order, Activity.CallingIn, c.How == LearnedBy.Body ? $"calling it in: a man down {_marks.Of(c.Place)}" : $"calling it in: somebody {_marks.Of(c.Place)}");
    }

    /// <summary>
    /// What he knows and the others may not, one thing at a time and once: the core, a man down, orders if they are his to give, and what
    /// that shooting is if nobody has said. It costs him the points and the noise of a call, and if he cannot make it nobody hears.
    /// </summary>
    private Act? News(SideView view, Soldier me, Head head)
    {
        var round = view.Round;
        Act? Say(Topic topic, Hex place, string words, IReadOnlyList<OrderSaid>? says = null)
        {
            if (head.Spoke.TryGetValue(topic, out var last) && last.Round == round) return null;
            foreach (var channel in new[] { Channel.Radio, Channel.Shout })
            {
                // Said once at the top of his voice is enough for those who could hear it.
                if (channel == Channel.Shout && head.Spoke.TryGetValue(topic, out var before) && before.Place == place && round - before.Round < 4) continue;
                var order = new CallOrder(channel, null, topic, place) { Says = says ?? Array.Empty<OrderSaid>() };
                if (!Can(view, order)) continue;
                head.Spoke[topic] = (round, place);
                return Again(head, order, Activity.CallingIn, words);
            }

            return null;
        }

        if (_net.CoreUntold(me.Id) && _net.Core is { } core && Say(Topic.CoreGone, core, view.Mission.PowerCut ? "calling it in: the stand is empty, the core is gone" : "calling it in: the relay is silent, the core is gone") is { } gone) return gone;
        if (_net.Untold(me.Id, round) is { } loss && Say(Topic.ManDown, loss.Hex, $"calling it in: {view.Own.First(s => s.Id == loss.Soldier).Name} is down {_marks.Of(loss.Hex)}") is { } down) return down;
        if (_net.OrdersDue(me, round) is { } trouble && Say(Topic.Orders, trouble, _net.KnowsCoreGone(me.Id) ? $"giving orders: the core is gone, last heard of them {_marks.Of(trouble)}, to the ways out" : $"giving orders: they are {_marks.Of(trouble)}", _net.WhatHeSays(view, me, trouble)) is { } orders) return orders;
        if (head.Heard is { } h && head.HeardSince < round && round - h.Round <= 2 && head.KitLeft == 0 && _net.About(me.Id) is null)
            return Say(Topic.Shooting, h.Place, $"asking on the radio what the shooting is {_marks.Of(h.Place)}");
        return null;
    }

    /// <summary>
    /// The first thing anybody does who has just been set down on a road in the middle of a fight: get behind something that is between him
    /// and them. Only then does he look for somebody to shoot at.
    /// </summary>
    private Act? Dismount(SideView view, Soldier me, Head head, List<Threat> threats)
    {
        head.Dismounts = false;
        var eyes = _net.Eyes(view.Round, threats, me.Id);
        double Bare(Hex h) => eyes.Count > 0 ? eyes.Sum(e => _fighter.Danger(h, Stance.Crouching, e)) : 0;
        var here = Bare(me.Hex);
        if (_lay.HasCover(me.Hex) && here < 1) return null;
        var taken = Mates(view, me).Select(m => m.Hex).ToHashSet();
        var best = view.Reach(me, _mover.Pace, me.Ap - 8).All.Where(r => r.Hex != me.Hex && _lay.HasCover(r.Hex) && taken.All(m => _lay.Metres(m, r.Hex) > 1.9))
            .Select(r => (r.Hex, Price: Bare(r.Hex) * 2 + r.Cost * 0.03)).OrderBy(x => x.Price).FirstOrDefault();
        if (best.Hex == default || best.Price > here * 2 + 4) return Screen.Between(view, _lay, me, eyes) is { } smoke ? Again(head, smoke, Activity.TakingCover, "nothing to get behind, throwing smoke") : null;
        head.Moves++;
        var run = new MoveOrder(best.Hex, _mover.Pace);
        return Can(view, run) ? Again(head, run, Activity.TakingCover, "off the transport and behind something") : null;
    }
}
