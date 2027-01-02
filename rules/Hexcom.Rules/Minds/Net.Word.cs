using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Minds;

/// <summary>
/// Who knows what. Nothing in here is common property: each thing has the list of those who saw it, heard it or were told, and it grows only
/// when one of them says it out loud and somebody is reached.
/// </summary>
internal sealed partial class Net
{
    /// <summary>One of ours who is down.</summary>
    private sealed class Loss
    {
        public int Soldier;
        public Hex Hex;
        public int Round;
        public bool OnAir;
        public readonly HashSet<int> KnownBy = new();
    }

    /// <summary>Whoever is thinking just now: what he does not know does not count.</summary>
    public int Who { get; set; } = -1;

    // ---- the core ----

    private readonly HashSet<int> _coreGone = new();
    private bool _coreOnAir;

    public bool KnowsCoreGone(int soldier) => _coreGone.Contains(soldier);

    public void CoreMissed(IEnumerable<int> knowers, int round, bool onAir)
    {
        _coreOnAir |= onAir;
        foreach (var id in knowers)
        {
            _dirty |= _coreGone.Add(id);
            Learn(id, round);
        }

        if (onAir) _words++;
    }

    // ---- where they came from ----

    private readonly Dictionary<int, Hex> _cameBy = new();
    private readonly Dictionary<int, (Hex Spot, Place Out)> _watchers = new();

    /// <summary>
    /// The first he ever saw or was told of them, or a door that he did not leave open: that side is the side they came from, as far as he
    /// can tell, and most likely the way they mean to go home.
    /// </summary>
    public void FirstSign(int soldier, Hex place) => _dirty |= _cameBy.TryAdd(soldier, place);

    /// <summary>
    /// Whoever thinks of the back door: the nearest of those with nobody in their sights who has an idea where they came from. He goes to a
    /// place on their way home, well short of the way out itself, with something to get behind. He may be wrong about which way that is.
    /// </summary>
    private void WatchTheWayOut(SideView view, IEnumerable<Soldier> men, Action<Soldier, Errand> give)
    {
        var free = men.Where(m => _cameBy.ContainsKey(m.Id) && !_hot.Contains(m.Id)).ToList();
        foreach (var gone in _watchers.Keys.Where(id => free.All(m => m.Id != id)).ToList()) _watchers.Remove(gone);
        foreach (var m in free.Where(m => _watchers.ContainsKey(m.Id)).ToList())
        {
            Send(m, _watchers[m.Id]);
            free.Remove(m);
        }

        while (_watchers.Count < _model.BackDoor && free.Count > 0)
        {
            var (man, post) = free.Select(m => (Man: m, Post: WayHome(m))).Where(x => x.Post is not null).OrderBy(x => _lay.Flood(x.Man.Hex)[x.Post!.Value.Spot]).FirstOrDefault();
            if (post is not { } where) return;
            _watchers[man.Id] = where;
            Send(man, where);
            free.Remove(man);
        }

        void Send(Soldier m, (Hex Spot, Place Out) post)
            => give(m, new Errand(Job.CutOff, post.Spot, Nearest(_known[m.Id], post.Spot) ?? Core, null, $"watching the way they came, {_marks.Of(post.Spot)}"));
    }

    /// <summary>He is there for when they leave, so that nobody coming yet is no reason to go.</summary>
    public bool WatchesTheWayOut(int soldier) => _watchers.ContainsKey(soldier);

    private (Hex Spot, Place Out)? WayHome(Soldier man)
    {
        if (WaysOut.Count == 0) return null;
        var from = _cameBy[man.Id];
        var way = WaysOut.OrderBy(w => w.ToOut[from]).First();
        if (way.Spots.Count == 0) return null;
        // One look at the ground from where he is does for all of them; the other way about would be one for each.
        var walk = _lay.Flood(man.Hex);
        var spot = way.Spots.OrderBy(h => walk[h] / 5 * 0.3 + Math.Abs(_lay.Metres(h, way.Narrow) - 9)).First();
        return (spot, way.Out);
    }

    private sealed record Leaving(Place Out, Lay.Distances ToOut, Hex Narrow, IReadOnlyList<Hex> Spots);

    private List<Leaving>? _waysOut;

    /// <summary>
    /// What everybody who works here knows about each way out: where on the way to it from the core the fence leaves least room, and what there
    /// is to lie behind with a view of that. Worked out once, because it means looking at the whole place.
    /// </summary>
    private List<Leaving> WaysOut => _waysOut ??= FindWaysOut();

    public void LearnWaysOut() => _ = WaysOut;

    private List<Leaving> FindWaysOut()
    {
        var ways = new List<Leaving>();
        if (Core is not { } core) return ways;
        var fences = _lay.Field.Site.Walls.Where(w => w.Building is null && (w.Id.StartsWith("fence", StringComparison.Ordinal) || w.Id.StartsWith("wall", StringComparison.Ordinal))).ToList();
        var toCore = _lay.Flood(core);
        foreach (var place in _lay.Field.Site.Places.Where(p => p.Kind == PlaceKind.Exit))
        {
            if (_lay.Near(place.At) is not { } at || !toCore.Reaches(at)) continue;
            var toOut = _lay.Flood(at);
            var length = toOut[core];
            var line = Lay.Around(core, (int)_lay.Metres(core, at) + 8).Where(h => toCore.Reaches(h) && toCore[h] + toOut[h] <= length + 12 && _lay.Field.CanStand(h)).ToList();
            if (line.Count == 0) continue;
            // Not at the very door of the core and not out at the end, where he would be by himself.
            var middle = line.Where(h => toCore[h] > length * 0.25 && toCore[h] < length * 0.8).DefaultIfEmpty(line[0]).ToList();
            var narrow = middle.OrderBy(h => fences.Count == 0 ? 0 : Math.Min(6, Math.Round(fences.Min(w => Lay.Away(w.A, w.B, h.Point()))))).ThenBy(h => Math.Abs(toCore[h] - length * 0.5)).First();
            var spots = Lay.Around(narrow, 13).Where(h => _lay.Field.CanStand(h) && _lay.HasCover(h) && toCore.Reaches(h) && _lay.Metres(h, narrow) > 5 && _lay.Peek(h, narrow) > 0.4).ToList();
            ways.Add(new Leaving(place, toOut, narrow, spots));
        }

        return ways;
    }

    // ---- shooting ----

    private int _noises;

    /// <summary>Shooting with nobody's name to it. Each lot of it is known to those who heard that lot, or were told of it.</summary>
    public void HeardFight(int round, Hex place, double blur, IEnumerable<int> knowers, bool onAir = false)
    {
        var who = knowers.ToList();
        if (who.Count == 0) return;
        var r = _reports.Values.FirstOrDefault(x => x.Subject < 0 && x.Round == round && x.OnAir == onAir && _lay.Metres(x.Place, place) < 8 && who.All(x.KnownBy.Contains));
        if (r is null)
        {
            r = new Report { Subject = -1 - ++_noises };
            _reports[r.Subject] = r;
        }

        (r.Place, r.Blur, r.Round, r.OnAir) = (place, Math.Max(4, blur), round, onAir);
        foreach (var id in who)
        {
            r.KnownBy.Add(id);
            Learn(id, round);
        }

        foreach (var old in _reports.Where(x => round - x.Value.Round > 12).Select(x => x.Key).ToList()) _reports.Remove(old);
        _dirty = true;
    }

    /// <summary>Whether a sound he has in mind is shooting he heard, and no step of somebody's.</summary>
    public bool HeardFightBy(int soldier, Hex place, double blur)
        => _reports.Values.Any(r => r.Subject < 0 && r.KnownBy.Contains(soldier) && _lay.Metres(r.Place, place) <= Math.Max(6, blur + r.Blur));

    // ---- ground somebody has been shot on ----

    private readonly List<(Hex Hex, int Round, double Worth, HashSet<int> KnownBy)> _shotOver = new();
    private readonly List<Loss> _losses = new();

    /// <summary>Somebody was hit here, or rounds went by, and these saw it.</summary>
    public void ShotOver(Hex hex, int round, double worth, HashSet<int> witnesses)
    {
        if (witnesses.Count > 0) _shotOver.Add((hex, round, worth, witnesses));
    }

    /// <summary>One of ours dropped here. Somebody can see this ground, and is waiting for the next.</summary>
    public void Fell(int soldier, Hex hex, int round, IReadOnlyCollection<int> knowers, bool onAir = false)
    {
        if (knowers.Count == 0) return;
        var loss = _losses.FirstOrDefault(l => l.Soldier == soldier);
        if (loss is null) _losses.Add(loss = new Loss { Soldier = soldier, Hex = hex, Round = round });
        loss.OnAir |= onAir;
        if (onAir) _words++;
        var fresh = knowers.Where(loss.KnownBy.Add).ToList();
        if (fresh.Count == 0) return;
        _dirty = true;
        // Whoever did it is not far from there, even if nobody could say where.
        var blank = fresh.Where(id => !_reports.Values.Any(r => round - r.Round <= 1 && r.KnownBy.Contains(id))).ToList();
        if (round - loss.Round <= 2) HeardFight(round, hex, 12, blank, onAir);
    }

    /// <summary>He knows that one of theirs is down, or has been shot at. Nobody calms down after that.</summary>
    public bool Grave(int soldier) => _grave.ContainsKey(soldier);

    /// <summary>Since when each has known it.</summary>
    private readonly Dictionary<int, int> _grave = new();

    public void Shaken(int soldier, int round) => _dirty |= _grave.TryAdd(soldier, round);

    /// <summary>Since when he has known that one of them is down. Null if he knows of none.</summary>
    private int? LossKnown(int soldier) => _losses.Any(l => l.KnownBy.Contains(soldier)) ? _losses.Where(l => l.KnownBy.Contains(soldier)).Min(l => l.Round) : null;

    private Hex? LastTrouble(int soldier)
        => _reports.Values.Where(r => r.KnownBy.Contains(soldier)).OrderByDescending(r => r.Round).ThenByDescending(r => r.Seen).Select(r => (Hex?)r.Place).FirstOrDefault()
           ?? _losses.Where(l => l.KnownBy.Contains(soldier)).OrderByDescending(l => l.Round).Select(l => (Hex?)l.Hex).FirstOrDefault();

    public bool KnowsDown(int soldier, int fallen) => _losses.Any(l => l.Soldier == fallen && l.KnownBy.Contains(soldier));

    /// <summary>Somebody he knows is down and nobody has said so on the radio.</summary>
    public (int Soldier, Hex Hex)? Untold(int soldier, int round)
        => _losses.Where(l => !l.OnAir && l.KnownBy.Contains(soldier) && round - l.Round <= 6).OrderByDescending(l => l.Round).Select(l => ((int, Hex)?)(l.Soldier, l.Hex)).FirstOrDefault();

    public bool CoreUntold(int soldier) => !_coreOnAir && _coreGone.Contains(soldier);

    private IEnumerable<Loss> Traps(int round) => _losses.Where(l => round - l.Round < _model.TrapRounds && l.KnownBy.Contains(Who));

    public bool Trap(Hex hex, int round) => Traps(round).Any(f => _lay.Metres(f.Hex, hex) < 3.6);

    /// <summary>The place close by where one of ours has just been dropped, if he knows of one.</summary>
    public Hex? TrapBy(Hex hex, int round)
        => Traps(round).Where(f => _lay.Metres(f.Hex, hex) is > 1 and < 14).OrderBy(f => _lay.Metres(f.Hex, hex)).Select(f => (Hex?)f.Hex).FirstOrDefault();

    /// <summary>Whether a way leads into one of those places, rather than out of it.</summary>
    public bool Deadly(IReadOnlyList<Hex> way, int round)
    {
        if (way.Count < 2) return false;
        foreach (var f in Traps(round))
        {
            var start = _lay.Metres(way[0], f.Hex);
            for (var i = 1; i < way.Count; i++)
                if (_lay.Metres(way[i], f.Hex) is < 3.6 and var near && near < start - 0.5) return true;
        }

        return false;
    }

    /// <summary>What crossing a hex should cost for what he knows has happened there lately, in points of walking.</summary>
    public double Bloodied(Hex hex, int round)
    {
        var toll = Trap(hex, round) ? 160.0 : 0.0;
        foreach (var (at, when, worth, by) in _shotOver)
            if (round - when <= 4 && by.Contains(Who) && _lay.Metres(at, hex) is < 5 and var m) toll = Math.Max(toll, worth * (1 - m / 6) * Math.Pow(0.75, round - when));
        return toll;
    }

    // ---- ground already looked at ----

    private readonly Dictionary<(int Soldier, Hex Hex), int> _cleared = new();

    /// <summary>He has looked there, and whoever is beside him saw him do it.</summary>
    public void Clear(IEnumerable<Hex> hexes, int round, IReadOnlyCollection<int> knowers)
    {
        foreach (var h in hexes)
            foreach (var id in knowers) _cleared[(id, h)] = round;
    }

    public bool IsClear(Hex hex, int round) => _cleared.TryGetValue((Who, hex), out var r) && round - r <= 4;

    // ---- orders ----

    /// <summary>For how many rounds people go on doing what they were last told.</summary>
    private const int OrdersLast = 3;

    private readonly Dictionary<int, (int Round, int By)> _ordered = new();
    private (int Round, Hex Place)? _lastCall;

    /// <summary>Whoever is in charge has told these what to do.</summary>
    public void Ordered(int caller, Hex place, int round, IEnumerable<int> reached)
    {
        if (caller != InCharge) return;
        _lastCall = (round, place);
        _ordered[caller] = (round, caller);
        foreach (var id in reached)
        {
            _ordered[id] = (round, caller);
            Learn(id, round);
        }

        _wordsAnswered = _words;
        _toSend = (round, caller, reached.ToList(), false);
        StartChase(caller, place, round, reached.ToList());

        // By then what they know of the place may be old. It is where they are sent now.
        if (Grave(caller) && !KnowsCoreGone(caller)) HeardFight(round - 1, place, 10, reached.Append(caller).Where(id => !_reports.Values.Any(r => r.KnownBy.Contains(id) && round - r.Round <= 1)).ToList());
        _dirty = true;
    }

    /// <summary>What he was told still goes: by whoever is in charge, or by the officer for as long as he does not know that the officer is down.</summary>
    internal bool HasOrders(int soldier, int round)
        => _ordered.TryGetValue(soldier, out var o) && (o.By == InCharge || (o.By == _officer && !KnowsDown(soldier, _officer))) && round - o.Round <= OrdersLast;

    /// <summary>Where he would send them, if he is the one to say so and it is time he did.</summary>
    public Hex? OrdersDue(Soldier me, int round)
    {
        if (InCharge != me.Id) return null;
        if (ChaseDue(me, round) is { } gone) return gone;
        var near = _known.TryGetValue(me.Id, out var fronts) ? Nearest(fronts, me.Hex) : null;

        // One of theirs is down, or was shot at, and those he sent say nothing: he does not wait to be called again.
        if (Grave(me.Id) && !_alarmUp && _lastCall is { } sent && round - sent.Round >= _model.SendsMoreAfter) return near ?? LastTrouble(me.Id) ?? sent.Place;
        if (near is not { } place) return null;
        // Until the siren goes he answers every further call with another order, and no more than one a round.
        if (!_alarmUp && (_lastCall is not { } first || first.Round < round && _words > _wordsAnswered)) return place;
        if (!IsHot(me.Id)) return null;
        return _lastCall is { } last && _ordered.TryGetValue(me.Id, out var own) && own.By == me.Id && round - last.Round < OrdersLast && _lay.Metres(last.Place, place) < 14 ? null : place;
    }

    /// <summary>He knows the officer is down, or has heard nothing from him for so long that it comes to the same.</summary>
    private bool OnHisOwn(int soldier, int round)
        => _officerDown >= 0 && soldier != InCharge && !HasOrders(soldier, round) && (KnowsDown(soldier, _officer) || round - _officerDown > OrdersLast);
}
