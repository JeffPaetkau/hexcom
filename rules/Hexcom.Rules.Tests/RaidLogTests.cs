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
    public void An_order_is_written_down_with_the_points_there_were_for_it_and_a_refusal_with_its_reason()
    {
        var battle = new Battle(Plans.Empty(), new[] { Rosters.Ours(new(0, 0), 90), Rosters.Theirs(new(8, 0), 270) }, 1);
        var log = new RaidLog(battle);
        Assert.Matches(@"^> \S+, 100 points: fires snap at \S+, costs \d+, \d+ ?%\n$", log.Order(new FireOrder(1, "Snap")));
        Assert.Contains("Refused: ", log.Order(new UseOrder("nothing")));
    }
}
