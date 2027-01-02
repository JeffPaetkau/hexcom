using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

/// <summary>How somebody goes. It is also the stance he sets off in and arrives in.</summary>
public enum Gait
{
    /// <summary>At a walk: he sees all round, is ready to shoot, and is heard close by only.</summary>
    Walk,

    /// <summary>
    /// The quickest. Heard further, sees little to the sides meanwhile, is out of breath for his next shot that turn and keeps less for acting out of turn.
    /// See <see cref="PaceRules"/>.
    /// </summary>
    Run,

    /// <summary>Slower, quieter and lower.</summary>
    Crouched,
}

public enum Channel
{
    /// <summary>Free and automatic, to squadmates who can see him.</summary>
    Hand,
    Shout,
    Radio,

    /// <summary>The alarm.</summary>
    Siren,
}

/// <summary>Something the active soldier is told to do. Ask <see cref="Battle.Plan"/> what it would cost and come to, then <see cref="Battle.Commit"/> it.</summary>
public abstract record Order;

/// <summary>Go there by the cheapest way, opening unlocked doors on the way. Goes to its end once ordered.</summary>
/// <param name="KeepFacing">He goes on looking the way he does now: a step back or aside. Nobody runs backwards.</param>
/// <param name="ByHand">It is a piece of a walk by hand, like a <see cref="StrideOrder"/>: until the <see cref="HaltOrder"/> nobody is asked twice about that walk, as in one long way.</param>
public sealed record MoveOrder(Hex To, Gait Gait = Gait.Walk, bool KeepFacing = false, bool ByHand = false) : Order;

/// <summary>
/// Walk so far toward a bearing, from wherever he stands to wherever that takes him: for whoever is walked by hand. He slides along what is in his way and round
/// whoever stands there, and pays for the metres he goes, exactly over the whole turn, so that many short orders cost what one long one does. One after the
/// other they are one movement, which <see cref="HaltOrder"/> or any other order ends. Shut doors, low walls and ladders are for <see cref="MoveOrder"/>.
/// Friends are no obstacle: he goes round them, and where there is no room they make some. Getting by like that is one movement, longer than what was asked, that ends where both
/// have room again.
/// </summary>
/// <param name="Metres">Up to <see cref="Longest"/>. If something stops him, or his points do, he goes less far.</param>
/// <param name="KeepFacing">He goes on looking the way he does now; otherwise he looks where he was told to go, also while he slides.</param>
/// <param name="Facing">Where he looks instead, if it is neither: for whoever walks one way and is turned another. It goes before <paramref name="KeepFacing"/>.</param>
public sealed record StrideOrder(double Bearing, double Metres = 0.25, Gait Gait = Gait.Walk, bool KeepFacing = false, double? Facing = null) : Order
{
    public const double Longest = 1;
}

/// <summary>The end of a walk by hand, for nothing. Refused when he is on none.</summary>
public sealed record HaltOrder : Order;

/// <summary>
/// Lean out to one side and look: past the corner he is beside, or, where there is none, a little aside. As long as he leans he sees and shoots from there, whichever way
/// he turns, and shows his head there. It has its price each time he goes out; staying, going further out or less far, and going back are free. Walking, crouching or getting
/// up, going at anything with his hands, and the end of his turn take him back first.
/// </summary>
/// <param name="Side">As he looks now.</param>
/// <param name="Far">How much of the way, to the nearest quarter. 0 is back.</param>
public sealed record LeanOrder(Hand Side, double Far = 1) : Order;

/// <summary>Face a compass bearing.</summary>
public sealed record TurnOrder(double Bearing) : Order;

public sealed record StanceOrder(Stance Stance) : Order;

/// <summary>Shoot at somebody, in one of the weapon's modes. He turns to fire; the turn is in the price.</summary>
/// <param name="Sidearm">With the second weapon, or not with it. If that is not the one in his hands he takes it first, which is in the price too. Null for whichever he has in them.</param>
public sealed record FireOrder(int Target, string Mode = "Standard", bool? Sidearm = null) : Order;

/// <summary>Take the second weapon in his hands, or the first again, without firing: to lie in wait with it.</summary>
public sealed record DrawOrder(bool Sidearm) : Order;

/// <summary>Go for somebody in the next hex with a knife: one who has no idea of him, or whom he does not reach from the front.</summary>
public sealed record KnifeOrder(int Target) : Order;

/// <summary>Change the magazine, or let the cell cool.</summary>
public sealed record ReadyWeaponOrder : Order;

/// <summary>Hold an arc with everything left in the bank. Ends the turn.</summary>
/// <param name="Sidearm">As for a <see cref="FireOrder"/>: with the second weapon or not with it, taking it in hand first at the price of that. Null for whichever he has in his hands.</param>
public sealed record OverwatchOrder(double Bearing, double Degrees = 90, bool? Sidearm = null) : Order;

/// <summary>Hold for a signal: nobody armed fires until one of them springs it or somebody walks into an arc. Ends the turn.</summary>
public sealed record ArmAmbushOrder(double Bearing, double Degrees = 120, bool? Sidearm = null) : Order;

/// <summary>Give the signal: everybody of the side who is armed and can see the target may fire, at once.</summary>
public sealed record SpringAmbushOrder(int Target) : Order;

public sealed record ThrowOrder(Hex At, GrenadeKind Kind = GrenadeKind.Frag) : Order
{
    /// <summary>How far it is to rise above the straight line, one of <see cref="SideView.ThrowPeaks"/>: flat under a roof, or high over a wall. Null: the first way that goes.</summary>
    public double? Peak { get; init; }
}

/// <summary>
/// One movement at a door within reach: open it, throw something in, pull it shut before it goes off. A door that stands open already is only pulled shut
/// after it. Not at a locked one, nor with somebody in the doorway.
/// </summary>
/// <param name="At">Where it is thrown at, on the other side of the door. <see cref="SideView.BestThrowIn"/> picks a place.</param>
public sealed record ThrowInOrder(string DoorId, Hex At, GrenadeKind Kind = GrenadeKind.Gas) : Order;

public enum GrenadeKind
{
    Frag,

    /// <summary>It hurts nobody and hides what is behind it for some rounds.</summary>
    Smoke,

    /// <summary>Whoever breathes it coughs, and is out cold if he is still in it at his next turn. It fills a room, and is gone in a moment outdoors.</summary>
    Gas,
}

/// <summary>
/// Open or shut a door within reach. A locked one is kicked in, loudly, by anybody without the keys. Or open it a crack and look through: he puts his eyes to the gap
/// and holds them there as with a <see cref="LeanOrder"/>, which now moves his head beside the gap, for nothing, and with 0 takes it away. The door stays as he leaves it.
/// </summary>
/// <param name="To">How it is to stand. Null opens it, or shuts it if it stands open.</param>
public sealed record DoorOrder(string DoorId, DoorState? To = null) : Order;

/// <summary>Use the thing in reach: take the core, throw the generator switch, cut an alarm panel (the squad), or raise the alarm at one (hostile). Null picks the nearest.</summary>
public sealed record UseOrder(string? PlaceId = null) : Order;

/// <summary>What a call is about.</summary>
public enum Topic
{
    /// <summary>Opponents he knows of.</summary>
    Contacts,

    /// <summary>The core is not on its stand. He must have seen that, or been told.</summary>
    CoreGone,

    /// <summary>One of his own is down: near him, in his sight, or found.</summary>
    ManDown,

    /// <summary>He has just heard shooting.</summary>
    Shooting,

    /// <summary>Whoever is in charge tells the others what to do. Who that is, and what he says, is the mind's affair.</summary>
    Orders,

    /// <summary>The officer calls round, and everybody who can answers. Whoever is not among those reached has not.</summary>
    RollCall,

    /// <summary>He sends one of them to see what is the matter with another who does not answer.</summary>
    GoAndSee,
}

/// <summary>
/// Tell the others what he knows about somebody, or about everybody he knows of; or, for the garrison, some other news. News puts no contact in
/// anybody's head: it arrives as a <see cref="WordPassed"/> with its topic, and wakes those it reaches.
/// </summary>
/// <param name="About">For contacts: whom. For <see cref="Topic.GoAndSee"/>: who does not answer.</param>
/// <param name="Place">For other news: where, as the caller would have it. His own hex if left out.</param>
public sealed record CallOrder(Channel Channel = Channel.Radio, int? About = null, Topic Topic = Topic.Contacts, Hex? Place = null) : Order
{
    /// <summary>For <see cref="Topic.GoAndSee"/>: who is to go.</summary>
    public int? Sent { get; init; }
}

/// <summary>Go out by the exit he is standing in.</summary>
public sealed record LeaveOrder : Order;

/// <summary>Free: say what he is up to and why, for the opponents who can read him and for the summary.</summary>
public sealed record DeclareOrder(Activity Activity, string Reason = "") : Order;

/// <summary>
/// The squad's turn is over, for all of them at once, whoever is chosen: each keeps a share of what he has left for acting out of turn. For a guard it ends his own
/// turn, and the next one acts.
/// </summary>
public sealed record EndTurnOrder : Order;

/// <summary>Free: this one of the squad has done for now and the others go on. He keeps his points and may be given another order as long as the turn lasts.</summary>
public sealed record PassOrder : Order;

/// <summary>Call the mission off: whoever is standing in an exit is out, and whoever is not is left behind. The squad's only.</summary>
public sealed record WithdrawOrder : Order;
