using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// A stub for the Integrator: there is no turn order any more, only our turn and theirs. Until the strip is gone from the screen it shows the squad.

/// <summary>A place in the turn order as it was.</summary>
public sealed record StripEntry(int Soldier, Side Side, string? Name, Role? Role, bool Acted, bool Active, int Key)
{
    public bool Unfound => false;

    public static IReadOnlyList<StripEntry> Of(SideView view)
        => view.Own.Where(s => s.InPlay).Select(s => new StripEntry(s.Id, s.Side, s.Name, s.Role, s.Acted, s == view.Active, s.Id)).ToList();
}

/// <summary>Never comes any more.</summary>
public sealed record LeftTheOrder(int Key) : BattleEvent;
