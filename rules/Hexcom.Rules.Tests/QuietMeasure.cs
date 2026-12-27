using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Minds;
using Hexcom.Rules.Sites;
using Xunit.Abstractions;

namespace Hexcom.Rules.Tests;

/// <summary>What happens when a door is opened on a man standing behind it, counted over many nights. Runs only when HEXCOM_DOOR is set.</summary>
public class QuietMeasure
{
    private readonly ITestOutputHelper _out;

    public QuietMeasure(ITestOutputHelper output) => _out = output;

    [Fact]
    public void ADoorOpenedOnAGuard()
    {
        if (Environment.GetEnvironmentVariable("HEXCOM_DOOR") is not { Length: > 0 }) return;
        GivesWay.ToEverything();
        var site = Rosters.Station;
        foreach (var (name, model) in new[] { ("easy", MindModel.Easy), ("normal", MindModel.Normal) })
        foreach (var door in new[] { "main-core", "main-core-side" })
        foreach (var facing in new double?[] { null, 0 })
        {
            var firsts = new Dictionary<string, int>();
            var whens = new List<int>();
            var alarms = new List<int>();
            var knew = 0;
            var nights = int.Parse(Environment.GetEnvironmentVariable("HEXCOM_DOOR")!);
            for (var seed = 1; seed <= nights; seed++)
            {
                var roster = OutpostRoster.Build(site, seed, "rear", model).ToList();
                var field = new Field(site, MovePrices.Default);
                var hale = roster.First(r => r.Name == "Hale");
                var middle = field.MiddleOf(door);
                // Outside the door, on the far side of it from him.
                var from = new Point(middle.X + (middle.X - hale.At.X) * 0.0 + Away(field, site, door, hale.At).X, middle.Z + Away(field, site, door, hale.At).Z);
                roster[0] = roster[0] with { At = from, Facing = Bearing.Of(from, middle)!.Value, Stats = roster[0].Stats with { Initiative = 40 } };
                var at = roster.IndexOf(hale);
                if (facing is not null) roster[at] = hale with { Facing = Bearing.Of(hale.At, middle)!.Value };
                roster.RemoveAll(r => r.Name == "Lt. Brandt" && door == "main-core-side");
                var battle = new Battle(site, roster, seed, model.Rules(MindsPlay.Rules, "rear"));
                var mind = new HostileMind(seed, model);
                mind.Prepare(battle.View(Side.Hostile));
                var me = battle.Everyone[0];
                var opened = false;
                var opens = 0;
                string? first = null;
                while (battle.Phase != Phase.Over && battle.Round <= 6)
                {
                    if (battle.Phase == Phase.Reaction)
                    {
                        var w = battle.Window!;
                        foreach (var o in w.Open.ToList()) battle.Answer(o.Reactor, w.Asked == Side.Hostile ? mind.React(battle.View(Side.Hostile), o) : o.Options.First(x => x.Action == ReactionAction.Hold));
                    }
                    else if (battle.Active == me && !opened && battle.Round == 2)
                    {
                        opened = true;
                        opens = battle.Clock;
                        var plan = battle.Commit(new DoorOrder(door));
                        if (!plan.Allowed) throw new InvalidOperationException(plan.Refusal);
                    }
                    else battle.Commit(battle.Active!.Side == Side.Hostile ? mind.Decide(battle.View(Side.Hostile), battle.Active) : new EndTurnOrder());
                }

                foreach (var e in battle.Log.Where(e => e.At >= opens))
                    if (e switch { ShotFired s => battle.Everyone[s.Shooter].Name + " fires", WordPassed { Channel: not Channel.Hand } w => battle.Everyone[w.Caller].Name + " " + w.Channel, AlarmRaised => "alarm", _ => null } is { } what)
                    {
                        first = what;
                        whens.Add(e.At - opens);
                        break;
                    }

                first ??= battle.Everyone.First(s => s.Name == "Hale").Alertness.ToString();
                firsts[first] = firsts.GetValueOrDefault(first) + 1;
                if (battle.Mission.Statistics.AlarmRound is { } r) alarms.Add(r);
                knew += battle.Everyone.Count(s => s.Side == Side.Hostile && s.Alertness >= Alertness.Alert);
            }

            _out.WriteLine($"{name,-6} {door,-14} {(facing is null ? "at his post" : "facing it  ")}: first {string.Join(", ", firsts.OrderByDescending(f => f.Value).Select(f => $"{f.Key} {f.Value}"))}; after {(whens.Count == 0 ? 0 : whens.OrderBy(x => x).ElementAt(whens.Count / 2)) / 10.0:0.0} s (median), quickest {(whens.Count == 0 ? 0 : whens.Min()) / 10.0:0.0}; siren {alarms.Count}/{nights}, median round {(alarms.Count == 0 ? 0 : alarms.OrderBy(x => x).ElementAt(alarms.Count / 2))}; awake at the end {(double)knew / nights:0.0}");
        }
    }

    private static Point Away(Field field, Site site, string door, Point from)
    {
        var d = site.Doors.First(x => x.Id == door);
        double dx = d.B.Z - d.A.Z, dz = d.A.X - d.B.X, length = Math.Sqrt(dx * dx + dz * dz);
        var middle = field.MiddleOf(door);
        var side = (from.X - middle.X) * dx + (from.Z - middle.Z) * dz > 0 ? -1 : 1;
        return new Point(side * dx / length * 0.9, side * dz / length * 0.9);
    }
}
