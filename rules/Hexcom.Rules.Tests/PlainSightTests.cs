using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Minds;
using Hexcom.Rules.Sites;
using Xunit;
using Xunit.Abstractions;

namespace Hexcom.Rules.Tests;

/// <summary>A guard who sees one of ours in his own turn does something about it in that turn, and does not stand there with the points for it.</summary>
public class PlainSightTests
{
    private readonly ITestOutputHelper _out;

    public PlainSightTests(ITestOutputHelper output) => _out = output;

    private static readonly Site Station = Outpost.Build();

    /// <summary>
    /// The guard goes out by the front door of the barracks and one of ours stands so far behind it. He sets out with so many points that he has about as many left as asked for when it is open.
    /// </summary>
    private (Battle Battle, List<string> Did, int Left) Opens(int seed, Alertness alertness, int left, double metres)
    {
        var door = Station.Doors.First(d => d.Id == "barracks-front");
        var (mx, mz) = ((door.A.X + door.B.X) / 2, (door.A.Z + door.B.Z) / 2);
        var length = door.A.DistanceTo(door.B);
        var (nx, nz) = (-(door.B.Z - door.A.Z) / length, (door.B.X - door.A.X) / length);
        var field = new Field(Station);
        if (field.BuildingAt(field.Nearest(new(mx + 2 * nx, mz + 2 * nz))!.Value) is not null) (nx, nz) = (-nx, -nz);
        var facing = Bearing.Of(new Point(mx, mz), new Point(mx + nx, mz + nz))!.Value;
        var roster = OutpostRoster.Build(Station, seed, force: Force.Trainees).Where(e => e.Name is "Okafor" or "Tomas").Select(e => e.Name == "Okafor"
            ? e with { At = new Point(mx + metres * nx, mz + metres * nz), Facing = facing + 180 } : e with { At = new Point(mx - 1.4 * nx, mz - 1.4 * nz), Facing = facing, Alertness = alertness }).ToList();
        var battle = new Battle(Station, roster, seed);
        var mind = new HostileMind(seed);
        mind.Prepare(battle.View(Side.Hostile));
        var guard = battle.Everyone.First(s => s.Side == Side.Hostile);
        while (battle.Turn == Side.Player)
        {
            battle.Commit(new EndTurnOrder());
            QuietTests.Settle(battle);
        }

        Assert.Equal(guard, battle.Active);
        var out_ = battle.Field.Nearest(new(mx + 1.2 * nx, mz + 1.2 * nz), h => h == battle.Everyone.First(s => s.Side == Side.Player).Hex)!.Value;
        var way = new MoveOrder(out_);
        // What he has spent by the time the door is open and he stands in it.
        var toThere = battle.Plan(way).Move!.Steps.First(s => s.Door is not null).Tick;
        guard.Ap = toThere + left;
        battle.Commit(guard.Ap >= battle.Plan(way).Move!.Steps[^1].Tick ? way : new MoveOrder(battle.Plan(way).Move?.Steps.LastOrDefault(s => s.Tick <= guard.Ap)?.Hex ?? out_));
        QuietTests.Settle(battle);
        var had = guard.Ap;
        var did = new List<string>();
        for (var i = 0; i < 30 && battle.Active == guard && battle.Turn == Side.Hostile; i++)
        {
            if (battle.Window is not null) { QuietTests.Settle(battle); continue; }
            var order = MatchRunner.Next(battle, mind);
            if (order is not DeclareOrder) did.Add(Trace.Say(order));
            battle.Commit(order);
        }

        return (battle, did, had);
    }

    [Theory]
    [InlineData(Alertness.Combat)]
    [InlineData(Alertness.Alert)]
    [InlineData(Alertness.Relaxed)]
    public void Who_opens_a_door_and_finds_one_of_ours_behind_it_acts_in_the_same_turn(Alertness alertness)
    {
        foreach (var left in new[] { 20, 40, 60 })
            foreach (var metres in new[] { 2.2, 3.2 })
                for (var seed = 1; seed <= 6; seed++)
                {
                    var (battle, did, had) = Opens(seed, alertness, left, metres);
                    var guard = battle.Everyone.First(s => s.Side == Side.Hostile);
                    var sees = battle.Log.Any(e => e is AlertnessChanged { After: Alertness.Combat }) || alertness == Alertness.Combat;
                    _out.WriteLine($"{alertness,-8} {left} at {metres} seed {seed}: had {had}, {string.Join("; ", did)}; kept {guard.Bank}{(battle.Log.OfType<Stared>().Any() ? ", stared" : "")}, may fire back {battle.View(Side.Player).MayFireBack(guard.Id)}");
                    Assert.True(sees);
                    var acted = battle.Log.Any(e => e is ShotFired f && f.Shooter == guard.Id) || did.Any(d => d.StartsWith("walks", StringComparison.Ordinal) || d.StartsWith("runs", StringComparison.Ordinal));
                    if (had >= 25) Assert.True(acted, string.Join("; ", did));
                }
    }

    [Fact]
    public void In_whole_raids_no_guard_ends_his_turn_in_plain_sight_without_cover_and_with_points_for_something_better()
    {
        var (insight, found) = (0, new List<string>());
        foreach (var way in new[] { "gate", "gap", "rear", "pad" })
            for (var seed = 1; seed <= 2; seed++)
            {
                IdleGuards? idle = null;
                MindsPlay.Raid(seed, way, force: Force.Trainees, watcher: b =>
                {
                    idle = new IdleGuards(b);
                    return _ => idle.Look();
                });
                insight += idle!.InSight;
                found.AddRange(idle.Found.Where(i => i.Shot >= 0.24 || i.Cover || i.Call).Select(i => $"{way} {seed}: {i}"));
            }

        _out.WriteLine($"{insight} turns ended in plain sight, {found.Count} of them with something better to do");
        Assert.True(found.Count == 0, string.Join("\n", found));
    }
}
