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
    }

    public Order Decide(SideView view, Soldier me)
    {
        Wake(view);
        Listen(view);
        var head = _heads[me.Id];
        if (head.Round != view.Round) NewTurn(view, me, head);

        // The reason was declared last time; now do it.
        if (head.Pending is { } ready)
        {
            head.Pending = null;
            Trace.Think(view, me, head.Mood.ToString(), ready.Order, ready.Reason, ready.Detail);
            return ready.Order;
        }

        var act = ++head.Orders > 12 ? new Act(new EndTurnOrder(), me.Activity, me.Reason) : Next(view, me, head);
        if (head.Said != (act.Activity, act.Reason) && act.Reason.Length > 0)
        {
            head.Said = (act.Activity, act.Reason);
            head.Pending = (act.Order, act.Activity, act.Reason, act.Detail);
            return new DeclareOrder(act.Activity, act.Reason);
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
            _fighter = new Fighter(_lay, Model);
            _mover = new Mover(_lay, _fighter);
            _marks = new Landmarks(view.Field);
            _net = new Net(Model, _lay, _fighter, _marks, Trace, _seed)
            {
                Mover = _mover,
                DutyOf = id => _heads.TryGetValue(id, out var h) ? h.Duty : Role.Trooper,
                HomeOf = id => _heads.TryGetValue(id, out var h) ? h.Home : default,
                Core = view.Field.Site.Places.Where(p => p.Kind == PlaceKind.Objective).Select(p => _lay.Near(p.At)).FirstOrDefault(),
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
                case WordPassed w when w.Channel != Channel.Siren:
                    var known = view.ContactsOf(w.Caller).FirstOrDefault(c => c.Subject == w.About);
                    // What he passes on may be a round or two old already, and saying it again does not make it new.
                    _net.Told(view.Round, view.Round - (known?.RoundsOld ?? 0) - (known?.How == LearnedBy.Body ? 3 : 0), w.Caller, w.About, w.Place, known?.Blur ?? 3, known?.Certainty ?? 55,
                        known is { How: LearnedBy.Sight or LearnedBy.BeingShot }, known?.Heading, w.Reached);
                    break;
                case NoiseHeard n when n.Noise is NoiseKind.Shot or NoiseKind.Blast:
                    var near = new List<int>();
                    foreach (var id in n.Listeners)
                    {
                        if (!_heads.TryGetValue(id, out var h) || view.Own.FirstOrDefault(s => s.Id == id) is not { } ears) continue;
                        var far = _lay.Metres(ears.Hex, n.Place) * (view.Field.BuildingAt(ears.Hex) == view.Field.BuildingAt(n.Place) ? 1 : 1.5);
                        if (far <= Model.FarShot) near.Add(id);
                        else if (h.Heard is not { } before || view.Round > before.Round)
                        {
                            // All a far-off man has is a direction, and he is some way out even in that.
                            var out_ = 0.3 * far;
                            var at = n.Place.Point();
                            h.Heard = (new Point(at.X + (h.Luck.NextDouble() - 0.5) * out_, at.Z + (h.Luck.NextDouble() - 0.5) * out_).Hex(), out_, view.Round);
                            h.HeardSince = h.Heard is { } b && view.Round - b.Round <= 3 && h.HeardSince > 0 ? h.HeardSince : view.Round;
                        }
                    }

                    if (near.Count > 0) _net.HeardFight(view.Round, n.Place, n.Blur, near);
                    else _net.Rumour(view.Round, n.Place, 0.3 * 45);
                    break;
                case AlarmRaised:
                    _net.Everyone(view.Round, view.Own.Where(s => s.InPlay).Select(s => s.Id));
                    break;
                case ReliefArrived r:
                    _net.Everyone(view.Round, r.Soldiers, withPlaces: true);
                    break;
                case Hurt h when _heads.ContainsKey(h.Soldier):
                    var hit = view.Own.First(s => s.Id == h.Soldier).Hex;
                    if (Witnessed(view, hit)) _net.ShotOver(hit, view.Round, 34);
                    break;
                case ShotGlimpsed g:
                    if (Witnessed(view, new Point(g.End.X, g.End.Z).Hex())) _net.ShotOver(new Point(g.End.X, g.End.Z).Hex(), view.Round, 12);
                    break;
                case WentDown d:
                    if (_heads.TryGetValue(d.Soldier, out var fallen))
                    {
                        _net.Stir();
                        var place = view.Own.First(o => o.Id == d.Soldier).Hex;
                        if (Noticed(view, place)) _net.Fell(place, view.Round);
                        // The ones who see their officer drop are as shaken as by the first shot.
                        if (fallen.Duty == Role.Officer)
                            foreach (var m in view.Own.Where(s => s.InPlay && _lay.Metres(s.Hex, view.Own.First(o => o.Id == d.Soldier).Hex) < 25)) _heads[m.Id].HadHisFright = false;
                    }
                    else _net.Gone(d.Soldier);
                    break;
            }
        }

        _heardTo = upTo;
    }

    /// <summary>
    /// Whether the others know that somebody fell there: they saw it, or were close enough to hear him go down. What nobody saw or heard
    /// they find out from the body.
    /// </summary>
    private bool Noticed(SideView view, Hex hex) => Witnessed(view, hex) || view.Own.Any(s => s.InPlay && _lay.Metres(s.Hex, hex) < 13);

    /// <summary>Whether anybody still on his feet was where he could see something happen there.</summary>
    private bool Witnessed(SideView view, Hex hex)
        => view.Own.Any(s => s.InPlay && (s.Hex == hex || (_lay.Metres(s.Hex, hex) < 40 && _lay.Field.CanStand(hex) && _lay.Exposure(s.Hex, Stance.Standing, hex, Stance.Standing) > 0.2)));

    private void NewTurn(SideView view, Soldier me, Head head)
    {
        head.Round = view.Round;
        head.Orders = head.Moves = head.Frozen = 0;
        head.StartAp = me.Ap;
        head.Glance = view.Round % 3 == me.Id % 3 ? head.Luck.Next(-50, 50) : 0;
        head.Called = head.Pottered = head.Closed = head.WordToMate = false;
        head.Pending = null;
        head.Futile.Clear();
        Look(view, me, head);
        MissTheCore(view, me);
        // He has come upon one of theirs lying there, and tells himself what that means.
        if (view.ContactsOf(me.Id).FirstOrDefault(c => c.How == LearnedBy.Body && c.RoundsOld <= 1) is { } body) _net.Fell(body.Place, view.Round);
        _net.RollCall(view);
        Relieve(view, me, head);
    }

    // ---- the ladder of what comes first ----

    private readonly record struct Act(Order Order, Activity Activity, string Reason, string Detail = "");

    private Act Next(SideView view, Soldier me, Head head)
    {
        var contacts = view.ContactsOf(me.Id).Where(c => c.Rung >= Rung.Suspicious).ToList();
        Weigh(view, me, head, contacts);
        var threats = contacts.Select(Threat.From).ToList();
        var errand = _net.For(view, me);

        if (head.Mood == Mood.Fighting) return Fight(view, me, head, contacts, threats, errand);
        if (errand is not null) return Run(view, me, head, contacts, threats, errand);
        if (head.Heard is { } h && view.Round - h.Round <= 2 && head.Mood is Mood.Routine or Mood.Guarding or Mood.Suspicious && head.Duty != Role.Officer) return FarOff(view, me, head, h.Place);
        return head.Mood switch
        {
            Mood.Suspicious => LookAt(view, me, head, contacts),
            Mood.Searching => LookFor(view, me, head, contacts, threats),
            _ => Routine(view, me, head),
        };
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

        // Something more than what he already thought nothing of.
        var on2 = contacts.Where(c => !Forgotten(head, c, round) && c.RoundsOld <= Model.SearchRounds
                // Shooting a long way off is a direction and not a man.
                && !(c.How == LearnedBy.Sound && c.Certainty < 50 && _lay.Metres(c.Place, me.Hex) > 22 && head.Heard is not null)
                // Somebody else's half-seen shape on the far side of the place is not his to stare at.
                && (c.How != LearnedBy.Told || c.Rung >= Rung.Searching || _lay.Metres(c.Place, me.Hex) < 25))
            .OrderByDescending(c => c.Certainty - c.RoundsOld * 8).FirstOrDefault();
        if (on2 is not null)
        {
            head.Trail = (on2.Subject, on2.Place, on2.Blur, round - on2.RoundsOld);
            var sure = on2.Rung >= Rung.Searching || (head.Mood is Mood.Searching or Mood.Fighting && on2.Certainty >= 25)
                       || (head.Mood == Mood.Suspicious && round - head.MoodSince >= Model.LookRounds && on2.Certainty >= Model.GoAndLookAt);
            Be(sure ? Mood.Searching : Mood.Suspicious);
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
    /// Whether the core is gone is only known to somebody who can see the stand it was on; he says so on the radio, and from then on they
    /// are after whoever has it rather than guarding an empty room.
    /// </summary>
    private void MissTheCore(SideView view, Soldier me)
    {
        if (_net.CoreGone || _net.Core is not { } core || view.Mission.Core == CoreState.InPlace) return;
        if (_lay.Metres(me.Hex, core) > 14 || _lay.Exposure(me.Hex, me.Stance, core, Stance.Standing) < 0.2) return;
        if (Bearing.Of(me.Hex, core) is { } b && Bearing.Apart(b, me.Facing) > 90) return;
        _net.CoreGone = true;
        _net.Stir();
        Trace.Settle(view, $"{me.Name} sees that the core is gone");
    }

    /// <summary>Marks the ground he can see properly from here as looked at.</summary>
    private void Look(SideView view, Soldier me, Head head)
    {
        if (head.Mood is not (Mood.Searching or Mood.Fighting) && !_net.Knows(me.Id)) return;
        var from = me.Hex.Point();
        _net.Clear(Lay.Around(me.Hex, 15).Where(h => _lay.Field.CanStand(h) && _lay.HasCover(h)
            && (Bearing.Of(from, h.Point()) is not { } b || Bearing.Apart(b, me.Facing) <= 70)
            && _lay.Exposure(me.Hex, me.Stance, h, Stance.Crouching) > 0.35), view.Round);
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
        if (want != me.Stance && Can(view, new StanceOrder(want))) return new Act(new StanceOrder(want), activity, reason);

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
        if (head.Called || !_net.Stale(c.Subject, c.Place, view.Round)) return null;
        head.Called = true;
        var order = new CallOrder(Channel.Radio);
        if (!Can(view, order)) return null;
        return new Act(order, Activity.CallingIn, c.How == LearnedBy.Body ? $"calling it in: a man down {_marks.Of(c.Place)}" : $"calling it in: somebody {_marks.Of(c.Place)}");
    }
}
