using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

// Smoke: something to put between oneself and somebody else's eyes. Everything it does to noticing, aiming and forecasts follows from the one
// look through it, Field.LookAt. A side plans with the clouds it knows of, as it does with doors.
public sealed partial class Battle
{
    private sealed record Smoking(int Thins, int Gone, Side By);

    private readonly Dictionary<int, Smoking> _smokes = new();
    private readonly HashSet<(int Soldier, int Cloud)> _sawSmoke = new();
    private int _clouds;

    private OrderPlan PlanSmoke(Soldier s, ThrowOrder toss, IReadOnlyList<BlastLanding> landings)
    {
        var field = FieldOf(s.Side);
        var cloud = field.Fill(landings[0].At, Rules.Smoke.Radius, Rules.Smoke.Height);
        var cuts = new List<CutView>();
        foreach (var contact in Contacts(s.Side).Concat(Remembered(s.Side)))
        foreach (var own in InPlay.Where(o => o.Side == s.Side))
        {
            var (his, ours) = (WouldLean(contact), Leans(own, contact.Place));
            var before = field.LookAt(contact.Place, contact.Stance, own.Hex, own.Stance, his, ours).Eyes;
            if (before < Rules.Noticing.LeastExposure) continue;

            var open = field.InClearAir(contact.Place, contact.Stance, own.Hex, own.Stance, his, ours).Eyes;
            var after = open * field.Clear(Body.Eye(field.Stand(contact.Place), contact.Stance), Body.Chest(field.Stand(own.Hex), own.Stance), cloud);
            if (after < before - 0.02) cuts.Add(new CutView(contact.Subject, own.Id, before, after));
        }

        return Priced(s, toss, s.Stats.Costs.Handle(Rules.Grenades.Ap), Nobody) with
        {
            Smoke = new SmokePlan(cloud, Round + Rules.Smoke.ThickRounds, Round + Rules.Smoke.ThickRounds + Rules.Smoke.ThinRounds, cuts, landings),
            Warning = landings.Where(l => l.FallsShort).Sum(l => l.Chance) >= 0.1 ? "It may catch on something and fall short" : null,
        };
    }

    private void Smoke(Soldier thrower, Hex aimed, int at)
    {
        var landed = Lands(Field, thrower, aimed, Smear(aimed, Metres(thrower.Hex, aimed) * Rules.Grenades.Scatter)).At;
        thrower.Facing = Bearing.Of(thrower.Hex, landed) ?? thrower.Facing;
        Note(new GrenadeThrown(thrower.Id, Body.Eye(Field.Stand(thrower.Hex), Stance.Standing), Field.Stand(landed), Rules.Grenades.Peak, 10, GrenadeKind.Smoke), Audience(thrower), at - 10);

        var cloud = Field.Fill(landed, Rules.Smoke.Radius, Rules.Smoke.Height).With(++_clouds, 1);
        _smokes[cloud.Id] = new Smoking(Round + Rules.Smoke.ThickRounds, Round + Rules.Smoke.ThickRounds + Rules.Smoke.ThinRounds, thrower.Side);
        Field.SetCloud(cloud);
        Reckon(thrower.Side, cloud, foundSo: false, at);

        // The pop says that there is smoke, over there. It says nothing about who threw it.
        var heard = Opponents(thrower).Where(o => Earshot(o, landed) < Rules.Smoke.PopMetres).OrderBy(o => Earshot(o, landed)).ThenBy(o => o.Id).ToList();
        if (heard.Count > 0) Note(new NoiseHeard(NoiseKind.Pop, landed, 0, heard[0].Id, heard.Select(h => h.Id).ToArray(), false), thrower.Side.Other().Flag(), at);
        foreach (var o in Opponents(thrower).ToList())
            if (heard.Contains(o) || SeesCloud(o, cloud)) Startle(o, cloud, foundSo: false, at);

        SettleEverybody();
    }

    /// <summary>At the start of a round what has stood its time thins, and then is gone.</summary>
    private void ThinTheSmoke()
    {
        if (_smokes.Count == 0) return;
        foreach (var (id, smoke) in _smokes.OrderBy(s => s.Key).ToList())
        {
            if (Round < smoke.Thins) continue;
            var gone = Round >= smoke.Gone;
            var knownTo = Sides.None;
            foreach (var side in new[] { Side.Player, Side.Hostile })
                if (FieldOf(side).Clouds.Any(c => c.Id == id)) knownTo |= side.Flag();

            var thin = Field.Clouds.First(c => c.Id == id).With(id, Rules.Smoke.Thin);
            foreach (var field in _asKnown.Append(Field))
                if (gone) field.ClearCloud(id);
                else if (field.Clouds.Any(c => c.Id == id)) field.SetCloud(thin);

            if (gone) _smokes.Remove(id);
            Note(gone ? new SmokeGone(id) : new SmokeThinned(id), knownTo);
        }

        SettleEverybody();
    }

    /// <summary>Somebody looks about him, and may see smoke he did not know of.</summary>
    private void SeeSmoke(Soldier observer)
    {
        if (_smokes.Count == 0 || !observer.InPlay) return;
        foreach (var cloud in Field.Clouds.ToList())
            if (_smokes[cloud.Id].By != observer.Side && !_sawSmoke.Contains((observer.Id, cloud.Id)) && SeesCloud(observer, cloud)) Startle(observer, cloud, foundSo: true, Clock);
    }

    private bool SeesCloud(Soldier observer, Cloud cloud)
    {
        var feet = Field.Stand(observer.Hex);
        var eye = Body.Eye(feet, observer.Stance);
        if (cloud.Holds(eye)) return true;
        if (feet.DistanceTo(cloud.Centre) > Rules.Noticing.FarthestMetres || Attention(observer, cloud.Centre.Plan.Hex()) <= Rules.Noticing.RearShare) return false;

        // Its middle, low and high, and either flank of it as he looks.
        double dx = cloud.Centre.X - eye.X, dz = cloud.Centre.Z - eye.Z, flat = Math.Max(0.1, Math.Sqrt(dx * dx + dz * dz)), aside = cloud.Radius * 0.8;
        foreach (var (side, up) in new[] { (0, 1.3), (0, 2.4), (-1, 1.3), (1, 1.3) })
        {
            var at = new Spot(cloud.Centre.X - dz / flat * side * aside, cloud.Centre.Y + up, cloud.Centre.Z + dx / flat * side * aside);
            if (cloud.Over(at.Plan) && EyesToward(observer, at.Plan.Hex()).Any(from => Field.SeesInClearAir(from, at))) return true;
        }

        return false;
    }

    /// <summary>Smoke where there was none: he is wary, and somebody who had nothing better to look at looks that way, if he has the points.</summary>
    private void Startle(Soldier observer, Cloud cloud, bool foundSo, int at)
    {
        if (!_sawSmoke.Add((observer.Id, cloud.Id))) return;
        Reckon(observer.Side, cloud, foundSo, at);

        var idle = observer.Alertness < Alertness.Alert;
        Rouse(observer, Alertness.Wary);
        if (!idle || observer == Active || observer.Held is not null || Bearing.Of(observer.Hex, cloud.Centre.Plan.Hex()) is not { } toward) return;

        var apart = Bearing.Apart(observer.Facing, toward);
        var price = observer.Stats.Costs.Turn(Rules.Prices.TurnPerSixth * apart / 60);
        if (apart < 15 || price > observer.Bank) return;
        observer.Bank -= price;
        Face(observer, toward, price);
    }

    /// <summary>A side comes to know of a cloud, and reckons with it from now on.</summary>
    private void Reckon(Side side, Cloud cloud, bool foundSo, int at)
    {
        if (FieldOf(side).Clouds.Any(c => c.Id == cloud.Id)) return;
        FieldOf(side).SetCloud(cloud);
        Note(new SmokeGrew(cloud, _smokes[cloud.Id].Thins, _smokes[cloud.Id].Gone, foundSo), side.Flag(), at);
    }

    private void SettleEverybody()
    {
        foreach (var a in InPlay.Where(s => s.Side == Side.Player).ToList())
            foreach (var b in Opponents(a).ToList())
            {
                Settle(Of(a, b));
                Settle(Of(b, a));
            }
    }
}
