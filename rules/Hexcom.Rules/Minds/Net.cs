using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Minds;

/// <summary>A thing somebody told the others, or that several of them heard.</summary>
/// <param name="Subject">Whom it is about, or -1 for shooting nobody has put a name to.</param>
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
    public readonly HashSet<int> KnownBy = new();
}

/// <summary>
/// What passes for command: who has been told what, and what each of those people should therefore be doing. It works only from words that
/// actually reached somebody and from noises they actually heard, so a man nobody told gets no errand, and a dead man's sighting that he
/// never called in is not in it.
/// </summary>
internal sealed class Net
{
    private readonly MindModel _model;
    private readonly Lay _lay;
    private readonly Fighter _fighter;
    private readonly Landmarks _marks;
    private readonly Trace _trace;
    private readonly Dictionary<int, Report> _reports = new();
    private readonly Dictionary<int, int> _knowSince = new();
    private readonly Dictionary<int, Errand> _errands = new();
    private readonly Dictionary<Hex, int> _cleared = new();
    private readonly Dictionary<string, FlankPlan> _flanks = new();
    private readonly Dictionary<int, Hex> _spots = new();
    private readonly Random _luck;
    private bool _dirty = true;
    private bool _sure;
    private int _settled = -1;
    private int _pursuit = -1;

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

    /// <summary>Somebody has seen the stand empty and said so.</summary>
    public bool CoreGone { get; set; }

    public IReadOnlyList<(string Id, Hex Hex)> Panels { get; set; } = Array.Empty<(string, Hex)>();

    public Func<int, Hex> HomeOf { get; set; } = _ => default;

    /// <summary>What somebody is doing tonight, which is not always what he came as: sentries are relieved.</summary>
    public Func<int, Role> DutyOf { get; set; } = _ => Role.Trooper;

    public required Mover Mover { get; init; }

    public bool Knows(int soldier) => _knowSince.ContainsKey(soldier);

    public int KnownSince(int soldier) => _knowSince.TryGetValue(soldier, out var r) ? r : int.MaxValue;

    public IEnumerable<Report> Reports => _reports.Values;

    /// <summary>Whether everybody has already been told of somebody being about there.</summary>
    public bool Stale(int subject, Hex place, int round)
        => !_reports.TryGetValue(subject, out var r) || (_lay.Metres(r.Place, place) > 7 && round > r.Round) || round - r.Round >= 3;

    public Report? About(int soldier)
        => _reports.Values.Where(r => r.KnownBy.Contains(soldier)).OrderByDescending(r => r.Round * 100 - r.Blur + (r.Seen ? 20 : 0)).FirstOrDefault();

    // ---- what comes in ----

    public void Told(int round, int confirmed, int caller, int subject, Hex place, double blur, double certainty, bool seen, double? heading, IEnumerable<int> reached)
    {
        // "Something moved over there" is not trouble yet: those who were nudged have it on their own minds, and that is all.
        if (certainty < 50) return;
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
        r.KnownBy.Add(caller);
        Learn(caller, round);
        foreach (var id in reached)
        {
            r.KnownBy.Add(id);
            Learn(id, round);
        }

        _dirty = true;
    }

    public void HeardFight(int round, Hex place, double blur, IEnumerable<int> listeners)
    {
        if (!_reports.TryGetValue(-1, out var r)) _reports[-1] = r = new Report { Subject = -1 };
        if (r.Round < round) r.KnownBy.Clear();
        r.Place = place;
        r.Blur = Math.Max(4, blur);
        r.Round = round;
        foreach (var id in listeners)
        {
            r.KnownBy.Add(id);
            Learn(id, round);
        }

        _dirty = true;
    }

    private (int Round, Hex Place, double Blur)? _rumour;

    /// <summary>Shooting that nobody was near enough to say anything useful about.</summary>
    public void Rumour(int round, Hex place, double blur)
    {
        if (_rumour is null || _rumour.Value.Round < round - 2) _rumour = (round, place, blur);
    }

    /// <summary>
    /// They ask each other on the radio what the shooting was. By the next round, if nobody has been able to say, it is taken to be real,
    /// somewhere over there: a place as rough as the noise was.
    /// </summary>
    public void RollCall(SideView view)
    {
        if (_rumour is not { } r || view.Round <= r.Round) return;
        _rumour = null;
        if (_reports.Values.Any(x => x.Round >= r.Round && x.Certainty >= 50)) return;
        var all = view.Own.Where(s => s.InPlay).Select(s => s.Id).ToList();
        HeardFight(view.Round, _lay.Near(r.Place.Point(), 6) ?? r.Place, r.Blur, all);
        var silent = view.Own.Where(s => s.Down).Select(s => s.Name).ToList();
        _trace.Settle(view, $"asking round on the radio: shooting {_marks.Of(r.Place)}{(silent.Count > 0 ? $", and no answer from {string.Join(" or ", silent.Take(2))}" : ", and nobody knows whose")}");
    }

    /// <summary>The siren, or a relief team told on the way in.</summary>
    public void Everyone(int round, IEnumerable<int> all, bool withPlaces = false)
    {
        foreach (var id in all)
        {
            Learn(id, round);
            if (withPlaces)
                foreach (var r in _reports.Values) r.KnownBy.Add(id);
        }

        _dirty = true;
    }

    public void Gone(int subject)
    {
        if (_reports.Remove(subject)) _dirty = true;
    }

    public void Stir() => _dirty = true;

    private void Learn(int id, int round) => _knowSince.TryAdd(id, round);

    // ---- ground somebody has been shot on ----

    private readonly List<(Hex Hex, int Round, double Worth)> _shotOver = new();

    /// <summary>Somebody was hit here, or rounds went by, and one of us who is still up saw it.</summary>
    public void ShotOver(Hex hex, int round, double worth) => _shotOver.Add((hex, round, worth));

    private readonly List<(Hex Hex, int Round)> _fell = new();

    /// <summary>One of ours dropped here. Somebody can see this ground, and is waiting for the next.</summary>
    public void Fell(Hex hex, int round)
    {
        if (_fell.Any(f => _lay.Metres(f.Hex, hex) < 4 && round - f.Round < 12)) return;
        _fell.Add((hex, round));
        _dirty = true;
        _shooting = round;
        // Whoever did it is not far from there, even if nobody could say where.
        if (!_reports.Values.Any(r => round - r.Round <= 1)) HeardFight(round, hex, 12, _knowSince.Keys.ToList());
    }

    private int _shooting = -9;

    public bool Trap(Hex hex, int round) => _fell.Any(f => round - f.Round < _model.TrapRounds && _lay.Metres(f.Hex, hex) < 3.6);

    /// <summary>The place close by where one of ours has just been dropped, if there is one.</summary>
    public Hex? TrapBy(Hex hex, int round)
        => _fell.Where(f => round - f.Round < _model.TrapRounds && _lay.Metres(f.Hex, hex) is > 1 and < 14).OrderBy(f => _lay.Metres(f.Hex, hex)).Select(f => (Hex?)f.Hex).FirstOrDefault();

    /// <summary>Whether a way leads into one of those places, rather than out of it.</summary>
    public bool Deadly(IReadOnlyList<Hex> way, int round)
    {
        if (way.Count < 2) return false;
        foreach (var f in _fell.Where(f => round - f.Round < _model.TrapRounds))
        {
            var start = _lay.Metres(way[0], f.Hex);
            for (var i = 1; i < way.Count; i++)
                if (_lay.Metres(way[i], f.Hex) is < 3.6 and var near && near < start - 0.5) return true;
        }

        return false;
    }

    /// <summary>What crossing a hex should cost for what has happened there lately, in points of walking.</summary>
    public double Bloodied(Hex hex, int round)
    {
        var toll = Trap(hex, round) ? 160.0 : 0.0;
        foreach (var (at, when, worth) in _shotOver)
            if (round - when <= 4 && _lay.Metres(at, hex) is < 5 and var m) toll = Math.Max(toll, worth * (1 - m / 6) * Math.Pow(0.75, round - when));
        return toll;
    }

    /// <summary>
    /// Everybody a soldier has been told of or knows of who may still be looking, as eyes to keep out of sight of. Somebody who was behind a
    /// rock last round is taken to be behind it still.
    /// </summary>
    public List<Threat> Eyes(int round, IEnumerable<Threat> own, int? soldier = null)
    {
        var eyes = own.Select(t => t with { Credence = t.Fresh ? Math.Max(t.Credence, 0.7) : t.Credence }).ToList();
        foreach (var r in _reports.Values.Where(r => round - r.Round <= 3 && r.Certainty >= 50 && (soldier is not { } s || r.KnownBy.Contains(s))))
            if (eyes.All(e => e.Id != r.Subject && _lay.Metres(e.At, r.Place) > 3))
                eyes.Add(new Threat(r.Subject, _lay.Near(r.Place.Point(), 4) ?? r.Place, r.Blur, Stance.Standing, 0.8 - 0.15 * (round - r.Round), round - r.Round <= 1, false, r.Certainty, r.Heading));
        return eyes;
    }

    /// <summary>Whether it is his turn to move while the others of his team watch. They go by turns, round about.</summary>
    public bool HisBound(Soldier me, int round)
    {
        var plan = _flanks.Values.FirstOrDefault(p => p.Men.Contains(me.Id));
        if (plan is null) return true;
        var up = plan.Men.Where(_up.Contains).OrderBy(i => i).ToList();
        return up.Count < 2 || up.IndexOf(me.Id) % 2 == (round - plan.Since) % 2;
    }

    public Soldier? Partner(SideView view, Soldier me)
        => _flanks.Values.FirstOrDefault(p => p.Men.Contains(me.Id)) is { } plan
            ? view.Own.Where(s => s.InPlay && s.Id != me.Id && plan.Men.Contains(s.Id)).OrderBy(s => _lay.Metres(s.Hex, me.Hex)).FirstOrDefault() : null;

    private readonly HashSet<int> _up = new();

    // ---- ground already looked at ----

    public void Clear(IEnumerable<Hex> hexes, int round)
    {
        foreach (var h in hexes) _cleared[h] = round;
    }

    public bool IsClear(Hex hex, int round) => _cleared.TryGetValue(hex, out var r) && round - r <= 4;

    /// <summary>
    /// The next place worth looking: near where he was last known, outwards as time goes by, out of sight, not looked at yet and not where
    /// somebody else is already going.
    /// </summary>
    public Hex? NextSpot(Soldier me, Hex last, double blur, int age, Func<Hex, bool>? allowed = null)
    {
        var round = _settled;
        var reach = Math.Min(_model.SearchReach, 5 + blur * 0.6 + _model.FugitiveSpeed * (age + 0.5));
        var walk = _lay.Flood(me.Hex);
        var others = _spots.Where(s => s.Key != me.Id).Select(s => s.Value).ToList();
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

        if (best is { } b) _spots[me.Id] = b;
        else _spots.Remove(me.Id);
        return best;
    }

    // ---- who does what ----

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
        _errands.Clear();
        var round = view.Round;
        var people = view.Own.Where(s => s.InPlay && Knows(s.Id)).ToList();
        _up.Clear();
        _up.UnionWith(view.Own.Where(s => s.InPlay).Select(s => s.Id));
        if (people.Count == 0) return;
        MindTheOfficer(view, people);

        var live = _reports.Values.Where(r => round - r.Round <= _model.SearchRounds).ToList();
        var fronts = Fronts(live, round);
        // As long as somebody has one of them in his sights it is a fight; the moment nobody has, it is a chase.
        var hot = fronts.Any(f => f.Age == 0) || (fronts.Count > 0 && round - _shooting <= 1) || people.Any(p => view.ContactsOf(p.Id).Any(c => c.InView));
        if (hot) _pursuit = round;

        _sure |= view.Mission.AlarmRaised || live.Any(r => r.Subject == -1 || r.Certainty >= 75) || people.Any(p => p.Alertness == Alertness.Combat);
        if (!_sure)
        {
            // Somebody thinks he saw something. The nearest pair with nothing better to do goes to look; nobody turns out the barracks for it.
            if (fronts.Count == 0) return;
            var near = people.Where(p => DutyOf(p.Id) is Role.Patrolman or Role.Trooper).GroupBy(TeamOf)
                .Select(g => (Name: g.Key, Men: g.OrderBy(m => _lay.Walk(m.Hex, fronts[0].At) ?? 999).Take(2).ToList()))
                .OrderBy(t => (_lay.Walk(t.Men[0].Hex, fronts[0].At) ?? 999) + (DutyOf(t.Men[0].Id) == Role.Trooper ? 25 : 0)).Take(1).ToList();
            if (near.Count > 0) Hunt(view, near, fronts.Take(1).ToList());
            return;
        }

        if (fronts.Count == 0) (_troubleSince, _block) = (-1, null);
        else if (_troubleSince < 0) _troubleSince = round;
        _cutters.RemoveWhere(id => fronts.Count == 0 || !_up.Contains(id));

        var left = people.ToDictionary(p => p.Id);
        void Give(Soldier s, Errand e)
        {
            _errands[s.Id] = e;
            left.Remove(s.Id);
        }

        // Somebody always stays with the core, told or not; if the one who should be there is gone, the nearest who knows it takes his place.
        if (Core is { } core && !CoreGone)
        {
            bool Keeper(Soldier s) => _lay.Metres(HomeOf(s.Id), core) < 6 && DutyOf(s.Id) is not Role.Officer;
            var keeper = view.Own.FirstOrDefault(s => s.InPlay && Keeper(s));
            keeper ??= people.Where(s => DutyOf(s.Id) is not Role.Watchman).OrderBy(s => _lay.Walk(s.Hex, core) ?? 999).FirstOrDefault(s => (_lay.Walk(s.Hex, core) ?? 999) < 45);
            if (keeper is not null && left.ContainsKey(keeper.Id))
                Give(keeper, new Errand(Job.GuardCore, CoreWatch(core), Nearest(fronts, core), null, "staying with the core"));
        }

        // The alarm: the nearest who can get to a panel without going through them, if it has not gone already.
        if (!view.Mission.AlarmRaised && !view.Mission.PowerCut && live.Any(r => (r.Seen && r.Certainty >= 75) || r.Subject == -1 || people.Any(p => p.Alertness == Alertness.Combat)))
        {
            var runner = (from s in left.Values
                          where DutyOf(s.Id) is not Role.Watchman
                          // Somebody who only heard a bang looks up first and runs second.
                          where KnownSince(s.Id) < round || s.Alertness == Alertness.Combat || live.Any(r => r.Seen && r.Certainty >= 75 && r.KnownBy.Contains(s.Id))
                          from p in Panels
                          let walk = _lay.Walk(s.Hex, p.Hex)
                          where walk is not null && walk <= _model.AlarmRun && fronts.All(f => _lay.Metres(f.At, p.Hex) > 7)
                          let busy = (view.ContactsOf(s.Id).Any(c => c.InView && c.Rung >= Rung.Alerted) ? 12 : 0) + (s.Acted ? 9 : 0)
                          orderby walk + busy
                          select (Soldier: s, Panel: p)).FirstOrDefault();
            if (runner.Soldier is not null)
                Give(runner.Soldier, new Errand(Job.Alarm, runner.Panel.Hex, Nearest(fronts, runner.Panel.Hex), null, "going for the alarm"));
        }

        var spent = !CoreGone && !view.Own.Any(s => s.InPlay && (DutyOf(s.Id) is Role.Trooper or Role.Patrolman));
        // The exits stay watched and the officer stays where he can be found.
        foreach (var s in left.Values.Where(s => DutyOf(s.Id) is Role.Sentry or Role.Watchman or Role.Officer).ToList())
        {
            var home = HomeOf(s.Id);
            // An empty stand needs no guarding: he goes after them with the rest.
            if (CoreGone && Core is { } stand && DutyOf(s.Id) == Role.Sentry && _lay.Metres(home, stand) < 6) continue;
            var near = Nearest(fronts, home);
            if (DutyOf(s.Id) == Role.Officer)
            {
                // With nothing going on he is better out seeing his people than sitting in his office.
                if (fronts.Count > 0) Give(s, new Errand(Job.Direct, DirectFrom(view, s, people, fronts), near, null, "directing"));
                else left.Remove(s.Id);
                continue;
            }

            // When nobody is left to send, a far post is worth less than the core: he falls back on it instead of watching an empty yard.
            if (spent && DutyOf(s.Id) == Role.Sentry && Core is { } last && _lay.Metres(home, last) > 8 && (near is null || _lay.Metres(near.Value, home) > 25))
            {
                var by = _lay.Near(last.Point(), 9, h => _lay.HasCover(h) && _lay.Metres(h, last) > 3) ?? last;
                Give(s, new Errand(Job.Guard, by, near, null, "falling back on the core"));
                continue;
            }

            // Trouble that goes on somewhere else, or the core walking away, is worth more than an empty gate: he goes to get between them and
            // the way out. While they still have to come and fetch it one of the posts is left manned.
            if (fronts.Count > 0 && DutyOf(s.Id) == Role.Sentry && (CoreGone || Core is not { } kept || _lay.Metres(home, kept) > 16) && _lay.Metres(home, near!.Value) > 30 && _troubleSince >= 0
                && (CoreGone || (round - _troubleSince >= _model.CutOffAfter && (_cutters.Count == 0 || _cutters.Contains(s.Id)))))
            {
                _cutters.Add(s.Id);
                var block = CutOff(s, near.Value, fronts);
                Give(s, new Errand(Job.CutOff, block, near, null, $"cutting them off {_marks.Of(block)}"));
                continue;
            }

            Give(s, new Errand(Job.Hold, home, near, null, $"holding his post {_marks.Of(home)}"));
        }

        if (left.Count == 0) return;

        var teams = left.Values.GroupBy(TeamOf).Select(g => (Name: g.Key, Men: g.OrderBy(s => s.Id).ToList())).ToList();
        if (teams.Count == 0) return;
        if (fronts.Count > 0 && _officerDown >= 0 && !Directed(round) && !CoreGone)
        {
            DigIn(view, left.Values.ToList(), fronts);
            return;
        }

        _holes.Clear();
        teams = Joined(teams);

        if (fronts.Count > 0 && hot) Fight(view, people, teams, fronts);
        else if (fronts.Count > 0 && round - _pursuit <= _model.SearchRounds) Hunt(view, teams, fronts);
        else Watch(view, teams, fronts);
        foreach (var gone in _flanks.Keys.Where(k => !hot).ToList()) _flanks.Remove(gone);
    }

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

    /// <summary>Where the trouble is: the reports gathered into at most two places.</summary>
    private List<Front> Fronts(List<Report> live, int round)
    {
        // A noise adds nothing once somebody has seen who is making it.
        if (live.Any(r => r.Subject >= 0 && round - r.Round <= 1)) live = live.Where(r => r.Subject >= 0).ToList();
        double Weight(Report r) => Math.Pow(0.6, round - r.Round) / (1 + r.Blur / 10);
        var fronts = new List<Front>();
        var rest = live;
        while (rest.Count > 0 && fronts.Count < 2)
        {
            var heart = rest.OrderByDescending(r => rest.Where(o => _lay.Metres(o.Place, r.Place) < 14).Sum(Weight)).First();
            var close = rest.Where(o => _lay.Metres(o.Place, heart.Place) < 14).ToList();
            var at = _lay.Near(heart.Place.Point(), 6) ?? heart.Place;
            fronts.Add(new Front(at, close.Sum(Weight), close.Min(r => round - r.Round), heart.Blur, heart.Heading));
            rest = rest.Where(o => _lay.Metres(o.Place, heart.Place) >= 26).ToList();
        }

        return fronts;
    }

    private Hex? Nearest(List<Front> fronts, Hex from)
        => fronts.Count == 0 ? null : fronts.OrderBy(f => _lay.Metres(f.At, from) + f.Age * 10).First().At;

    private void Fight(SideView view, List<Soldier> people, List<(string Name, List<Soldier> Men)> teams, List<Front> fronts)
    {
        // An officer who is in the picture can keep one team busy in front while another goes round. Without him a team only looks after itself.
        var directed = Directed(view.Round);
        var hold = new HashSet<string>();
        var words = new List<string>();

        foreach (var front in fronts)
        {
            var mine = teams.Where(t => Nearest(fronts, t.Men[0].Hex) == front.At).OrderBy(t => t.Men.Min(m => _lay.Walk(m.Hex, front.At) ?? 999)).ToList();
            // Whoever was sent round goes on going round: the two teams do not swap jobs because one has got nearer.
            mine = mine.OrderBy(t => _flanks.ContainsKey(t.Name) ? 1 : 0).ToList();
            for (var i = 0; i < mine.Count; i++)
            {
                var (name, men) = mine[i];
                if (i >= (CoreGone ? 3 : 2))
                {
                    // Two teams are enough for one place. The rest see to it that this is not a trick to draw everybody off.
                    Watch(view, new List<(string, List<Soldier>)> { mine[i] }, fronts, evenPatrol: true);
                    continue;
                }

                var wholeTeamFixes = i == 0 && directed && mine.Count > 1;
                // Two men stay together, whichever they do.
                var fixers = wholeTeamFixes || (_officerDown >= 0 && !directed) || men.Count == 1 || _model.FlankShare <= 0 || (men.Count == 2 && (i == 0 || !directed))
                    ? men
                    : i > 0 && directed ? new List<Soldier>()
                    : men.OrderByDescending(m => Heavy(m) ? 1 : 0).ThenBy(m => _flanks.TryGetValue(name, out var on) && on.Men.Contains(m.Id) ? 1 : 0).ThenBy(m => _lay.Metres(m.Hex, front.At))
                        .Take(Math.Max(1, men.Count - (int)Math.Round(men.Count * _model.FlankShare))).ToList();
                var flankers = men.Except(fixers).ToList();
                // Told to go round, they look at the ground first. If there is no way that is not under somebody's eye they say so and hold.
                if (flankers.Count > 0 && !Flank(view, name, flankers, front.At, people.Where(p => !flankers.Contains(p)).ToList()))
                {
                    hold.Add(name);
                    fixers = men;
                    flankers = new List<Soldier>();
                }

                foreach (var m in fixers)
                    _errands[m.Id] = new Errand(Job.Fix, front.At, front.At, null, (Heavy(m) ? $"keeping their heads down {_marks.Of(front.At)}" : $"holding them {_marks.Of(front.At)}")
                        + (!directed && _officerDown >= 0 ? ", nobody telling him anything" : _flanks.TryGetValue(name, out var tried) && tried.NoWay ? ", no way round out of their sight" : ""), Heavy(m));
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
        if (directed && sent != _lastOrders) _orders = _lastOrders = sent;
        _trace.Settle(view, $"trouble {string.Join(" and ", fronts.Select(f => _marks.Of(f.At)))}; {string.Join("; ", words)}");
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
        var eyes = Eyes(round, Array.Empty<Threat>());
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
        var away = front.Heading ?? (Core is { } core ? Bearing.Of(core, trouble) : null) ?? 180;
        var there = trouble.Point();
        var walk = _lay.Flood(man.Hex);
        var eyes = Eyes(_settled, Array.Empty<Threat>());
        var best = man.Hex;
        var least = double.MaxValue;
        foreach (var turn in new[] { 0, -30, 30, -60, 60, -90, 90 })
            foreach (var metres in new[] { 18.0, 25 })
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
    private bool _hadOfficer;
    private (Hex Spot, Hex Trouble)? _direct;

    /// <summary>Who gives the orders: the officer, and some rounds after he is gone the next man who feels like one.</summary>
    public int? InCharge { get; private set; }

    private bool Directed(int round) => _officerDown < 0 ? _hadOfficer : InCharge is not null && round - _officerDown >= _model.Leaderless;

    /// <summary>
    /// When the officer stops answering nobody puts the teams together any more: each holds where it is and fights for itself, until
    /// somebody takes it on himself.
    /// </summary>
    private void MindTheOfficer(SideView view, List<Soldier> people)
    {
        var officer = view.Own.FirstOrDefault(s => s.InPlay && DutyOf(s.Id) == Role.Officer);
        if (officer is not null)
        {
            _hadOfficer = true;
            InCharge = officer.Id;
            return;
        }

        if (!_hadOfficer) return;
        if (_officerDown < 0)
        {
            _officerDown = view.Round;
            InCharge = null;
            _flanks.Clear();
            _trace.Settle(view, "the officer is down: nobody is putting it together");
        }

        if (view.Round - _officerDown < _model.Leaderless || people.Any(p => p.Id == InCharge)) return;
        var next = people.Where(p => DutyOf(p.Id) is not Role.Watchman).OrderByDescending(p => p.Name.StartsWith("Sgt", StringComparison.Ordinal) ? 100 : p.Stats.Initiative).ThenBy(p => p.Id).FirstOrDefault();
        if (next is null) return;
        InCharge = next.Id;
        _trace.Settle(view, $"{next.Name} takes over");
    }

    private readonly Dictionary<int, Hex> _holes = new();

    /// <summary>
    /// With nobody to say otherwise each finds the best cover he can get to, near somebody he knows, with a line to where they are thought to
    /// be; and there he stays and shouts down the radio until somebody answers.
    /// </summary>
    private void DigIn(SideView view, List<Soldier> men, List<Front> fronts)
    {
        var eyes = Eyes(view.Round, Array.Empty<Threat>());
        foreach (var m in men)
        {
            var trouble = Nearest(fronts, m.Hex)!.Value;
            if (!_holes.TryGetValue(m.Id, out var hole))
            {
                var walk = _lay.Flood(m.Hex);
                hole = m.Hex;
                var least = double.MaxValue;
                foreach (var h in Lay.Around(m.Hex, 11))
                {
                    if (!_lay.Field.CanStand(h) || !_lay.HasCover(h) || walk[h] > 65 || _holes.Values.Any(o => _lay.Metres(o, h) < 2.6)) continue;
                    var price = walk[h] / 5 * 0.4 + (eyes.Count == 0 ? 0 : eyes.Max(e => _lay.Exposure(e.At, Stance.Standing, h, Stance.Crouching))) * 14
                                - _lay.Exposure(h, Stance.Standing, trouble, Stance.Standing) * 4 - (_lay.Field.BuildingAt(h) is null ? 0 : 1.5)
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
        var eyes = Eyes(view.Round, Array.Empty<Threat>());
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
        var pairs = teams.SelectMany(t => Pairs(t.Men)).OrderBy(p => _lay.Walk(p[0].Hex, fronts[0].At) ?? 999).ToList();
        var words = new List<string>();
        for (var i = 0; i < pairs.Count; i++)
        {
            var front = fronts[i % fronts.Count];
            var towards = Ahead(front);
            var pair = pairs[i];
            // Two pairs look; whoever is left goes back to watching doors, so that they are not all in one bush.
            if (i >= 2 * fronts.Count)
            {
                Watch(view, new List<(string, List<Soldier>)> { ("rest", pair.ToList()) }, fronts);
                continue;
            }

            if (pair.Length == 1 && _sure && !CoreGone)
            {
                // The last of them does not go beating the bushes alone. He finds cover with a view of the place and waits for help.
                _errands[pair[0].Id] = new Errand(Job.Cover, front.At, front.At, null, $"on his own, watching {_marks.Of(front.At)}");
                words.Add($"{pair[0].Name} watching, on his own");
                continue;
            }

            var looker = pair.OrderBy(m => (_lookers.Contains(m.Id) ? -15 : 0) + (_lay.Walk(m.Hex, front.At) ?? 999)).First();
            foreach (var m in pair) _lookers.Remove(m.Id);
            _lookers.Add(looker.Id);
            _errands[looker.Id] = new Errand(Job.Search, towards, front.At, pair.Length > 1 ? pair.First(m => m != looker).Id : null, CoreGone ? $"after whoever has the core, {_marks.Of(towards)}" : $"looking for them {_marks.Of(towards)}");
            foreach (var m in pair.Where(m => m != looker))
                _errands[m.Id] = new Errand(Job.Cover, front.At, front.At, looker.Id, $"covering {looker.Name}");
            words.Add($"{looker.Name} looking{(pair.Length > 1 ? ", covered by " + pair.First(m => m != looker).Name : "")}");
        }

        _trace.Settle(view, $"{(_sure ? "lost them" : "somebody may be")} {_marks.Of(fronts[0].At)}; {string.Join("; ", words)}");
    }

    private readonly HashSet<int> _lookers = new();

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

    private Hex? _coreWatch;

    /// <summary>Where to stand to have the core under one's eyes, a few steps off and with something to get behind.</summary>
    private Hex CoreWatch(Hex core)
        => _coreWatch ??= Lay.Around(core, 6)
            .Where(h => h != core && _lay.Field.CanStand(h) && _lay.Field.BuildingAt(h) == _lay.Field.BuildingAt(core) && (_lay.Walk(h, core) ?? 99) < 7
                        && _lay.Exposure(h, Stance.Crouching, core, Stance.Standing) > 0.5)
            .OrderByDescending(h => Math.Min(4, _lay.Metres(h, core)) + (_lay.HasCover(h) ? 1.5 : 0) - Math.Max(0, (_lay.Walk(h, core) ?? 0) - _lay.Metres(h, core)))
            .Cast<Hex?>().FirstOrDefault() ?? core;

    /// <summary>Nothing to chase: stand where it would matter, two to a door, looking out.</summary>
    private void Watch(SideView view, List<(string Name, List<Soldier> Men)> teams, List<Front> fronts, bool evenPatrol = false)
    {
        var doors = GuardSpots();
        var used = _errands.Values.Where(e => e.Job == Job.Guard).Select(e => e.Where).ToList();
        foreach (var m in teams.SelectMany(t => t.Men))
        {
            // A patrol goes back to walking its beat: that is how the rest of the fence gets watched.
            if (DutyOf(m.Id) == Role.Patrolman && !evenPatrol) continue;
            var spot = doors.Where(d => used.All(u => _lay.Metres(u, d) > 2.5)).OrderBy(d => used.Count(u => _lay.Metres(u, d) < 9) * 25 + (_lay.Walk(m.Hex, d) ?? 999)).Cast<Hex?>().FirstOrDefault() ?? m.Hex;
            used.Add(spot);
            _errands[m.Id] = new Errand(Job.Guard, spot, Nearest(fronts, spot), null, $"watching the {_doorNames.GetValueOrDefault(spot, "way in")}");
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
