using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Minds;
using Xunit.Abstractions;

namespace Hexcom.Rules.Tests;

/// <summary>
/// Whole matches. The batch runs only when HEXCOM_RAIDS says which: "gate,gap:1-10" for ways and seeds, with "rash" among the ways for a
/// squad that runs in, and "run-gap" for one that runs in and out and never fights (<see cref="Runner"/>). HEXCOM_LEVEL is easy, normal or hard, and HEXCOM_FORCE specialists if it is not to be the trainees. HEXCOM_RAIDS_OUT names a folder for the results and, with HEXCOM_STORIES set, each match as a story.
/// </summary>
public class MindsMatchTests
{
    private readonly ITestOutputHelper _out;

    public MindsMatchTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void Batch()
    {
        if (Environment.GetEnvironmentVariable("HEXCOM_RAIDS") is not { Length: > 0 } what) return;
        GivesWay.ToEverything();
        var folder = Environment.GetEnvironmentVariable("HEXCOM_RAIDS_OUT") ?? ".";
        var stories = Environment.GetEnvironmentVariable("HEXCOM_STORIES") is { Length: > 0 };
        var level = Environment.GetEnvironmentVariable("HEXCOM_LEVEL") switch { "easy" => MindModel.Easy, "hard" => MindModel.Hard, "old" => MindModel.Normal with { TrapRounds = 0, CutOffAfter = 99 }, _ => MindModel.Normal };
        var force = Environment.GetEnvironmentVariable("HEXCOM_FORCE") == "specialists" ? Force.Specialists : Force.Trainees;
        var parts = what.Split(':');
        var seeds = parts[1].Split('-').Select(int.Parse).ToArray();
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, $"raids-{parts[0].Replace(',', '-')}-{parts[1]}.txt");
        File.WriteAllText(file, "");
        for (var seed = seeds[0]; seed <= seeds[^1]; seed++)
            foreach (var way in parts[0].Split(','))
            {
                var rash = way.StartsWith("rash", StringComparison.Ordinal);
                var runs = way.StartsWith("run-", StringComparison.Ordinal);
                var play = MindsPlay.Raid(seed, rash ? "gate" : runs ? way[4..] : way, rash, level, force: force, runs: runs);
                File.AppendAllText(file, (rash ? "RASH " : "") + play.Result + $"  followed {play.Followed} backs {play.BackTurned.Turns}/{play.BackTurned.Of}  {Quiet(play.Battle)}" + Environment.NewLine);
                foreach (var no in play.Refused.Take(4)) File.AppendAllText(file, "    refused " + no + Environment.NewLine);
                foreach (var slow in play.Slow) File.AppendAllText(file, "    slow " + slow + Environment.NewLine);
                if (stories) File.WriteAllText(Path.Combine(folder, $"story-{way}-{seed}.txt"), play.Result + Environment.NewLine + play.Story());
            }

        _out.WriteLine(File.ReadAllText(file));
    }

    /// <summary>How often each of the quiet ways was used, and what came of it.</summary>
    private static string Quiet(Battle battle)
    {
        bool Theirs(int id) => battle.Everyone[id].Side == Side.Hostile;
        var log = battle.Log;
        var knives = log.OfType<Knifed>().Where(k => Theirs(k.Soldier)).ToList();
        var shots = log.OfType<ShotFired>().Where(s => s.Weapon == Armoury.QuietPistol.Name).GroupBy(s => (s.At, s.Shooter, s.Aimed)).Select(g => g.First()).ToList();
        return $"knife {knives.Count}/{knives.Count(k => k.Down)} on ours {log.OfType<Knifed>().Count(k => !Theirs(k.Soldier))} pistol {shots.Count}/{shots.Count(s => s.StruckSoldier is { } hit && Theirs(hit))}/{log.OfType<WentDown>().Count(d => Theirs(d.Soldier) && d.Quietly && !d.OutCold) - knives.Count(k => k.Down)}"
             + $" gas {log.OfType<GrenadeThrown>().Count(t => t.Kind == GrenadeKind.Gas)}/{log.OfType<WentDown>().Count(d => Theirs(d.Soldier) && d.OutCold && !d.FoundSo)} ours cold {battle.Everyone.Count(s => s.Side == Side.Player && s.OutCold)}"
             + $" stares {log.OfType<Stared>().Count()} calls {log.OfType<SeenCalling>().Count(c => c.Takes > 0)} cut {log.OfType<CallCutShort>().Count()} stops {log.OfType<Reacted>().Count(r => r.Kind == ReactionKind.Interrupt)}"
             + $" rolls {log.OfType<WordPassed>().Count(w => w.Topic == Topic.RollCall)} sent {log.OfType<WordPassed>().Count(w => w.Topic == Topic.GoAndSee)}";
    }
}
