using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using Hexcom.Rules.Battles;
using Side = Hexcom.Rules.Side;

namespace Hexcom.Game.Play;

// What was ordered, kept line by line, so that the same raid can be taken up again where the last run left it (--lead).
public sealed partial class Referee
{
    /// <summary>The file the orders are written to; null for none.</summary>
    public string? Keeps { get; init; }

    private void Keep(string line) { if (Keeps is { } path) File.AppendAllText(path, line + "\n"); }

    private void Keep(Order order) { if (Keeps is not null) Keep($"{order.GetType().Name} {JsonSerializer.Serialize(order, order.GetType())}"); }

    private void Keep(int reactor, ReactionOption option)
    {
        if (Keeps is not null) Keep($"answer {reactor} {Battle.Window!.Open.First(o => o.Reactor == reactor).Options.ToList().IndexOf(option)}");
    }

    /// <summary>Everything in the file is ordered again, without a picture. False if there is nothing in it.</summary>
    public bool Resume()
    {
        if (Keeps is not { } path || !File.Exists(path)) return false;
        _ready?.Wait();
        Theirs();
        foreach (var line in File.ReadAllLines(path).Where(l => l.Contains(' ')))
        {
            var (word, rest) = (line[..line.IndexOf(' ')], line[(line.IndexOf(' ') + 1)..]);
            if (word == "choose") Battle.Choose(int.Parse(rest));
            else if (word == "answer")
            {
                var n = rest.Split(' ').Select(int.Parse).ToArray();
                if (Battle.Window?.Open.FirstOrDefault(o => o.Reactor == n[0]) is { } offer && n[1] >= 0 && n[1] < offer.Options.Count) Battle.Answer(n[0], offer.Options[n[1]]);
                else GD.Print($"resumed: nobody asks for {line}");
            }
            else if (typeof(Order).Assembly.GetType($"Hexcom.Rules.Battles.{word}") is not { } kind || JsonSerializer.Deserialize(rest, kind) is not Order order || !Battle.Commit(order).Allowed)
                GD.Print($"resumed: refused {line}");
            Theirs();
        }
        _seen = Battle.Log.Count;
        GD.Print($"resumed in round {Battle.Round}");
        return true;
    }

    /// <summary>The guards play on until the squad is wanted.</summary>
    private void Theirs()
    {
        while (Battle.Phase != Phase.Over)
            if (Battle.Phase == Phase.Reaction) { if (Battle.Window!.Asked == Side.Player) return; AnswerFor(_hostile); }
            else if (Battle.Active!.Side == Side.Player) return;
            else OrderFor(_hostile);
    }
}
