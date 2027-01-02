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
    /// <param name="rosters">Who would be there on Easy, on Normal and on Hard.</param>
    public static BriefingView Briefing(Site site, IReadOnlyList<IReadOnlyList<RosterEntry>> rosters, Func<Side, Role, Texture2D?> portrait, int difficulty, string? way, int relief) => new()
    {
        Choices = new[]
        {
            SquadChoice.Ask(rosters[difficulty].Any(r => r.Title is not null) ? 0 : 1),
            new OptionView("difficulty", "Garrison", OptionKind.Choice, difficulty, new[] { "Easy", "Normal", "Hard" })
            {
                Details = rosters.Zip(new[] { "They shoot worse than you do, and give up sooner.", "They make mistakes, but not many twice.", "They waste no time and seldom choose badly." }, (r, how) => $"{Strength(r)} {how}").ToArray(),
            },
        },
        Kind = "Raid",
        Title = "Kestrel",
        Place = "A relay station in the dry uplands, an hour before the shift changes",
        Situation = "The station's data core holds the convoy routes. Four of you go in on foot, take it from the command block and "
            + "walk out again. They do not know you are coming, but lifting the core silences the relay: then they will know. "
            + $"If the alarm goes, {(rosters[difficulty].Count(r => r.Relief) == 1 ? "one more of them" : "a relief team")} is here {Rounds(relief)} later; the raid goes on.",
        Objectives = new[] { "Take the data core from the command block", "Get it out by any of the three exits", "Bring everybody home" },
        WaysIn = new[]
        {
            In(site, 3, "A", "gate", "Front gate", "The hard way, and the watched one", "Up the road from block to block, three pairs of eyes, most of the garrison close by.",
                (-19.1f, 36.2f), (-16.9f, 37.3f), (-13.5f, 39), (-5.5f, 32.5f), (4.8f, 25.7f), (6.5f, 5), (6.5f, -8.5f), (4, -9.5f), (2.5f, -12.7f), (4, -15), (3.4f, -17.3f)),
            In(site, 2, "B", "gap", "Gap in the fence", "Between the generator and the barracks", "Nobody watches it, but it opens beside the barracks. The generator is on the way.",
                (-38.5f, -26), (-31.4f, -12), (-30.4f, -10.7f), (-20, -11), (-7, -12), (3.5f, -14.5f), (3.4f, -17.3f)),
            In(site, 1, "C", "rear", "Rear wall", "Only the patrol goes there", "Close to the core and out of sight. Let the patrol go past first: there is no cover to run back to.",
                (-14, -33), (-6, -31), (-4, -18), (-3.5f, -13.5f), (-2.5f, -13), (3.5f, -14.5f), (3.4f, -17.3f)),
            In(site, 1, "D", "pad", "Landing pad", "A gully, one watcher, bare concrete", "A gully as far as the pad, then one watcher and twenty metres of bare concrete.",
                (48.4f, -32.6f), (44.6f, -27.6f), (41.6f, -22.8f), (38.9f, -19.2f), (36, -19.6f), (33.8f, -16.2f), (34.4f, -14.2f), (32.9f, -12.9f), (24.2f, -10.9f), (16, -11), (9.5f, -14.5f), (4, -15), (3.4f, -17.3f)),
        },
        Way = way,
        Squad = rosters[difficulty].Where(r => r.Side == Side.Player).Select(r => new SquadMember(r.Name, Words.Of(r.Role, r.Title), r.Weapon.Name, portrait(Side.Player, r.Role))
        {
            Kit = r.Title is null ? "" : SquadChoice.TraineeKit, Note = r is { Title: not null, Role: Role.Leader } ? "leading" : "",
        }).ToList(),
        Opposition = Opposition(rosters[difficulty].Where(r => r is { Side: Side.Hostile, Relief: false }).ToList()),
        Plan = PlanOf(site), Behind = Afar,
    };

    private static string[] Opposition(IReadOnlyList<RosterEntry> theirs)
    {
        // The one at the back door is the only one with no post to his name.
        var door = theirs.Any(r => r.Role == Role.Sentry && r.Assignment == new Assignment());
        var (walking, resting) = (theirs.Count(r => r.Role == Role.Patrolman), theirs.Count(r => r.Role == Role.Trooper));
        return new[]
        {
            "One on the gate, one in the tower", door ? "One on the landing pad, one at the back door" : "One on the landing pad",
            walking == 1 ? "One man walking the fence" : "A pair walking the fence", "An officer and a guard by the core", $"{Number(resting)} off duty in the barracks",
        };
    }

    /// <summary>How many there are and what they have to throw: what makes a raid among equals harder.</summary>
    private static string Strength(IReadOnlyList<RosterEntry> roster)
    {
        var theirs = roster.Where(r => r.Side == Side.Hostile).ToList();
        var (relief, armed) = (theirs.Count(r => r.Relief), theirs.Count(r => r.Grenades > 0));
        var grenades = armed == 0 ? "no grenades" : armed == theirs.Count ? "all with grenades" : $"{Number(armed).ToLowerInvariant()} with grenades";
        return $"{Number(theirs.Count - relief)}, and {Number(relief).ToLowerInvariant()} more later; {grenades}.";
    }

    /// <summary>The ways in the site has a place to start for.</summary>
    public static IReadOnlyList<string> Starts(Site site) => site.Places.Where(p => p is { Kind: PlaceKind.Start, Group: not null }).Select(p => p.Group!).Distinct().ToList();

    /// <summary>A way in with the walk from where it starts to the core. It begins at the place the site gives; the corners after that are laid by hand between the walls and through the doors.</summary>
    private static WayIn In(Site site, int grade, string mark, string id, string name, string note, string bargain, params (float X, float Z)[] route)
        => (Starts(site).Contains(id) ? new WayIn(mark, name, note, id, bargain, route.Select(p => new Vector2(p.X, p.Z)).Prepend(site.Places.First(p => p.Kind == PlaceKind.Start && p.Group == id).At.ToVector()).ToList()) : new WayIn(mark, name, note)) with
        {
            Grade = grade, GradeWord = grade switch { 1 => "Easier", 2 => "In between", _ => "Hardest" },
        };

    public static string Rounds(int count)
        => (count is > 0 and < 16 ? new[] { "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve", "thirteen", "fourteen", "fifteen" }[count - 1] : $"{count}") + (count == 1 ? " round" : " rounds");

    public static PlanMap PlanOf(Site site)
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
            new(PlanMarkKind.WayIn, new Vector2(4.8f, 25.7f), "A"), new(PlanMarkKind.WayIn, new Vector2(-30.4f, -10.7f), "B"),
            new(PlanMarkKind.WayIn, new Vector2(-6f, -31f), "C"), new(PlanMarkKind.WayIn, new Vector2(33.1f, -15f), "D"),
        };
        foreach (var place in site.Places)
        {
            if (place is { Kind: PlaceKind.Start, Group: null }) marks.Add(new PlanMark(PlanMarkKind.Start, V(place.At), "Start"));
            if (place.Kind == PlaceKind.Exit) marks.Add(new PlanMark(PlanMarkKind.Exit, V(place.At), "Exit"));
            if (place.Kind == PlaceKind.Objective) marks.Add(new PlanMark(PlanMarkKind.Objective, V(place.At), "Core"));
        }
        var low = new Vector2((float)Math.Min(site.SouthWest.X, site.NorthEast.X), (float)Math.Min(site.SouthWest.Z, site.NorthEast.Z));
        var high = new Vector2((float)Math.Max(site.SouthWest.X, site.NorthEast.X), (float)Math.Max(site.SouthWest.Z, site.NorthEast.Z));
        return new PlanMap(new Rect2(low, high - low), shapes, marks) { Photo = (Above, BriefingScreen.OnPhoto(new Rect2(low, high - low))) };
    }

    /// <summary>Our own station from straight above, and from where one would come upon it. Both are taken by SiteDemo, see there, and have to be taken again when anything moves.</summary>
    public const string Above = "res://assets/hud/station_above.webp", Afar = "res://assets/hud/station_afar.webp";

    /// <summary>What of the ground is on the picture from above.</summary>
    public static Rect2 OnPhoto(Site site) => PlanOf(site).Photo!.Value.Of;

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
                Verdict.Lost => m.Core == CoreState.InPlace ? "The core is still in its cradle and the station knows how you came." : "The core got as far as the man who carried it.",
                _ => $"{Number(home)} got away, {(m.Core == CoreState.InPlace ? "and the core stays where it was" : "and the core was left behind")}.",
            },
            Squad = end.Own.Select(o => new DebriefSoldier(o.Name, Words.Of(o.Role, o.Title), !o.Down, o.Hp, o.HpMax, o.Record.Shots, o.Record.Hits, o.Record.Downed, portrait(Side.Player, o.Role))).ToList(),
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

    private static string Number(int n) => n switch { 0 => "Nobody", 1 => "One", 2 => "Two", 3 => "Three", 4 => "Four", 5 => "Five", 6 => "Six", 7 => "Seven", 8 => "Eight", 9 => "Nine", 10 => "Ten", _ => n.ToString() };
}
