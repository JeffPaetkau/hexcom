using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;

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

    public void CoreMissed(IEnumerable<int> knowers, bool onAir)
    {
        _coreOnAir |= onAir;
        foreach (var id in knowers) _dirty |= _coreGone.Add(id);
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
        var fresh = knowers.Where(loss.KnownBy.Add).ToList();
        if (fresh.Count == 0) return;
        _dirty = true;
        // Whoever did it is not far from there, even if nobody could say where.
        var blank = fresh.Where(id => !_reports.Values.Any(r => round - r.Round <= 1 && r.KnownBy.Contains(id))).ToList();
        if (round - loss.Round <= 2) HeardFight(round, hex, 12, blank, onAir);
    }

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
        foreach (var id in reached) _ordered[id] = (round, caller);
        _dirty = true;
    }

    private bool HasOrders(int soldier, int round) => _ordered.TryGetValue(soldier, out var o) && o.By == InCharge && round - o.Round <= OrdersLast;

    /// <summary>Where he would send them, if he is the one to say so and it is time he did.</summary>
    public Hex? OrdersDue(Soldier me, int round)
    {
        if (InCharge != me.Id || !_known.TryGetValue(me.Id, out var fronts) || Nearest(fronts, me.Hex) is not { } place || !IsHot(me.Id)) return null;
        return _lastCall is { } last && _ordered.TryGetValue(me.Id, out var own) && own.By == me.Id && round - last.Round < OrdersLast && _lay.Metres(last.Place, place) < 14 ? null : place;
    }

    /// <summary>He knows the officer is down, or has heard nothing from him for so long that it comes to the same.</summary>
    private bool OnHisOwn(int soldier, int round)
        => _officerDown >= 0 && soldier != InCharge && !HasOrders(soldier, round) && (KnowsDown(soldier, _officer) || round - _officerDown > OrdersLast);
}
