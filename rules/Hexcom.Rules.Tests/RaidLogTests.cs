using System.Linq;
using System.Text;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Minds;
using Hexcom.Rules.Sites;
using Xunit;
using Xunit.Abstractions;

namespace Hexcom.Rules.Tests;

/// <summary>What is written down of a raid, to answer afterwards why somebody did what he did.</summary>
public class RaidLogTests
{
    private readonly ITestOutputHelper _out;

    public RaidLogTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void A_whole_raid_is_a_small_file_that_says_with_what_each_guard_ended_each_of_his_turns()
    {
        RaidLog? log = null;
        var text = new StringBuilder();
        var played = MindsPlay.Raid(3, "gate", force: Force.Specialists, watcher: b =>
        {
            log = new RaidLog(b);
            text.Append(log.Head());
            return _ => text.Append(log.News());
        });
        text.Append(log!.News());
        var (battle, all) = (played.Battle, text.ToString());
        _out.WriteLine($"{all.Length / 1024} KB, {battle.Round} rounds");
        _out.WriteLine(all[..System.Math.Min(all.Length, 6000)]);
        Assert.InRange(all.Length, 5_000, 200_000);
        var ended = battle.Log.OfType<TurnEnded>().Count(e => battle.Everyone[e.Soldier].Side == Side.Hostile);
        Assert.Equal(ended, all.Split('\n').Count(l => l.StartsWith("< ") && l.Contains("ends his turn and keeps")));
        Assert.Contains($"==== {battle.Mission.Verdict}", all);
    }

    [Fact]
    public void Writing_it_changes_nothing_in_the_raid()
    {
        string Played(bool written)
        {
            var site = Outpost.Build();
            var battle = new Battle(site, OutpostRoster.Build(site, 5, "gap", force: Force.Trainees), 5, MindModel.Normal.Rules(MindsPlay.Rules, "gap"), start: "gap");
            var (ours, theirs) = (new SquadBot(5, Approach.Outpost.First(a => a.Name == "gap")), new HostileMind(5));
            var (squad, guards) = ((IMind)ours, (IMind)theirs);
            theirs.Prepare(battle.View(Side.Hostile));
            var log = new RaidLog(battle);
            var (ms, calls, most) = (new double[3], new int[3], new double[3]);
            void Timed(int which, System.Func<string> say)
            {
                if (!written) return;
                var clock = System.Diagnostics.Stopwatch.StartNew();
                say();
                var took = clock.Elapsed.TotalMilliseconds;
                (ms[which], calls[which], most[which]) = (ms[which] + took, calls[which] + 1, System.Math.Max(most[which], took));
            }

            Timed(2, log.Head);
            for (var i = 0; i < 4000 && battle.Phase != Phase.Over && battle.Round <= 12; i++)
            {
                if (battle.Window is { } window)
                {
                    var offer = window.Open.First();
                    var option = (window.Asked == Side.Player ? squad : guards).React(battle.View(window.Asked), offer);
                    Timed(1, () => log.Answer(offer.Reactor, option));
                    battle.Answer(offer.Reactor, option);
                }
                else
                {
                    var order = MatchRunner.Next(battle, battle.Active!.Side == Side.Player ? squad : guards);
                    Timed(0, () => log.Order(order));
                    if (!battle.Commit(order).Allowed) battle.Commit(MatchRunner.Through(battle));
                }

                Timed(2, log.News);
            }

            if (written) _out.WriteLine($"Order {ms[0] / calls[0]:0.00} ms (most {most[0]:0.0}), Answer {ms[1] / System.Math.Max(1, calls[1]):0.000} ms, News {ms[2] / calls[2]:0.000} ms (most {most[2]:0.0}), {calls[0]} orders");
            return string.Join("\n", battle.Log.Select(e => e.ToString()));
        }

        Assert.Equal(Played(written: false), Played(written: true));
    }

    [Fact]
    public void An_order_is_written_down_with_the_points_there_were_for_it_and_a_refusal_with_its_reason()
    {
        var battle = new Battle(Plans.Empty(), new[] { Rosters.Ours(new(0, 0), 90), Rosters.Theirs(new(8, 0), 270) }, 1);
        var log = new RaidLog(battle);
        Assert.Matches(@"^> \S+, 100 points: fires snap at \S+, costs \d+, \d+ ?%\n$", log.Order(new FireOrder(1, "Snap")));
        Assert.Contains("Refused: ", log.Order(new UseOrder("nothing")));
    }
}
