using System;
using System.Linq;

namespace Hexcom.Game.Interface;

// What only the pointer could do: the pace, somebody in the order of play, and what an answer would come to before it is given.
public partial class BattleHud
{
    /// <summary>Whoever is named in the order of play by the key stays so for this long, seconds.</summary>
    private const double Named = 4;

    private string? _named, _weighed;
    private double _namedFor;

    /// <summary>The next in the order of play is as if pointed at. Whoever is not found yet is passed over.</summary>
    private void Name(int way)
    {
        var ids = State.Order.Where(s => !s.Unfound).Select(s => s.Id).Distinct().ToList();
        if (ids.Count == 0) return;
        var at = _named is null ? way > 0 ? -1 : 0 : ids.IndexOf(_named);
        (_named, _namedFor) = (ids[(at + way + ids.Count) % ids.Count], Named);
        Hover();
    }

    /// <summary>The next answer is as if pointed at: the map shows it, and Space gives it.</summary>
    private void Weigh(ReactionView reaction, int way)
    {
        var ids = reaction.Options.Where(o => o.Refusal is null).Select(o => o.Id).Append("hold").ToList();
        var from = _weighed ?? reaction.Options.FirstOrDefault(o => o.Suggested)?.Id ?? "hold";
        _weighed = ids[(Math.Max(ids.IndexOf(from), 0) + way + ids.Count) % ids.Count];
        Hover();
    }

    private void NextPace()
    {
        if (State.Step is not { Paces: { Count: > 1 } paces } step) return;
        var at = paces.ToList().FindIndex(p => p.Id == step.Pace);
        RaisePace(paces[(at + 1) % paces.Count].Id);
    }

    /// <summary>For the tests: what can be clicked on the page that is up, and what a key has got to on it.</summary>
    internal (string[] Zones, string? Focus) PageHas => Page is { } page ? (page.Zones.Select(z => z.Id).Distinct().ToArray(), page.Focus) : (Array.Empty<string>(), null);

    private void Remember(double delta)
    {
        if (State.Phase != HudPhase.Reaction) _weighed = null;
        if (_named is not null && ((_namedFor -= delta) <= 0 || State.Order.All(s => s.Id != _named))) _named = null;
    }
}
