using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Minds;
using Hexcom.Rules.Sites;

namespace Hexcom.Play;

/// <summary>
/// One raid being played over many runs of the program. A battle is decided by its seed and its orders, so all that is kept is a text file of
/// those, played again from the start each time.
/// </summary>
internal sealed class Table
{
    private readonly string _file;
    private readonly HostileMind _hostile;
    private readonly Dictionary<int, string> _labels = new();
    private readonly List<string> _lines = new();

    public Table(string file, int seed, int night, string? way, string level)
    {
        _file = file;
        var model = level switch { "easy" => MindModel.Easy, "hard" => MindModel.Hard, "normal" => MindModel.Normal, _ => throw new ArgumentException($"no such level as {level}") };
        Site = Outpost.Build();
        Battle = new Battle(Site, OutpostRoster.Build(Site, night, way, model), seed, model.Rules(RuleBook.Default, way), start: way);
        View = Battle.View(Side.Player);
        _hostile = new HostileMind(seed, model);
        _hostile.Prepare(Battle.View(Side.Hostile));
        Seed = seed;
        Night = night;
        Run();
    }

    public int Seed { get; }
    public int Night { get; }
    public Site Site { get; }
    public Battle Battle { get; }
    public SideView View { get; }
    public Trace Trace => _hostile.Trace;

    /// <summary>Where the log stood before the last thing the player said.</summary>
    public int Before { get; private set; }

    /// <summary>What the player said, and the round he said it in, for the story afterwards.</summary>
    public List<(int At, int Round, string Words)> Said { get; } = new();

    /// <summary>Every moment the player was asked to answer out of turn.</summary>
    public List<string> Asked { get; } = new();

    public static Table New(string file, int seed, int night, string? way, string level)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllLines(file, new[] { $"seed {seed} night {night}" + (way is null ? "" : $" way {way}") + $" level {level} force trainees" });
        return new Table(file, seed, night, way, level);
    }

    public static Table Open(string file)
    {
        var lines = File.ReadAllLines(file).Where(l => l.Trim().Length > 0).ToList();
        var head = lines[0].Split(' ');
        string? Named(string name) => Array.IndexOf(head, name) is >= 0 and var i ? head[i + 1] : null;
        var table = new Table(file, int.Parse(head[1]), int.Parse(head[3]), Named("way"), Named("level") ?? "normal");
        foreach (var line in lines.Skip(1))
            if (table.Say(line, replay: true) is { } refusal) Console.WriteLine($"!! replay: \"{line}\" is now refused: {refusal}. The rules have changed under this game.");
        return table;
    }

    /// <summary>Do what a line says. Null when it was done, else why not.</summary>
    public string? Say(string line, bool replay = false)
    {
        var words = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var before = View.LogLength;
        var round = View.Round;
        if (Battle.Phase == Phase.Over) return "it is over";

        if (words[0] == "answer")
        {
            if (Answer(words) is { } no) return no;
        }
        else
        {
            if (Battle.Phase == Phase.Reaction) return "there is a moment to answer first";
            Order order;
            try { order = Parse(words); }
            catch (Exception e) when (e is FormatException or ArgumentException or InvalidOperationException) { return $"not understood: {e.Message}"; }
            var plan = View.Plan(order);
            if (!plan.Allowed) return plan.Refusal;
            Battle.Commit(order);
        }

        Before = before;
        Said.Add((before, round, line));
        Run();
        if (!replay) File.AppendAllLines(_file, new[] { line });
        return null;
    }

    private string? Answer(string[] words)
    {
        if (View.Window is not { } window) return "nothing is waiting for an answer";
        foreach (var offer in window.Open.ToList())
        {
            var name = View.Own.First(s => s.Id == offer.Reactor).Name;
            if (words[1] != "all" && !name.StartsWith(words[1], StringComparison.OrdinalIgnoreCase)) continue;
            var choice = words.Length < 3 || words[2] == "suggested" ? offer.Suggested
                : words[2] == "hold" ? offer.Options.First(o => o.Action == ReactionAction.Hold)
                : int.TryParse(words[2], out var n) && n >= 1 && n <= offer.Options.Count ? offer.Options[n - 1] : null;
            if (choice is null) return "no such option";
            Battle.Answer(offer.Reactor, choice);
            return null;
        }
        return "nobody of that name is asked";
    }

    /// <summary>Everybody else plays until the player is needed.</summary>
    private void Run()
    {
        int given = 0, whose = -1, round = -1;
        while (Battle.Phase != Phase.Over)
        {
            Label();
            if (Battle.Window is { } window)
            {
                if (window.Asked == Side.Player)
                {
                    Asked.Add($"R{Battle.Round} about {LabelOf(window.Subject)}: " + string.Join("; ", window.Offers.Select(o => $"{View.Own.First(s => s.Id == o.Reactor).Name} ({o.Kind}, purse {o.Purse}, {o.Options.Count} options, suggests {o.Suggested.Words})")));
                    return;
                }
                foreach (var offer in window.Open.ToList())
                {
                    if (Battle.Window != window) break;
                    Battle.Answer(offer.Reactor, _hostile.React(Battle.View(Side.Hostile), offer));
                }
                continue;
            }

            var active = Battle.Active!;
            if (active.Side == Side.Player) return;
            if (whose != active.Id || round != Battle.Round) given = 0;
            (whose, round) = (active.Id, Battle.Round);
            var order = ++given > 40 ? new EndTurnOrder() : _hostile.Decide(Battle.View(Side.Hostile), active);
            if (!Battle.Commit(order).Allowed)
            {
                Refused.Add($"R{Battle.Round} {active.Name}: {Trace.Say(order)}: {Battle.Plan(order).Refusal}");
                Battle.Commit(new EndTurnOrder());
            }
        }
        Label();
    }

    public List<string> Refused { get; } = new();

    // ---- names for the opponents, in the order they are met, so that a number gives nothing away ----

    private void Label()
    {
        foreach (var c in View.Contacts)
        {
            LabelOf(c.Subject);
            if (c.Mind.Name is { } name) Met[c.Subject] = $"{c.Mind.Role} {name}";
        }
    }

    /// <summary>Who each turned out to be, kept after he is gone.</summary>
    public Dictionary<int, string> Met { get; } = new();

    public string LabelOf(int id)
    {
        if (!_labels.TryGetValue(id, out var label)) _labels[id] = label = "E" + (_labels.Count + 1);
        return label;
    }

    public int? Labelled(string label) => _labels.Where(p => string.Equals(p.Value, label, StringComparison.OrdinalIgnoreCase)).Select(p => (int?)p.Key).FirstOrDefault();

    // ---- reading orders ----

    public Order Parse(string[] w)
    {
        var me = View.Active ?? throw new ArgumentException("nobody of ours has the turn");
        double Way(string text) => text.Contains(',') ? Bearing.Of(me.Hex, HexOf(text)) ?? 0
            : Labelled(text) is { } id ? Bearing.Of(me.Hex, View.ContactOn(id)?.Place ?? throw new ArgumentException($"nothing is known of {text}")) ?? 0
            : Compass.TryGetValue(text.ToLowerInvariant(), out var named) ? named : double.Parse(text, CultureInfo.InvariantCulture);
        int Who(string text) => Labelled(text) ?? throw new ArgumentException($"who is {text}?");

        return w[0].ToLowerInvariant() switch
        {
            "move" or "go" => new MoveOrder(HexOf(w[1]), w.Length > 2 && w[2].StartsWith('c') ? Gait.Crouched : w.Length > 2 ? Gait.Walk : me.Stance == Stance.Crouching ? Gait.Crouched : Gait.Walk),
            "turn" or "face" => new TurnOrder(Way(w[1])),
            "crouch" => new StanceOrder(Stance.Crouching),
            "stand" => new StanceOrder(Stance.Standing),
            "fire" => new FireOrder(Who(w[1]), w.Length > 2 ? char.ToUpperInvariant(w[2][0]) + w[2][1..].ToLowerInvariant() : "Standard", w.Length > 3 ? w[3] == "pistol" : null),
            "knife" => new KnifeOrder(Who(w[1])),
            "gas" => new ThrowOrder(HexOf(w[1]), GrenadeKind.Gas),
            "pistol" => new DrawOrder(true),
            "rifle" => new DrawOrder(false),
            "reload" => new ReadyWeaponOrder(),
            "watch" => new OverwatchOrder(Way(w[1]), w.Length > 2 ? double.Parse(w[2], CultureInfo.InvariantCulture) : 60),
            "ambush" => new ArmAmbushOrder(Way(w[1]), w.Length > 2 ? double.Parse(w[2], CultureInfo.InvariantCulture) : 120),
            "spring" => new SpringAmbushOrder(Who(w[1])),
            "throw" => new ThrowOrder(HexOf(w[1])),
            "smoke" => new ThrowOrder(HexOf(w[1]), GrenadeKind.Smoke),
            "door" => new DoorOrder(w.Length > 1 ? w[1] : Site.Doors.OrderBy(d => View.Field.ToDoor(d.Id, me.Hex.Point())).First().Id),
            "window" => new WindowOrder(w.Length > 1 ? w[1] : Site.Walls.Where(p => p.Matter == Matter.Glass && !View.Field.IsBroken(p.Id)).OrderBy(p => View.Field.ToDoor(p.Id, me.Hex.Point())).First().Id, me.Stance == Stance.Crouching ? Gait.Crouched : Gait.Walk),
            "use" => new UseOrder(w.Length > 1 ? w[1] : null),
            "call" => new CallOrder(w.Length > 1 && w[1] == "shout" ? Channel.Shout : Channel.Radio),
            "leave" => new LeaveOrder(),
            "end" => new EndTurnOrder(),
            "withdraw" => new WithdrawOrder(),
            _ => throw new ArgumentException($"no such order as {w[0]}"),
        };
    }

    private static readonly Dictionary<string, double> Compass = new()
    {
        ["n"] = 0, ["ne"] = 45, ["e"] = 90, ["se"] = 135, ["s"] = 180, ["sw"] = 225, ["w"] = 270, ["nw"] = 315,
    };

    /// <summary>The hex at a point, or the nearest to it that can be stood in.</summary>
    public Hex HexOf(string text)
    {
        var parts = text.Split(',');
        var at = new Point(double.Parse(parts[0], CultureInfo.InvariantCulture), double.Parse(parts[1], CultureInfo.InvariantCulture));
        return View.Field.CanStand(at.Hex()) ? at.Hex() : View.Field.Nearest(at, within: 2) ?? at.Hex();
    }
}
