using System.Collections.Generic;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

/// <summary>
/// What an order would come to, worked out from what the side giving it knows. Making one changes nothing. <see cref="Refusal"/> is in
/// the player's words, or null when it can be done.
/// </summary>
/// <param name="Cost">Points it takes, which is also how many ticks it lasts.</param>
/// <param name="ApAfter">Points left after it.</param>
/// <param name="BankAfter">What would be banked if the turn ended straight after it.</param>
/// <param name="Witnesses">Known opponents who would, as far as this side knows, see or hear it.</param>
/// <param name="Warning">Something that is allowed and worth knowing: "friend in the line", "breaks the glass first".</param>
public sealed record OrderPlan(
    Order Order,
    string? Refusal,
    int Cost,
    int ApAfter,
    int BankAfter,
    IReadOnlyList<Witness> Witnesses,
    MovePlan? Move = null,
    ShotPlan? Shot = null,
    BlastPlan? Blast = null,
    string? Warning = null)
{
    public bool Allowed => Refusal is null;
}

/// <summary>A known opponent who would notice something, by the planner's lights.</summary>
/// <param name="Before">How sure of the doer the planner thinks he is now.</param>
/// <param name="After">How sure he would be.</param>
public sealed record Witness(int Enemy, bool Sees, bool Hears, Rung Before, Rung After);

/// <summary>The way a move would go: the hexes in order, the first being where he stands, with the tick he reaches each.</summary>
public sealed record MovePlan(Gait Gait, IReadOnlyList<PathStep> Steps, int StanceCost);

/// <summary>How a shot stands before it is fired.</summary>
/// <param name="Chance">That one round hits. A burst rolls it for each.</param>
/// <param name="Exposure">How much of the target the rounds can get at, 0 to 1.</param>
/// <param name="ExpectedDamage">Over the whole burst.</param>
/// <param name="DownChance">That it puts him down. Known only as far as his state is: a fresh man is assumed.</param>
public sealed record ShotPlan(int Shooter, int Target, FireMode Mode, double Range, double Exposure, double Chance, double ExpectedDamage, double DownChance, bool BreaksGlass);

/// <summary>Where a grenade would go and whom it could catch, of those the thrower's side knows about.</summary>
public sealed record BlastPlan(Hex At, double Radius, double Scatter, IReadOnlyList<BlastVictim> Victims);

public sealed record BlastVictim(int Soldier, double ExpectedDamage);
