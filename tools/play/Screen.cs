using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Play;

/// <summary>What the player may see, as text. Everything here comes from the player's <see cref="SideView"/>.</summary>
internal sealed partial class Screen
{
    private readonly Table _t;
    private readonly SideView _v;

    public Screen(Table table) => (_t, _v) = (table, table.View);

    private static string P(Hex h) => h.Point() is var p ? $"{p.X:0},{p.Z:0}" : "";
    private string Name(int id) => _v.Own.FirstOrDefault(s => s.Id == id)?.Name ?? Enemy(id);

    private string Enemy(int id) => _t.Met.TryGetValue(id, out var who) ? $"{_t.LabelOf(id)}({who})" : _t.LabelOf(id);

    // ---- how things stand ----

    /// <summary>The mission clock as the screen has it: the raid begins at 04:46:20.</summary>
    private static string Clock(double ticks) => TimeSpan.FromSeconds(4 * 3600 + 46 * 60 + 20 + (int)(ticks / 10)).ToString(@"hh\:mm\:ss");

    /// <summary>What an opponent has left, if we saw him hit; the screen shows it as a bar and as hits to drop him.</summary>
    private int? LeftOf(int id) => _v.EventsFrom(0).OfType<Hurt>().Where(h => h.Soldier == id).Select(h => (int?)h.HitPointsLeft).LastOrDefault();

    public void Standing()
    {
        var m = _v.Mission;
        Console.WriteLine($"== Round {_v.Round}  clock {Clock(_v.Clock)}  core {m.Core}{(m.CoreAt is { } c ? $" at {P(c)}" : "")}{(m.Carrier is { } who ? $" with {Name(who)}" : "")}"
            + $"{(m.AlarmRaised ? "  ALARM RAISED" : "")}{(m.PowerCut ? "  power cut" : "")}{(m.ReliefHere ? "  relief is here" : m.ReliefRound is { } due ? $"  relief in round {due}{(m.ReliefBy is { } road ? $" by {road.Name}" : "")}" : "")}{(m.Over ? $"  OVER: {m.Verdict}" : "")}");
        Console.WriteLine("Turn: " + string.Join(" > ", _v.Strip.Select(s => (s.Active ? "*" : s.Acted ? "(" : "") + (s.Side == Side.Player ? s.Name : _t.LabelOf(s.Soldier)) + (s.Acted && !s.Active ? ")" : ""))));
        foreach (var s in _v.Own)
        {
            if (!s.InPlay) { Console.WriteLine($"  {s.Name}: {(s.Left ? "out" : "DOWN")}"); continue; }
            var ammo = s.Weapon.Magazine > 0 ? $"{s.Loaded}/{s.Weapon.Magazine} rounds" : $"heat {s.Heat}/{s.Weapon.HeatLimit}";
            Console.WriteLine($" {(s == _v.Active ? "*" : " ")}{s.Name,-9} {s.Title ?? s.Role.ToString(),-16} {P(s.Hex),7}{(_v.Field.BuildingAt(s.Hex) is { } b ? $" in {b.Name}" : "")} {s.Stance.ToString().ToLowerInvariant()}, faces {s.Facing:0}  HP {s.HitPoints}/{s.Stats.HitPoints}  AP {s.Ap} bank {s.Bank}  {s.Weapon.Name} {ammo}  gren {s.Grenades} smoke {s.Smokes}{Badge(s)}"
                + (s.Held is { } h ? $"  holding {h.Degrees:0} deg at {h.Bearing:0}{(h.Ambush ? " (ambush)" : "")}" : "") + (s.CarriesCore ? "  CORE" : ""));
        }

        Contacts();
        if (_v.Window is { } window) Window(window);
    }

    /// <summary>The same in few words, for after each order.</summary>
    public void Short()
    {
        var m = _v.Mission;
        Console.WriteLine($"== R{_v.Round}{(m.Core == CoreState.InPlace ? "" : $" core {m.Core}")}{(m.AlarmRaised ? " ALARM" : "")}{(m.PowerCut ? " power cut" : "")}{(m.ReliefHere ? " relief here" : m.ReliefRound is { } due ? $" relief R{due}" : "")}{(m.Over ? $" OVER: {m.Verdict}" : "")}  "
            + string.Join(" > ", _v.Strip.Select(s => (s.Active ? "*" : s.Acted ? "(" : "") + (s.Side == Side.Player ? s.Name : _t.LabelOf(s.Soldier)) + (s.Acted && !s.Active ? ")" : ""))));
        foreach (var s in _v.Own)
        {
            var arm = s.Weapon.Magazine > 0 ? $"{s.Loaded}/{s.Weapon.Magazine}" : $"heat {s.Heat}";
            Console.WriteLine(!s.InPlay ? $"  {s.Name}: {(s.Left ? "out" : "DOWN")}"
                : $" {(s == _v.Active ? "*" : " ")}{s.Name} {P(s.Hex)}{(_v.Field.BuildingAt(s.Hex) is { } b ? $" in {b.Id}" : "")}{(s.Stance == Stance.Crouching ? " low" : "")} >{s.Facing:0} hp{s.HitPoints} {(s == _v.Active ? $"AP {s.Ap}" : $"bank {s.Bank}")} {arm}{(s.Sidearm is { } side ? $" pistol {s.LoadedIn(side)}{(s.Drawn ? " in hand" : "")}" : "")}{(s.Gases > 0 ? $" gas {s.Gases}" : "")}{(s.Coughs ? " COUGHS" : "")}{(s.Held is { } h ? $" {(h.Ambush ? "ambush" : "holds")} {h.Degrees:0}@{h.Bearing:0}" : "")}{(s.CarriesCore ? " CORE" : "")}{(s.Smokes > 0 ? " smoke" : "")}{(s.Grenades > 0 ? " gren" : "")}{(s.InPlay ? Badge(s) : "")}");
        }
        Contacts();
        if (_v.Window is { } window) Window(window);
    }

    public void Contacts()
    {
        var list = _v.Contacts.Where(c => c.Rung > Rung.Unaware).ToList();
        foreach (var r in _v.Remembered) Console.WriteLine($"  {_t.LabelOf(r.Subject)} was last known at {P(r.Place)}, and nobody has looked since");
        foreach (var p in _v.Pressing) Console.WriteLine($"  !! {Enemy(p.Soldier)} {p.Kind}: {p.Ticks} ticks left");
        foreach (var g in _v.Gas) Console.WriteLine($"  gas at {g.Cloud.Centre.X:0},{g.Cloud.Centre.Z:0}, gone in {g.GoneRound}");
        if (list.Count == 0) { Console.WriteLine("No contacts."); return; }
        var me = _v.Active;
        foreach (var c in list)
        {
            var seers = _v.Own.Where(s => s.InPlay && _v.ContactsOf(s.Id).Any(x => x.Subject == c.Subject && x.InView)).Select(s => s.Name[..2]).ToList();
            var mind = c.Mind;
            var know = new List<string>();
            if (mind.Activity is { } a) know.Add(a.ToString());
            if (mind.Alertness is { } al) know.Add(al.ToString().ToLowerInvariant());
            if (mind.Noticed is { } n) know.Add(n == Rung.Unaware ? "HAS NO IDEA" : $"noticed {(mind.ThinksOf is { } of ? Name(of) : "somebody")} ({n}){(mind.ThinksAt is { } at ? $" thinks at {P(at)}" : "")}");
            Console.WriteLine($"  {Enemy(c.Subject),-22} {(c.InView ? $"SEEN by {string.Join("/", seers)}" : $"not in view, {c.RoundsOld} rounds old, by {c.How}")} {c.Rung} at {P(c.Place)}{(_v.Field.BuildingAt(c.Place) is { } inside ? $" (in {inside.Name})" : "")}{(c.Blur > 0 ? $" +-{c.Blur:0}m" : "")} {(c.Stance == Stance.Crouching ? "crouched" : "standing")}{(LeftOf(c.Subject) is { } left ? $" hp{left}" : "")}"
                + $"{(c.Heading is { } h ? $" faces {h:0}" : "")}{(me is not null ? $"  {me.Hex.Point().DistanceTo(c.Place.Point()):0} m from {me.Name}" : "")}{(know.Count > 0 ? "  [" + string.Join(", ", know) + "]" : "")}");
        }
    }

    private void Window(ReactionWindow w)
    {
        Console.WriteLine($"-- A MOMENT: {Name(w.Subject)}, tick {w.Tick} of {w.Ends}");
        foreach (var o in w.Open)
        {
            Console.WriteLine($"   {Name(o.Reactor)}: {o.Kind}, {o.Purse} points");
            for (var i = 0; i < o.Options.Count; i++)
            {
                var x = o.Options[i];
                Console.WriteLine($"     {i + 1}{(x == o.Suggested ? "*" : " ")} {x.Words}  cost {x.Cost}, lands at {x.Lands}, he will be at {P(x.CatchesAt)}{(x.Shot is { } s ? $"  {(s.Mode.Rounds > 1 ? string.Join("/", s.Rounds.Select(r => $"{r * 100:0}")) + " %" : $"{s.Chance:P0}")}, down {s.DownChance:P0}, {(s.Exposure > 0.75 ? "catches him in the open" : s.Exposure > 0.35 ? "partly covered by then" : s.Exposure > 0.02 ? "little of him shows by then" : "out of sight by then")}" : "")}");
            }
        }
    }

    // ---- what happened ----

    /// <param name="brief">Leave out who loses sight of whom, and what the others are told: it is all in the list of contacts.</param>
    public void Events(int from, bool brief = false)
    {
        var walk = new Dictionary<int, (Hex From, Hex To, int Steps)>();
        void EndWalk(int id)
        {
            if (walk.Remove(id, out var w)) Console.WriteLine($"  {Name(id)} moves {P(w.From)} -> {P(w.To)}");
        }

        foreach (var e in _v.EventsFrom(from))
        {
            if (e is Stepped s)
            {
                walk[s.Soldier] = walk.TryGetValue(s.Soldier, out var w) ? (w.From, s.To, w.Steps + 1) : (s.From, s.To, 1);
                if (!s.ToView && _v.Own.All(o => o.Id != s.Soldier)) { EndWalk(s.Soldier); Console.WriteLine($"  {Name(s.Soldier)} goes out of view"); }
                continue;
            }
            if (e is MoveEnded me) { EndWalk(me.Soldier); continue; }
            if (brief && e is ContactChanged { Contact.InView: false } c && (c.WasInView || c.Contact.How == LearnedBy.Told) || brief && e is WordPassed) continue;
            if (Say(e) is not { } line) continue;
            foreach (var id in walk.Keys.ToList()) EndWalk(id);
            Console.WriteLine("  " + line);
        }
        foreach (var id in walk.Keys.ToList()) EndWalk(id);
    }

    private bool Ours(int id) => _v.Own.Any(s => s.Id == id);

    private string? Say(BattleEvent e) => e switch
    {
        RoundBegan r => $"---- round {r.Round}",
        TurnBegan t => Ours(t.Soldier) ? $"- {Name(t.Soldier)}'s turn" : $"- {Name(t.Soldier)} acts",
        Turned t when !Ours(t.Soldier) => $"{Name(t.Soldier)} turns to {t.To:0}",
        StanceChanged c when !Ours(c.Soldier) => $"{Name(c.Soldier)} {(c.Stance == Stance.Crouching ? "gets down" : "stands up")}",
        ShotFired f => $"{Name(f.Shooter)} fires ({f.Mode}{(f.Rounds > 1 ? $" {f.Round}/{f.Rounds}" : "")}{(f.Leaning ? ", leaning out" : "")}) at {Name(f.Aimed)}: {(f.StruckSoldier is { } hit ? $"HITS {Name(hit)}" : $"misses, {f.Struck.ToString().ToLowerInvariant()} {f.StruckId}")}",
        ShotGlimpsed g => $"A {(g.Family == WeaponFamily.Energy ? "beam" : "shot")} out of the dark, by way of {g.From.X:0},{g.From.Z:0}, strikes {(g.StruckSoldier is { } hit ? Name(hit) : g.Struck.ToString().ToLowerInvariant())} at {g.End.X:0},{g.End.Z:0}",
        Hurt h => $"{Name(h.Soldier)} loses {h.Damage}{(Ours(h.Soldier) ? $", {h.HitPointsLeft} left" : "")}",
        WentDown d => $"** {Name(d.Soldier)} IS {(d.OutCold ? "OUT COLD" : "DOWN")}{(d.Quietly ? ", quietly" : "")}{(d.FoundSo ? " (found so)" : "")}",
        Suppressed s => $"{Name(s.Soldier)} is pinned, -{s.BankLost} bank",
        WeaponReadied r when !Ours(r.Soldier) => $"{Name(r.Soldier)} reloads",
        GrenadeThrown g => $"{Name(g.Soldier)} throws {(g.Kind == GrenadeKind.Smoke ? "smoke" : g.Kind == GrenadeKind.Gas ? "gas" : "a grenade")} to {g.To.X:0},{g.To.Z:0}{(g.Leaning ? ", leaning out" : "")}",
        SmokeGrew g => $"** smoke stands at {g.Cloud.Centre.X:0},{g.Cloud.Centre.Z:0}, thins in round {g.ThinsRound}, gone in {g.GoneRound}{(g.FoundSo ? " (found so)" : "")}",
        Knifed k => $"{Name(k.By)} goes for {Name(k.Soldier)} with the knife{(k.Struggled ? ": a struggle" : "")}{(k.Down ? "" : ", and fails")}",
        WeaponDrawn w => $"{Name(w.Soldier)} takes the {w.Weapon} in hand",
        GasGrew g => $"** gas stands at {g.Cloud.Centre.X:0},{g.Cloud.Centre.Z:0}{(g.Thin ? ", thin" : "")}",
        GasGone => "the gas is gone",
        Coughing c => $"{Name(c.Soldier)} coughs",
        Recovered r => $"{Name(r.Soldier)} has his breath back",
        Stared s => $"** {Name(s.Soldier)} STARES at {Name(s.Whom)}, for {s.Ticks} ticks",
        SeenCalling s => $"** {Name(s.Caller)} {(s.Channel == Channel.Siren ? "reaches for the alarm" : s.Channel == Channel.Shout ? "is shouting" : "is on his radio")}{(s.Takes > 0 ? $", {s.Takes} ticks" : s.Calmly ? ", calmly: calling round" : ": said")}",
        RadioTalk { Topic: Topic.GoAndSee } t => $"** {Name(t.Listener)} hears a handset{(t.Place is { } h ? $" near {P(h)}" : "")}: somebody is sent to {(t.Where is { } w ? P(w) : "look")}{(t.Silent.Count > 0 ? $" to see after {Name(t.Silent[0])}" : "")}",
        RadioTalk t => $"** {Name(t.Listener)} hears a handset{(t.Place is { } h ? $" near {P(h)}" : "")}: they call round. {t.Answers} answer, {t.Unanswered} {(t.Unanswered == 1 ? "does" : "do")} not{(t.Silent.Count > 0 ? $" ({string.Join(", ", t.Silent.Select(Name))})" : "")}",
        CallCutShort c => $"** {Name(c.Caller)} is cut short",
        SmokeThinned => "the smoke thins",
        SmokeGone => "the smoke is gone",
        GrenadeBurst g => $"** grenade bursts at {g.Centre.X:0},{g.Centre.Z:0}",
        GlassBroken g => $"glass broken: {g.WallId}",
        NoiseHeard { Noise: NoiseKind.Fall } n => $"{Name(n.Listener)}: somebody falls {(n.Behind is { } door ? $"behind {door}" : $"near {P(n.Place)}")}",
        NoiseHeard { Noise: NoiseKind.Cough, Behind: { } door } n => $"{Name(n.Listener)}: somebody coughs behind {door}",
        NoiseHeard n => $"{Name(n.Listener)} hears {n.Noise.ToString().ToLowerInvariant()} near {P(n.Place)} (+-{n.Blur:0} m)",
        ContactChanged c when c.Contact.InView && !c.WasInView => $"{Name(c.Observer)} SEES {Enemy(c.Subject)} at {P(c.Contact.Place)} ({c.Contact.Rung})",
        ContactChanged c when !c.Contact.InView && c.WasInView => $"{Name(c.Observer)} loses sight of {Enemy(c.Subject)}",
        ContactChanged c when c.Contact.Rung > c.Before => $"{Name(c.Observer)}: {Enemy(c.Subject)} {c.Before} -> {c.Contact.Rung} at {P(c.Contact.Place)} by {c.Contact.How}",
        WordPassed w when w.Channel != Channel.Hand => $"{Name(w.Caller)} tells {string.Join(", ", w.Reached.Select(Name))} about {Name(w.About)} by {w.Channel.ToString().ToLowerInvariant()}",
        Reacted r => $"{Name(r.Soldier)} REACTS: {r.Kind} {r.Action}",
        ArcHeld a when !Ours(a.Soldier) => $"{Name(a.Soldier)} holds an arc",
        DoorMoved d => $"door {d.DoorId} is {(d.Open ? "open" : "shut")}{(d.Forced ? ", kicked in" : "")}{(d.By is { } by ? $" by {Name(by)}" : "")}{(d.FoundSo ? " (found so)" : "")}",
        AlarmRaised a => $"** THE ALARM GOES{(a.By is { } by ? $", raised by {Name(by)}" : "")}. Relief in round {a.ReliefRound}{(a.From is { } road ? $", by {road}" : "")}",
        PowerCut c => $"** The lights go out: the power is cut{(c.From is { } road ? $". Relief by {road}" : "")}",
        AlarmCut c => $"alarm panel {c.PanelId} is cut",
        ReliefArrived => "** the relief team arrives",
        CoreTaken c => $"** {Name(c.By)} has the core",
        CoreDropped d => $"** the core lies at {P(d.Place)}",
        SoldierLeft l => $"** {Name(l.Soldier)} gets out{(l.WithCore ? " with the core" : "")}",
        MissionEnded m => $"==== {m.Verdict}",
        _ => null,
    };

    // ---- the ground ----

    public void Map(Point centre, double halfWidth, double halfHeight, int perMetre, Reach? reach = null)
    {
        double x0 = Math.Round(centre.X - halfWidth), x1 = Math.Round(centre.X + halfWidth), z0 = Math.Round(centre.Z - halfHeight), z1 = Math.Round(centre.Z + halfHeight);
        var width = (int)((x1 - x0) * perMetre) + 1;
        var ruler = new StringBuilder("      ");
        for (var i = 0; i < width; i++)
        {
            var x = x0 + i / (double)perMetre;
            if (Math.Abs(x - Math.Round(x)) < 0.01 && (int)Math.Round(x) % 5 == 0) { var mark = $"|{x:0}"; ruler.Append(mark); i += mark.Length - 1; }
            else ruler.Append(' ');
        }
        Console.WriteLine(ruler);

        var rows = new List<char[]>();
        for (var z = z0; z <= z1; z++)
        {
            var row = new char[width];
            for (var i = 0; i < width; i++) row[i] = Glyph(new Point(x0 + i / (double)perMetre, z), 0.5 / perMetre, reach);
            rows.Add(row);
        }

        void Put(Point p, string mark)
        {
            int row = (int)Math.Round(p.Z - z0), col = (int)Math.Round((p.X - x0) * perMetre);
            if (row < 0 || row >= rows.Count) return;
            for (var i = 0; i < mark.Length; i++) if (col + i >= 0 && col + i < width) rows[row][col + i] = mark[i];
        }

        foreach (var place in _t.Site.Places)
            if (place.Kind is PlaceKind.Alarm) Put(place.At, "A");
            else if (place.Kind is PlaceKind.Power) Put(place.At, "$");
        if (_v.Mission is { Core: CoreState.InPlace or CoreState.Dropped, CoreAt: { } core }) Put(core.Point(), "*");
        for (var z = 0; z < rows.Count; z++)
            for (var i = 0; i < width; i++)
                if (rows[z][i] is '.' or ',' or '-' && _v.Field.Clouds.Any(c => c.Over(new Point(x0 + i / (double)perMetre, z0 + z)))) rows[z][i] = '%';
        foreach (var r in _v.Remembered) Put(r.Place.Point(), "?" + _t.LabelOf(r.Subject)[1..]);
        foreach (var c in _v.Contacts.Where(c => c.Rung > Rung.Unaware).OrderBy(c => c.InView)) Put(c.Place.Point(), (c.InView ? "E" : "e") + _t.LabelOf(c.Subject)[1..]);
        foreach (var s in _v.Own.Where(s => s.InPlay)) Put(s.Hex.Point(), s == _v.Active ? "@" + s.Name[0] : s.Name[..1]);
        for (var i = 0; i < rows.Count; i++) Console.WriteLine($"{z0 + i,5} {new string(rows[i])}");
        Console.WriteLine("      # wall  = window/low wall  : mesh  ~ energy fence  + door  ' open door  O high prop  o low cover  . ground  , indoors  T deck  E seen  e last known  ? his post, not looked at since  % smoke  $ switch  A alarm  * core" + (reach is not null ? "  - reachable" : ""));
    }

    private char Glyph(Point p, double half, Reach? reach)
    {
        var field = _v.Field;
        foreach (var d in _t.Site.Doors)
            if (Hexcom.Rules.Sites.Plan.DistanceTo(d.A, d.B, p) <= 0.5) return field.IsOpen(d.Id) ? '\'' : '+';
        var best = (Glyph: '\0', Away: 0.55, Rank: 0);
        foreach (var w in _t.Site.Walls)
        {
            if (w.Foot > 2) continue;
            var away = Hexcom.Rules.Sites.Plan.DistanceTo(w.A, w.B, p);
            if (away > 0.5) continue;
            if (w.Matter == Matter.Field && _v.Mission.PowerCut) continue;
            var g = w.Matter switch { Matter.Mesh => ':', Matter.Field => '~', Matter.Glass => '=', _ => w.Top < 1.3 ? '=' : '#' };
            var rank = g == '#' ? 1 : 2;
            if (best.Glyph == '\0' || rank > best.Rank) best = (g, away, rank);
        }
        if (best.Glyph != '\0') return best.Glyph;
        foreach (var prop in _t.Site.Props)
        {
            var (along, across) = Hexcom.Rules.Sites.Plan.ToLocal(prop.Centre, prop.TurnDegrees, p);
            if (Math.Abs(along) <= prop.Width / 2 + 0.2 && Math.Abs(across) <= prop.Depth / 2 + 0.2) return prop.Height > 1.3 ? 'O' : 'o';
        }
        var hex = p.Hex();
        if (!field.CanStand(hex)) return ' ';
        if (field.OnDeck(hex)) return 'T';
        if (reach?.Contains(hex) == true) return '-';
        return field.BuildingAt(hex) is not null ? ',' : '.';
    }

    // ---- thinking about it ----

    public void ReachSummary()
    {
        if (_v.Active is not { } me) return;
        foreach (var gait in new[] { Gait.Walk, Gait.Crouched })
        {
            var all = _v.Reach(me, gait).All.Where(r => r.Hex != me.Hex).ToList();
            if (all.Count == 0) continue;
            string Far(double bearing) => all.Where(r => Bearing.Of(me.Hex, r.Hex) is { } b && Bearing.Apart(b, bearing) < 25).OrderByDescending(r => me.Hex.Point().DistanceTo(r.Hex.Point())).Select(r => $"{Bearing.Name(bearing)} {P(r.Hex)} ({r.Cost})").FirstOrDefault() ?? "";
            Console.WriteLine($"Reach {gait}: {all.Count} hexes; furthest {string.Join(", ", Enumerable.Range(0, 8).Select(i => Far(i * 45)).Where(s => s.Length > 0))}");
        }
    }

    /// <summary>Hexes within reach where the known opponents can see least of him, nearest a point first when one is given.</summary>
    public void Spots(Gait gait, Point? toward, int count = 12)
    {
        if (_v.Active is not { } me) return;
        var stance = gait == Gait.Crouched ? Stance.Crouching : Stance.Standing;
        var all = _v.Reach(me, gait).All.Select(r => (R: r, Rep: _v.Report(r.Hex, stance))).ToList();
        foreach (var (r, rep) in all.OrderBy(x => toward is { } t ? x.R.Hex.Point().DistanceTo(t) + x.Rep.Danger * 10 : x.Rep.Danger * 100 + x.R.Cost).Take(count))
            Console.WriteLine($"  {P(r.Hex),7} cost {r.Cost}, bank {r.BankAfter}, worst seen {rep.Worst:P0}, danger {rep.Danger:0.00}{(rep.Indoors is { } i ? $" in {i}" : "")}");
    }

    public void WhatIf(string at, string? how)
    {
        if (_v.Active is not { } me) { Console.WriteLine("Not our turn."); return; }
        var hex = _t.HexOf(at);
        foreach (var gait in how is null ? new[] { Gait.Walk, Gait.Crouched } : new[] { how.StartsWith('c') ? Gait.Crouched : Gait.Walk })
        {
            var stance = gait == Gait.Crouched ? Stance.Crouching : Stance.Standing;
            var plan = _v.Plan(new MoveOrder(hex, gait));
            Console.WriteLine(hex == me.Hex ? $"{gait} here" : plan.Allowed ? $"{gait} to {P(hex)}: cost {plan.Cost}, {plan.ApAfter} AP left, bank {plan.BankAfter}{(plan.Warning is { } warn ? $"  ({warn})" : "")}" : $"{gait} to {P(hex)}: {plan.Refusal}");
            if (plan.Move is { } move)
            {
                var doors = move.Steps.Where(s => s.Door is not null || s.Kind is StepKind.Vault or StepKind.Ladder or StepKind.Stairs).Select(s => $"{s.Kind} {s.Door} at {P(s.Hex)}");
                if (doors.Any()) Console.WriteLine("   by way of " + string.Join(", ", doors));
            }
            Witnesses(plan);
            var report = _v.Report(hex, stance);
            foreach (var l in report.Lines.Where(l => l.Enemy.Rung > Rung.Unaware || _v.Remembered.Any(m => m.Subject == l.Enemy.Subject)))
            {
                var modes = l.OfHim > 0 ? string.Join(" ", me.Weapon.Modes.Select(m => _v.ShotFrom(me, hex, stance, l.Enemy.Subject, m) is { Chance: > 0 } s ? s.BreaksGlass && m.Rounds < 2 ? "glass first" : $"{m.Name.ToLowerInvariant()} {s.Chance:P0}" : "")) : "";
                Console.WriteLine($"   {Enemy(l.Enemy.Subject)}: {l.Metres:0} m, sees {l.OfMe:P0} of me{(l.OfMe > 0 ? l.Watching ? " (looking that way)" : " (not looking that way)" : "")}, his shot {l.HitChance:P0}; I see {l.OfHim:P0} of him  {modes}");
            }
            if (report.Lines.Count(l => l.Enemy.Rung > Rung.Unaware || _v.Remembered.Any(m => m.Subject == l.Enemy.Subject)) == 0) Console.WriteLine("   nobody known to see it");
        }
    }

    private void Witnesses(OrderPlan plan)
    {
        if (From(plan.Move?.Shots) is { } from) Console.WriteLine($"   {from}");
        if (InSights(plan, plan.Move is not null) is { } danger) Console.WriteLine($"   !! {danger}");
        if (plan.Move is not null && CouldFire(plan) is { } fire) Console.WriteLine($"   !! {fire}");
        if (plan.Move is not null) foreach (var words in AtTheDoor(plan)) Console.WriteLine($"   !! {words}");
        foreach (var w in plan.Witnesses)
            Console.WriteLine($"   ! {Enemy(w.Enemy)} would {(w.Sees ? "see" : "")}{(w.Sees && w.Hears ? " and " : "")}{(w.Hears ? "hear" : "")} it: {w.Before} -> {w.After}{Known(w)}{(w.FromLitRoom ? " (looking out of a lit room)" : "")}");
        if (plan.Keeps is { } kept) Console.WriteLine($"   he keeps up his {(kept.Ambush ? "ambush" : "overwatch")}");
    }

    public void Try(string line)
    {
        Order order;
        try { order = _t.Parse(line.Split(' ', StringSplitOptions.RemoveEmptyEntries)); }
        catch (Exception e) { Console.WriteLine($"not understood: {e.Message}"); return; }
        var plan = _v.Plan(order);
        Console.WriteLine(plan.Allowed ? $"\"{line}\": cost {plan.Cost}, {plan.ApAfter} AP left, bank {plan.BankAfter}{(plan.Warning is { } w ? $"  ({w})" : "")}" : $"\"{line}\": {plan.Refusal}");
        if (plan.Shot is { } s) Console.WriteLine($"   {string.Join("/", s.Rounds.Select(r => $"{r * 100:0}"))} %, {s.Range:0} m, {s.Exposure:P0} of him shows, expected {s.ExpectedDamage:0.0}, down {s.DownChance:P0}{(s.BreaksGlass ? ", breaks glass first" : "")}{(s.StoppedBy == Stopper.EnergyFence ? ", the energy fence stops it" : "")}");
        if (plan.Blast is { } b) Console.WriteLine($"   burst {b.Radius:0.0} m, scatter {b.Scatter:0.0} m: {string.Join(", ", b.Victims.Select(v => $"{Name(v.Soldier)} {v.Least}-{v.Most}, hurt {v.Chance:P0}, down {v.DownChance:P0}{(v.RoundsOld > 0 ? $", seen {v.RoundsOld} rounds ago" : "")}"))}{(b.Landings.Where(l => l.FallsShort).Sum(l => l.Chance) is > 0 and var fall ? $"; falls short {fall:P0}" : "")}");
        if (plan.Smoke is { } smoke) Smoke(smoke);
        if (plan.Knife is { } k) Console.WriteLine($"   the knife: {(k.Sure ? "sure" : $"{k.Chance:P0}")}, {k.From}");
        if (plan.Shot is { } with) Console.WriteLine($"   with the {with.Weapon.Name}{(with.Unsuspecting ? ", and he is off his guard: a hit puts him down" : "")}");
        if (plan.InTime is { } before) Console.WriteLine(before ? "   it lands before he is through" : "   TOO LATE for what he is doing");
        if (plan.Gas is { } gas) Console.WriteLine($"   gas {(gas.Thin ? "in the open" : gas.Closed ? "shut in" : "with something open")}, gone in {gas.GoneRound}{(gas.Core ? ", the core in it" : "")}: {(gas.Inside.Count == 0 ? "nobody known there" : string.Join(", ", gas.Inside.Select(v => $"{Name(v.Soldier)} coughs {v.Chance:P0}, out cold {v.OutCold:P0}")))}");
        if (plan.Throw is { Leans: true }) Console.WriteLine("   he leans out for it");
        Witnesses(plan);
        foreach (var words in AtTheDoor(plan)) Console.WriteLine($"   !! {words}");
    }

    public void Shots()
    {
        if (_v.Active is not { } me) { Console.WriteLine("Not our turn."); return; }
        var any = false;
        foreach (var c in _v.ContactsOf(me.Id).Where(c => c.InView))
        {
            any = true;
            Console.WriteLine($" at {Enemy(c.Subject)}, {me.Hex.Point().DistanceTo(c.Place.Point()):0} m");
            foreach (var (mode, pistol) in me.Main.Modes.Select(m => (m, false)).Concat((me.Sidearm?.Modes ?? me.Main.Modes.Take(0)).Select(m => (m, true))))
            {
                if (pistol && mode == me.Sidearm!.Modes[0]) Console.WriteLine($"   -- {me.Sidearm.Name}, {me.LoadedIn(me.Sidearm)} left");
                var plan = _v.Plan(new FireOrder(c.Subject, mode.Name, pistol));
                Console.WriteLine(plan is { Allowed: true, Shot: { } s }
                    ? $"   {mode.Name}: {plan.Cost} AP ({plan.ApAfter} left), {string.Join("/", s.Rounds.Select(r => $"{r * 100:0}"))} %, expected {s.ExpectedDamage:0.0}, down {s.DownChance:P0}, shows {s.Exposure:P0}{(s.LeansTo is not null ? ", leaning out" : "")}{(s.AtLeaning ? ", only his head and shoulder show" : "")}{(plan.Warning is { } w ? $" ({w})" : "")}  tells {string.Join(", ", plan.Witnesses.Select(x => $"{_t.LabelOf(x.Enemy)} {x.Before}->{x.After}"))}"
                    : $"   {mode.Name}: {plan.Refusal}");
            }
        }
        if (!any) Console.WriteLine($" {me.Name} has nobody in view.");
    }
}
