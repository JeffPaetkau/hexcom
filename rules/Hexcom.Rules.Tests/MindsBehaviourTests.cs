using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Minds;
using Hexcom.Rules.Sites;
using Xunit.Abstractions;

namespace Hexcom.Rules.Tests;

/// <summary>How the people of the outpost behave: before trouble, when something is not right, in a fight and afterwards.</summary>
public class MindsBehaviourTests
{
    private readonly ITestOutputHelper _out;

    public MindsBehaviourTests(ITestOutputHelper output) => _out = output;

    private static readonly Site Station = Outpost.Build();

    /// <summary>The outpost with the squad put where a test wants it. Anybody not named waits at the start, well out of it.</summary>
    internal static Rehearsal With(int seed, int rounds, IMind squad, params (string Name, double X, double Z)[] placed)
    {
        var roster = OutpostRoster.Build(Station, seed, force: Force.Specialists).Select(e =>
        {
            foreach (var (name, x, z) in placed)
                if (e.Name == name) return e with { At = new Point(x, z) };
            return e.Side == Side.Player ? e with { At = new Point(-51 + (e.Name[0] % 4), 42 - (e.Name[0] % 3)) } : e;
        }).ToList();
        return new Rehearsal(Station, roster, squad, new HostileMind(seed), seed, roundLimit: rounds);
    }

    private static Soldier Man(Rehearsal play, string name) => play.Battle.Everyone.First(s => s.Name == name);

    private static IEnumerable<Soldier> Theirs(Rehearsal play) => play.Battle.Everyone.Where(s => s.Side == Side.Hostile && !s.Waiting);

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void On_a_quiet_night_everybody_has_something_to_do_and_nobody_is_in_a_hurry(int seed)
    {
        var play = With(seed, 12, new Puppet());
        Assert.False(play.Battle.Mission.AlarmRaised);
        foreach (var s in Theirs(play))
        {
            var moved = s.Record.MetresMoved;
            var did = play.Hostile.Trace.Thoughts.Count(t => t.Soldier == s.Id && t.Order != "ends his turn");
            _out.WriteLine($"{s.Name}: {moved} steps, {did} doings, {s.Alertness}, {string.Join("; ", play.Hostile.Trace.Thoughts.Where(t => t.Soldier == s.Id).Select(t => t.Reason).Distinct())}");
            Assert.Equal(Alertness.Relaxed, s.Alertness);
            Assert.True(did >= 2, $"{s.Name} stood like a post");
            Assert.True(moved <= 12 * 15, $"{s.Name} ran about");
        }

        // Whoever has the watch, every post has somebody on it.
        foreach (var post in Station.Places.Where(p => p.Id is "post-gate" or "post-tower" or "post-pad" or "post-core"))
            Assert.True(Theirs(play).Min(s => s.Hex.Point().DistanceTo(post.At)) < 5, $"nobody at {post.Id}");

        // The patrol gets round and stays together.
        var pair = Theirs(play).Where(s => s.Role == Role.Patrolman).ToList();
        Assert.All(pair, p => Assert.True(p.Record.MetresMoved > 40));
        Assert.True(pair[0].Hex.Point().DistanceTo(pair[1].Hex.Point()) < 14);
    }

    [Fact]
    public void What_nobody_has_seen_or_heard_changes_nothing()
    {
        // The same night twice, with the squad hidden in two quite different places.
        string Diary(double x, double z)
        {
            var play = With(4, 8, new Puppet(), ("Morgan", x, z), ("Reyes", x - 1, z + 1), ("Okafor", x - 2, z), ("Lindqvist", x - 1, z - 1));
            Assert.All(Theirs(play), s => Assert.Equal(Alertness.Relaxed, s.Alertness));
            return string.Join("\n", play.Hostile.Trace.Thoughts.Select(t => $"{t.Round} {t.Name} {t.Hex} {t.Order} {t.Reason}").OrderBy(t => t, StringComparer.Ordinal));
        }

        Assert.Equal(Diary(-51, 42), Diary(-49, -41));
    }

    [Fact]
    public void One_shot_wakes_the_place_and_each_does_his_own_job()
    {
        var play = With(2, 5, new Puppet().Do("Lindqvist", 1, new StanceOrder(Stance.Standing), new FireOrder(4)), ("Lindqvist", -9.5, 34.6));
        play = With(2, 4, new Puppet().Do("Lindqvist", 2, new StanceOrder(Stance.Standing), new FireOrder(Man(play, "Vasik").Id, "Standard"), new StanceOrder(Stance.Crouching)), ("Lindqvist", -9.5, 34.6));
        _out.WriteLine(play.Story());
        Assert.True(Man(play, "Lindqvist").Record.Shots > 0, "the test never got its shot off");
        Assert.All(Theirs(play).Where(s => s.InPlay), s => Assert.True(s.Alertness > Alertness.Relaxed, $"{s.Name} is oblivious"));
        // The shot by itself brings no siren. That it put a man down does, once that has been said.
        var log = play.Battle.Log.ToList();
        var siren = log.FindIndex(e => e is AlarmRaised);
        Assert.True(siren < 0 || log.FindIndex(e => e is WordPassed { Topic: Topic.ManDown }) is >= 0 and var said && said < siren, "the siren for one shot");

        var core = Station.Places.First(p => p.Kind == PlaceKind.Objective).At;
        Assert.True(Man(play, "Hale").Hex.Point().DistanceTo(core) < 8, "nobody stayed with the core");
        // Anywhere at the pad will do, not only at his post: its edge is ten metres and a half from the middle.
        Assert.True(Man(play, "Sorel").Hex.Point().DistanceTo(OutpostGround.Pad) < 15, "the pad was left open");
        var reasons = play.Hostile.Trace.Thoughts.Where(t => t.Round == 4).Select(t => t.Reason).Distinct().Count();
        Assert.True(reasons >= 5, "they are all doing the same thing");
    }

    [Fact]
    public void Having_lost_him_they_search_outwards_and_then_go_back_to_a_wary_watch()
    {
        var left = new int[5];
        var bare = new System.Collections.Concurrent.ConcurrentBag<string>();
        System.Threading.Tasks.Parallel.For(1, left.Length, seed =>
        {
            var run = new Puppet().Do("Lindqvist", 2, new StanceOrder(Stance.Standing), new FireOrder(4, "Snap"), new MoveOrder(new Point(-22, 32).Hex()));
            for (var r = 3; r < 9; r++) run.Do("Lindqvist", r, new MoveOrder(new Point(-50, 40).Hex(), Gait.Walk));
            var play = With(seed, 20, run, ("Lindqvist", -9.5, 34.6));
            if (seed == 2)
            {
                _out.WriteLine(play.Story());
                Assert.Contains(play.Hostile.Trace.Thoughts, t => t.Mood == "Searching" && t.Order.Contains("to ("));
            }

            Assert.DoesNotContain(Theirs(play), s => s.Alertness == Alertness.Relaxed);
            var men = Theirs(play).Where(s => s.InPlay).ToList();
            left[seed] = men.Count - men.Max(a => men.Count(b => a.Hex.Point().DistanceTo(b.Hex.Point()) < 8));
            foreach (var post in Station.Places.Where(p => p.Id is "post-core" or "post-tower"))
                if (!men.Any(m => m.Hex.Point().DistanceTo(post.At) < 8)) bare.Add($"seed {seed}: {post.Id}");
        });

        // Those who are sent may end up in one knot round him (seven of thirteen, now and then), but the station is not emptied for it.
        Assert.Empty(bare);
        Assert.True(left.Skip(1).Min() >= 5, "left elsewhere: " + string.Join(" ", left.Skip(1)));
    }

    [Fact]
    public void A_shape_in_the_distance_brings_whoever_saw_it_to_look_and_nobody_else_hears_of_it()
    {
        for (var seed = 1; seed < 100; seed++)
        {
            var walk = new Puppet().Do("Reyes", 2, new StanceOrder(Stance.Standing), new MoveOrder(new Point(-13, 41).Hex())).Do("Reyes", 3, new MoveOrder(new Point(-26, 44).Hex()))
                .Do("Reyes", 4, new MoveOrder(new Point(-38, 46).Hex())).Do("Reyes", 5, new MoveOrder(new Point(-49, 40).Hex())).Do("Reyes", 6, new MoveOrder(new Point(-50, 38).Hex()), new LeaveOrder());
            // The others are nowhere on his trail: whoever goes to look is to find nobody.
            var play = With(seed, 12, walk, ("Reyes", -24, 44), ("Morgan", -50, -37), ("Okafor", -49, -38.5), ("Lindqvist", -51.5, -36));
            var thoughts = play.Hostile.Trace.Thoughts;
            var looked = thoughts.Where(t => t.Reason.StartsWith("looking at something", StringComparison.Ordinal)).Select(t => t.Name).Distinct().ToList();
            if (looked.Count == 0 || Theirs(play).Any(s => s.Alertness == Alertness.Combat)) continue;

            _out.WriteLine($"seed {seed}\n{play.Story()}");
            Assert.False(play.Battle.Mission.AlarmRaised, "the alarm for a shape in the dark");
            Assert.InRange(looked.Count, 1, 2);
            Assert.DoesNotContain(play.Battle.Log.OfType<WordPassed>(), w => w.Topic == Topic.Contacts && play.Battle.Everyone[w.Caller].Side == Side.Hostile);

            // He found nothing, and is the warier for it.
            Assert.All(looked, name => Assert.Equal(Alertness.Wary, Man(play, name).Alertness));
            return;
        }

        Assert.Fail("nobody ever half saw him");
    }

    [Fact]
    public void Everything_anybody_does_comes_with_a_reason()
    {
        var play = MindsPlay.Raid(3);
        Assert.All(play.Hostile.Trace.Thoughts, t => Assert.False(string.IsNullOrWhiteSpace(t.Reason)));
        Assert.Contains(play.Battle.Log, e => e is ActivityDeclared);
        Assert.Empty(play.Refused);
    }

    [Fact]
    public void The_same_seed_plays_the_same_match()
        => Assert.Equal(MindsPlay.Raid(5).Story(), MindsPlay.Raid(5).Story());

    /// <summary>Five nights by each of the four ways, and one in which somebody was shot as he opened a door on a man behind it. HEXCOM_NIGHTS=1-50 plays
    /// two hundred.</summary>
    public static IEnumerable<object[]> Nights()
    {
        var range = (Environment.GetEnvironmentVariable("HEXCOM_NIGHTS") is { Length: > 0 } wanted ? wanted : "6-10").Split('-').Select(int.Parse).ToArray();
        return (from seed in Enumerable.Range(range[0], range[^1] - range[0] + 1) from way in Approach.Outpost select (seed, way.Name)).Append((44, "rear")).Distinct().Select(n => new object[] { n.Item1, n.Item2 });
    }

    [Theory]
    [MemberData(nameof(Nights))]
    public void Nobody_in_a_whole_match_knows_what_he_had_no_means_of_knowing(int seed, string way)
        => MindsPlay.Raid(seed, way, watcher: battle => new Audit(battle).Check);

    [Fact]
    public void When_the_lights_go_out_somebody_goes_to_see()
    {
        var power = Station.Places.First(p => p.Kind == PlaceKind.Power);
        var play = With(3, 9, new Puppet().Do("Reyes", 2, new UseOrder(power.Id)).Do("Reyes", 3, new MoveOrder(new Point(-34, -20).Hex(), Gait.Crouched)), ("Reyes", power.At.X, power.At.Z));
        Assert.True(play.Battle.Mission.PowerCut, "the test never cut it");
        _out.WriteLine(play.Story());
        Assert.Contains(Theirs(play), s => play.Hostile.Trace.Thoughts.Any(t => t.Soldier == s.Id && t.Mood is "Searching" or "Suspicious" && t.Order.Contains("to (")));
    }

    [Fact]
    public void Before_the_night_is_old_somebody_is_relieved()
    {
        var play = With(1, 22, new Puppet());
        var change = play.Hostile.Trace.Plans.FirstOrDefault(p => p.Words.Contains("has relieved"));
        _out.WriteLine(string.Join("\n", play.Hostile.Trace.Plans.Select(p => $"R{p.Round} {p.Words}")));
        Assert.NotNull(change.Words);
        foreach (var post in Station.Places.Where(p => p.Id is "post-gate" or "post-tower" or "post-pad" or "post-core"))
            Assert.True(Theirs(play).Min(s => s.Hex.Point().DistanceTo(post.At)) < 5, $"nobody at {post.Id}");
    }

    [Fact]
    public void Shooting_a_long_way_off_is_a_direction_and_not_a_target()
    {
        var play = With(2, 7, new Puppet().Do("Lindqvist", 2, new StanceOrder(Stance.Standing), new FireOrder(4, "Snap"), new StanceOrder(Stance.Crouching)), ("Lindqvist", -9.5, 34.6));
        var sorel = play.Hostile.Trace.Thoughts.Where(t => t.Name == "Sorel" && t.Round >= 2 && !t.Reason.StartsWith("surprise", StringComparison.Ordinal)).ToList();
        _out.WriteLine(string.Join("\n", sorel));
        // Told where it is or not, it is something going on elsewhere.
        Assert.Contains(sorel, t => t.Reason.StartsWith("shooting, far off to the", StringComparison.Ordinal) || t.Reason.StartsWith("holding his post", StringComparison.Ordinal));
        // He does more than one thing about it, and none of it is leaving the pad, until it has gone on so long that he goes to cut them off.
        Assert.True(sorel.Where(t => t.Round >= 3).Select(t => t.Reason).Distinct().Count() >= 3, "he stares");
        Assert.All(sorel.Where(t => t.Round < 6 || !t.Reason.StartsWith("cutting them off", StringComparison.Ordinal)), t => Assert.True(t.Hex.Point().DistanceTo(Station.Places.First(p => p.Id == "post-pad").At) < 11));
        // Once he has gone after them he may well come upon them.
        Assert.DoesNotContain(sorel, t => t.Mood == "Fighting" && !t.Reason.StartsWith("cutting them off", StringComparison.Ordinal));
    }

    [Fact]
    public void Without_their_officer_those_who_know_it_dig_in_until_somebody_takes_over()
    {
        for (var seed = 1; seed < 25; seed++)
        {
            var play = MindsPlay.Raid(seed, seed % 2 == 0 ? "gap" : "rear");
            var plans = play.Hostile.Trace.Plans;
            var down = plans.FirstOrDefault(p => p.Words.StartsWith("the officer is down", StringComparison.Ordinal));
            if (down.Words is null || play.Battle.Round < down.Round + MindModel.Normal.Leaderless + 1 || !plans.Any(p => p.Words.StartsWith("nobody in charge", StringComparison.Ordinal))) continue;
            _out.WriteLine($"seed {seed}\n" + string.Join("\n", plans.Where(p => p.Round >= down.Round).Select(p => $"R{p.Round} {p.Words}")));
            // A team that has not heard yet may be finishing what it was last told. Whoever has dug in stays there until somebody takes over, or
            // the core is gone and there is something plainer to do.
            var until = plans.Where(p => p.At > down.At && (p.Words.EndsWith("takes over", StringComparison.Ordinal) || p.Words.EndsWith("the core is gone", StringComparison.Ordinal))).Select(p => p.At).DefaultIfEmpty(int.MaxValue).Min();
            var digging = play.Hostile.Trace.Thoughts.Where(t => t.At > down.At && t.At < until && t.Reason.StartsWith("digging in", StringComparison.Ordinal)).ToList();
            if (digging.Count == 0) continue;
            foreach (var man in digging.GroupBy(t => t.Soldier))
                Assert.DoesNotContain(play.Hostile.Trace.Thoughts, t => t.Soldier == man.Key && t.At > man.First().At && t.At < until && t.Reason.StartsWith("going round", StringComparison.Ordinal));
            return;
        }

        Assert.Fail("nobody ever got the officer");
    }

    [Fact]
    public void Nobody_is_sent_round_over_open_ground_they_are_watching_and_two_never_cross_together()
    {
        var crossings = 0;
        for (var seed = 1; seed <= 6; seed++)
        {
            var play = MindsPlay.Raid(seed, seed % 2 == 0 ? "gate" : "pad");
            var dashes = play.Hostile.Trace.Thoughts.Where(t => t.Reason.StartsWith("crossing the open", StringComparison.Ordinal) && t.Order.Contains("to (")).ToList();
            var waits = play.Hostile.Trace.Thoughts.Where(t => t.Reason.StartsWith("watching while", StringComparison.Ordinal)).ToList();
            crossings += dashes.Count;
            foreach (var w in waits)
            {
                var who = w.Reason["watching while ".Length..].Split(' ')[0];
                Assert.DoesNotContain(dashes, d => d.Round == w.Round && d.Soldier == w.Soldier && d.At > w.At);
                Assert.NotEqual(w.Name, who);
            }
        }

        _out.WriteLine($"{crossings} dashes");
        Assert.True(crossings > 0, "nobody ever ran for it");
    }

    [Fact]
    public void Nobody_knows_that_the_core_is_gone_until_he_has_seen_it_or_been_told_and_orders_reach_people_by_voice()
    {
        var called = 0;
        for (var seed = 501; seed <= 508; seed++)
        {
            var play = MindsPlay.Raid(seed, seed % 2 == 0 ? "gap" : "rear");
            var words = play.Battle.Log.OfType<WordPassed>().Where(w => w.Topic == Topic.CoreGone).ToList();
            called += words.Count;
            foreach (var after in play.Hostile.Trace.Thoughts.Where(t => t.Reason.StartsWith("after whoever has the core", StringComparison.Ordinal) || t.Reason.Contains("the core is gone: to the way out", StringComparison.Ordinal)))
                Assert.True(play.Hostile.Trace.Plans.Any(p => p.At <= after.At && p.Words == $"{after.Name} sees that the core is gone")
                            || play.Battle.Log.Take(after.At).OfType<RelaySilent>().Any(r => r.Noticed.Contains(after.Soldier))
                            || play.Battle.Log.Take(after.At).OfType<WordPassed>().Any(w => w.Topic == Topic.CoreGone && (w.Reached.Contains(after.Soldier) || (w.Channel == Channel.Radio && play.Battle.Everyone[after.Soldier].Name is "Sgt. Kovar" or "Pell" or "Anders"))), $"seed {seed}: who told {after.Name}?");
            foreach (var plan in play.Hostile.Trace.Thoughts.Where(t => t.Reason.Contains("sending", StringComparison.Ordinal)))
                Assert.Contains(play.Battle.Log.Take(plan.At).OfType<WordPassed>(), w => w.Topic == Topic.Orders && w.Caller == plan.Soldier);
        }

        Assert.True(called > 0, "nobody ever missed it");
    }

    [Fact]
    public void Whoever_stays_with_the_core_stands_where_he_can_see_it()
    {
        var stand = new Field(Station).Nearest(Station.Places.First(p => p.Kind == PlaceKind.Objective).At)!.Value;
        var stayed = 0;
        foreach (var (seed, way) in new[] { (41, "pad"), (803, "gate"), (805, "gap"), (806, "rear") })
        {
            var play = MindsPlay.Raid(seed, way);
            // The doors as they were left, since a man in the next room can see it through an open one.
            var field = play.Battle.View(Side.Hostile).Field;
            var held = play.Hostile.Trace.Thoughts.Where(t => t.Reason.StartsWith("staying with the core", StringComparison.Ordinal) && t.Order.StartsWith("holds", StringComparison.Ordinal)).ToList();
            stayed += held.Count;
            // Somebody new to the job may need a turn to get there.
            foreach (var man in held.GroupBy(t => t.Soldier))
                Assert.True(man.Skip(1).All(t => field.Exposure(t.Hex, Stance.Standing, stand, Stance.Standing) > 0.2), $"seed {seed}: {man.First().Name} guards a wall");
        }

        Assert.True(stayed > 0, "nobody ever stayed with it");
    }

    [Fact]
    public void Smoke_is_thrown_to_hide_somebody_and_those_who_face_it_watch_its_edges()
    {
        int theirs = 0, ours = 0, edges = 0;
        for (var seed = 1101; seed <= 1106; seed++)
        {
            var play = MindsPlay.Raid(seed, new[] { "gap", "gate", "pad", "rear" }[seed % 4]);
            theirs += play.Hostile.Trace.Thoughts.Count(t => t.Order.StartsWith("throws smoke", StringComparison.Ordinal));
            ours += play.Battle.Everyone.Where(s => s.Side == Side.Player).Sum(s => (s.Name is "Morgan" or "Reyes" ? 1 : 0) - s.Smokes);
            edges += play.Hostile.Trace.Thoughts.Count(t => t.Reason.Contains("the edge of the smoke"));
            // Nobody throws his away with nothing to hide from.
            foreach (var t in play.Hostile.Trace.Thoughts.Where(t => t.Order.StartsWith("throws smoke", StringComparison.Ordinal)))
                Assert.Matches("get out of it|get across|get behind", t.Reason);
        }

        _out.WriteLine($"theirs {theirs}, ours {ours}, edges {edges}");
        Assert.True(ours > 0 && edges > 0, $"ours {ours}, edges {edges}");
    }

    [Fact]
    public void Once_the_siren_has_gone_one_of_them_watches_the_way_the_squad_came_and_only_one_who_could_know_it()
    {
        var watched = 0;
        for (var seed = 1101; seed <= 1108; seed++)
        {
            var play = MindsPlay.Raid(seed, seed % 2 == 0 ? "gap" : "rear");
            var log = play.Battle.Log;
            foreach (var t in play.Hostile.Trace.Thoughts.Where(t => t.Reason.StartsWith("watching the way they came", StringComparison.Ordinal)))
            {
                watched++;
                Assert.True(log.Take(t.At).Any(e => e is AlarmRaised), $"seed {seed}: {t.Name} before the siren");
                Assert.True(log.Take(t.At).Any(e => (e is ContactChanged c && c.Observer == t.Soldier) || (e is WordPassed w && w.Reached.Contains(t.Soldier))), $"seed {seed}: {t.Name} out of thin air");
            }
        }

        Assert.True(watched > 0, "nobody thought of it");
    }

    [Fact]
    public void Somebody_told_to_hold_them_who_can_see_nobody_goes_to_where_he_can()
    {
        int closed = 0, sat = 0;
        for (var seed = 1143; seed <= 1150; seed++)
        {
            var play = MindsPlay.Raid(seed, seed % 2 == 0 ? "gate" : "pad");
            foreach (var man in play.Hostile.Trace.Thoughts.GroupBy(t => t.Soldier))
            {
                closed += man.Count(t => t.Reason.StartsWith("cannot see them from here", StringComparison.Ordinal));
                var run = 0;
                foreach (var turn in man.GroupBy(t => t.Round).OrderBy(g => g.Key))
                {
                    var front = turn.Any(t => t.Reason.StartsWith("holding them", StringComparison.Ordinal) || t.Reason.StartsWith("keeping their heads down", StringComparison.Ordinal));
                    var did = turn.Any(t => (t.Order.StartsWith("walks", StringComparison.Ordinal) || t.Order.StartsWith("runs", StringComparison.Ordinal)) || t.Order.StartsWith("fires", StringComparison.Ordinal) || t.Order.StartsWith("throws", StringComparison.Ordinal));
                    run = front && !did ? run + 1 : 0;
                    if (run == 4) sat++;
                }
            }
        }

        Assert.True(closed > 0, "nobody ever closed up");
        Assert.True(sat <= 1, $"{sat} of them sat out four rounds of a fight in front of nobody");
    }

    [Fact]
    public void The_careful_squad_throws_something_into_a_held_room_before_it_goes_in()
    {
        int thrown = 0, raids = 0, shut = 0;
        for (var seed = 1; seed <= 6; seed++)
        {
            var play = MindsPlay.Raid(seed, seed % 2 == 0 ? "gap" : "pad", force: Force.Trainees);
            var reasons = ((SquadBot)play.Player).Trace.Thoughts.Select(t => t.Reason).ToList();
            var atDoors = reasons.Count(r => r.EndsWith("in at the door, and shuts it", StringComparison.Ordinal));
            var n = atDoors + reasons.Count(r => r.EndsWith("in before they go in", StringComparison.Ordinal));
            if (atDoors > 0) shut++;
            thrown += n;
            if (n > 0) raids++;
        }

        _out.WriteLine($"{thrown} in {raids} raids, and the door shut on it in {shut}");
        Assert.True(raids >= 3 && shut >= 2, $"{raids}, {shut}");
    }

    [Fact]
    public void Whoever_keeps_the_core_does_it_by_a_habit_that_can_be_read_and_every_fourth_round_holds_no_door()
    {
        int walks = 0, held = 0, watches = 0;
        for (var seed = 1; seed <= 14; seed++)
        {
            var play = MindsPlay.Raid(seed, new[] { "gap", "pad" }[seed % 2], force: Force.Trainees);
            var his = play.Hostile.Trace.Thoughts.Where(t => t.Name == "Hale").ToList();
            foreach (var round in his.Where(t => t.Reason.Contains("a turn across the room", StringComparison.Ordinal)).GroupBy(t => t.Round))
            {
                walks++;
                Assert.Equal(3, round.Key % 4);
                if (round.Any(t => t.Order.StartsWith("holds", StringComparison.Ordinal))) held++;
            }

            watches += his.Count(t => t.Reason.Contains("watching the one door", StringComparison.Ordinal) || t.Reason.Contains("watching the other door", StringComparison.Ordinal));
        }

        _out.WriteLine($"{walks} walks, {held} of them with a door held, {watches} watches");
        Assert.True(walks >= 3 && watches >= 6 && held == 0, $"{walks}, {watches}, {held}");
    }

    [Fact]
    public void Where_they_think_the_trouble_is_does_not_go_back_and_forth_within_a_round()
    {
        int rounds = 0, back = 0;
        for (var seed = 1201; seed <= 1208; seed++)
        {
            var play = MindsPlay.Raid(seed, new[] { "gap", "gate", "pad", "rear" }[seed % 4]);
            foreach (var round in play.Hostile.Trace.Plans.Where(p => p.Words.StartsWith("trouble ", StringComparison.Ordinal)).GroupBy(p => p.Round))
            {
                rounds++;
                var places = round.Select(p => p.Words.Split(';')[0]).ToList();
                places = places.Where((p, n) => n == 0 || p != places[n - 1]).ToList();
                if (places.Distinct().Count() < places.Count) back++;
            }
        }

        _out.WriteLine($"{back} of {rounds} rounds");
        Assert.True(rounds > 20 && back <= rounds * 0.08, $"in {back} of {rounds} rounds they changed their minds and changed them back");
    }

    [Theory]
    [InlineData("gap", 11, 9)]
    [InlineData("rear", 11, 9)]
    [InlineData("pad", 11, 9)]
    [InlineData("gate", 15, 13)]
    public void The_relief_gives_somebody_new_to_it_two_rounds_more_and_four_to_whoever_comes_up_its_own_road(string way, int easy, int others)
    {
        int After(MindModel model) => model.Rules(RuleBook.Default, way).Mission.ReliefAfter;
        Assert.Equal((easy, others, others), (After(MindModel.Easy), After(MindModel.Normal), After(MindModel.Hard)));
    }

    [Fact]
    public void The_patrol_is_nowhere_near_the_squad_when_it_arrives_nor_about_to_be()
    {
        var site = Outpost.Build();
        var faults = new List<string>();
        foreach (var way in new[] { "gap", "gate", "rear", "pad" })
            foreach (var (model, name, seeds) in new[] { (MindModel.Easy, "easy", 4), (MindModel.Normal, "normal", 10), (MindModel.Hard, "hard", 4) })
                for (var seed = 1; seed <= seeds; seed++)
                {
                    var starts = OutpostRoster.StartsFor(site, way).Select(p => p.At).ToList();
                    var near = 999.0;
                    var noticed = false;
                    // The bot goes in as a player would, so that the two rounds are not only those of a squad that lies still.
                    _ = new Rehearsal(site, OutpostRoster.Build(site, seed, way, model, Force.Specialists), new SquadBot(seed, Approach.Outpost.First(a => a.Name == way)), new HostileMind(seed, model), seed, way, RuleBook.Default, 2, battle =>
                    {
                        var patrol = battle.Everyone.Where(s => s.Side == Side.Hostile && s.Assignment.Route is not null).ToList();
                        return _ =>
                        {
                            if (battle.Round > 2) return;
                            near = Math.Min(near, patrol.Min(p => starts.Min(s => s.DistanceTo(p.Hex.Point()))));
                            // Once there is shooting they come, and should.
                            if (battle.Mission.AlarmRaised || battle.Log.Any(e => e is ShotFired)) return;
                            noticed |= patrol.Any(p => battle.View(Side.Hostile).ContactsOf(p.Id).Any(c => c.How == LearnedBy.Sight && c.Certainty > 0));
                        };
                    });
                    if (near <= 30 || noticed) faults.Add($"{way} {name} seed {seed}: {near:0} m{(noticed ? ", noticed" : "")}");
                }

        Assert.True(faults.Count == 0, $"{faults.Count}: {string.Join("; ", faults.Take(12))}");
    }

    /// <summary>They open up on the gate from behind the rocks, and then stay down and let off a shot now and then.</summary>
    private sealed class Siege : IMind
    {
        public Order Decide(SideView view, Soldier me)
        {
            if (me.Name == "Lindqvist")
            {
                if (view.Round == 1 && view.Field.Nearest(new Point(-15, 40)) is { } rock && me.Hex != rock && view.Plan(new MoveOrder(rock)).Allowed) return new MoveOrder(rock);
                if (view.Round % 2 == 0 && !me.Acted)
                    foreach (var c in view.ContactsOf(me.Id).Where(c => c.InView))
                        if (view.Plan(new FireOrder(c.Subject, "Snap")).Allowed) return new FireOrder(c.Subject, "Snap");
            }

            var down = new StanceOrder(Stance.Crouching);
            return me.Stance != Stance.Crouching && view.Plan(down).Allowed ? down : view.AllThrough ? new EndTurnOrder() : new PassOrder();
        }

        public ReactionOption React(SideView view, ReactionOffer offer) => offer.Options.First(o => o.Action == ReactionAction.Hold);
    }

    /// <summary>Whether any of theirs had one of ours in view at this moment, or since the round before began.</summary>
    private static bool SawSomebody(Battle battle, int at, int round)
    {
        var inView = new HashSet<(int, int)>();
        var began = 0;
        var last = -1;
        foreach (var e in battle.Log.TakeWhile(e => e.At <= at))
        {
            if (e is RoundBegan r && r.Round == round - 1) began = e.At;
            if (e is not ContactChanged c || battle.Everyone[c.Observer].Side != Side.Hostile) continue;
            if (inView.Contains((c.Observer, c.Subject)) || c.Contact.InView) last = e.At;
            if (c.Contact.InView) inView.Add((c.Observer, c.Subject));
            else inView.Remove((c.Observer, c.Subject));
        }

        return inView.Count > 0 || last >= began;
    }

    [Fact]
    public void In_a_stand_off_somebody_comes_to_look()
    {
        int holding = 0, looking = 0;
        for (var seed = 1; seed <= 8; seed++)
        {
            var play = new Rehearsal(Station, OutpostRoster.Build(Station, seed, "gate", force: Force.Specialists), new Siege(), new HostileMind(seed), seed, "gate", MindModel.Normal.Rules(RuleBook.Default, "gate"), 9);
            var free = play.Hostile.Trace.Thoughts.Where(t => t.Round is >= 3 and <= 8 && t.Name is "Ilic" or "Marek" or "Tomas" or "Brok").ToList();
            var went = free.Where(t => t.Reason.StartsWith("looking for", StringComparison.Ordinal) || t.Reason.StartsWith("going to look", StringComparison.Ordinal) || t.Reason.StartsWith("searching", StringComparison.Ordinal)).ToList();
            Assert.True(went.Count > 0, $"seed {seed}: nobody came");
            looking += went.Count;
            // Holding somebody they have in sight, or had until a moment ago, is what they are there for. The other kind is the stand-off.
            holding += free.Count(t => (t.Reason.StartsWith("holding them", StringComparison.Ordinal) || t.Reason.StartsWith("keeping their heads down", StringComparison.Ordinal)) && !SawSomebody(play.Battle, t.At, t.Round));
        }

        _out.WriteLine($"holding {holding}, looking {looking}");
        // At a run they are there in two thirds of the time, so fewer turns go on looking than did: 42 to 123, where it was 25 to 159.
        Assert.True(holding * 2 < looking, $"{holding} turns spent holding nobody against {looking} looking for them");
    }
}
