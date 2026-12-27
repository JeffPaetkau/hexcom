using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Minds;
using Hexcom.Rules.Sites;
using Xunit;

namespace Hexcom.Rules.Tests;

/// <summary>A man who went down without a sound is missed when he does not answer, and not before; and what the squad hears of that and of what it cannot see.</summary>
public class RollCallTests
{
    private static readonly Site Station = Outpost.Build();

    private const string Pad = "Sorel", Officer = "Lt. Brandt";

    private static Hex Desk => Station.Places.First(p => p.Id == "post-officer").At.Hex();

    /// <summary>
    /// The outpost without the man in the tower, who sees too much, and with everybody well out of it but Morgan, who may be put behind somebody with a knife in the first round and then sits where he is.
    /// </summary>
    private static Rehearsal Night(int seed, int rounds, string? victim = null, RuleBook? rules = null, MindModel? model = null, Alertness officer = Alertness.Relaxed, Hex? scout = null)
    {
        var roster = OutpostRoster.Build(Station, seed, force: Force.Specialists).Where(e => e.Name != "Drum").Select(e =>
        {
            if (e.Name == Officer) return e with { Alertness = officer };
            if (e.Side == Side.Hostile) return e;
            if (e.Name == "Reyes" && scout is { } at) return e with { At = at.Point() };
            return e with { At = new Point(-51 + (e.Name[0] % 4), 42 - (e.Name[0] % 3)), Stats = e.Stats with { Initiative = 5 }, Listens = false };
        }).ToList();
        var puppet = new Puppet();
        if (victim is not null)
        {
            var him = roster.First(e => e.Name == victim);
            var (x, z) = Bearing.Vector(Bearing.Wrap(him.Facing + 180));
            var behind = new Point(him.At.X + 1.1 * x, him.At.Z + 1.1 * z);
            var mine = roster.FindIndex(e => e.Name == "Morgan");
            roster[mine] = roster[mine] with { At = behind, Facing = him.Facing, Stats = roster[mine].Stats with { Initiative = 40 } };
            puppet.Do("Morgan", 1, new TurnOrder(him.Facing + 50), new TurnOrder(him.Facing), new KnifeOrder(roster.FindIndex(e => e.Name == victim)));
        }

        var play = new Rehearsal(Station, roster, puppet, new HostileMind(seed, model), seed, rules: rules, roundLimit: rounds);
        if (victim is not null) Assert.Contains(play.Battle.Log, e => e is Knifed { Struggled: false, Down: true });
        return play;
    }

    private static List<(int Round, WordPassed Word)> Said(Rehearsal play, Topic topic)
    {
        var round = 0;
        var said = new List<(int, WordPassed)>();
        foreach (var e in play.Battle.Log)
            if (e is RoundBegan r) round = r.Round;
            else if (e is WordPassed w && w.Topic == topic) said.Add((round, w));
        return said;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void On_a_quiet_night_the_officer_calls_round_about_every_fourth_round_and_everybody_answers(int seed)
    {
        var play = Night(seed, 14);
        var calls = Said(play, Topic.RollCall);
        Assert.InRange(calls.Count, 3, 5);
        Assert.All(calls.Zip(calls.Skip(1)), p => Assert.InRange(p.Second.Round - p.First.Round, 3, 5));
        Assert.All(calls, c => Assert.Equal(play.Battle.Everyone.Count(s => s.Side == Side.Hostile && !s.Waiting) - 1, c.Word.Reached.Count));
        Assert.Empty(Said(play, Topic.GoAndSee));
        Assert.All(play.Battle.Everyone.Where(s => s.Side == Side.Hostile && !s.Waiting), s => Assert.Equal(Alertness.Relaxed, s.Alertness));
    }

    [Fact]
    public void Somebody_who_twice_does_not_answer_is_looked_for_by_one_man_and_not_by_the_alarm()
    {
        var nights = 0;
        for (var seed = 1; seed <= 5; seed++)
        {
            var play = Night(seed, 18, Pad);
            var him = play.Battle.Everyone.First(s => s.Name == Pad);

            // The patrol, the relief or the officer on his round may come by before he has been called twice.
            if (Said(play, Topic.GoAndSee).FirstOrDefault() is not { Word: { } sent, Round: var when }) continue;
            nights++;
            Assert.Equal(him.Id, sent.About);
            Assert.Equal(2, Said(play, Topic.RollCall).Count(c => c.Round <= when && !c.Word.Reached.Contains(him.Id)));

            // Until then nobody knew anything, and it is told to one man.
            var before = play.Battle.Log.TakeWhile(e => e != (BattleEvent)sent).ToList();
            Assert.DoesNotContain(before, e => e is AlarmRaised or WordPassed { Topic: Topic.ManDown });
            var looker = Assert.Single(sent.Reached);
            Assert.Contains(play.Hostile.Trace.Thoughts, t => t.Soldier == looker && t.Reason.StartsWith($"{Pad} does not answer: going to see"));

            // He finds him, and that is known then.
            Assert.Contains(play.Battle.Log.Skip(before.Count), e => e is ContactChanged { Contact.How: LearnedBy.Body or LearnedBy.Sight } c && c.Observer == looker || e is WordPassed { Topic: Topic.ManDown });
        }

        Assert.InRange(nights, 2, 5);
    }

    [Fact]
    public void An_officer_who_is_wary_sends_at_the_first_call_that_is_not_answered()
    {
        var play = Night(1, 12, Pad, officer: Alertness.Wary);
        var sent = Said(play, Topic.GoAndSee).First();
        Assert.Equal(Said(play, Topic.RollCall).First().Round, sent.Round);
    }

    [Fact]
    public void Nobody_calls_round_once_the_officer_is_silent()
    {
        var play = Night(1, 14, Officer);
        Assert.True(play.Battle.Everyone.First(s => s.Name == Officer).Down);
        Assert.Empty(Said(play, Topic.RollCall));
    }

    [Fact]
    public void With_the_switch_off_nobody_calls_round_and_a_man_is_missed_only_when_he_is_found()
    {
        var play = Night(1, 14, Pad, RuleBook.Default with { Quiet = new QuietRules { RollCall = false } });
        Assert.Empty(Said(play, Topic.RollCall));
        Assert.Empty(Said(play, Topic.GoAndSee));
    }

    [Fact]
    public void Whoever_lies_beside_the_man_he_silenced_hears_him_called_on_his_own_handset()
    {
        var play = Night(1, 18, Pad);
        var him = play.Battle.Everyone.First(s => s.Name == Pad);
        var ours = play.Battle.View(Side.Player).EventsFrom(0).OfType<RadioTalk>().ToList();
        var first = ours.First();
        Assert.Equal((Topic.RollCall, 1), (first.Topic, first.Unanswered));
        Assert.Equal(him.Id, Assert.Single(first.Silent));
        Assert.True(first.Place!.Value.Point().DistanceTo(him.Hex.Point()) < 3);
        Assert.Contains(ours, t => t.Topic == Topic.GoAndSee && t.Where is not null);
        Assert.DoesNotContain(play.Battle.View(Side.Hostile).EventsFrom(0), e => e is RadioTalk);
    }

    [Fact]
    public void Out_of_earshot_of_every_handset_only_whoever_has_a_set_of_his_own_hears_it()
    {
        Assert.DoesNotContain(Night(1, 8).Battle.Log, e => e is RadioTalk);
        var talk = Night(1, 8, scout: new Point(-50, -40).Hex()).Battle.Log.OfType<RadioTalk>().ToList();
        Assert.NotEmpty(talk);
        Assert.All(talk, t => Assert.True(t.Place is null && t.Silent.Count == 0));
    }

    [Fact]
    public void To_call_round_is_the_officers_business_and_he_can_send_only_somebody_who_answers()
    {
        RosterEntry Man(string name, Role role, double x) => Rosters.Theirs(new Point(x, 0), 0, Armoury.ServiceRifle, name: name) with { Role = role, Stats = new SoldierStats { Initiative = role == Role.Officer ? 30 : 20 } };
        var battle = new Battle(Plans.Empty(), new[] { Man("Chief", Role.Officer, 0), Man("Sentry", Role.Sentry, 5), Rosters.Ours(new Point(-20, 20), 0, Armoury.ServiceRifle) }, 1);
        Assert.True(battle.Plan(new CallOrder(Topic: Topic.RollCall)).Allowed);
        Assert.Equal("He does not answer", battle.Plan(new CallOrder(Topic: Topic.GoAndSee) { Sent = 7 }).Refusal);
        battle.Commit(new CallOrder(Topic: Topic.RollCall));
        Assert.Equal(Alertness.Relaxed, battle.Everyone[1].Alertness);
        battle.Commit(new CallOrder(About: 1, Topic: Topic.GoAndSee, Place: new Hex(3, 0)) { Sent = 1 });
        Assert.Equal(Alertness.Wary, battle.Everyone[1].Alertness);
        battle.Commit(new EndTurnOrder());
        Assert.False(battle.Plan(new CallOrder(Topic: Topic.RollCall)).Allowed);
    }
}
