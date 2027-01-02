using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

// Gas: a room full of people put to sleep. It spreads like smoke, between the walls, and is kept apart from it, since it hides nothing. Each side
// reckons with what it knows of: nobody walks into gas he knows about unless he is sent there, and nobody is kept out of gas he does not.
public sealed partial class Battle
{
    private sealed record Gassed(Cloud Cloud, Hex At, int Since, Soldier By, bool Thin)
    {
        public HashSet<Hex> Covers { get; } = Cloud.Covers.ToHashSet();
    }

    private readonly Dictionary<int, Gassed> _gas = new();
    private readonly HashSet<(Side Side, int Cloud)> _knowsGas = new();
    private readonly Dictionary<(Field Field, Hex At, int Version), Cloud> _fills = new();

    internal IReadOnlyList<GasCloud> GasKnownTo(Side side)
        => _gas.Where(g => _knowsGas.Contains((side, g.Key))).OrderBy(g => g.Key).Select(g => new GasCloud(g.Value.Cloud, g.Value.Thin, GoneBy(FieldOf(side), g.Value))).ToList();

    private bool InGas(Hex hex) => _gas.Count > 0 && _gas.Values.Any(g => g.Covers.Contains(hex));

    private bool InKnownGas(Side side, Hex hex) => _gas.Count > 0 && _gas.Any(g => _knowsGas.Contains((side, g.Key)) && g.Value.Covers.Contains(hex));

    /// <summary>Where it would stand, let off in a hex. Indoors it takes the floor of a room, or goes on through an open door; outdoors the air takes it.</summary>
    private Cloud GasFrom(Field field, Hex at)
    {
        var key = (field, at, field.Version);
        if (_fills.TryGetValue(key, out var known)) return known;
        if (_fills.Count > 400) _fills.Clear();
        var q = Rules.Quiet;
        return _fills[key] = field.BuildingAt(at) is null ? field.Fill(at, q.GasOutdoors, q.GasHeight) : field.Fill(at, q.GasIndoors, q.GasHeight, q.GasFloor);
    }

    /// <summary>The round at whose start it is gone, as the doors stand now.</summary>
    private int GoneBy(Field field, Gassed gas)
        => gas.Since + (gas.Thin ? 1 : Airs(field, gas.Cloud) ? Rules.Quiet.GasRoundsOpen : Rules.Quiet.GasRounds);

    /// <summary>A door stands open on it, or a window is broken.</summary>
    private static bool Airs(Field field, Cloud cloud) => field.Openings.Any(id => field.IsOpen(id) && Touches(field, cloud, id));

    private static bool Touches(Field field, Cloud cloud, string id)
    {
        var middle = field.MiddleOf(id);
        if (middle.DistanceTo(cloud.Centre.Plan) > cloud.Radius + 1) return false;
        for (var a = 0; a < 8; a++)
            if (cloud.Over(new Sites.Point(middle.X + 0.7 * Math.Cos(a * Math.PI / 4), middle.Z + 0.7 * Math.Sin(a * Math.PI / 4)))) return true;
        return false;
    }

    private OrderPlan PlanGas(Soldier s, ThrowOrder toss, IReadOnlyList<BlastLanding> landings, Where from, int points)
    {
        var field = FieldOf(s.Side);
        var clouds = landings.Take(6).Select(l => (l.Chance, Cloud: GasFrom(field, l.At), Thin: field.BuildingAt(l.At) is null)).ToList();
        var most = clouds.Sum(c => c.Chance);
        var likeliest = clouds[0];
        var inside = new List<GasVictim>();
        foreach (var v in _everyone)
            if (v.Side == s.Side) { if (v.InPlay) Add(v, v == s ? from.Hex : v.Hex, 0, 1, 0); }
            else if (ContactOf(s.Side, v) is { Rung: >= Rung.Searching } known) Add(v, known.Place, known.Blur, StillThere(known), known.RoundsOld);

        var core = _coreAt is { } lies && likeliest.Cloud.Covers.Contains(lies);
        var plan = Priced(s, toss, s.Stats.Costs.Handle(Rules.Quiet.GasAp), Hearers(s, toss.At, Rules.Quiet.CanisterHeard), points);
        var gone = GoneBy(field, new Gassed(likeliest.Cloud, landings[0].At, Round, s, likeliest.Thin));
        return plan with
        {
            Gas = new GasPlan(likeliest.Cloud, likeliest.Thin, !likeliest.Thin && !Airs(field, likeliest.Cloud), gone, inside, core, landings),
            Warning = inside.Any(v => _everyone[v.Soldier].Side == s.Side && v.Chance >= 0.1) ? "One of ours would breathe it"
                : likeliest.Thin ? "In the open it makes them cough and no more"
                : landings.Where(l => l.FallsShort).Sum(l => l.Chance) >= 0.1 ? "It may catch on something and fall short"
                : core ? $"The core lies in it: nobody can stay in there before round {gone}" : null,
        };

        void Add(Soldier v, Hex at, double blur, double there, int old)
        {
            // Somebody whose place is only roughly known may be in it or beside it.
            var about = blur < LeastBlur ? new List<Hex> { at } : About(at, blur);
            double breathes = 0, sleeps = 0;
            foreach (var (chance, cloud, thin) in clouds)
            {
                var share = chance / most * about.Count(h => cloud.Covers.Contains(h)) / about.Count;
                breathes += share;
                if (!thin) sleeps += share;
            }

            if (breathes >= 0.02) inside.Add(new GasVictim(v.Id, breathes * there, sleeps * there, there, old));
        }

        List<Hex> About(Hex at, double blur)
        {
            var reach = (int)Math.Ceiling(Math.Min(blur, 6));
            var all = new List<Hex> { at };
            for (var q = -reach; q <= reach; q++)
            for (var r = -reach; r <= reach; r++)
                if (new Hex(at.Q + q, at.R + r) is var h && h != at && h.Point().DistanceTo(at.Point()) <= Math.Min(blur, 6) && field.CanStand(h)) all.Add(h);
            return all;
        }
    }

    private void LetOffGas(Soldier thrower, Hex landed, int at)
    {
        var gas = new Gassed(GasFrom(Field, landed).With(++_clouds, 1), landed, Round, thrower, Field.BuildingAt(landed) is null);
        _gas[gas.Cloud.Id] = gas;
        KnowsGas(thrower.Side, gas, foundSo: false, at);
        Thud(null, thrower, landed, NoiseKind.Canister, Rules.Quiet.CanisterHeard);
        foreach (var s in InPlay.ToList()) if (gas.Covers.Contains(s.Hex)) Breathe(s, gas, at);
        foreach (var o in Opponents(thrower).ToList()) SeeGas(o);
    }

    private void KnowsGas(Side side, Gassed gas, bool foundSo, int at)
    {
        if (_knowsGas.Add((side, gas.Cloud.Id))) Note(new GasGrew(gas.Cloud, gas.Thin, foundSo), side.Flag(), at);
    }

    /// <summary>He gets it in his lungs: whatever he was doing or waiting to do, he does not.</summary>
    private void Breathe(Soldier s, Gassed gas, int at)
    {
        KnowsGas(s.Side, gas, foundSo: s.Side != gas.By.Side, at);
        if (s.Coughs) return;
        s.Coughs = true;
        s.Bank = 0;
        s.Watches = null;
        if (s == Active) s.Ap /= 2;
        CutShort(s, at);
        if (s.Held is not null)
        {
            s.Held = null;
            Note(new ArcDropped(s.Id), s.Side.Flag(), at);
        }

        Rouse(s, Alertness.Alert);
        var seen = Audience(s);
        Note(new Coughing(s.Id), seen, at);
        CoughAloud(s, seen, at);
    }

    /// <summary>
    /// It can be heard through a door. Of theirs whoever is near knows that something is wrong with him, and of the squad, that somebody in there has it; one
    /// of the squad who coughs gives himself away like that.
    /// </summary>
    private void CoughAloud(Soldier s, Sides seen, int at)
    {
        var near = InPlay.Where(o => o != s && !o.Coughs && Earshot(o, s.Where) < Rules.Quiet.CoughHeard).OrderBy(o => Earshot(o, s.Where)).ThenBy(o => o.Id).ToList();
        var others = near.Where(o => o.Side != s.Side).ToList();
        if (s.Side == Side.Player) Sound(s, s.Where, NoiseKind.Cough, Rules.Quiet.CoughHeard);
        else
        {
            if (others.Count > 0 && !seen.Includes(Side.Player))
            {
                var blur = Rules.Noise.BlurPerMetre * Earshot(others[0], s.Where);
                Note(new NoiseHeard(NoiseKind.Cough, Smear(s.Hex, blur, _echoes), blur, others[0].Id, others.Select(o => o.Id).ToArray(), false) { Behind = DoorBetween(others[0], s.Where) }, Sides.Player, at);
            }

            foreach (var friend in near.Where(o => o.Side == s.Side))
            {
                Rouse(friend, Alertness.Wary);
                if (_gas.Values.FirstOrDefault(g => g.Covers.Contains(s.Hex)) is { By: { InPlay: true } by } && by.Side != friend.Side) Suspect(friend, by, Rules.Noticing.SignWorth, s.Hex, 3);
            }
        }
    }

    /// <summary>His turn begins in it: that was too much for him. True if he is out cold.</summary>
    private bool Overcome(Soldier s)
    {
        if (!s.Coughs) return false;
        var gas = _gas.Values.FirstOrDefault(g => !g.Thin && g.Covers.Contains(s.Hex));
        s.CoughedAtFirst = true;
        if (gas is null)
        {
            s.Ap = Math.Min(s.Ap, Rules.Quiet.CoughingAp);
            return false;
        }

        s.OutCold = true;
        s.Ap = 0;
        var seen = Audience(s);
        GoDown(s, gas.By, seen, Clock, quietly: true);
        HearHimFall(s, gas.By, seen, Clock);
        return true;
    }

    private void CatchHisBreath(Soldier s)
    {
        if (!s.Coughs || !s.CoughedAtFirst || InGas(s.Hex)) return;
        s.Coughs = s.CoughedAtFirst = false;
        Note(new Recovered(s.Id), Audience(s));
    }

    /// <summary>What somebody who can hardly breathe is not up to.</summary>
    private static string? TooBreathless(Soldier s, Order order)
        => order is GoToOrder { Then: var then } ? TooBreathless(s, then) : s.Coughs && (order is FireOrder or KnifeOrder or ThrowOrder or ThrowInOrder or CallOrder or OverwatchOrder or ArmAmbushOrder or SpringAmbushOrder || order is UseOrder && s.Side == Side.Hostile)
            ? "He can do nothing but cough" : null;

    private void AirTheGas()
    {
        foreach (var (id, gas) in _gas.OrderBy(g => g.Key).ToList())
        {
            if (Round < GoneBy(Field, gas)) continue;
            _gas.Remove(id);
            var knew = Sides.None;
            foreach (var side in new[] { Side.Player, Side.Hostile })
                if (_knowsGas.Remove((side, id))) knew |= side.Flag();
            Note(new GasGone(id), knew);
        }
    }

    /// <summary>A door is opened on it, or a pane breaks: it comes out to whoever did that.</summary>
    private void GasComesOut(string opening, int at)
    {
        if (_gas.Count == 0 || !Field.IsOpen(opening)) return;
        foreach (var (id, gas) in _gas.OrderBy(g => g.Key).ToList())
        {
            if (gas.Thin || !Touches(Field, gas.Cloud, opening)) continue;
            var wider = new Gassed(GasFrom(Field, gas.At).With(id, 1), gas.At, gas.Since, gas.By, gas.Thin);
            _gas[id] = wider;
            foreach (var side in new[] { Side.Player, Side.Hostile })
                if (_knowsGas.Contains((side, id)) && Opened(side)) Note(new GasGrew(wider.Cloud, false), side.Flag(), at);
            foreach (var s in InPlay.ToList()) if (wider.Covers.Contains(s.Hex)) Breathe(s, wider, at);
        }

        bool Opened(Side side) => !_mistaken[(int)side].Contains(opening);
    }

    /// <summary>What he would let out by opening a door, as far as his side knows of any.</summary>
    private GasBehind? GasBehindDoor(Soldier s, string id, Where from)
    {
        if (_gas.Count == 0) return null;
        var field = FieldOf(s.Side);
        if (field.IsOpen(id)) return null;
        var known = _gas.Where(g => !g.Value.Thin && _knowsGas.Contains((s.Side, g.Key)) && Touches(field, g.Value.Cloud, id)).Select(g => g.Value.At).ToList();
        if (known.Count == 0) return null;
        var then = field.Suppose(id, true, () => known.SelectMany(at => GasFrom(field, at).Covers).ToHashSet());
        return new GasBehind(then.Contains(from.Hex), Friends(s).Where(f => !f.Coughs && then.Contains(f.Hex)).Select(f => f.Id).ToList());
    }

    /// <summary>He looks about him and may see it hanging there.</summary>
    private void SeeGas(Soldier observer)
    {
        if (_gas.Count == 0 || !observer.InPlay) return;
        foreach (var gas in _gas.Values.Where(g => !_knowsGas.Contains((observer.Side, g.Cloud.Id))).OrderBy(g => g.Cloud.Id).ToList())
        {
            if (!SeesCloud(observer, gas.Cloud)) continue;
            KnowsGas(observer.Side, gas, foundSo: true, Clock);
            Rouse(observer, Alertness.Alert);
            if (gas.By.InPlay && gas.By.Side != observer.Side) Suspect(observer, gas.By, Rules.Noticing.SignWorth, gas.At, 3);
        }
    }
}
