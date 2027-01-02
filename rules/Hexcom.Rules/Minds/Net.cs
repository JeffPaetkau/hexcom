using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Minds;

/// <summary>A thing somebody told the others, or that several of them heard.</summary>
/// <param name="Subject">Whom it is about, or below nought for shooting nobody has put a name to.</param>
internal sealed class Report
{
    public int Subject;
    public Hex Place;
    public double Blur;
    public int Round;
    public int By;
    public bool Seen;
    public double Certainty;
    public double? Heading;

    /// <summary>It went out by radio, so anybody asking on the way in would be told it.</summary>
    public bool OnAir;
    public readonly HashSet<int> KnownBy = new();
}

/// <summary>
/// What passes for command: who has been told what, and what each of those people should therefore be doing. It works only from words that
/// actually reached somebody and from noises they actually heard, so a man nobody told gets no errand, and a dead man's sighting that he
/// never called in is not in it.
/// </summary>
internal sealed partial class Net
{
    private readonly MindModel _model;
    private readonly Lay _lay;
    private readonly Fighter _fighter;
    private readonly Landmarks _marks;
    private readonly Trace _trace;
    private readonly Dictionary<int, Report> _reports = new();
    private readonly Dictionary<int, int> _knowSince = new();
    private readonly Dictionary<int, Errand> _errands = new();
    private readonly Dictionary<string, FlankPlan> _flanks = new();
    private readonly Dictionary<int, (Hex Hex, int Round)> _spots = new();
    private readonly Random _luck;
    private bool _dirty = true;
    private int _settled = -1;
    private readonly Dictionary<int, int> _pursuit = new();

    private sealed class FlankPlan
    {
        public Hex Trouble, Form;
        public int Since, FirstThere = -1;
        public bool In;

        /// <summary>There is no way round that does not show them to somebody.</summary>
        public bool NoWay;
        public readonly HashSet<int> Men = new();
    }

    public Net(MindModel model, Lay lay, Fighter fighter, Landmarks marks, Trace trace, int seed)
    {
        (_model, _lay, _fighter, _marks, _trace) = (model, lay, fighter, marks, trace);
        _luck = new Random(seed * 31 + 5);
    }

    public Hex? Core { get; set; }

    /// <summary>Whether a post is with the core: near it and under the same roof, not on the other side of the wall.</summary>
    public bool AtCore(Hex post) => Core is { } core && _lay.Metres(post, core) < 6 && _lay.Field.BuildingAt(post) == _lay.Field.BuildingAt(core);

    public IReadOnlyList<(string Id, Hex Hex)> Panels { get; set; } = Array.Empty<(string, Hex)>();

    public Func<int, Hex> HomeOf { get; set; } = _ => default;

    /// <summary>What somebody is doing tonight, which is not always what he came as: sentries are relieved.</summary>
    public Func<int, Role> DutyOf { get; set; } = _ => Role.Trooper;

    public required Mover Mover { get; init; }

    public bool Knows(int soldier) => _knowSince.ContainsKey(soldier);

    public int KnownSince(int soldier) => _knowSince.TryGetValue(soldier, out var r) ? r : int.MaxValue;

    public IEnumerable<Report> Reports => _reports.Values;

    /// <summary>Whether, as far as he knows, the others have yet to be told of somebody being about there.</summary>
    public bool Stale(int subject, Hex place, int round, int caller)
        => !_reports.TryGetValue(subject, out var r) || !r.KnownBy.Contains(caller) || (_lay.Metres(r.Place, place) > 7 && round > r.Round) || round - r.Round >= 3;

    public Report? About(int soldier)
        => _reports.Values.Where(r => r.KnownBy.Contains(soldier)).OrderByDescending(r => r.Round * 100 - r.Blur + (r.Seen ? 20 : 0)).FirstOrDefault();

    // ---- what comes in ----

    public void Told(int round, int confirmed, int caller, int subject, Hex place, double blur, double certainty, bool seen, double? heading, IEnumerable<int> reached, bool onAir)
    {
        // "Something moved over there" is not trouble yet: those who were nudged have it on their own minds, and that is all.
        if (certainty < _model.WorthTelling) return;
        if (!_reports.TryGetValue(subject, out var r)) _reports[subject] = r = new Report { Subject = subject };
        // A squadmate's vaguer word does not wipe out a better one of the same round.
        if (r.KnownBy.Count == 0 || confirmed > r.Round || (confirmed == r.Round && r.Blur >= blur))
        {
            r.Place = place;
            r.Blur = blur;
            r.Seen = seen;
            r.Heading = heading ?? r.Heading;
        }

        r.Certainty = r.Round < confirmed ? certainty : Math.Max(r.Certainty, certainty);

        r.Round = Math.Max(r.Round, confirmed);
        r.By = caller;
        r.OnAir |= onAir;
        // Somebody asking where they are is no news.
        if (onAir && seen && caller != InCharge) _words++;
        r.KnownBy.Add(caller);
        Learn(caller, round);
        FirstSign(caller, place);
        foreach (var id in reached)
        {
            FirstSign(id, place);
            r.KnownBy.Add(id);
            Learn(id, round);
        }

        _dirty = true;
    }

    /// <summary>The siren, or a relief team told on the way in.</summary>
    public void Everyone(int round, IEnumerable<int> all, bool withPlaces = false)
    {
        foreach (var id in all)
        {
            Learn(id, round);
            if (withPlaces)
            {
                foreach (var r in _reports.Values.Where(r => r.OnAir)) r.KnownBy.Add(id);
                foreach (var l in _losses.Where(l => l.OnAir)) l.KnownBy.Add(id);
                if (!_coreOnAir) continue;
                _coreGone.Add(id);
                _roadside.Add(id);
            }
        }

        _dirty = true;
    }

    public Hex? PlaceOf(int subject) => _reports.TryGetValue(subject, out var r) ? r.Place : null;

    /// <summary>These saw one of them go down. Anybody else goes on looking for him until it grows old.</summary>
    public void Gone(int subject, IEnumerable<int> witnesses)
    {
        if (!_reports.TryGetValue(subject, out var r)) return;
        r.KnownBy.ExceptWith(witnesses);
        if (r.KnownBy.Count == 0) _reports.Remove(subject);
        _dirty = true;
    }

    public void Stir() => _dirty = true;

    private void Learn(int id, int round) => _knowSince.TryAdd(id, round);

    /// <summary>
    /// Everybody a soldier has been told of or knows of who may still be looking, as eyes to keep out of sight of. Somebody who was behind a
    /// rock last round is taken to be behind it still.
    /// </summary>
    public List<Threat> Eyes(int round, IEnumerable<Threat> own, int soldier)
    {
        var eyes = own.Select(t => t with { Credence = t.Fresh ? Math.Max(t.Credence, 0.7) : t.Credence }).ToList();
        foreach (var r in _reports.Values.Where(r => round - r.Round <= 3 && r.Certainty >= _model.WorthTelling && r.KnownBy.Contains(soldier)))
            if (eyes.All(e => e.Id != r.Subject && _lay.Metres(e.At, r.Place) > 3))
                eyes.Add(new Threat(r.Subject, _lay.Near(r.Place.Point(), 4) ?? r.Place, r.Blur, Stance.Standing, 0.8 - 0.15 * (round - r.Round), round - r.Round <= 1, false, r.Certainty, r.Heading));
        return eyes;
    }

    /// <summary>Whether it is his turn to move while the others of his team watch. They go by turns, round about.</summary>
    public bool HisBound(Soldier me, int round)
    {
        var plan = _flanks.Values.FirstOrDefault(p => p.Men.Contains(me.Id));
        if (plan is null) return true;
        var up = plan.Men.Where(i => !KnowsDown(me.Id, i)).OrderBy(i => i).ToList();
        return up.Count < 2 || up.IndexOf(me.Id) % 2 == (round - plan.Since) % 2;
    }

    public Soldier? Partner(SideView view, Soldier me)
        => _flanks.Values.FirstOrDefault(p => p.Men.Contains(me.Id)) is { } plan
            ? view.Own.Where(s => s.InPlay && s.Id != me.Id && plan.Men.Contains(s.Id)).OrderBy(s => _lay.Metres(s.Hex, me.Hex)).FirstOrDefault() : null;

    /// <summary>
    /// The next place worth looking: near where he was last known, outwards as time goes by, out of sight, not looked at yet and not where
    /// somebody else is already going.
    /// </summary>
    public Hex? NextSpot(Soldier me, Hex last, double blur, int age, Func<Hex, bool>? allowed = null)
    {
        var round = _settled;
        var reach = Math.Min(_model.SearchReach, 5 + blur * 0.6 + _model.FugitiveSpeed * (age + 0.5));
        var walk = _lay.Flood(me.Hex);
        // Only of those who have said so lately: one who fell on his way, or gave it up, keeps nobody from looking there.
        var others = _spots.Where(s => s.Key != me.Id && round - s.Value.Round <= 1 && _where.TryGetValue(s.Key, out var at) && _lay.Metres(at, me.Hex) < 25).Select(s => s.Value.Hex).ToList();
        Hex? best = null;
        var least = double.MaxValue;
        foreach (var h in Lay.Around(last, (int)Math.Ceiling(reach)))
        {
            var away = _lay.Metres(last, h);
            if (away > reach || !_lay.Field.CanStand(h) || !_lay.HasCover(h) || IsClear(h, round) || !walk.Reaches(h) || Trap(h, round)) continue;
            var ap = walk[h];
            if (allowed is not null && !allowed(h)) continue;
            var price = away * 0.8 + ap / 5 * 0.35 + Fighter.Luck(me.Id * 31 + round / 2, h) * 3;
            foreach (var o in others)
                if (_lay.Metres(o, h) < 9) price += 12;
            if (price < least) (least, best) = (price, h);
        }

        if (best is { } b) _spots[me.Id] = (b, round);
        else _spots.Remove(me.Id);
        return best;
    }

    /// <summary>He is still on his way there.</summary>
    public void GoesTo(int soldier, Hex spot, int round) => _spots[soldier] = (spot, round);

    // ---- who does what ----

    /// <summary>What he has been told to do, or would do by the drill for what he knows. Nothing, if he knows of no trouble.</summary>
    /// <summary>What he does whose job is the core: he stays close by it, and looks to the side the smoke is on when there is any.</summary>
    /// <remarks>Smoke can come before anything else is known of anybody.</remarks>
    private Errand CoreErrand(SideView view, Soldier keeper, Hex core)
        => new(Job.GuardCore, CoreWatch(core), _known.TryGetValue(keeper.Id, out var fronts) ? Nearest(fronts, core) : null, null, SmokeBy(view) is null ? "staying with the core" : "smoke near the core, staying close by it");

    /// <summary>Where they know of smoke close enough to the core for somebody to come for it that way.</summary>
    public Hex? SmokeBy(SideView view)
        => !_model.KeepsCoreInSmoke || Core is not { } core ? null
            : view.Field.Clouds.Select(c => c.Centre.Plan.Hex()).Where(h => _lay.Metres(h, core) < 14).OrderBy(h => _lay.Metres(h, core)).Cast<Hex?>().FirstOrDefault();

    /// <summary>There is smoke by the core, and it is his to look after: no word of trouble is needed for that.</summary>
    public Errand? Smoked(SideView view, Soldier me)
        => Core is { } core && AtCore(HomeOf(me.Id)) && DutyOf(me.Id) is not Role.Officer && !KnowsCoreGone(me.Id) && _lay.Metres(me.Hex, core) < 30 && SmokeBy(view) is not null
            ? CoreErrand(view, me, core) : null;

    /// <summary>Who has gone to look to the core since the lights went out.</summary>
    private int? _looksToCore;

    /// <summary>
    /// With the lights the hum of the relay goes, so that nobody can hear any more whether the core is still there. Somebody has to go and see: whoever should be with it, or else the
    /// nearest. He stays there, and if the stand is empty he says so.
    /// </summary>
    private Soldier? InTheDark(SideView view)
    {
        if (!view.Mission.PowerCut || Core is not { } core) return null;
        var can = view.Own.Where(s => s.InPlay && !s.Waiting && DutyOf(s.Id) is not (Role.Officer or Role.Watchman) && !KnowsCoreGone(s.Id)).ToList();
        var goes = can.FirstOrDefault(s => s.Id == _looksToCore) ?? can.OrderBy(s => AtCore(HomeOf(s.Id)) ? 0 : 1).ThenBy(s => _lay.Walk(s.Hex, core) ?? 999).ThenBy(s => s.Id).FirstOrDefault(s => (_lay.Walk(s.Hex, core) ?? 999) < 60);
        _looksToCore = goes?.Id;
        return goes;
    }

    /// <summary>The lights are out, and it is he who goes to look to the core: no word of trouble is needed for that either.</summary>
    public Errand? Darkened(SideView view, Soldier me)
        => Core is { } core && InTheDark(view)?.Id == me.Id ? CoreErrand(view, me, core) with { Why = "the lights are out, looking to the core" } : null;

    /// <summary>Smoke has come up, or cleared: what they were told may not hold any more.</summary>
    public void Smoke() => _dirty = true;

    public Errand? For(SideView view, Soldier me)
    {
        if (!Knows(me.Id)) return null;
        if (_dirty || _settled != view.Round) Settle(view);
        return _errands.TryGetValue(me.Id, out var e) ? e : null;
    }

    private void Settle(SideView view)
    {
        _dirty = false;
        _settled = view.Round;
        _alarmUp = view.Mission.AlarmRaised;
        _errands.Clear();
        var round = view.Round;
        var people = view.Own.Where(s => s.InPlay && Knows(s.Id)).ToList();
        _where.Clear();
        foreach (var s in view.Own) _where[s.Id] = s.Hex;
        _known.Clear();
        _hot.Clear();
        if (people.Count == 0) return;

        // Each has his own picture of it, from what has reached him. The one put together from all of them is only for telling places apart.
        var live = _reports.Values.Where(r => round - r.Round <= _model.SearchRounds && r.KnownBy.Count > 0).ToList();
        foreach (var p in people)
        {
            var own = _known[p.Id] = Fronts(live.Where(r => r.KnownBy.Contains(p.Id)).ToList(), round, p.Id);
            // As long as he has one of them in his sights, or hears that somebody has, it is a fight; after that it is a chase.
            if (own.Any(f => f.Age == 0) || view.ContactsOf(p.Id).Any(c => c.InView) || (own.Count > 0 && _losses.Any(l => l.KnownBy.Contains(p.Id) && round - l.Round <= 1))) _hot.Add(p.Id);
            if (_hot.Contains(p.Id)) _pursuit[p.Id] = round;
            if (view.ContactsOf(p.Id).Any(c => c.InView && c.Rung >= Rung.Alerted)) _saw[p.Id] = round;
            else if (_hot.Contains(p.Id)) _saw.TryAdd(p.Id, round);
        }

        MindTheOfficer(view, people);
        var fronts = Fronts(live, round, Everybody);
        if (fronts.Count == 0 && !view.Mission.AlarmRaised) _sent.Clear();
        PickWhoGoes(view, people, fronts);

        // Only whoever is alerted goes to war by himself. Until the siren goes the others do what they are told, or stand by their posts.
        _sure.Clear();
        foreach (var p in people.Where(p => view.Mission.AlarmRaised || p.Alertness == Alertness.Combat)) _sure.Add(p.Id);
        var roused = people.Where(p => !_sure.Contains(p.Id)).ToList();

        if (fronts.Count == 0) (_troubleSince, _block) = (-1, null);
        else if (_troubleSince < 0) _troubleSince = round;
        _cutters.RemoveWhere(id => fronts.Count == 0 || _losses.Any(l => l.Soldier == id && l.OnAir));

        people = people.Except(roused).ToList();
        var left = people.ToDictionary(p => p.Id);
        void Give(Soldier s, Errand e)
        {
            _errands[s.Id] = e;
            left.Remove(s.Id);
        }

        // Somebody always stays with the core; if the one who should be there is gone, the nearest who knows it takes his place.
        if (Core is { } core)
        {
            bool Keeper(Soldier s) => AtCore(HomeOf(s.Id)) && DutyOf(s.Id) is not Role.Officer;
            var keepers = view.Own.Where(Keeper).ToList();
            var keeper = keepers.FirstOrDefault(s => s.InPlay);
            keeper ??= InTheDark(view) is { } looks && people.Any(s => s.Id == looks.Id) ? looks : null;
            keeper ??= people.Where(s => DutyOf(s.Id) is not Role.Watchman && keepers.All(k => KnowsDown(s.Id, k.Id))).OrderBy(s => _lay.Walk(s.Hex, core) ?? 999).FirstOrDefault(s => (_lay.Walk(s.Hex, core) ?? 999) < 45);
            if (keeper is not null && left.ContainsKey(keeper.Id) && !KnowsCoreGone(keeper.Id))
                Give(keeper, CoreErrand(view, keeper, core));
        }

        // The alarm is for whoever is in charge to order. Only where nobody is does somebody think of it himself.
        if (!view.Mission.AlarmRaised && !view.Mission.PowerCut)
        {
            var runner = (from s in left.Values.Concat(roused)
                          where DutyOf(s.Id) is not Role.Watchman && !(AtCore(HomeOf(s.Id)) && DutyOf(s.Id) is not Role.Officer)
                          where _alarmFor.Contains(s.Id) || s.Id == InCharge && _alarmOrdered || (_sure.Contains(s.Id) || LossKnown(s.Id) is not null) && OnHisOwn(s.Id, round)
                          from p in Panels
                          let walk = _lay.Walk(s.Hex, p.Hex)
                          where walk is not null && walk <= _model.AlarmRun && _known[s.Id].All(f => _lay.Metres(f.At, p.Hex) > 7)
                          let busy = (view.ContactsOf(s.Id).Any(c => c.InView && c.Rung >= Rung.Alerted) ? 12 : 0) + (s.Acted ? 9 : 0) + (_sent.ContainsKey(s.Id) ? 15 : 0)
                                     + (DutyOf(s.Id) is Role.Sentry ? 12 : 0) + (s.Id == InCharge ? 8 : 0)
                          orderby walk + busy
                          select (Soldier: s, Panel: p)).FirstOrDefault();
            if (runner.Soldier is not null)
            {
                roused.Remove(runner.Soldier);
                Give(runner.Soldier, new Errand(Job.Alarm, runner.Panel.Hex, Nearest(_known[runner.Soldier.Id], runner.Panel.Hex), null, "going for the alarm"));
            }
        }

        SendToTheWaysOut(view, left.Values.Concat(roused).ToList(), (s, e) =>
        {
            roused.Remove(s);
            Give(s, e);
        });
        StandTo(view, roused);
        if (left.Count == 0) return;

        bool Spent(int id) => !KnowsCoreGone(id) && view.Own.Where(o => DutyOf(o.Id) is Role.Trooper or Role.Patrolman).All(o => KnowsDown(id, o.Id));
        // Whether, as far as he knows, somebody is still on one of the other far posts if he leaves his.
        bool OthersPosted(int id) => Core is not { } kept || view.Own.Any(o => o.Id != id && DutyOf(o.Id) == Role.Sentry && _lay.Metres(HomeOf(o.Id), kept) > 16 && !KnowsDown(id, o.Id));

        // The exits stay watched and the officer stays where he can be found.
        foreach (var s in left.Values.Where(s => DutyOf(s.Id) is Role.Sentry or Role.Watchman or Role.Officer).ToList())
        {
            var home = HomeOf(s.Id);
            var gone = KnowsCoreGone(s.Id);
            var own = _known[s.Id];
            // An empty stand needs no guarding: he goes after them with the rest.
            if (gone && DutyOf(s.Id) == Role.Sentry && AtCore(home)) continue;
            var near = Nearest(own, home);
            if (DutyOf(s.Id) == Role.Officer)
            {
                // With nothing going on he is better out seeing his people than sitting in his office.
                if (own.Count > 0) Give(s, new Errand(Job.Direct, DirectFrom(view, s, people, own), near, null, "directing"));
                else left.Remove(s.Id);
                continue;
            }

            // When nobody is left to send, a far post is worth less than the core: he falls back on it instead of watching an empty yard.
            if (DutyOf(s.Id) == Role.Sentry && Spent(s.Id) && DutyOf(s.Id) == Role.Sentry && Core is { } last && _lay.Metres(home, last) > 8 && (near is null || _lay.Metres(near.Value, home) > 25))
            {
                var by = _lay.Near(last.Point(), 9, h => _lay.HasCover(h) && _lay.Metres(h, last) > 3) ?? last;
                Give(s, new Errand(Job.Guard, by, near, null, "falling back on the core"));
                continue;
            }

            // Trouble that goes on somewhere else, or the core walking away, is worth more than an empty gate: he goes to get between them and
            // the way out. While they still have to come and fetch it one of the posts is left manned.
            if (own.Count > 0 && DutyOf(s.Id) == Role.Sentry && (gone || Core is not { } kept || _lay.Metres(home, kept) > 16) && _lay.Metres(home, near!.Value) > 30 && _troubleSince >= 0
                && (gone || (OthersPosted(s.Id) && round - Math.Max(_troubleSince, KnownSince(s.Id)) >= _model.CutOffAfter && (_cutters.Count == 0 || _cutters.Contains(s.Id)))))
            {
                _cutters.Add(s.Id);
                var block = CutOff(s, near.Value, own);
                Give(s, new Errand(Job.CutOff, block, near, null, $"cutting them off {_marks.Of(block)}"));
                continue;
            }

            Give(s, new Errand(Job.Hold, home, near, null, $"holding his post {_marks.Of(home)}"));
        }

        if (left.Count == 0) return;

        // Once the siren has gone somebody thinks of the back door. With only a man or two left there is nobody to spare for it.
        if (view.Mission.AlarmRaised && left.Values.Count(s => DutyOf(s.Id) is Role.Trooper or Role.Patrolman) > 2)
            WatchTheWayOut(view, left.Values.Where(s => DutyOf(s.Id) is Role.Trooper or Role.Patrolman).ToList(), Give);

        // Nobody is telling these anything, and they know why or can guess it: each sees to himself.
        var lost = left.Values.Where(s => _known[s.Id].Count > 0 && !KnowsCoreGone(s.Id) && OnHisOwn(s.Id, round) && _lay.Metres(Theirs(s), s.Hex) <= _model.DigsInWithin).ToList();
        if (lost.Count > 0) DigIn(view, lost);
        foreach (var s in lost) left.Remove(s.Id);
        foreach (var id in _holes.Keys.Where(id => lost.All(s => s.Id != id)).ToList()) _holes.Remove(id);

        // The siren alone says that there is trouble and not where: they turn out and see to the doors.
        var blind = left.Values.Where(s => _known[s.Id].Count == 0).ToList();
        if (blind.Count > 0) Watch(view, Teams(blind));
        var teams = Joined(Teams(left.Values.Except(blind)));

        // Noise alone does not make a fight. When none of a team has had anybody in his sights for a while they stop holding what may be an
        // empty rock and send one to look, unless they are on their way round it already.
        bool Staring((string Name, List<Soldier> Men) t) => t.Men.All(m => round - _saw.GetValueOrDefault(m.Id, round) >= _model.StareRounds)
                                                             && !(_flanks.TryGetValue(t.Name, out var plan) && !plan.NoWay);
        var fighting = teams.Where(t => t.Men.Any(m => _hot.Contains(m.Id)) && !Staring(t)).ToList();
        var chasing = teams.Where(t => !fighting.Contains(t) && t.Men.Any(m => _pursuit.TryGetValue(m.Id, out var since) && round - since <= _model.SearchRounds)).ToList();
        if (fighting.Count > 0) Fight(view, people, fighting, fronts);
        else _flanks.Clear();
        if (chasing.Count > 0) Hunt(view, chasing, fronts);
        else if (_line is { } line) _trace.Settle(view, line);
        _line = null;
        Watch(view, teams.Where(t => !fighting.Contains(t) && !chasing.Contains(t)).ToList());
    }

    // ---- before the siren ----

    /// <summary>Those who were sent to see, and with which order.</summary>
    private readonly Dictionary<int, int> _sent = new();

    /// <summary>Who has been told to raise the alarm if he is the nearest.</summary>
    private readonly HashSet<int> _alarmFor = new();
    private bool _alarmOrdered, _alarmUp;
    private int _given;
    private (int Round, int Caller, List<int> Reached, bool Counted)? _toSend;

    /// <summary>
    /// Whoever is in charge has said that somebody is to go and see: one or two of the nearest who are free, and with every order after that one or two more as long as there
    /// are any. With a later one, or once the core is gone, he wants the alarm as well.
    /// </summary>
    private void PickWhoGoes(SideView view, List<Soldier> people, List<Front> fronts)
    {
        if (_toSend is not { } order) return;
        _toSend = null;
        var again = order.Counted;
        if (!again) _given++;
        if (_given >= _model.AlarmOnOrder || KnowsCoreGone(order.Caller) || LossKnown(order.Caller) is { } lost && view.Round - lost >= _model.AlarmAfterLoss)
        {
            _alarmOrdered = true;
            _alarmFor.UnionWith(order.Reached);
        }

        if (fronts.Count == 0 || view.Mission.AlarmRaised) return;
        var go = people.Where(p => order.Reached.Contains(p.Id) && p.Alertness < Alertness.Combat && !_sent.ContainsKey(p.Id) && DutyOf(p.Id) is Role.Trooper or Role.Patrolman && _known[p.Id].Count > 0)
            .OrderBy(p => _lay.Walk(p.Hex, _known[p.Id][0].At) ?? 999).ThenBy(p => p.Id).Take(_model.SentAtOnce).ToList();

        // With a man down and nobody to send there is nothing left to him but to have them all out.
        if (go.Count == 0 && !again && LossKnown(order.Caller) is not null && people.All(p => DutyOf(p.Id) is not (Role.Trooper or Role.Patrolman) || _sent.ContainsKey(p.Id)))
        {
            _alarmOrdered = true;
            _alarmFor.UnionWith(order.Reached);
        }

        // Nobody who is free has made anything of it yet: whoever does first is the one to go.
        if (go.Count == 0 && view.Round - order.Round < 2) _toSend = order with { Counted = true };
        foreach (var p in go) _sent[p.Id] = _given;
        if (go.Count > 0) _orders = $"sending {string.Join(" and ", go.Select(p => p.Name))} to see {_marks.Of(fronts[0].At)}";
    }

    /// <summary>
    /// Those who have only heard it, or been told: whoever was sent goes to see, by twos if there are two. Everybody else stays where he belongs and watches that way.
    /// </summary>
    private void StandTo(SideView view, List<Soldier> roused)
    {
        var sent = roused.Where(s => _sent.ContainsKey(s.Id) && _known[s.Id].Count > 0).GroupBy(s => _sent[s.Id]).Select(g => (Name: $"sent {g.Key}", Men: g.OrderBy(s => s.Id).ToList())).ToList();
        foreach (var team in sent) Hunt(view, new List<(string, List<Soldier>)> { team }, _known[team.Men[0].Id]);
        foreach (var s in roused.Where(s => !_errands.ContainsKey(s.Id) && _known[s.Id].Count > 0))
        {
            var home = HomeOf(s.Id);
            if (Core is { } core && AtCore(home) && DutyOf(s.Id) is not Role.Officer && !KnowsCoreGone(s.Id)) _errands[s.Id] = CoreErrand(view, s, core);
            else if (s.Id == InCharge) _errands[s.Id] = new Errand(Job.Direct, s.Hex, Nearest(_known[s.Id], s.Hex), null, "directing");
            else if (DutyOf(s.Id) is Role.Trooper or Role.Patrolman)
            {
                // He has no post: where the word reached him is where he stands.
                if (!_stands.TryGetValue(s.Id, out var at) || _settled - at.Round > 2) at.Hex = s.Hex;
                _stands[s.Id] = (at.Hex, _settled);
                _errands[s.Id] = new Errand(Job.Guard, at.Hex, Nearest(_known[s.Id], s.Hex), null, "standing by");
            }
            else _errands[s.Id] = new Errand(Job.Hold, home, Nearest(_known[s.Id], home), null, $"holding his post {_marks.Of(home)}");
        }
    }

    private readonly Dictionary<int, (Hex Hex, int Round)> _stands = new();

    /// <summary>Word that has come in by radio, or that he has heard for himself, since whoever is in charge last gave orders.</summary>
    private int _words, _wordsAnswered;

    /// <summary>What each knows of where the trouble is, and who has reason to think it is still going on.</summary>
    private readonly Dictionary<int, List<Front>> _known = new();
    private readonly HashSet<int> _hot = new();

    /// <summary>When each last had one of them in his own sights, or when the fight reached him.</summary>
    private readonly Dictionary<int, int> _saw = new();
    private readonly HashSet<int> _sure = new();
    private readonly Dictionary<int, Hex> _where = new();

    private bool IsHot(int soldier) => _hot.Contains(soldier);

    /// <summary>Where he would go to find them.</summary>
    /// <summary>The one of the places he knows of that is his to deal with. He does not turn from it to another that is only a little nearer.</summary>
    private Hex Theirs(Soldier s)
    {
        var known = _known[s.Id];
        double Price(Front f) => _lay.Metres(f.At, s.Hex) + f.Age * 10;
        var best = known.OrderBy(Price).First();
        if (_his.TryGetValue(s.Id, out var had) && known.Where(f => _lay.Metres(f.At, had) < 10).Select(f => (Front?)f).FirstOrDefault() is { } still && Price(still) < Price(best) + _model.Steady) best = still;
        _his[s.Id] = best.At;
        return best.At;
    }

    private readonly Dictionary<int, Hex> _his = new();

    private static List<(string Name, List<Soldier> Men)> Teams(IEnumerable<Soldier> men)
        => men.GroupBy(TeamOf).Select(g => (Name: g.Key, Men: g.OrderBy(s => s.Id).ToList())).ToList();

    public static string TeamOf(Soldier s) => s.Assignment.Team ?? s.Assignment.Route ?? s.Role.ToString();

    /// <summary>Somebody whose mates are down falls in with the nearest others: nobody goes to war by himself if there is anybody to go with.</summary>
    private List<(string Name, List<Soldier> Men)> Joined(List<(string Name, List<Soldier> Men)> teams)
    {
        teams = teams.OrderByDescending(t => t.Men.Count).ThenBy(t => t.Name, StringComparer.Ordinal).ToList();
        for (var i = teams.Count - 1; i > 0; i--)
        {
            if (teams[i].Men.Count > 1) continue;
            var alone = teams[i].Men[0];
            var to = Enumerable.Range(0, i).OrderBy(k => teams[k].Men.Min(m => _lay.Metres(m.Hex, alone.Hex))).First();
            teams[to].Men.Add(alone);
            teams.RemoveAt(i);
        }

        return teams;
    }

    private readonly record struct Front(Hex At, double Weight, int Age, double Blur, double? Heading);

    private const int Everybody = -1;

    private readonly Dictionary<int, List<(Hex At, int Round)>> _held = new();

    /// <summary>
    /// Where the trouble is: the reports gathered into at most two places. People do not change their minds about that with every shout: the
    /// place they have in mind stands until the news of it is two rounds older than of another, or there is a good deal more of that, or whoever
    /// was there has been seen elsewhere.
    /// </summary>
    private List<Front> Fronts(List<Report> live, int round, int whose)
    {
        var held = _held.GetValueOrDefault(whose) ?? new List<(Hex At, int Round)>();
        double Known(Report r) => held.Count > 0 && _lay.Metres(held[0].At, r.Place) < 10 ? 1.9 : held.Count > 1 && _lay.Metres(held[1].At, r.Place) < 10 ? 1.4 : 1;
        // A noise adds nothing once somebody has seen who is making it.
        if (live.Any(r => r.Subject >= 0 && round - r.Round <= 1)) live = live.Where(r => r.Subject >= 0).ToList();
        double Weight(Report r) => Math.Pow(0.6, round - r.Round) / (1 + r.Blur / 10);
        var fronts = new List<Front>();
        var rest = live;
        while (rest.Count > 0 && fronts.Count < 2)
        {
            var heart = rest.OrderByDescending(r => rest.Where(o => _lay.Metres(o.Place, r.Place) < 14).Sum(Weight) * Known(r)).First();
            var close = rest.Where(o => _lay.Metres(o.Place, heart.Place) < 14).ToList();
            var at = _lay.Near(heart.Place.Point(), 6) ?? heart.Place;
            // A few metres this way or that in the same round is the same place.
            foreach (var h in held.Where(h => _lay.Metres(h.At, at) is var off && (off < 4 || (off < 8 && (h.Round == round || heart.Round <= h.Round)))).Take(1)) at = h.At;
            fronts.Add(new Front(at, close.Sum(Weight), close.Min(r => round - r.Round), heart.Blur, heart.Heading));
            // A second place has to be well away from the first to count as one; once it does, it does not stop at every step.
            rest = rest.Where(o => _lay.Metres(o.Place, heart.Place) is var off && (off >= 26 || (off >= 17 && held.Any(h => _lay.Metres(h.At, o.Place) < 10)))).ToList();
        }

        _held[whose] = fronts.Select(f => (f.At, held.Where(h => h.At == f.At).Select(h => (int?)h.Round).FirstOrDefault() ?? round)).ToList();
        return fronts;
    }

    private Hex? Nearest(List<Front> fronts, Hex from)
        => fronts.Count == 0 ? null : fronts.OrderBy(f => _lay.Metres(f.At, from) + f.Age * 10).First().At;

    private void Fight(SideView view, List<Soldier> people, List<(string Name, List<Soldier> Men)> teams, List<Front> fronts)
    {
        // An officer who has told them so can keep one team busy in front while another goes round. Without his word a team only looks after itself.
        bool Told((string Name, List<Soldier> Men) t) => t.Men.All(m => HasOrders(m.Id, view.Round));
        var hold = new HashSet<string>();
        var words = new List<string>();

        foreach (var front in fronts)
        {
            var mine = teams.Where(t => fronts.OrderBy(f => _lay.Metres(f.At, Theirs(t.Men[0]))).First() == front).OrderBy(t => t.Men.Min(m => _lay.Walk(m.Hex, Theirs(m)) ?? 999)).ToList();
            // Whoever was sent round goes on going round: the two teams do not swap jobs because one has got nearer.
            mine = mine.OrderBy(t => _flanks.ContainsKey(t.Name) ? 1 : 0).ToList();
            for (var i = 0; i < mine.Count; i++)
            {
                var (name, men) = mine[i];
                var directed = Told(mine[i]);
                var place = Theirs(men[0]);
                if (i >= (men.All(m => KnowsCoreGone(m.Id)) ? 3 : 2))
                {
                    // Two teams are enough for one place. The rest see to it that this is not a trick to draw everybody off.
                    Watch(view, new List<(string, List<Soldier>)> { mine[i] }, evenPatrol: true);
                    continue;
                }

                var wholeTeamFixes = i == 0 && directed && mine.Count > 1 && Told(mine[1]);
                // Two men stay together, whichever they do.
                var fixers = wholeTeamFixes || men.Count == 1 || _model.FlankShare <= 0 || (men.Count == 2 && (i == 0 || !directed))
                    ? men
                    : i > 0 && directed ? new List<Soldier>()
                    : men.OrderByDescending(m => Heavy(m) ? 1 : 0).ThenBy(m => _flanks.TryGetValue(name, out var on) && on.Men.Contains(m.Id) ? 1 : 0).ThenBy(m => _lay.Metres(m.Hex, place))
                        .Take(Math.Max(1, men.Count - (int)Math.Round(men.Count * _model.FlankShare))).ToList();
                var flankers = men.Except(fixers).ToList();
                // Told to go round, they look at the ground first. If there is no way that is not under somebody's eye they say so and hold.
                if (flankers.Count > 0 && !Flank(view, name, flankers, place, people.Where(p => !flankers.Contains(p)).ToList()))
                {
                    hold.Add(name);
                    fixers = men;
                    flankers = new List<Soldier>();
                }

                foreach (var m in fixers)
                {
                    var at = Theirs(m);
                    _errands[m.Id] = new Errand(Job.Fix, at, at, null, (Heavy(m) ? $"keeping their heads down {_marks.Of(at)}" : $"holding them {_marks.Of(at)}")
                        + (_flanks.TryGetValue(name, out var tried) && tried.NoWay ? ", no way round out of their sight" : ""), Heavy(m));
                }

                if (flankers.Count > 0)
                {
                    hold.Add(name);
                }

                words.Add($"{name}: {string.Join(", ", fixers.Select(m => m.Name))}{(fixers.Count > 0 ? " in front" : "")}{(flankers.Count > 0 && fixers.Count > 0 ? "; " : "")}{(flankers.Count > 0 ? string.Join(", ", flankers.Select(m => m.Name)) + (_flanks[name].In ? " going in from the side" : " going round " + _marks.Via(_flanks[name].Form)) : "")}");
            }
        }

        foreach (var gone in _flanks.Keys.Where(k => !hold.Contains(k)).ToList()) _flanks.Remove(gone);
        var round2 = _flanks.Values.FirstOrDefault(p => !p.NoWay && !p.In && p.Men.Count > 0);
        var sent = round2 is null ? $"telling them to hold {_marks.Of(fronts[0].At)}"
            : $"sending {string.Join(" and ", people.Where(p => round2.Men.Contains(p.Id)).Take(2).Select(p => p.Name))} round {_marks.Via(round2.Form)}";
        if (teams.Any(Told) && sent != _lastOrders) _orders = _lastOrders = sent;
        _line = $"trouble {string.Join(" and ", fronts.Select(f => _marks.Of(f.At)))}; {string.Join("; ", words)}";
    }

    private static bool Heavy(Soldier s) => s.Weapon.Modes.Any(m => m.Rounds > 1);

    /// <summary>Sends a team round the side. False when there is no way there that they could live through.</summary>
    private bool Flank(SideView view, string name, List<Soldier> men, Hex trouble, List<Soldier> others)
    {
        var round = view.Round;
        if (!_flanks.TryGetValue(name, out var plan) || _lay.Metres(plan.Trouble, trouble) > 12 || (plan.NoWay && round - plan.Since >= 2))
        {
            var (form, open) = FormUp(men, trouble, others, round);
            _flanks[name] = plan = new FlankPlan { Trouble = trouble, Form = form ?? men[0].Hex, Since = round, NoWay = form is null || open > _model.OpenDash };
        }

        if (plan.NoWay) return false;

        plan.Men.UnionWith(men.Select(m => m.Id));

        // Go in together: when the last is up, or the first has waited long enough.
        var there = men.Count(m => (_lay.Walk(m.Hex, plan.Form) ?? 99) < 7);
        if (there > 0 && plan.FirstThere < 0) plan.FirstThere = round;
        if (!plan.In && (there == men.Count || (plan.FirstThere >= 0 && round - plan.FirstThere >= _model.FormUpRounds) || round - plan.Since > 6)) plan.In = true;

        var taken = new List<Hex>();
        foreach (var m in men)
        {
            if (plan.In)
            {
                _errands[m.Id] = new Errand(Job.Assault, trouble, trouble, null, $"going in on them {_marks.Of(trouble)}");
                continue;
            }

            var own = _lay.Near(plan.Form.Point(), 5, h => (_lay.HasCover(h) || _lay.Metres(h, plan.Form) < 3) && taken.All(o => _lay.Metres(o, h) >= 2.6)
                                                            && _lay.Exposure(trouble, Stance.Standing, h, Stance.Crouching) < 0.4) ?? plan.Form;
            taken.Add(own);
            _errands[m.Id] = new Errand(Job.Flank, own, trouble, null, $"going round {_marks.Via(plan.Form)}");
        }

        return true;
    }

    /// <summary>Somewhere to the side of them, out of their sight, that the team can get to without crossing in front.</summary>
    private (Hex? Form, double Open) FormUp(List<Soldier> men, Hex trouble, List<Soldier> others, int round)
    {
        var from = _lay.Flood(men[0].Hex);
        var there = trouble.Point();
        var front = others.Where(o => _lay.Metres(o.Hex, trouble) < 45).ToList();
        var facing = front.Count > 0
            ? Bearing.Of(there, new Point(front.Average(o => o.Hex.Point().X), front.Average(o => o.Hex.Point().Z)))
            : Bearing.Of(there, men[0].Hex.Point());
        // The way is judged by whoever leads them, on what he knows.
        var (eyes, before) = (Eyes(round, Array.Empty<Threat>(), men[0].Id), Who);
        Who = men[0].Id;
        var places = new List<(Hex Hex, double Price)>();
        for (var ring = -1; ring <= 1; ring++)
            for (var bearing = 0; bearing < 360; bearing += 15)
            {
                var (x, z) = Bearing.Vector(bearing);
                var d = _model.FlankDistance + ring * 3.5;
                if (_lay.Near(new Point(there.X + x * d, there.Z + z * d), 2, _lay.HasCover) is not { } h || !from.Reaches(h)) continue;
                var ap = from[h];
                var side = facing is { } f ? Bearing.Apart(f, bearing) : 90;
                var price = ap / 5 * 0.55 + Math.Abs(side - 95) * 0.14 + _lay.Exposure(trouble, Stance.Standing, h, Stance.Crouching) * 14
                            + (_lay.Walk(h, trouble) is { } w ? Math.Max(0, w - d * 1.6) * 0.5 : 60) + _luck.NextDouble() * 6;
                places.Add((h, price));
            }

        // The likeliest few again, with the way there looked at hex by hex: a longer way in dead ground beats a short one down a street.
        Hex? best = null;
        double least = double.MaxValue, bare = 0;
        foreach (var (h, price) in places.DistinctBy(p => p.Hex).OrderBy(p => p.Price).Take(5))
        {
            var (metres, open) = Mover.Best(men[0].Hex, h, eyes, 1.6);
            var full = price + open * 1.1 + Math.Max(0, metres - from[h] / 5) * 0.4;
            if (full < least) (least, best, bare) = (full, h, open);
        }

        Who = before;
        return (best, bare);
    }

    private int _troubleSince = -1;
    private readonly HashSet<int> _cutters = new();
    private (Hex Spot, Hex Trouble)? _block;

    /// <summary>
    /// Ground on the far side of them from the core, the way they were last seen going if anybody knows: whichever way they came in, they
    /// have to get out past it.
    /// </summary>
    private Hex CutOff(Soldier man, Hex trouble, List<Front> fronts)
    {
        if (_block is { } was && _lay.Metres(was.Trouble, trouble) < 15 && _cutters.Count < 2) return was.Spot;
        var front = fronts.FirstOrDefault(f => f.At == trouble);
        // With the core in their hands they are leaving, and he knows the ways out of here as well as they do.
        var leaving = KnowsCoreGone(man.Id) ? WayOut(trouble) : null;
        var away = leaving ?? front.Heading ?? (Core is { } core ? Bearing.Of(core, trouble) : null) ?? 180;
        var there = trouble.Point();
        var walk = _lay.Flood(man.Hex);
        var eyes = Eyes(_settled, Array.Empty<Threat>(), man.Id);
        var best = man.Hex;
        var least = double.MaxValue;
        foreach (var turn in new[] { 0, -30, 30, -60, 60, -90, 90 })
            foreach (var metres in leaving is null ? new[] { 18.0, 25 } : new[] { 18.0, 25, 34 })
            {
                var (x, z) = Bearing.Vector(Bearing.Wrap(away + turn));
                if (_lay.Near(new Point(there.X + x * metres, there.Z + z * metres), 3, _lay.HasCover) is not { } h || !walk.Reaches(h)) continue;
                var price = walk[h] / 5 * 0.5 + Math.Abs(turn) * 0.12 + (eyes.Count == 0 ? 0 : eyes.Max(e => _lay.Exposure(e.At, Stance.Standing, h, Stance.Crouching))) * 8
                            + (_block is { } other && _lay.Metres(other.Spot, h) < 8 ? 12 : 0);
                if (price < least) (least, best) = (price, h);
            }

        _block = (best, trouble);
        return best;
    }

    // ---- whoever is in charge ----

    private int _officerDown = -1;
    private int _officer = -1;
    private readonly Dictionary<int, int> _lostSince = new();
    private (Hex Spot, Hex Trouble)? _direct;

    /// <summary>Who gives the orders: the officer, and some rounds after he is gone the next man who feels like one.</summary>
    public int? InCharge { get; private set; }

    /// <summary>
    /// When the officer stops answering nobody puts the teams together any more: each holds where it is and fights for itself, until
    /// somebody takes it on himself.
    /// </summary>
    private void MindTheOfficer(SideView view, List<Soldier> people)
    {
        var officer = view.Own.FirstOrDefault(s => s.InPlay && DutyOf(s.Id) == Role.Officer);
        if (officer is not null)
        {
            _officer = officer.Id;
            InCharge = officer.Id;
            return;
        }

        if (_officer < 0) return;
        if (_officerDown < 0)
        {
            _officerDown = view.Round;
            InCharge = null;
            _trace.Settle(view, "the officer is down: no more orders");
        }

        foreach (var p in people.Where(p => OnHisOwn(p.Id, view.Round))) _lostSince.TryAdd(p.Id, view.Round);
        if (people.Any(p => p.Id == InCharge)) return;
        // Whoever saw him fall takes a while to see that it is up to him now. Whoever only wondered at the silence has had some of that already.
        bool Ready(Soldier p) => _lostSince.TryGetValue(p.Id, out var since) && view.Round - since >= (KnowsDown(p.Id, _officer) ? _model.Leaderless : (_model.Leaderless + 1) / 2);
        var next = people.Where(p => DutyOf(p.Id) is not Role.Watchman && Ready(p)).OrderByDescending(p => p.Name.StartsWith("Sgt", StringComparison.Ordinal) ? 100 : p.Stats.Perception).ThenBy(p => p.Id).FirstOrDefault();
        if (next is null) return;
        InCharge = next.Id;
        _trace.Settle(view, $"{next.Name} takes over");
    }

    private readonly Dictionary<int, Hex> _holes = new();

    /// <summary>
    /// With nobody to say otherwise each finds the best cover he can get to, near somebody he knows, with a line to where they are thought to
    /// be; and there he stays and shouts down the radio until somebody answers.
    /// </summary>
    private void DigIn(SideView view, List<Soldier> men)
    {
        foreach (var m in men)
        {
            var eyes = Eyes(view.Round, Array.Empty<Threat>(), m.Id);
            var trouble = Theirs(m);
            if (!_holes.TryGetValue(m.Id, out var hole))
            {
                var walk = _lay.Flood(m.Hex);
                hole = m.Hex;
                var least = double.MaxValue;
                foreach (var h in Lay.Around(m.Hex, 11))
                {
                    if (!_lay.Field.CanStand(h) || !_lay.HasCover(h) || walk[h] > 65 || _holes.Values.Any(o => _lay.Metres(o, h) < 2.6)) continue;
                    var price = walk[h] / 5 * 0.4 + (eyes.Count == 0 ? 0 : eyes.Max(e => _lay.Exposure(e.At, Stance.Standing, h, Stance.Crouching))) * 14
                                - _lay.Peek(h, trouble) * 4 - (_lay.Field.BuildingAt(h) is null ? 0 : 1.5)
                                - (men.Any(o => o.Id != m.Id && _lay.Metres(o.Hex, h) < 10) ? 2 : 0);
                    if (price < least) (least, hole) = (price, h);
                }

                _holes[m.Id] = hole;
            }

            var spot = _marks.Of(hole) is var name && name.StartsWith("out in", StringComparison.Ordinal) ? "where he is" : name;
            var words = (view.Round + m.Id) % 2 == 0 ? $"digging in {spot}, calling for orders" : $"digging in {spot}, nobody telling him anything";
            _errands[m.Id] = new Errand(Job.DigIn, hole, trouble, null, words, Heavy(m));
        }

        _trace.Settle(view, $"nobody in charge: {string.Join(", ", men.Select(m => m.Name))} digging in");
    }

    /// <summary>
    /// Where an officer runs a fight from: behind his people, out of their sight and within a run of the core, where he can see as many of
    /// his own as may be. He stays there until it comes too near.
    /// </summary>
    private Hex DirectFrom(SideView view, Soldier officer, List<Soldier> people, List<Front> fronts)
    {
        var trouble = Nearest(fronts, officer.Hex)!.Value;
        var eyes = Eyes(view.Round, Array.Empty<Threat>(), officer.Id);
        double Seen(Hex h) => eyes.Count == 0 ? 0 : eyes.Max(e => _lay.Exposure(e.At, Stance.Standing, h, Stance.Crouching));
        if (_direct is { } was && _lay.Metres(was.Trouble, trouble) < 14 && _lay.Metres(was.Spot, trouble) > 13 && Seen(was.Spot) < 0.35) return was.Spot;

        var core = Core ?? HomeOf(officer.Id);
        var mates = people.Where(p => p.Id != officer.Id).ToList();
        var walk = _lay.Flood(officer.Hex);
        var doors = _lay.Field.Site.Doors.Where(d => d.Building is not null && d.Building == _lay.Field.BuildingAt(core)?.Id).Select(d => new Point((d.A.X + d.B.X) / 2, (d.A.Z + d.B.Z) / 2)).ToList();
        var best = HomeOf(officer.Id);
        var least = double.MaxValue;
        foreach (var h in Lay.Around(core, 17))
        {
            if (!_lay.Field.CanStand(h) || !_lay.HasCover(h) || walk[h] > 230) continue;
            var away = _lay.Metres(h, trouble);
            var price = walk[h] / 5 * 0.25 + Math.Abs(away - 27) * (away < 20 ? 1.6 : 0.35) + _lay.Metres(h, core) * 0.2;
            price -= doors.Any(d => d.DistanceTo(h.Point()) < 4) ? 4 : 0;
            if (price - 12 > least) continue;
            price += Seen(h) * 22;
            price -= Math.Min(4, mates.Count(m => _lay.Metres(m.Hex, h) < 45 && _lay.Exposure(h, Stance.Standing, m.Hex, Stance.Standing) > 0.25)) * 3;
            if (price < least) (least, best) = (price, h);
        }

        _direct = (best, trouble);
        return best;
    }

    /// <summary>The last thing whoever is in charge told somebody to do, once.</summary>
    public string? Told()
    {
        var said = _orders;
        _orders = null;
        return said;
    }

    private string? _orders;
    private string _lastOrders = "";


    /// <summary>In pairs, outwards from where they were last seen: one looks and one watches over him.</summary>
    private void Hunt(SideView view, List<(string Name, List<Soldier> Men)> teams, List<Front> fronts)
    {
        var pairs = teams.SelectMany(t => Pairs(t.Men)).OrderBy(p => _lay.Walk(p[0].Hex, Theirs(p[0])) ?? 999).ToList();
        var words = new List<string>();
        for (var i = 0; i < pairs.Count; i++)
        {
            var pair = pairs[i];
            var own = _known[pair[0].Id];
            var front = own[i % own.Count];
            var gone = pair.All(m => KnowsCoreGone(m.Id));
            var towards = Ahead(gone && front.Heading is null ? front with { Heading = WayOut(front.At) } : front);
            // Two pairs look; whoever is left goes back to watching doors, so that they are not all in one bush.
            if (i >= 2 * fronts.Count)
            {
                Watch(view, new List<(string, List<Soldier>)> { ("rest", pair.ToList()) });
                continue;
            }

            if (pair.Length == 1 && _sure.Contains(pair[0].Id) && !gone && pair[0].HitPoints * 2 < pair[0].Stats.HitPoints)
            {
                // Nobody goes beating the bushes alone with half his blood gone. He finds cover with a view of the place and waits for help.
                _errands[pair[0].Id] = new Errand(Job.Cover, pair[0].Hex, front.At, null, $"on his own, watching {_marks.Of(front.At)}");
                words.Add($"{pair[0].Name} watching, on his own");
                continue;
            }

            var looker = pair.OrderBy(m => (_lookers.Contains(m.Id) ? -15 : 0) + (_lay.Walk(m.Hex, front.At) ?? 999)).First();
            foreach (var m in pair) _lookers.Remove(m.Id);
            _lookers.Add(looker.Id);
            _errands[looker.Id] = new Errand(Job.Search, towards, front.At, pair.Length > 1 ? pair.First(m => m != looker).Id : null, gone ? $"after whoever has the core, {_marks.Of(towards)}" : $"looking for them {_marks.Of(towards)}");
            foreach (var m in pair.Where(m => m != looker))
                _errands[m.Id] = new Errand(Job.Cover, front.At, front.At, looker.Id, $"covering {looker.Name}");
            words.Add($"{looker.Name} looking{(pair.Length > 1 ? ", covered by " + pair.First(m => m != looker).Name : "")}");
        }

        // Some holding them while others look is one plan, and is said as one.
        _trace.Settle(view, $"{_line ?? $"{(teams.Any(t => t.Men.Any(m => _sure.Contains(m.Id))) ? "lost them" : "somebody may be")} {_marks.Of(fronts[0].At)}"}; {string.Join("; ", words)}");
        _line = null;
    }

    private readonly HashSet<int> _lookers = new();

    /// <summary>What has been settled so far this time about those who are in the thick of it, not yet written down.</summary>
    private string? _line;

    /// <summary>By twos, and an odd man goes along with the last pair rather than off by himself.</summary>
    private static IEnumerable<Soldier[]> Pairs(List<Soldier> men)
    {
        var pairs = men.Chunk(2).ToList();
        if (pairs.Count > 1 && pairs[^1].Length == 1)
        {
            pairs[^2] = pairs[^2].Append(pairs[^1][0]).ToArray();
            pairs.RemoveAt(pairs.Count - 1);
        }

        return pairs;
    }

    /// <summary>Where somebody last seen going that way will have got to, by the lights of whoever is after him.</summary>
    private Hex Ahead(Front front)
    {
        if (front.Heading is not { } way || front.Age < 1) return front.At;
        var (x, z) = Bearing.Vector(way);
        var from = front.At.Point();
        for (var metres = Math.Min(16, 6.0 * front.Age); metres > 2; metres -= 3)
            if (_lay.Near(new Point(from.X + x * metres, from.Z + z * metres), 3) is { } h && _lay.Walk(front.At, h) is { } walk && walk < metres * 1.8 + 3) return h;
        return front.At;
    }

    /// <summary>The direction of the nearest way out from somewhere.</summary>
    private double? WayOut(Hex from)
        => _lay.Field.Site.Places.Where(p => p.Kind == PlaceKind.Exit).OrderBy(p => p.At.DistanceTo(from.Point())).Select(p => Bearing.Of(from.Point(), p.At)).FirstOrDefault();

    private Hex? _coreWatch;

    /// <summary>Where to stand to have the core under one's eyes, a few steps off and with something to get behind.</summary>
    private Hex CoreWatch(Hex core)
        => _coreWatch ??= Lay.Around(core, 6)
            .Where(h => h != core && _lay.Field.CanStand(h) && _lay.Field.BuildingAt(h) == _lay.Field.BuildingAt(core) && (_lay.Walk(h, core) ?? 99) < 7
                        && _lay.Exposure(h, Stance.Crouching, core, Stance.Standing) > 0.5)
            .OrderByDescending(h => Math.Min(4, _lay.Metres(h, core)) + (_lay.HasCover(h) ? 1.5 : 0) - Math.Max(0, (_lay.Walk(h, core) ?? 0) - _lay.Metres(h, core)))
            .Cast<Hex?>().FirstOrDefault() ?? core;

    /// <summary>Nothing to chase: stand where it would matter, two to a door, looking out.</summary>
    private void Watch(SideView view, List<(string Name, List<Soldier> Men)> teams, bool evenPatrol = false)
    {
        var doors = GuardSpots();
        var used = _errands.Values.Where(e => e.Job == Job.Guard).Select(e => e.Where).ToList();
        foreach (var m in teams.SelectMany(t => t.Men))
        {
            // A patrol goes back to walking its beat: that is how the rest of the fence gets watched.
            if (DutyOf(m.Id) == Role.Patrolman && !evenPatrol) continue;
            var spot = doors.Where(d => used.All(u => _lay.Metres(u, d) > 2.5)).OrderBy(d => used.Count(u => _lay.Metres(u, d) < 9) * 25 + (_lay.Walk(m.Hex, d) ?? 999)).Cast<Hex?>().FirstOrDefault() ?? m.Hex;
            used.Add(spot);
            _errands[m.Id] = new Errand(Job.Guard, spot, Nearest(_known[m.Id], spot), null, $"watching the {_doorNames.GetValueOrDefault(spot, "way in")}");
        }
    }

    private List<Hex>? _guardSpots;
    private readonly Dictionary<Hex, string> _doorNames = new();

    /// <summary>What they call a door of the building the core is in.</summary>
    public string DoorName(Door d)
    {
        var outline = _lay.Field.Site.Buildings.FirstOrDefault(b => b.Id == d.Building)?.Outline;
        if (outline is null) return "door";
        var middle = new Point((d.A.X + d.B.X) / 2, (d.A.Z + d.B.Z) / 2);
        return (Math.Round((Bearing.Of(new Point(outline.Average(o => o.X), outline.Average(o => o.Z)), middle) ?? 180) / 90) % 4) switch { 0 => "back door", 1 => "east door", 2 => "front door", _ => "west door" };
    }

    /// <summary>Places behind something just outside the doors of the building the core is in.</summary>
    private List<Hex> GuardSpots()
    {
        if (_guardSpots is not null) return _guardSpots;
        var spots = new List<Hex>();
        var home = Core is { } c ? _lay.Field.BuildingAt(c)?.Id : null;
        foreach (var d in _lay.Field.Site.Doors.Where(d => d.Building is not null && d.Building == home))
        {
            var middle = new Point((d.A.X + d.B.X) / 2, (d.A.Z + d.B.Z) / 2);
            var name = DoorName(d);
            if (_lay.Near(middle, 3, h => _lay.Field.BuildingAt(h) is null) is not { } step) continue;
            var a = _lay.Near(middle, 8, h => _lay.Field.BuildingAt(h) is null && _lay.HasCover(h) && _lay.Metres(h, step) > 2);
            if (a is { } first)
            {
                spots.Add(first);
                _doorNames[first] = name;
                if (_lay.Near(middle, 9, h => _lay.Field.BuildingAt(h) is null && _lay.HasCover(h) && _lay.Metres(h, first) > 4 && _lay.Metres(h, step) > 2) is { } second)
                {
                    spots.Add(second);
                    _doorNames.TryAdd(second, name);
                }
            }
        }

        return _guardSpots = spots;
    }
}
