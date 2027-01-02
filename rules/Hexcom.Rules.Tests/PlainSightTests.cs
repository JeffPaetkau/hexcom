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
    private (Battle Battle, List<string> Did, int Left) Opens(int seed, Alertness alertness, int left, double metres, int? oursHad = null)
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
            if (oursHad is { } points) battle.Active!.Ap = points;
            battle.Commit(new EndTurnOrder());
            QuietTests.Settle(battle);
        }

        void Answer()
        {
            while (battle.Window is { Asked: Side.Player } window && oursHad is not null)
                battle.Answer(window.Open.First().Reactor, window.Open.First().Options.FirstOrDefault(o => o.Action == ReactionAction.Fire) ?? window.Open.First().Options[^1]);
            QuietTests.Settle(battle);
        }

        Assert.Equal(guard, battle.Active);
        var out_ = battle.Field.Nearest(new(mx + 1.2 * nx, mz + 1.2 * nz), h => h == battle.Everyone.First(s => s.Side == Side.Player).Hex)!.Value;
        var way = new MoveOrder(out_);
        // What he has spent by the time the door is open and he stands in it.
        var toThere = battle.Plan(way).Move!.Steps.First(s => s.Door is not null).Tick;
        guard.Ap = toThere + left;
        battle.Commit(guard.Ap >= battle.Plan(way).Move!.Steps[^1].Tick ? way : new MoveOrder(battle.Plan(way).Move?.Steps.LastOrDefault(s => s.Tick <= guard.Ap)?.Hex ?? out_));
        Answer();
        var had = guard.Ap;
        var did = new List<string>();
        for (var i = 0; i < 30 && battle.Active == guard && battle.Turn == Side.Hostile; i++)
        {
            if (battle.Window is not null) { Answer(); continue; }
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

    /// <summary>The player's chance at a door is the time that a guard who expected nobody stares: with half his points he has to be able to use it, whoever of the two has opened the door.</summary>
    [Theory]
    [InlineData(1.0)]
    [InlineData(2.2)]
    [InlineData(3.2)]
    public void With_half_his_points_one_of_ours_fires_first_at_a_guard_who_expected_nobody(double metres)
    {
        for (var seed = 1; seed <= 6; seed++)
        {
            // The guard opens it, in his own turn: what ours has saved of half his points is enough for a shot, and it goes off before he has done staring.
            var (battle, did, _) = Opens(seed, Alertness.Relaxed, 60, metres, oursHad: 50);
            var (stared, first) = (battle.Log.OfType<Stared>().FirstOrDefault(), battle.Log.OfType<ShotFired>().FirstOrDefault());
            _out.WriteLine($"{metres} seed {seed}: stares at {stared?.At}, first shot by {first?.Shooter} at {first?.At}; {string.Join("; ", did)}");
            Assert.Equal(Side.Player, battle.Everyone[first!.Shooter].Side);
            Assert.DoesNotContain(battle.Log.OfType<ShotFired>(), f => battle.Everyone[f.Shooter].Side == Side.Hostile && f.At <= first.At);

            // Ours opens it, and has as much left: his shot goes off before the guard's, who is asked at once.
            var hut = new Battle(QuietTests.Hut(open: false), new[] { QuietTests.Ours(3.4, 0, 90) with { Stance = Stance.Standing }, QuietTests.Guard(3.4 + metres, 0, 270) }, seed);
            hut.Everyone[0].Ap = hut.Plan(new DoorOrder("d")).Cost + 50;
            hut.Commit(new DoorOrder("d"));
            QuietTests.Settle(hut, guards: ReactionAction.Fire);
            Assert.Equal(50, hut.Everyone[0].Ap);
            var fire = hut.Commit(new FireOrder(1, "Snap"));
            Assert.True(fire.Allowed, fire.Refusal);
            QuietTests.Settle(hut, guards: ReactionAction.Fire);
            Assert.Equal(0, hut.Log.OfType<ShotFired>().First().Shooter);
        }
    }

    /// <summary>The guard comes into sight as he squeezes past a friend, and does not stop on top of him: whoever sees him has him where he stands then.</summary>
    [Fact]
    public void Who_stops_beside_a_friend_is_seen_where_he_stands()
    {
        var battle = new Battle(Plans.Empty(30, new Wall("n", new(-20, -2), new(3.9, -2), 3), new Wall("s", new(-20, 2), new(20, 2), 3)), new[]
        {
            // His friends stand across the passage: he has to squeeze past one of them, and has ours in view just there.
            Rosters.Ours(new(12, -8), 230, alertness: Alertness.Combat), Rosters.Theirs(new(0, 0), 90, alertness: Alertness.Combat),
            Rosters.Theirs(new(2.6, -1.5), 180, name: "A"), Rosters.Theirs(new(2.6, -0.5), 180, name: "B"), Rosters.Theirs(new(2.6, 0.5), 180, name: "C"), Rosters.Theirs(new(2.6, 1.5), 180, name: "D"),
        }, 1);
        while (battle.Active!.Id != 1 && !battle.Choose(1)) { battle.Commit(new EndTurnOrder()); QuietTests.Settle(battle); }
        var guard = battle.Everyone[1];
        battle.Commit(new MoveOrder(battle.Field.Nearest(new(9, 0))!.Value));
        QuietTests.Settle(battle);
        Assert.Contains(battle.Log, e => e is Stepped { Soldier: 1, Kind: StepKind.Walk, Ticks: 2, Squeezes: not null });
        Assert.DoesNotContain(battle.Everyone, o => o != guard && o.Hex == guard.Hex);
        // Here the step aside takes him back behind the end of the wall, and nobody has him in view any more.
        var held = battle.View(Side.Player).ContactsOf(0).Single(c => c.Subject == 1);
        Assert.True(!held.InView || held.Place == guard.Hex, $"in view at {held.Place}, and he stands at {guard.Hex}");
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
                found.AddRange(idle.Ran.Select(i => $"{way} {seed}, ran before them: {i}"));
                found.AddRange(idle.Found.Where(i => i.Shot >= 0.24 || i.Cover || i.Call).Select(i => $"{way} {seed}: {i}"));
            }

        _out.WriteLine($"{insight} turns ended in plain sight, {found.Count} of them with something better to do");
        Assert.True(found.Count == 0, string.Join("\n", found));
    }
}
