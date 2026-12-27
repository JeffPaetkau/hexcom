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
        foreach (var (name, model) in new[] { ("easy", MindModel.Easy), ("normal", MindModel.Normal) }.Where(m => Environment.GetEnvironmentVariable("HEXCOM_DOOR_LEVEL") is not { } only || only == m.Item1))
        foreach (var door in new[] { "main-core", "main-core-side" })
        foreach (var then in Environment.GetEnvironmentVariable("HEXCOM_DOOR_THEN")?.Split(',') ?? new[] { "nothing", "acts", "hurried", "mate" })
        {
            var firsts = new Dictionary<string, int>();
            var whens = new List<int>();
            var alarms = new List<int>();
            var knew = 0;
            int silenced = 0, kept = 0, shots = 0;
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
                roster[at] = hale with { Facing = Bearing.Of(hale.At, middle)!.Value };
                // Just behind him, looking over his shoulder.
                if (then == "mate")
                {
                    var behind = new Point(from.X + (from.X - middle.X) * 1.2, from.Z + (from.Z - middle.Z) * 1.2);
                    roster[1] = roster[1] with { At = behind, Facing = Bearing.Of(behind, middle)!.Value, Stats = roster[1].Stats with { Initiative = 39 } };
                }
                roster.RemoveAll(r => r.Name == "Lt. Brandt" && door == "main-core-side");
                var battle = new Battle(site, roster, seed, model.Rules(MindsPlay.Rules, "rear"));
                var mind = new HostileMind(seed, model);
                mind.Prepare(battle.View(Side.Hostile));
                var me = battle.Everyone[0];
                var opened = false;
                var him = battle.Everyone.First(s => s.Name == "Hale");
                var view = battle.View(Side.Player);
                var opens = 0;
                string? first = null;
                while (battle.Phase != Phase.Over && battle.Round <= 6)
                {
                    if (battle.Phase == Phase.Reaction)
                    {
                        var w = battle.Window!;
                        foreach (var o in w.Open.ToList()) battle.Answer(o.Reactor, w.Asked == Side.Hostile ? mind.React(battle.View(Side.Hostile), o) : then != "mate" ? o.Options.First(x => x.Action == ReactionAction.Hold)
                            : o.Options.Where(x => x.Shot is not null || x.Knife is not null).OrderByDescending(x => x.Shot?.Chance ?? x.Knife!.Chance).FirstOrDefault() ?? o.Suggested);
                    }
                    else if (battle.Active == me && !opened && battle.Round == 2)
                    {
                        // Somebody who came in a hurry has not much left when the door is open.
                        while (then == "hurried" && me.Ap > 55) battle.Commit(new TurnOrder((me.Facing + 180) % 360));
                        if (then == "hurried") battle.Commit(new TurnOrder(Bearing.Of(me.Hex.Point(), middle)!.Value));
                        opened = true;
                        opens = battle.Clock;
                        var plan = battle.Commit(new DoorOrder(door));
                        if (!plan.Allowed) throw new InvalidOperationException(plan.Refusal);
                    }
                    else if (battle.Active == me && opened && then is "acts" or "hurried" && !him.Down && battle.Round == 2 && SquadBot.Stop(view, him.Id) is { } stop)
                    {
                        shots++;
                        if (Environment.GetEnvironmentVariable("HEXCOM_DOOR_TELL") is not null)
                        {
                            var p = battle.Plan(stop.Item1);
                            _out.WriteLine($"  {name} {door} night {seed}: {stop.Item2}, {string.Join(" ", view.Pressing)}, {p.Shot?.Weapon.Name} {p.Shot?.Mode.Name} at {p.Shot?.Range:0.0} m, chance {p.Shot?.Chance:P0} down {p.Shot?.DownChance:P0} off guard {p.Shot?.Unsuspecting} in time {p.InTime}; {him.Alertness}, hp {him.HitPoints}");
                        }

                        battle.Commit(stop.Item1);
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

                foreach (var e in battle.Log.Where(e => e.At >= opens))
                {
                    if (e is ShotFired g && battle.Everyone[g.Shooter].Side == Side.Hostile || e is AlarmRaised || e is WordPassed { Channel: not Channel.Hand } p && battle.Everyone[p.Caller].Side == Side.Hostile) break;
                    if (e is WentDown d && d.Soldier == him.Id) { silenced++; break; }
                }

                if (!battle.Mission.AlarmRaised) kept++;
                first ??= battle.Everyone.First(s => s.Name == "Hale").Alertness.ToString();
                firsts[first] = firsts.GetValueOrDefault(first) + 1;
                if (battle.Mission.Statistics.AlarmRound is { } r) alarms.Add(r);
                knew += battle.Everyone.Count(s => s.Side == Side.Hostile && s.Alertness >= Alertness.Alert);
            }

            _out.WriteLine($"{name,-6} {door,-14} {then,-8}: first {string.Join(", ", firsts.OrderByDescending(f => f.Value).Select(f => $"{f.Key} {f.Value}"))}; after {(whens.Count == 0 ? 0 : whens.OrderBy(x => x).ElementAt(whens.Count / 2)) / 10.0:0.0} s (median), quickest {(whens.Count == 0 ? 0 : whens.Min()) / 10.0:0.0}; silenced first {silenced}/{nights} with {shots} tries, no siren by round 6 {kept}/{nights}; siren {alarms.Count}/{nights}, median round {(alarms.Count == 0 ? 0 : alarms.OrderBy(x => x).ElementAt(alarms.Count / 2))}; awake at the end {(double)knew / nights:0.0}");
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
