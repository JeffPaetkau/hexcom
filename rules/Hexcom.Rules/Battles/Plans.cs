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
/// <param name="Keeps">For ending the turn: the arc he goes on holding because he did nothing else, which <paramref name="Cost"/> pays for.</param>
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
    string? Warning = null,
    HeldArc? Keeps = null,
    SmokePlan? Smoke = null)
{
    public bool Allowed => Refusal is null;
}

/// <summary>A known opponent who would notice something, by the planner's lights.</summary>
/// <param name="Before">How sure of the doer the planner thinks he is now.</param>
/// <param name="After">How sure he would be.</param>
/// <param name="FromMemory">He is not a contact any more: this is if he is still where he was last known to be.</param>
/// <param name="FromLitRoom">He would be looking out of a lit room, and so sees half as well: the reason it is no worse.</param>
/// <param name="IfLooking">He was last seen looking another way, a round ago or more, and would see it if he has turned since.</param>
public sealed record Witness(int Enemy, bool Sees, bool Hears, Rung Before, Rung After, bool FromMemory = false, bool FromLitRoom = false, bool IfLooking = false);

/// <summary>The way a move would go: the hexes in order, the first being where he stands, with the tick he reaches each.</summary>
public sealed record MovePlan(Gait Gait, IReadOnlyList<PathStep> Steps, int StanceCost);

/// <summary>How a shot stands before it is fired.</summary>
/// <param name="Chance">That the first round hits, or the first that is not spent on the glass.</param>
/// <param name="Rounds">The chance of each round that can hit, in order: every one is worse than the last.</param>
/// <param name="Exposure">How much of the target the rounds can get at, 0 to 1.</param>
/// <param name="ExpectedDamage">Over the whole burst.</param>
/// <param name="DownChance">That it puts him down. Known only as far as his state is: a fresh man is assumed.</param>
public sealed record ShotPlan(int Shooter, int Target, FireMode Mode, double Range, double Exposure, double Chance, double ExpectedDamage, double DownChance, bool BreaksGlass, IReadOnlyList<double> Rounds);

/// <summary>Where a cloud would stand, thrown straight, and what it would hide.</summary>
/// <param name="Cloud">Its shape on the ground as the thrower's side knows it.</param>
/// <param name="ThinsRound">The round at whose start it would thin.</param>
/// <param name="GoneRound">The round at whose start it would be gone.</param>
/// <param name="Cuts">Every line between a known opponent and one of ours that it would dim or cut. It works both ways.</param>
/// <param name="Landings">Every hex it may burst in, the likeliest first.</param>
public sealed record SmokePlan(Cloud Cloud, int ThinsRound, int GoneRound, IReadOnlyList<CutView> Cuts, IReadOnlyList<BlastLanding> Landings);

/// <summary>How much of one of ours an opponent could see now and through the smoke, whichever way he is looking.</summary>
public sealed record CutView(int Enemy, int Own, double Before, double After)
{
    /// <summary>He would see nothing of him.</summary>
    public bool Hidden => After < 0.05;
}

/// <summary>Where a grenade would go and whom it could catch, of those the thrower's side knows about.</summary>
/// <param name="At">Where it is aimed.</param>
/// <param name="Scatter">How far from there it may come down.</param>
/// <param name="Victims">Everybody known of whom it could hurt, wherever it lands.</param>
/// <param name="Landings">Every hex it may burst in, the likeliest first.</param>
public sealed record BlastPlan(Hex At, double Radius, double Scatter, IReadOnlyList<BlastVictim> Victims, IReadOnlyList<BlastLanding> Landings);

/// <param name="FallsShort">It hits something on the way and drops there.</param>
public sealed record BlastLanding(Hex At, double Chance, bool FallsShort);

/// <param name="ExpectedDamage">Over all the places it may land, those that miss him included.</param>
/// <param name="Least">The damage of the worst throw, 0 if one may miss him altogether.</param>
/// <param name="Most">The damage of the best.</param>
/// <param name="Chance">That it hurts him at all.</param>
/// <param name="DownChance">That it puts him down. For an opponent, as far as his state is known.</param>
public sealed record BlastVictim(int Soldier, double ExpectedDamage, int Least, int Most, double Chance, double DownChance);
