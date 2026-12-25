using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Game.Interface;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Minds;
using Hexcom.Rules.Sites;
using Side = Hexcom.Rules.Side;
using Verdict = Hexcom.Rules.Battles.Verdict;

namespace Hexcom.Game.Play;

/// <summary>What is said before the raid and after it.</summary>
public static class Papers
{
    public static BriefingView Briefing(Site site, IReadOnlyList<RosterEntry> roster, Func<Side, Role, Texture2D?> portrait, int difficulty, string? way) => new()
    {
        Choices = new[]
        {
            new OptionView("difficulty", "Garrison", OptionKind.Choice, difficulty, new[] { "Easy", "Normal", "Hard" })
            {
                Details = new[]
                {
                    "Slow to settle on anything, and they give up looking soon.", "They make mistakes, but not many twice.", "They search for longer, waste no time and seldom choose badly.",
                },
            },
        },
        Kind = "Raid",
        Title = "Kestrel",
        Place = "A relay station in the dry uplands, an hour before the shift changes",
        Situation = "The station's data core holds the convoy routes. Four of you go in on foot, take it from the command block and "
            + "walk out again. They do not know you are coming. If the alarm goes, a relief team is on the road within a few rounds; the raid goes on.",
        Objectives = new[] { "Take the data core from the command block", site.Places.Count(p => p.Kind == PlaceKind.Exit) > 2 ? "Get it out by any exit" : "Get it out by either exit", "Bring everybody home" },
        WaysIn = new[]
        {
            In(site, "A", "gate", "Front gate", "The gate and the tower watch it", "The quickest way to a fight: two posts have to be dealt with, and one has an alarm panel."),
            In(site, "B", "gap", "Gap in the fence", "Nobody watches it. Beside the barracks", "Quiet all the way in. Those off duty sleep next door, and wake at the first shot."),
            In(site, "C", "rear", "Rear wall", "Only the patrol goes there", "Over a low wall straight on to the command block, if the patrol is somewhere else."),
            In(site, "D", "pad", "Landing pad", "No fence, one watcher, bare concrete", "One man to deal with, then forty metres with little to get behind."),
        },
        Way = way,
        Squad = roster.Where(r => r.Side == Side.Player).Select(r => new SquadMember(r.Name, Words.Of(r.Role), r.Weapon.Name, portrait(Side.Player, r.Role))).ToList(),
        Opposition = new[] { "One on the gate, one in the tower", "One on the landing pad", "A pair walking the fence", "An officer and a guard by the core", "Three or so off duty in the barracks" },
        Plan = PlanOf(site),
    };

    /// <summary>The ways in the site has a place to start for.</summary>
    public static IReadOnlyList<string> Starts(Site site) => site.Places.Where(p => p is { Kind: PlaceKind.Start, Group: not null }).Select(p => p.Group!).Distinct().ToList();

    private static WayIn In(Site site, string mark, string id, string name, string note, string bargain)
    {
        var starts = site.Places.Where(p => p.Kind == PlaceKind.Start && p.Group == id).Select(p => p.At.ToVector()).ToList();
        if (starts.Count == 0) return new WayIn(mark, name, note);

        // The way as the stand-in player walks it, from the first of its corners that is not behind the squad.
        var route = new List<Vector2> { starts.Aggregate((a, b) => a + b) / starts.Count };
        var via = Approach.Outpost.First(a => a.Name == id).Via.Select(p => p.ToVector()).ToList();
        while (via.Count > 1 && via[1].DistanceTo(route[0]) < via[0].DistanceTo(route[0])) via.RemoveAt(0);
        route.AddRange(via);
        route.Add(site.Places.First(p => p.Kind == PlaceKind.Objective).At.ToVector());
        return new WayIn(mark, name, note, id, bargain, route);
    }

    private static PlanMap PlanOf(Site site)
    {
        static Vector2 V(Rules.Sites.Point p) => p.ToVector();
        var shapes = new List<PlanShape>();
        foreach (var b in site.Buildings) shapes.Add(new PlanShape(PlanKind.Building, b.Outline.Select(V).ToList(), true, b.Name));
        foreach (var d in site.Decks) shapes.Add(new PlanShape(PlanKind.Building, Rules.Sites.Plan.Corners(d.Centre, d.Width, d.Depth, d.TurnDegrees).Select(V).ToList(), true, "Tower"));
        foreach (var w in site.Walls.Where(w => w.Foot < 0.5 && w.Matter != Matter.Glass))
            shapes.Add(new PlanShape(w.Matter is Matter.Mesh or Matter.Field ? PlanKind.Fence : PlanKind.Wall, new[] { V(w.A), V(w.B) }, false));
        foreach (var p in site.Props.Where(p => p.Width * p.Depth > 2.5))
            shapes.Add(new PlanShape(PlanKind.Prop, Rules.Sites.Plan.Corners(p.Centre, p.Width, p.Depth, p.TurnDegrees).Select(V).ToList()));

        var marks = new List<PlanMark>
        {
            new(PlanMarkKind.WayIn, new Vector2(4.8f, 27.5f), "A"), new(PlanMarkKind.WayIn, new Vector2(-31.5f, -10.7f), "B"),
            new(PlanMarkKind.WayIn, new Vector2(-6f, -32.5f), "C"), new(PlanMarkKind.WayIn, new Vector2(51.5f, -7.7f), "D"),
        };
        foreach (var place in site.Places)
        {
            if (place is { Kind: PlaceKind.Start, Group: null }) marks.Add(new PlanMark(PlanMarkKind.Start, V(place.At), "Start"));
            if (place.Kind == PlaceKind.Exit) marks.Add(new PlanMark(PlanMarkKind.Exit, V(place.At), "Exit"));
            if (place.Kind == PlaceKind.Objective) marks.Add(new PlanMark(PlanMarkKind.Objective, V(place.At), "Core"));
        }
        var low = new Vector2((float)Math.Min(site.SouthWest.X, site.NorthEast.X), (float)Math.Min(site.SouthWest.Z, site.NorthEast.Z));
        var high = new Vector2((float)Math.Max(site.SouthWest.X, site.NorthEast.X), (float)Math.Max(site.SouthWest.Z, site.NorthEast.Z));
        return new PlanMap(new Rect2(low, high - low), shapes, marks);
    }

    public static DebriefView Debrief(Snapshot end, Func<Side, Role, Texture2D?> portrait)
    {
        var m = end.Mission;
        var s = m.Statistics;
        var home = end.Own.Count(o => o.Left && !o.Down);
        var lost = end.Own.Count(o => o.Down);
        return new DebriefView
        {
            Outcome = m.Verdict switch { Verdict.Won => Outcome.Won, Verdict.Lost => Outcome.Lost, _ => Outcome.Abandoned },
            Verdict = m.Verdict switch { Verdict.Won => lost == 0 ? "Core taken, everybody home" : "Core taken", Verdict.Lost => "Nobody came back", _ => "Out without the core" },
            Summary = m.Verdict switch
            {
                Verdict.Won when s.FirstSpottedRound is null => "In and out, and nobody ever knew you were there.",
                Verdict.Won when !m.AlarmRaised => "The core is out, and the alarm never went.",
                Verdict.Won => lost == 0 ? "They were ready for you by the end, and it did them no good." : $"The core is out. {Number(lost)} stayed behind.",
                Verdict.Lost => "The core is still in its cradle and the station knows how you came.",
                _ => $"{Number(home)} got away, and the core stays where it was.",
            },
            Squad = end.Own.Select(o => new DebriefSoldier(o.Name, Words.Of(o.Role), !o.Down, o.Hp, o.HpMax, o.Record.Shots, o.Record.Hits, o.Record.Downed, portrait(Side.Player, o.Role))).ToList(),
            Statistics = new[]
            {
                new Statistic("Rounds", s.Rounds.ToString()), new Statistic("Home", $"{home} of {end.Own.Count}"), new Statistic("Hostiles down", s.HostilesDown.ToString()),
                new Statistic("Shots", s.Shots.ToString()), new Statistic("Hits", s.Hits.ToString()),
                new Statistic("Noticed in round", s.FirstSpottedRound is { } f ? f.ToString() : "Never"),
                new Statistic("First shot in round", s.FirstShotRound is { } g ? g.ToString() : "None"),
                new Statistic("Alarm in round", s.AlarmRound is { } a ? a.ToString() : "Never"),
            },
        };
    }

    private static string Number(int n) => n switch { 0 => "Nobody", 1 => "One", 2 => "Two", 3 => "Three", 4 => "Four", _ => n.ToString() };
}
