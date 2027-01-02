using System;
using System.Collections.Generic;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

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
    /// <summary>For a <see cref="LeanOrder"/> and for looking through the crack of a door: where his eyes would be and what for.</summary>
    public PeekPlan? Peek { get; init; }

    /// <summary>For a door and a lean: how far it is heard, metres. 0 is not at all.</summary>
    public double Heard { get; init; }

    /// <summary>For a canister of gas: how it would lie and who is believed to be in there.</summary>
    public GasPlan? Gas { get; init; }

    /// <summary>The way goes into gas his side knows of, or through it.</summary>
    public bool IntoGas { get; init; }

    /// <summary>For a run: what comes with it besides the points, in words.</summary>
    public string? Running { get; init; }

    /// <summary>For the knife: how it stands.</summary>
    public KnifePlan? Knife { get; init; }

    /// <summary>For a shot or the knife at somebody who has just seen one of them, or is calling or at the alarm: whether it would land before he is through. Null for all others.</summary>
    public bool? InTime { get; init; }

    public bool Allowed => Refusal is null;

    /// <summary>How many points he lacks for it: 0 when he has them, or when it is refused for another reason.</summary>
    public int Short => System.Math.Max(0, -ApAfter);

    /// <summary>For a <see cref="GoToOrder"/>: where he goes first and what of the price is for that. Null if he can do it from where he stands.</summary>
    public GoFirst? First { get; init; }

    /// <summary>For a move refused because it is too far this turn: the whole way there. Null for all others.</summary>
    public FarMove? Far { get; init; }

    /// <summary>
    /// Those who have him in their sights: already certain of him, and able to shoot him while he does it or where he stands afterwards. The
    /// likeliest first. Those who would only now notice him are the <see cref="Witnesses"/>.
    /// </summary>
    public IReadOnlyList<Threat> Threats { get; init; } = System.Array.Empty<Threat>();

    /// <summary>
    /// For a move: those known to be alert or fighting, and not known to be after him already, who would make him out on the way and could then fire.
    /// Their <see cref="Threat.OnTheWay"/> counts from the step at which they would. Could: whether they are waiting to is not known.
    /// </summary>
    public IReadOnlyList<Threat> CouldFire { get; init; } = System.Array.Empty<Threat>();

    /// <summary>
    /// For a shot, the knife, a throw, a door, a look and a move: known guards who could fire at him for it before their own turn comes, the worst first. Those who are alerted may be waiting
    /// for it, and may take aim. Those whom it would alert have at most a snap shot, and a moment to get over it first.
    /// </summary>
    public IReadOnlyList<ShotBack> Back { get; init; } = System.Array.Empty<ShotBack>();

    /// <summary>
    /// For a door, a switch, a panel or the core: the way he turns to put his hand to it, which is part of its price, and how he is left facing. Null for
    /// all others, and if he is on the very spot.
    /// </summary>
    public double? TurnsTo { get; init; }

    /// <summary>For working at the core in its stand: how much would be left to do. At 0 he has it. He puts in what he has, up to that. Null for all others.</summary>
    public int? WorkLeft { get; init; }

    /// <summary>For the core in a locked stand: he has it as his next turn begins, not now.</summary>
    public bool FreeNextTurn { get; init; }

    /// <summary>For the core in its stand: with this it comes out, now or at his next turn, and the relay falls silent. They will know that it is gone. False if the power is off already.</summary>
    public bool Silences { get; init; }

    /// <summary>For something thrown, when it can be: how it goes.</summary>
    public ThrowPlan? Throw { get; init; }

    /// <summary>For something thrown that does not get there: how it would have gone, and what stops it. Only as far as his side knows what stands there.</summary>
    public ThrowStop? Stopped { get; init; }

    /// <summary>For something thrown in at a door: when what happens, how far it is heard, and who is known to be in there.</summary>
    public ThrowInPlan? In { get; init; }

    /// <summary>For an order that opens a door, and for a move through one (the first on the way): what that lays open. Null for all others.</summary>
    public DoorPlan? Door { get; init; }
}

/// <summary>A known opponent who would notice something, by the planner's lights.</summary>
/// <param name="Before">How sure of the doer the planner thinks he is now.</param>
/// <param name="After">How sure he would be.</param>
/// <param name="FromMemory">Nobody sees him now: this is if he is still where he was last seen.</param>
/// <param name="FromLitRoom">He would be looking out of a lit room, and so sees half as well: the reason it is no worse.</param>
/// <param name="IfLooking">He was last seen looking another way, a round ago or more, and would see it if he has turned since.</param>
public sealed record Witness(int Enemy, bool Sees, bool Hears, Rung Before, Rung After, bool FromMemory = false, bool FromLitRoom = false, bool IfLooking = false);

/// <summary>A way out for one of ours.</summary>
/// <param name="Metres">How far he would have to walk to where he can leave by it.</param>
/// <param name="Cost">And what that costs him, walking.</param>
/// <param name="Manned">One of them has been seen or heard by that way lately, and is not known to be down. False says nothing: nobody may have looked.</param>
/// <param name="OrderedClosed">The round in which the squad last overheard the order to close it. Whether anybody has got there is not known.</param>
public sealed record WayOut(Place Exit, double Metres, int Cost, bool Manned, int? OrderedClosed);

/// <summary>Whether a guard could still fire out of turn, as far as the squad can know.</summary>
public enum FiresBack
{
    /// <summary>He has fired, or has spent his turn before somebody's eyes.</summary>
    No,

    /// <summary>Nobody has watched what he did with his turn, or where he has got to.</summary>
    Perhaps,

    /// <summary>He was watched, and has the points for it.</summary>
    Yes,
}

/// <summary>A guard who could answer an order with his one shot out of turn.</summary>
/// <param name="Chance">That its first round hits, where the order shows him worst.</param>
/// <param name="DownChance">That it puts him down with the health he has now.</param>
/// <param name="IfLooking">He was last seen looking another way, and would only know of it if he has turned since.</param>
public sealed record ShotBack(int Enemy, double Chance, double DownChance, bool InView, bool IfLooking)
{
    /// <summary>Yes, or only perhaps. Somebody of whom it is known that he cannot is not in the list.</summary>
    public FiresBack May { get; init; } = FiresBack.Yes;

    /// <summary>He has no idea of anybody yet, and fires only if this gives him away: what there is to say is that he would notice, see <see cref="OrderPlan.Witnesses"/>.</summary>
    public bool IfHeNotices { get; init; }

    /// <summary>
    /// For somebody heard or seen only lately, who would have no line from there and may by now be where he has one: the hex it is about. There is no chance to give then, and
    /// <see cref="Chance"/> is 0.
    /// </summary>
    public Hex? Near { get; init; }

    /// <summary>For a move: where on the way that is. Null for all others.</summary>
    public Hex? At { get; init; }

    /// <summary>The way of firing that would be the worst for him.</summary>
    public FireMode Mode { get; init; } = null!;

    /// <summary>What one hit takes.</summary>
    public int Damage { get; init; }
}

/// <summary>What opening a door would lay him open to, as far as his side knows.</summary>
/// <param name="Lines">Known opponents who have no line to him now and would have one through the open door, with the chance of a shot. The likeliest first.</param>
/// <param name="Unseen">It leads indoors, and nobody of his side has looked in there in this round or the two before. It says nothing about whether anybody is there.</param>
public sealed record DoorPlan(string DoorId, IReadOnlyList<Threat> Lines, bool Unseen)
{
    /// <summary>Gas his side knows of stands behind it, and comes out once it is open. Null if there is none.</summary>
    public GasBehind? Gas { get; init; }
}

/// <param name="ReachesHim">It comes as far as whoever opens: he coughs, and half his points are gone.</param>
/// <param name="Others">Whom else of his side it reaches.</param>
public sealed record GasBehind(bool ReachesHim, IReadOnlyList<int> Others);

/// <summary>
/// Something thrown in at a door. Where it comes down and whom it catches is in the plan's <see cref="OrderPlan.Blast"/>, <see cref="OrderPlan.Gas"/> or
/// <see cref="OrderPlan.Smoke"/>, reckoned with the door shut again; what the open door lays him open to meanwhile is in its <see cref="OrderPlan.Door"/>.
/// </summary>
/// <param name="Opens">He opens it first. Otherwise it stands open already.</param>
/// <param name="OpenAt">Points after which it stands open: 0 if it does already.</param>
/// <param name="ThrownAt">Points after which it leaves his hand.</param>
/// <param name="ShutAt">Points after which the door is shut and the thing goes off: the whole price.</param>
/// <param name="DoorHeard">How far the door is heard, metres, each time.</param>
/// <param name="Heard">How far what he throws is heard, metres.</param>
/// <param name="Thin">A thin door: splinters come through it, half as bad.</param>
/// <param name="Inside">Everybody known or believed to be in there, one's own included. Empty says that nobody is known of, not that nobody is there: see <see cref="DoorPlan.Unseen"/>.</param>
public sealed record ThrowInPlan(string DoorId, bool Opens, int OpenAt, int ThrownAt, int ShutAt, double DoorHeard, double Heard, bool Thin, IReadOnlyList<InsidePlan> Inside)
{
    /// <summary>For how long it stands open, in points.</summary>
    public int StandsOpen => ShutAt - OpenAt;
}

/// <param name="InView">He is seen in there now.</param>
/// <param name="StillThere">How likely he is to be there still.</param>
public sealed record InsidePlan(int Soldier, bool InView, double StillThere, int RoundsOld);

/// <summary>The first part of going to a thing and doing something with it.</summary>
/// <param name="At">Where he does it from.</param>
/// <param name="Cost">Points for the way alone.</param>
/// <param name="Steps">How many of the steps of <see cref="OrderPlan.Move"/> belong to it: all of them but for a window, which he then climbs through.</param>
/// <param name="Beside">He stands beside the frame there, out of the line through it.</param>
public sealed record GoFirst(Hex At, int Cost, int Steps, bool Beside);

/// <summary>The way a move would go: the hexes in order, the first being where he stands, with the tick he reaches each.</summary>
/// <param name="Shots">The best few shots he would have from its end, with the points he would have left.</param>
public sealed record MovePlan(Gait Gait, IReadOnlyList<PathStep> Steps, int StanceCost, IReadOnlyList<ShotAfter> Shots)
{
    /// <summary>Which way he would be facing at the end, as far as his side can tell: as he walked, or toward somebody he comes upon.</summary>
    public double EndFacing { get; init; }

}

/// <summary>A way he cannot finish this turn.</summary>
/// <param name="Cost">Points for all of it.</param>
/// <param name="Short">How many of them he does not have.</param>
/// <param name="By">Which way round he has to go, to be read after "the way goes": "through the gate", "round by the fence". Null if it is about straight.</param>
/// <param name="Turning">Where it is furthest off the straight line, when it is not about straight.</param>
/// <param name="Steps">The hexes in order, with the tick he would reach each: those up to his points are for this turn.</param>
public sealed record FarMove(int Cost, int Short, double Metres, string? By, Hex? Turning, IReadOnlyList<PathStep> Steps);

/// <summary>A shot he would have after a move, at somebody where he was last known to be.</summary>
/// <param name="Mode">The best he could pay for; the cheapest if he could pay for none.</param>
/// <param name="Chance">That its first round hits.</param>
/// <param name="Affordable">Whether he would have the points left.</param>
/// <param name="StoppedBy">Glass spends the first round. The energy fence stops all of them.</param>
/// <param name="RoundsOld">How old the sighting is.</param>
/// <param name="Refusal">Why he could not take it on arriving, if he could not: something stops it, or the weapon would not fire.
/// The chance is then what it would be once that is mended. Promise a shot only when this is null and it is affordable.</param>
/// <param name="InView">Somebody of his side sees him now. If not, all this supposes him still there.</param>
public sealed record ShotAfter(int Enemy, FireMode Mode, double Chance, double DownChance, bool Affordable, Stopper StoppedBy, int RoundsOld, string? Refusal, bool InView)
{
    /// <summary>He would take it leaning past a corner or over something, with only his head and shoulder showing.</summary>
    public bool Leaning { get; init; }

    /// <summary>What the other would have between them.</summary>
    public Grounds.Cover Behind { get; init; }

    /// <summary>He would have nothing: the move gets round him, or catches him in the open.</summary>
    public bool Flanked { get; init; }
}

/// <summary>An opponent who already knows of him, as far as can be told, and has or would have a line to him.</summary>
/// <param name="Chance">About what a standard shot of his would have where the order leaves him.</param>
/// <param name="OnTheWay">The most it would have before that: at any step of a move, or as he stands before he ducks or gets up.</param>
/// <param name="StoppedBy">Why the chance is nothing, or less than it looks, where the order leaves him.</param>
/// <param name="InView">Seen at this moment. If not, this is from where he was last known to be.</param>
public sealed record Threat(int Enemy, double Chance, double OnTheWay, Stopper StoppedBy, bool InView, int RoundsOld)
{
    /// <summary>He was last seen looking another way, a round ago or more: it is so only if he has turned since.</summary>
    public bool IfLooking { get; init; }
}

/// <summary>How a shot stands before it is fired.</summary>
/// <param name="Chance">That the first round hits, or the first that is not spent on the glass.</param>
/// <param name="StoppedBy">What can be seen through and not shot through, if that is why the chance is nothing or the first round is wasted.</param>
/// <param name="Rounds">The chance of each round that can hit, in order: every one is worse than the last.</param>
/// <param name="Exposure">How much of the target the rounds can get at, 0 to 1.</param>
/// <param name="ExpectedDamage">Over the whole burst.</param>
/// <param name="DownChance">That it puts him down. Known only as far as his state is: a fresh man is assumed.</param>
public sealed record ShotPlan(int Shooter, int Target, FireMode Mode, double Range, double Exposure, double Chance, double ExpectedDamage, double DownChance, bool BreaksGlass, IReadOnlyList<double> Rounds, Stopper StoppedBy = Stopper.None)
{
    /// <summary>What the chance of the first round that can hit is made of: the weapon's points first, then all that is added to them or taken off. They add up to <see cref="Chance"/> in points. Empty if there is no shot.</summary>
    public IReadOnlyList<ChanceTerm> Terms { get; init; } = System.Array.Empty<ChanceTerm>();

    internal Battle.Aiming? How { get; init; }

    /// <summary>What the target has between himself and the shooter, as the shields on the ground show it. Nothing for somebody who suspects nothing, whatever he stands beside.</summary>
    public Grounds.Cover Behind { get; init; }

    /// <summary>Which side of his hex that is, in the order of <see cref="Hex.Directions"/>, or -1.</summary>
    public int BehindSide { get; init; } = -1;

    /// <summary>He has nothing towards the shooter, and would if he knew of him: in the open, or got round.</summary>
    public bool Flanked { get; init; }

    /// <summary>What it is fired with, which need not be what he has in his hands.</summary>
    public Firearm Weapon { get; init; } = Armoury.ServiceRifle;

    /// <summary>What a hit does before luck, and the least and the most it may do. No hit does less or more than that.</summary>
    public int Damage { get; init; }

    public int Least => Of(1 - Weapon.Spread);
    public int Most => Of(1 + Weapon.Spread);

    internal int Of(double luck) => Math.Max(1, (int)Math.Round(Damage * luck));

    /// <summary>He is wholly behind something light, and the round does half its damage by the time it has gone through: "through the crate". Null if any of him shows, for then the cover's points are the whole price.</summary>
    public string? Through { get; init; }

    /// <summary>
    /// The man suspects nothing, is only just startled or has not made anybody out, and this is the weapon, the care and the distance for it: a hit puts an ordinary man down. As far as the shooter's side can tell; <see cref="DownChance"/> has it in it.
    /// </summary>
    public bool Unsuspecting { get; init; }

    /// <summary>How much of what he can get at of the target is covered by others who stand between, as far as his side knows of them. It is out of every chance here already.</summary>
    public double Covered { get; init; }

    /// <summary>Those of his own whom the burst may hit, the likeliest first: in the line, or near enough to it for a round that misses. Empty when it is nobody.</summary>
    public IReadOnlyList<FriendRisk> Risks { get; init; } = System.Array.Empty<FriendRisk>();

    /// <summary>The worst of those risks, 0 to 1.</summary>
    public double Risk => Risks.Count > 0 ? Risks[0].Chance : 0;

    /// <summary>He takes it leaning past a corner or over the top of something: where his head would be. Null if he shoots from where he stands.</summary>
    public Spot? LeansTo { get; init; }

    /// <summary>The other is leaning, and his head and shoulder are all there is to hit.</summary>
    public bool AtLeaning { get; init; }

    /// <summary>What he has already loosed off since the turn began, grenades that hurt counted: every one of them makes the next worse.</summary>
    public int Earlier { get; init; }

    /// <summary>How much of the chance that has taken, 0 to 1. It is out of <see cref="Chance"/> already.</summary>
    public double WorseBy { get; init; }

    /// <summary>The same in words, "Second attack this turn: 20 points worse", or null when it takes nothing.</summary>
    public string? Worse { get; init; }
}

/// <summary>Somebody puts his head out to look.</summary>
/// <param name="Eyes">Where he would hold his eyes. His feet stay.</param>
/// <param name="Round">There is something there to look round or through. If not he only leans a little aside: "nothing to look round here".</param>
/// <param name="DoorId">The door whose gap he would look through.</param>
public sealed record PeekPlan(Spot Eyes, bool Round, string? DoorId = null);

/// <summary>From where somebody goes for another with a knife, and what the other knows of it.</summary>
public enum KnifeFrom
{
    /// <summary>He has no idea of him, whichever way he faces. It is sure.</summary>
    Unawares,

    Behind,
    TheSide,

    /// <summary>He has just seen him and is still staring.</summary>
    InFront,
}

/// <summary>How it stands to go for somebody with a knife, as far as the attacker's side can tell. If it fails he cries out and is in the fight.</summary>
public sealed record KnifePlan(int By, int Target, double Chance, KnifeFrom From)
{
    public bool Sure => Chance >= 1;

    /// <summary>Where he steps for it, if he is not beside him yet. The step is in the price.</summary>
    public Hex? StepsTo { get; init; }
}

/// <summary>Gas that a side knows of.</summary>
/// <param name="Thin">In the open: it makes one cough and no more.</param>
/// <param name="GoneRound">The round at whose start it is gone, as the doors stand now. A door shut on it keeps it a round longer.</param>
public sealed record GasCloud(Cloud Cloud, bool Thin, int GoneRound);

/// <summary>Where gas would lie, if it comes down where it is likeliest to, and what it would do.</summary>
/// <param name="Closed">Nothing stands open on it, so that it lasts longest.</param>
/// <param name="Inside">Everybody believed to be where it may go, one's own included.</param>
/// <param name="Core">The core lies in it. It does the core no harm.</param>
public sealed record GasPlan(Cloud Cloud, bool Thin, bool Closed, int GoneRound, IReadOnlyList<GasVictim> Inside, bool Core, IReadOnlyList<BlastLanding> Landings);

/// <param name="Chance">That he breathes it, and coughs: he can neither call, nor aim, nor act out of turn.</param>
/// <param name="OutCold">That he is out cold when his turn comes, unless somebody opens a door on it and he is quick. Nothing in the open.</param>
/// <param name="StillThere">How likely he is to be there at all. It is in the chances already.</param>
public sealed record GasVictim(int Soldier, double Chance, double OutCold, double StillThere, int RoundsOld);

public enum PressingKind
{
    /// <summary>He has just seen one of them and stares. What he will do nobody knows.</summary>
    Staring,

    /// <summary>He has got over it and is about to fire, turn or get down.</summary>
    Acting,

    Calling,
    AtTheAlarm,
}

/// <summary>Something somebody is at that a side can see, and that a hit, gas or a knife would stop.</summary>
/// <param name="Ticks">How long until he is through with it, by the battle's clock; for one who stares, until he begins to do anything.</param>
public sealed record Pressing(int Soldier, PressingKind Kind, int Ticks);

/// <summary>How something is thrown, straight at where it is aimed.</summary>
/// <param name="From">Where it leaves his hand.</param>
/// <param name="Peak">How far it rises above the straight line between the two, in the middle.</param>
/// <param name="Leans">He has to lean out past something for it, and <paramref name="From"/> is out there.</param>
public sealed record ThrowPlan(Spot From, double Peak, bool Leans);

/// <summary>A throw that is stopped on its way, for the picture to end it there.</summary>
/// <param name="At">Where it strikes something.</param>
public sealed record ThrowStop(Spot From, double Peak, Spot At);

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

/// <param name="ExpectedDamage">Over all the places it may land, those that miss him included, and that he may have gone.</param>
/// <param name="Least">The damage of the worst throw, 0 if one may miss him altogether or he may have gone.</param>
/// <param name="Most">The damage of the best.</param>
/// <param name="Chance">That it hurts him at all.</param>
/// <param name="DownChance">That it puts him down. For an opponent, as far as his state is known.</param>
/// <param name="StillThere">How likely he is to be near enough where he was last known to be. It is in the chances already. 1 when he is in view.</param>
/// <param name="RoundsOld">How old that is.</param>
public sealed record BlastVictim(int Soldier, double ExpectedDamage, int Least, int Most, double Chance, double DownChance, double StillThere = 1, int RoundsOld = 0);
