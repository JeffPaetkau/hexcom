using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Hexcom.Play;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

var a = args.ToList();
string? Option(string name)
{
    var i = a.IndexOf(name);
    if (i < 0) return null;
    var value = a[i + 1];
    a.RemoveRange(i, 2);
    return value;
}

var game = Option("--game") ?? "raid";
var seed = Option("--seed");
var night = Option("--night");
var way = Option("--way");
var level = Option("--level") ?? "normal";
var as_ = Option("--as");
var full = a.Remove("--full");
var folder = Environment.GetEnvironmentVariable("HEXCOM_PLAY") ?? Path.Combine(FindRoot(), "tmp", "play");
var file = Path.Combine(folder, game + ".txt");
var verb = a.Count > 0 ? a[0] : "help";

if (verb == "help")
{
    Console.WriteLine("""
        play [--game NAME] new --seed N [--night N] [--way gate|gap|rear|pad] [--level easy|normal|hard]   begin a raid (the night, by default the seed, is where the patrol happens to be)
        play look                                       how things stand, with the map round the active soldier
        play [--as NAME] [--full] do "ORDER; ORDER; ..." for NAME only, if given; stops early at a moment to answer, a refusal, a new face or the end of the turn
        play answer NAME|all N|hold|suggested           answer a moment
        play what-if X,Z [walk|crouch]                  a move there: cost, bank, who would see it, shots from there
        play card X,Z [walk|crouch]                     the same as the game's own card has it, and no more
        play tips                                       what the game tells somebody new
        play try "ORDER"                                what an order would come to
        play shots / contacts / reach / spots [walk|crouch] [X,Z]
        play march X,Z [walk|crouch] [ROUNDS] [keep N] [out]  everybody moves that way turn after turn, keeping N points back, until anything at all is noticed; with out, each leaves when he can
        play map [all | X,Z [RADIUS]] [reach]
        play events [N]                                 everything known to have happened, or the last N lines' worth of log
        play reveal [FROM [TO]] / play summary          only once it is over
        ORDERS: move X,Z [walk|crouch]; toward X,Z [walk|crouch] [KEEP] as far that way as the points go, keeping some; turn B; crouch; stand; fire E1 [snap|standard|aimed|burst] [pistol|rifle]; knife E1; gas X,Z; pistol; rifle; reload; watch B [DEG]; ambush B [DEG];
                spring E1; throw X,Z; smoke X,Z; door [ID]; window [ID]; use [ID]; call [radio|shout]; leave; end; withdraw. A bearing B is degrees, n/ne/.., X,Z or E1.
        """);
    return;
}

if (verb == "new")
{
    var n = int.Parse(seed ?? "1");
    if (File.Exists(file)) File.Move(file, Path.Combine(folder, $"{game}-{DateTime.Now:MMdd-HHmmss}.txt"));
    var fresh = Table.New(file, n, night is null ? n : int.Parse(night), way, level);
    var first = new Screen(fresh);
    first.Events(0);
    first.Standing();
    return;
}

var table = Table.Open(file);
var screen = new Screen(table);
var view = table.View;
Point Here() => view.Active is { } me ? me.Hex.Point() : view.Window is { } w ? view.Own.First(s => s.Id == w.Offers[0].Reactor).Hex.Point() : view.Own.FirstOrDefault(s => s.InPlay)?.Hex.Point() ?? new Point(0, 0);
Point PointOf(string text) { var p = text.Split(','); return new Point(double.Parse(p[0], CultureInfo.InvariantCulture), double.Parse(p[1], CultureInfo.InvariantCulture)); }

switch (verb)
{
    case "look":
        screen.Events(table.Before);
        screen.Standing();
        screen.Map(Here(), 16, 12, 2);
        break;
    case "do" or "answer":
    {
        var lines = verb == "answer" ? new[] { "answer " + string.Join(' ', a.Skip(1)) } : string.Join(' ', a.Skip(1)).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var given = 0;
        var first = view.Active;
        foreach (var said in lines)
        {
            var line = said;
            var who = view.Active;
            // A row of orders is for one man: when it stops halfway, the next row must not go to him by mistake, nor to the next in turn.
            if (as_ is not null && who?.Name.StartsWith(as_, StringComparison.OrdinalIgnoreCase) != true) { Console.WriteLine($"  !! It is {who?.Name ?? "nobody"}'s turn, not {as_}'s: nothing done"); break; }
            if (said.StartsWith("toward ") && who is not null)
            {
                var w = said.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                line = Toward(who, PointOf(w[1]), w.ElementAtOrDefault(2) ?? "walk", w.Length > 3 ? int.Parse(w[3]) : 0) ?? "end";
            }
            var inView = view.Contacts.Count(c => c.InView);
            Console.WriteLine($"> {who?.Name ?? ""}: {line}");
            if (table.Say(line) is { } refusal) { Console.WriteLine($"  REFUSED: {refusal}"); break; }
            given++;
            screen.Events(table.Before, !full);
            if (view.Window is not null || view.Active != who || view.Mission.Over || view.Contacts.Count(c => c.InView) > inView) break;
        }
        if (given < lines.Length) Console.WriteLine($"  !! NOT GIVEN: {string.Join("; ", lines.Skip(given))}{(view.Active == first && first is not null ? $"  (still {first.Name}'s turn)" : "")}");
        screen.Short();
        break;
    }
    case "march": March(a[1], a.Skip(2).Any(x => x.StartsWith('w')) ? "walk" : "crouch", a.Skip(2).Where(x => int.TryParse(x, out _)).Select(int.Parse).DefaultIfEmpty(1).First(), a.IndexOf("keep") is > 0 and var k ? int.Parse(a[k + 1]) : 0, a.Contains("out")); screen.Short(); break;
    case "what-if": screen.WhatIf(a[1], a.ElementAtOrDefault(2)); break;
    case "card": screen.Card(a[1], a.ElementAtOrDefault(2)); break;
    case "tips": Screen.Tips(FindRoot()); break;
    case "try": screen.Try(string.Join(' ', a.Skip(1))); break;
    case "shots": screen.Shots(); break;
    case "contacts": screen.Contacts(); break;
    case "reach": screen.ReachSummary(); break;
    case "spots": screen.Spots(a.Skip(1).Any(x => x.StartsWith('w')) ? Gait.Walk : Gait.Crouched, a.Skip(1).FirstOrDefault(x => x.Contains(',')) is { } to ? PointOf(to) : null); break;
    case "events": screen.Events(a.Count > 1 ? Math.Max(0, view.LogLength - int.Parse(a[1])) : 0); break;
    case "map":
    {
        var reach = a.Remove("reach") && view.Active is { } me ? view.Reach(me, me.Stance == Stance.Crouching ? Gait.Crouched : Gait.Walk) : null;
        if (a.ElementAtOrDefault(1) == "all") screen.Map(new Point(2, 0), 56, 45, 1, reach);
        else
        {
            var radius = a.Count > 2 ? double.Parse(a[2]) : 14;
            screen.Map(a.Count > 1 ? PointOf(a[1]) : Here(), radius * 1.3, radius, 2, reach);
        }
        break;
    }
    case "reveal" or "summary":
        if (table.Battle.Phase != Phase.Over) { Console.WriteLine("It is not over. The truth comes afterwards."); break; }
        if (verb == "summary") new Reveal(table).Summary();
        else new Reveal(table).Story(a.Count > 1 ? int.Parse(a[1]) : 0, a.Count > 2 ? int.Parse(a[2]) : a.Count > 1 ? int.Parse(a[1]) : 99);
        break;
    default: Console.WriteLine($"There is no {verb}; try help."); break;
}

string? Toward(Soldier me, Point goal, string gait, int keep)
{
    var how = gait.StartsWith('w') ? Gait.Walk : Gait.Crouched;
    if (view.Field.Nearest(goal, h => view.Own.Any(o => o.InPlay && o.Hex == h), within: 4) is not { } end) return null;
    var spots = view.Reach(me, how);
    var step = view.Reach(me, how, 100000).PathTo(end).LastOrDefault(s => spots.At(s.Hex) is { } r && r.ApAfter >= keep && view.Plan(new MoveOrder(s.Hex, how)).Allowed);
    if (step is null || step.Hex == me.Hex) return null;
    var p = step.Hex.Point();
    return FormattableString.Invariant($"move {p.X:0.00},{p.Z:0.00} {gait}");
}

void March(string to, string gait, int rounds, int keep, bool leaving)
{
    var goal = PointOf(to);
    var last = view.Round + rounds;
    var offsets = new[] { new Point(0, 0), new Point(2, -1), new Point(-2, 1), new Point(-1, -2.5) };
    var still = 0;
    while (view.Active is { } me && view.Round < last && still < 4)
    {
        still++;
        var mark = new Point(goal.X + offsets[me.Id % 4].X, goal.Z + offsets[me.Id % 4].Z);
        var mine = view.LogLength;
        if (leaving && table.Say("leave") is null) { Console.WriteLine($"  {me.Name} leaves"); still = 0; continue; }
        if (Toward(me, mark, gait, keep) is { } line)
        {
            if (table.Say(line) is { } no) { Console.WriteLine($"  {me.Name}: {no}"); return; }
            still = 0;
        }
        bool Odd(BattleEvent e) => e is NoiseHeard or Hurt or ShotGlimpsed or DoorMoved or AlarmRaised or WentDown || e is ContactChanged c && (c.Contact.Rung > c.Before || c.Contact.InView != c.WasInView);
        if (view.EventsFrom(mine).Any(Odd) || view.Window is not null) { screen.Events(mine); return; }
        if (view.Active == me) table.Say("end");
        if (view.EventsFrom(mine).Any(Odd) || view.Window is not null) { screen.Events(mine); return; }
    }
}

static string FindRoot()
{
    var at = new DirectoryInfo(AppContext.BaseDirectory);
    while (at is not null && !File.Exists(Path.Combine(at.FullName, "Hexcom.sln"))) at = at.Parent;
    return at?.FullName ?? Directory.GetCurrentDirectory();
}
