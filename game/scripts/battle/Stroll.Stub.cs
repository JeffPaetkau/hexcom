using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.Play;

// A stub for the Integrator: nobody is walked by hand any more, and the rules refuse these. They go with Intent.Stroll, Intent.Passing and Playback.Yield.

public enum Passing { SideOn, LeaningOver }

public sealed record StrideOrder(double Bearing, double Metres = 0.25, Gait Gait = Gait.Walk, bool KeepFacing = false, double? Facing = null) : Order
{
    public const double Longest = 1;
}

public sealed record HaltOrder : Order;

/// <summary>Never comes any more.</summary>
public sealed record MadeRoom(int Soldier, int For, Passing Passing, Spot Home, Spot Aside, int There, int Returns, int Back) : BattleEvent;
