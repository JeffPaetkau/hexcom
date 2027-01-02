using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Minds;

/// <summary>What a soldier is out to do besides stay alive and hit something: a place to be near, and how much that matters.</summary>
/// <param name="Goal">Walking points to where he should be, from everywhere (see <see cref="Lay.Flood"/>). Null for no pull.</param>
/// <param name="Room">Metres from it that are as good as there.</param>
/// <param name="Pull">Hit points a metre further is worth.</param>
/// <param name="Post">A place he will not go further than <paramref name="Leash"/> from.</param>
/// <param name="Nerve">Multiplier on the danger he counts: below one for somebody told to push.</param>
/// <param name="Suppress">Fire at them is worth something even when it is unlikely to hit.</param>
/// <param name="Quiet">What firing at all costs, for somebody who would rather not be heard yet.</param>
/// <param name="InSightOf">Something he must not let out of his sight: he goes nowhere that he could not see it from.</param>
internal sealed record Want(
    Lay.Distances? Goal = null, double Room = 2, double Pull = 0.5, Hex? Post = null, double Leash = 999,
    double Nerve = 1, bool Suppress = false, double Quiet = 0, Hex? InSightOf = null);

/// <summary>The best found: where to end up, how, and what to shoot from where on the way.</summary>
internal sealed record Intent(
    Hex End, Stance EndStance, Stance ShootStance, int? Target, string Mode, bool ShootFirst, double Score, double Gain, double Risk, double Task)
{
    public string Detail => $"gain {Gain:0.0}, risk {Risk:0.0}, task {Task:0.0}";
}

/// <summary>
/// The sums both sides do under fire: what each place in reach is worth to shoot from and to be shot at in, in hit points. Few terms, all of
/// them things a soldier would say aloud: I can hit him from there, they can hit me there, it is nearer where I should be, there is a mate
/// too close.
/// </summary>
internal sealed class Fighter
{
    private const int MostPlaces = 260;

    private readonly Lay _lay;
    private readonly MindModel _model;

    /// <summary>What the others are taken to be armed with.</summary>
    public Firearm Theirs { get; init; } = Armoury.GuardRifle;

    public Fighter(Lay lay, MindModel model)
    {
        _lay = lay;
        _model = model;
    }

    /// <summary>Whether a way goes where one of his own has just been dropped. Nobody follows him through the same door.</summary>
    public Func<IReadOnlyList<Hex>, bool> Deadly { get; set; } = _ => false;

    // ---- the two basic questions ----

    /// <summary>The chance of a shot at somebody who is in the line, by the sum the rules use, near enough to compare places by: nobody thinks of who is on the move or above whom.</summary>
    private double Odds(Firearm w, FireMode mode, int skill, double metres, Hex from, Hex at, Stance stance, bool aware = true)
    {
        var points = Prices.WeaponPoints(w, mode, metres, skill);
        if (points <= 0) return 0;
        var cover = aware ? _lay.Field.CoverAgainst(at, _lay.Field.Stand(from).Plan, out _) : Cover.None;
        if (metres < Prices.Adjacent && cover == Cover.None) return 0.97;
        return Math.Clamp((points - Prices.CoverPoints(cover) - (cover != Cover.None && stance == Stance.Crouching ? Prices.CrouchedInCover : 0)) / 100.0, Prices.Least, Prices.Most);
    }

    /// <summary>The damage somebody he believes in might do him in a round, standing or crouching there. </summary>
    public double Danger(Hex hex, Stance stance, Threat t)
    {
        var metres = _lay.Metres(hex, t.At);
        if (metres > 90) return 0;
        // At a corner he would be leaning out at the man, and so might the man be at him.
        var seen = Math.Max(_lay.Field.Exposure(t.At, Stance.Standing, hex, stance, eyeLeans: t.Awake, bodyLeans: true), t.Fresh ? 0 : 0.05);
        if (metres < 2) seen = Math.Max(seen, 0.6);

        // Where he is thought to be may be a metre out, so that a sliver is a line and it may be none: full weight only from a fifth of the man on.
        return t.Credence * Math.Min(1, seen * 5) * Odds(Theirs, Theirs.Mode("Standard") ?? Theirs.Modes[0], 10, metres, t.At, hex, stance) * Theirs.Damage * 1.9;
    }

    public double Danger(Hex hex, Stance stance, IReadOnlyList<Threat> threats)
    {
        var sum = 0.0;
        foreach (var t in threats) sum += Danger(hex, stance, t);
        return sum;
    }

    /// <summary>The chance one round of his would have from there, as he believes in the target.</summary>
    public double Chance(Soldier me, Hex from, Stance stance, Threat t, FireMode mode)
    {
        var metres = _lay.Metres(from, t.At);
        if (metres > me.Weapon.Range) return 0;
        if (metres < 1.8) return 0.97;
        var look = _lay.Field.LookAt(from, stance, t.At, t.Stance, eyeLeans: true, bodyLeans: t.LooksAt(from));
        if (look.Eyes < 0.02) return 0;
        return look.For(me.Weapon.Family) <= 0 ? 0 : Odds(me.Weapon, mode, me.Stats.Aim, metres, from, t.At, t.Stance);
    }

    /// <summary>Rounds he can fire before he has to stop and see to his weapon.</summary>
    public static int RoundsReady(Soldier me)
        => me.Weapon.Magazine > 0 ? me.Loaded
            : me.Weapon.HeatPerRound > 0 ? Math.Max(0, (me.Weapon.HeatLimit - me.Heat) / me.Weapon.HeatPerRound) : 99;

    /// <summary>What a number of points spent shooting at somebody from there is worth, and in which mode.</summary>
    public (double Worth, string Mode, double Chance) Shooting(Soldier me, Hex from, Stance stance, Threat t, int ap, bool suppress)
    {
        var best = (Worth: 0.0, Mode: "", Chance: 0.0);
        var ready = RoundsReady(me);

        // Somebody behind him he has to turn to first; from another hex he would be facing the way he went there.
        var way = from == me.Hex ? me.Facing : Bearing.Of(me.Hex, from) ?? me.Facing;
        var apart = Bearing.Of(from, t.At) is { } toward ? Bearing.Apart(way, toward) : 0;
        var about = RuleBook.Default.Noticing.Beyond(apart, me.Alertness) ? me.Stats.Costs.Turn(RuleBook.Default.Prices.TurnPerSixth * apart / 60) : 0;
        foreach (var mode in me.Weapon.Modes)
        {
            var cost = me.Stats.Costs.Shot(mode.Ap);
            if (cost + about > ap || ready < mode.Rounds) continue;
            var chance = Chance(me, from, stance, t, mode);
            if (chance <= 0) continue;
            var shots = Math.Min((ap - about) / cost, ready / mode.Rounds);
            // Out of breath from the run: the first of them is worse.
            if (from == me.Hex ? me.Winded : Pace == Gait.Run) chance = Math.Max(0.02, chance - RuleBook.Default.Paces.OutOfBreath / shots);
            var damage = Hits(chance, shots, mode.Rounds) * me.Weapon.Damage;
            var down = Math.Min(1, damage / 28.0);
            var worth = Math.Min(damage, 32) + _model.DownBonus * 28 * down * down;
            // A long shot costs a round and shows where he is; only somebody told to keep heads down takes it for its own sake.
            if (chance < _model.PoorShot) worth = suppress && mode.Rounds > 1 ? Math.Max(worth, 3.0) : worth * 0.15;
            else if (suppress && mode.Rounds > 1) worth += 2.5;
            worth *= t.Credence;
            if (worth > best.Worth) best = (worth, mode.Name, chance);
        }

        return best;
    }

    /// <summary>
    /// Whether a grenade does more good than the same points spent shooting at any of them from where he stands, by the measure of <see cref="Shooting"/>,
    /// with one of his own caught in it counting double against it.
    /// </summary>
    public bool BetterThrown(SideView view, Soldier me, IReadOnlyList<Threat> threats, OrderPlan toss)
    {
        var good = toss.Blast!.Victims.Sum(v => view.Own.Any(o => o.Id == v.Soldier) ? -2 * v.ExpectedDamage : v.ExpectedDamage + _model.DownBonus * 28 * v.DownChance);
        return threats.All(t => Shooting(me, me.Hex, me.Stance, t, toss.Cost, false).Worth < good);
    }

    /// <summary>
    /// How many rounds he can expect to land. Everybody knows how a burst climbs and how the second and third hurried shot go wide, so nobody
    /// counts on them.
    /// </summary>
    private static double Hits(double chance, int shots, int rounds)
    {
        var sum = 0.0;
        for (var s = 0; s < shots; s++)
            for (var r = 0; r < rounds; r++) sum += Math.Max(Prices.Least, chance - s * Prices.PerFurtherShot - r * Prices.PerFurtherRound);
        return sum;
    }

    /// <summary>The chance that at least one round of a burst lands.</summary>
    public double AnyHit(double chance, int rounds)
        => 1 - Enumerable.Range(0, rounds).Aggregate(1.0, (miss, r) => miss * (1 - (chance <= 0 ? 0 : Math.Max(Prices.Least, chance - r * Prices.PerFurtherRound))));

    private static readonly ShootingRules Prices = RuleBook.Default.Shooting;

    /// <summary>How he would go: see <see cref="Mover.Pace"/>.</summary>
    public Gait Pace { get; set; }

    /// <summary>The order that takes him where he has chosen to be. Who would shoot from there walks if that leaves him the points: he shoots better for it.</summary>
    public MoveOrder Go(SideView view, Soldier me, Intent intent)
    {
        var walk = new MoveOrder(intent.End);
        if (Pace != Gait.Run) return new MoveOrder(intent.End, Pace);
        // With nobody to shoot at from there he still wants to be able to when he is: enough left that the bank buys a quick shot.
        var mode = intent.Target is null || intent.ShootFirst ? null : me.Weapon.Mode(intent.Mode);
        var needs = mode is null ? _model.ShotKept : me.Stats.Costs.Shot(mode.Ap) + (intent.ShootStance == Stance.Standing ? 0 : 8) + (intent.EndStance == intent.ShootStance ? 0 : 8);
        return view.Plan(walk) is { Allowed: true } plan && plan.ApAfter >= needs ? walk : walk with { Gait = Gait.Run };
    }

    // ---- the choice ----

    /// <summary>Looks over everywhere he can get to and weighs shooting, being shot at, and what he is there for.</summary>
    public Intent Choose(SideView view, Soldier me, IReadOnlyList<Threat> threats, Want want, IReadOnlyList<Soldier> mates, int salt, int ap, double mistake, bool leave = false)
    {
        var reach = view.Reach(me, Pace, ap);
        var frail = 1 + 0.8 * (1 - (double)me.HitPoints / me.Stats.HitPoints);
        var nerve = _model.Caution * want.Nerve * frail;
        var shootable = threats.Where(t => t.Shootable || t.Fresh).ToList();

        // What he could do from here before going anywhere: shoot, then get behind something.
        var here = Best(me, me.Hex, me.Stance, shootable, ap, want.Suppress);

        var taken = mates.Select(m => m.Hex).ToHashSet();
        var places = new List<(Hex Hex, int Cost, double Guess)>();
        foreach (var r in reach.All)
        {
            if (r.Hex == me.Hex && leave) continue;
            if (r.Hex != me.Hex)
            {
                if (taken.Contains(r.Hex) || r.Cost > ap) continue;
                if (want.Post is { } post && _lay.Metres(post, r.Hex) > want.Leash && _lay.Metres(post, r.Hex) >= _lay.Metres(post, me.Hex)) continue;
                if (want.InSightOf is { } kept && _lay.Exposure(r.Hex, Stance.Standing, kept, Stance.Standing) < 0.3) continue;
            }

            var cover = _lay.HasCover(r.Hex);
            if (!cover && r.Hex != me.Hex && ((r.Hex.Q % 3) != 0 || (r.Hex.R % 3) != 0)) continue;
            places.Add((r.Hex, r.Hex == me.Hex ? 0 : r.Cost, (cover ? 4 : 0) - Task(want, r.Hex) - r.Cost * 0.02));
        }

        if (places.Count > MostPlaces)
            places = places.OrderByDescending(p => p.Hex == me.Hex ? 1e9 : p.Guess).Take(MostPlaces).ToList();

        Intent? best = null;
        var likely = new List<Intent>();
        foreach (var (hex, cost, _) in places)
        {
            best = null;
            var task = Task(want, hex);
            var crowd = 0.0;
            foreach (var m in mates)
            {
                var gap = _lay.Metres(hex, m.Hex);
                if (gap < _model.Elbow) crowd += 2.5 * (1 - gap / _model.Elbow) + 0.8;
            }

            var haste = hex == me.Hex ? -2.2 : cost * 0.012;
            var blur = mistake * Luck(salt, hex);
            foreach (var end in Stances)
            {
                var risk = nerve * Danger(hex, end, threats);
                if (!_lay.HasCover(hex)) risk += 0.6;
                var left = ap - cost - (hex == me.Hex && end == me.Stance ? 0 : hex != me.Hex && end == Stance.Standing ? 0 : 8);
                if (left < 0) continue;

                // Shoot from there, in the stance he ends in or up and down again.
                foreach (var shoot in Stances)
                {
                    if (shoot == Stance.Crouching && end == Stance.Standing) continue;
                    var forShots = shoot == end ? left : left - 8;
                    var gain = Best(me, hex, shoot, shootable, forShots, want.Suppress);
                    var kept = gain.Worth > 0 ? 0 : Holding(me, hex, end, threats, left);
                    var score = gain.Worth - (gain.Worth > 0 ? want.Quiet : 0) + kept - risk - task - crowd - haste + blur;
                    if (best is null || score > best.Score)
                        best = new Intent(hex, end, shoot, gain.Target, gain.Mode, false, score, gain.Worth + kept, risk, task);
                }

                // Or shoot now and be there by the end.
                if (hex != me.Hex && here.Target is not null && ap - here.Cost - cost - (end == Stance.Standing ? 0 : 8) >= 0)
                {
                    var now = Best(me, me.Hex, me.Stance, shootable, ap - cost - (end == Stance.Standing ? 0 : 8), want.Suppress);
                    var score = now.Worth - (now.Worth > 0 ? want.Quiet : 0) - risk - task - crowd - haste + blur;
                    if (now.Worth > 0 && score > best!.Score)
                        best = new Intent(hex, end, me.Stance, now.Target, now.Mode, true, score, now.Worth, risk, task);
                }
            }
            if (best is not null) likely.Add(best);
        }

        // What it costs to get there: the best few again, with somebody taking a shot at him on the way.
        best = null;
        foreach (var i in likely.OrderByDescending(i => i.Score).Take(8))
        {
            var after = i with { Score = i.Score - nerve * OnTheWay(view, me, i.End, threats) };
            if (best is null || after.Score > best.Score) best = after;
        }

        return best ?? new Intent(me.Hex, me.Stance, me.Stance, null, "", false, 0, 0, 0, 0);
    }

    /// <summary>What crossing to a place might cost him: one shot from each who could follow him over the open part of it.</summary>
    private double OnTheWay(SideView view, Soldier me, Hex to, IReadOnlyList<Threat> threats)
    {
        if (to == me.Hex) return 0;
        var way = Mover.Way(view, to, Pace);
        var sum = Deadly(way) ? 60.0 : 0.0;
        foreach (var t in threats.Where(t => t.Fresh))
        {
            double worst = 0, open = 0;
            for (var i = 1; i < way.Count - 1; i++)
            {
                if (_lay.Exposure(t.At, Stance.Standing, way[i], Stance.Standing) is not > 0.3) continue;
                open += _lay.Metres(way[i - 1], way[i]);
                worst = Math.Max(worst, Odds(Theirs, Theirs.Mode("Standard") ?? Theirs.Modes[0], 10, _lay.Metres(t.At, way[i]), t.At, way[i], Stance.Standing));
            }

            sum += t.Credence * worst * 8 * Math.Min(1, open / 6);
        }

        return sum;
    }

    /// <summary>
    /// How wrong he is about a place this turn, -1 to 1. The same each time he looks at it, so that he does not dither.
    /// </summary>
    internal static double Luck(int salt, Hex hex)
    {
        unchecked
        {
            var h = (uint)salt * 2654435761u ^ (uint)hex.Q * 73856093u ^ (uint)hex.R * 19349663u;
            h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16;
            return h / (double)uint.MaxValue * 2 - 1;
        }
    }

    private static readonly Stance[] Stances = { Stance.Crouching, Stance.Standing };

    private double Task(Want want, Hex hex)
    {
        if (want.Goal is null) return 0;
        var metres = Math.Min(200, want.Goal[hex] / 5.0);
        return want.Pull * Math.Max(0, metres - want.Room);
    }

    private (double Worth, int? Target, string Mode, int Cost) Best(Soldier me, Hex from, Stance stance, List<Threat> targets, int ap, bool suppress)
    {
        var best = (Worth: 0.0, Target: (int?)null, Mode: "", Cost: 0);
        foreach (var t in targets)
        {
            var (worth, mode, _) = Shooting(me, from, stance, t, ap, suppress);
            // Somebody who is not in view now may have gone by the time he gets there.
            if (!t.Shootable) worth *= from == me.Hex ? 0 : 0.4;
            if (worth > best.Worth) best = (worth, t.Id, mode, me.Stats.Costs.Shot(me.Weapon.Mode(mode)!.Ap));
        }

        return best;
    }

    /// <summary>What points in the bank are worth there: a snap shot at whoever shows himself where he is looking.</summary>
    private double Holding(Soldier me, Hex hex, Stance stance, IReadOnlyList<Threat> threats, int left)
    {
        var bank = (int)(left * 0.7);
        var snap = me.Weapon.Modes[0];
        if (bank < me.Stats.Costs.Shot(snap.Ap) || RoundsReady(me) < snap.Rounds) return 0;
        var best = 0.0;
        foreach (var t in threats)
        {
            // He will show himself standing, more or less where he was.
            var chance = Chance(me, hex, stance, t with { Stance = Stance.Standing }, snap);
            best = Math.Max(best, t.Credence * chance * me.Weapon.Damage);
        }

        // Whoever may turn up, a man with a shot in hand is better placed than one who has just run himself out.
        return _model.Later * best + 1.2;
    }
}
