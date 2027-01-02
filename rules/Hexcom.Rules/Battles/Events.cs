using System;
using System.Collections.Generic;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

/// <summary>Which sides are entitled to know a thing.</summary>
[Flags]
public enum Sides
{
    None = 0,
    Player = 1,
    Hostile = 2,
    Both = 3,
}

public static class SidesOf
{
    public static Sides Flag(this Side side) => side == Side.Player ? Sides.Player : Sides.Hostile;

    public static Side Other(this Side side) => side == Side.Player ? Side.Hostile : Side.Player;

    public static bool Includes(this Sides sides, Side side) => (sides & side.Flag()) != 0;
}

/// <summary>
/// Something that happened. Events come in order; <see cref="At"/> is the battle clock in ticks (one AP, a tenth of a second) when it
/// began, so two that overlap can be played together. A view plays only those whose <see cref="KnownTo"/> includes its side, and then
/// has nothing to hide: an event says nothing its audience is not entitled to.
/// </summary>
public abstract record BattleEvent
{
    public int At { get; init; }

    public Sides KnownTo { get; init; }

    /// <summary>Its place in the battle's log.</summary>
    public int Index { get; init; }
}

// ---- the shape of the battle ----

public sealed record RoundBegan(int Round) : BattleEvent;

/// <summary>The squad's turn, in which any of them may be given orders, or the guards', who act one by one. A round is the one and then the other.</summary>
public sealed record SideTurnBegan(Side Side, int Round) : BattleEvent;

public sealed record SideTurnEnded(Side Side) : BattleEvent;

/// <summary>A guard acts. The squad is told only if it has him in view. Of ours there is none of these: they act in the order they are given orders.</summary>
public sealed record TurnBegan(int Soldier) : BattleEvent;

/// <summary>A guard is through.</summary>
public sealed record TurnEnded(int Soldier, int Banked) : BattleEvent;

/// <summary>A move, a shot or a trap has come to a moment that can be answered. See <see cref="Battle.Window"/>.</summary>
public sealed record WindowOpened(Side Asked, int Subject) : BattleEvent;

// ---- bodies ----

/// <summary>One stride, vault, climb or doorway. It starts at <see cref="BattleEvent.At"/> and takes <paramref name="Ticks"/>.</summary>
/// <param name="ToView">Whether the opponents have him in view when he gets there; if not, the picture fades him out on the way.</param>
public sealed record Stepped(int Soldier, Hex From, Hex To, Spot FromSpot, Spot ToSpot, StepKind Kind, Stance Stance, double Facing, int Ticks, bool ToView) : BattleEvent
{
    /// <summary>The friend he squeezes past, as in <see cref="PathStep.Squeezes"/>. Null also when this side does not see that there is anybody.</summary>
    public int? Squeezes { get; init; }

    /// <summary>How he goes. A step aside to make room is a walk.</summary>
    public Gait Gait { get; init; }

    /// <summary>With <see cref="Squeezes"/>: on which side of him, as the walker goes.</summary>
    public Hand Room { get; init; }

    /// <summary>The one he steps over, if this side knows that somebody lies there.</summary>
    public int? Over { get; init; }
}

public sealed record MoveEnded(int Soldier, Hex Place) : BattleEvent;

public sealed record Turned(int Soldier, double From, double To, int Ticks) : BattleEvent;

/// <summary>He leans out by order, or goes back.</summary>
/// <param name="Eyes">Where his eyes are now; null when he is back.</param>
/// <param name="DoorId">He looks through the gap of this door.</param>
public sealed record Leaned(int Soldier, Spot? Eyes, Hand Side, double Far, int Ticks, string? DoorId = null) : BattleEvent;

public sealed record StanceChanged(int Soldier, Stance Stance, int Ticks) : BattleEvent;

public sealed record ArcHeld(int Soldier, HeldArc Arc) : BattleEvent;

/// <summary>An arc was given up: used, or his next turn came.</summary>
public sealed record ArcDropped(int Soldier) : BattleEvent;

// ---- shooting ----

public enum Struck
{
    Nothing,
    Soldier,
    Wall,
    Prop,
    Glass,
    Ground,
}

/// <summary>One round. Known to whoever sees the shooter; an opponent who does not gets a <see cref="ShotGlimpsed"/> instead.</summary>
/// <param name="Aimed">Whom it was meant for.</param>
/// <param name="End">Where it stopped: on a body, a wall, the ground, or away in the air.</param>
/// <param name="StruckSoldier">Who was hit, who may not be who was meant. Null when the round struck somebody this side cannot see: it is then told as if it had gone on past him, and
/// <c>End</c> and <c>Struck</c> are what it would have come to.</param>
/// <param name="StruckId">The wall, door or prop it stopped on.</param>
public sealed record ShotFired(int Shooter, int Aimed, WeaponFamily Family, string Weapon, string Mode, int Round, int Rounds, Spot Muzzle, Spot End, Struck Struck, int? StruckSoldier, string? StruckId) : BattleEvent
{
    /// <summary>He fired leaning out past something. The muzzle is out there with him.</summary>
    public bool Leaning { get; init; }
}

/// <summary>A round seen from the wrong end: a crack and a hole in a wall, from over there somewhere.</summary>
/// <param name="From">Which of the eight winds it came from, as a point that way from where it ended. Never on the round's own line: that would lead straight back to him.</param>
public sealed record ShotGlimpsed(WeaponFamily Family, Spot From, Spot End, Struck Struck, int? StruckSoldier) : BattleEvent
{
    /// <summary>For a wall: the bearing the side faces that was hit, which anybody can see by the hole.</summary>
    public double? Face { get; init; }

    /// <summary>All that is told of where a round came from that ended here.</summary>
    public static Spot Somewhere(Spot muzzle, Spot end)
    {
        var (x, z) = Bearing.Vector(Math.Round((Bearing.Of(end.Plan, muzzle.Plan) ?? 0) / 45) * 45);
        return new Spot(end.X + 20 * x, end.Y, end.Z + 20 * z);
    }
}

/// <param name="By">Who did it, for a side that sees him; null for one that does not.</param>
public sealed record Hurt(int Soldier, int Damage, int HitPointsLeft, int? By) : BattleEvent
{
    /// <summary>He made no sound. He is down, then: the <see cref="WentDown"/> follows.</summary>
    public bool Quietly { get; init; }
}

/// <param name="By">As for <see cref="Hurt"/>.</param>
/// <param name="FoundSo">He fell unseen by this side, which has just come upon him.</param>
public sealed record WentDown(int Soldier, int? By, bool FoundSo = false) : BattleEvent
{
    /// <summary>He is not hurt: he lies there out cold, from gas. He will not get up again this raid.</summary>
    public bool OutCold { get; init; }

    /// <summary>He went without a cry: only somebody who was looking, or finds him, knows of it.</summary>
    public bool Quietly { get; init; }
}

/// <summary>Rounds came close enough to spoil what he was saving himself for.</summary>
public sealed record Suppressed(int Soldier, int BankLost) : BattleEvent;

/// <summary>He has taken his other weapon in his hands.</summary>
public sealed record WeaponDrawn(int Soldier, string Weapon, int Ticks) : BattleEvent;

/// <summary>One goes for another with a knife, from <see cref="BattleEvent.At"/> on for so many ticks. What came of it follows: he goes down, or he cries out and is in the fight.</summary>
/// <param name="Struggled">He was awake to it, and it was a struggle; if not it was over at once.</param>
/// <param name="Down">It put him down.</param>
public sealed record Knifed(int By, int Soldier, bool Struggled, bool Down, int Ticks) : BattleEvent;

/// <summary>He has breathed gas and can hardly do anything else but cough. Told to those who see him; others may hear it.</summary>
public sealed record Coughing(int Soldier) : BattleEvent;

/// <summary>He has his breath again.</summary>
public sealed record Recovered(int Soldier) : BattleEvent;

public sealed record WeaponReadied(int Soldier, WeaponFamily Family, int Ticks) : BattleEvent;

/// <param name="From">Where it left his hand.</param>
/// <param name="Peak">How far it rose above the straight line between the two, in the middle.</param>
public sealed record GrenadeThrown(int Soldier, Spot From, Spot To, double Peak, int Ticks, GrenadeKind Kind = GrenadeKind.Frag) : BattleEvent
{
    /// <summary>He threw it leaning out past something, and <see cref="From"/> is out there with him.</summary>
    public bool Leaning { get; init; }
}

public sealed record GrenadeBurst(Spot Centre, double Radius) : BattleEvent;

/// <summary>A cloud stands there: it grew in a moment, and hides what is behind it from now. Told to a side when one of its own sees or hears it.</summary>
/// <param name="Cloud">Its shape, bounded by walls. Its id is the one the later events name.</param>
/// <param name="ThinsRound">The round at whose start it thins.</param>
/// <param name="GoneRound">The round at whose start it is gone.</param>
/// <param name="FoundSo">It had been standing there before this side came to see it.</param>
public sealed record SmokeGrew(Cloud Cloud, int ThinsRound, int GoneRound, bool FoundSo = false) : BattleEvent;

public sealed record SmokeThinned(int Cloud) : BattleEvent;

public sealed record SmokeGone(int Cloud) : BattleEvent;

/// <summary>Gas stands there from now on. Told to a side when one of its own sees it, breathes it or let it off.</summary>
/// <param name="Cloud">Its shape, bounded by walls and shut doors. Told again under the same id when a door opened on it lets it spread.</param>
/// <param name="Thin">In the open: it makes one cough and no more, and is gone at the start of the next round.</param>
public sealed record GasGrew(Cloud Cloud, bool Thin, bool FoundSo = false) : BattleEvent;

public sealed record GasGone(int Cloud) : BattleEvent;

/// <summary>A pane is gone, as one side has come to know it: see <see cref="DoorMoved"/>.</summary>
public sealed record GlassBroken(string WallId, bool FoundSo = false) : BattleEvent;

// ---- knowing ----

public enum NoiseKind
{
    Footsteps,
    Shot,
    Beam,
    Blast,
    Voice,
    Door,
    Siren,
    Glass,
    Reload,

    /// <summary>A smoke grenade going off: a soft pop and a hiss.</summary>
    Pop,

    /// <summary>A silenced shot: a clap, no more. Nobody further off than some fifteen metres hears it.</summary>
    Muffled,

    /// <summary>Two men at close quarters, and hardly that.</summary>
    Struggle,

    /// <summary>A man going down.</summary>
    Fall,

    /// <summary>A canister of gas: a dull pop.</summary>
    Canister,

    /// <summary>Somebody who has breathed it.</summary>
    Cough,

    /// <summary>Somebody hurt cries out. Told only to a side that did not see him hurt. It says neither who nor how badly: a contact of his moves there, and no new one is made.</summary>
    Cry,

    /// <summary>Metal on metal: somebody working at the core.</summary>
    Work,
}

/// <summary>A side heard something it could not see being done.</summary>
/// <param name="Place">Where it seemed to come from.</param>
/// <param name="Blur">How far out that may be, metres.</param>
/// <param name="Listener">The soldier who heard it best; the place is as he judged it.</param>
/// <param name="Listeners">Everybody of the side who heard it.</param>
/// <param name="Friendly">It was one of their own: a shot, a blast or the siren, heard from away.</param>
public sealed record NoiseHeard(NoiseKind Noise, Hex Place, double Blur, int Listener, IReadOnlyList<int> Listeners, bool Friendly) : BattleEvent
{
    /// <summary>The shut door it came from behind, for somebody coughing or going down.</summary>
    public string? Behind { get; init; }
}

/// <summary>One soldier's idea of an opponent went up or down a rung, or he came into or went out of view.</summary>
public sealed record ContactChanged(Contact Contact, Rung Before, bool WasInView) : BattleEvent
{
    public int Observer => Contact.Observer;
    public int Subject => Contact.Subject;
}

public sealed record AlertnessChanged(int Soldier, Alertness Before, Alertness After) : BattleEvent;

/// <summary>What one soldier knows about another reached his friends; or other news did.</summary>
/// <param name="About">The opponent, or -1 when the topic is not a contact; for <see cref="Topic.GoAndSee"/> the friend who does not answer.</param>
/// <param name="Reached">Those it told something: for a contact those who knew less, for other news everybody in reach.</param>
public sealed record WordPassed(int Caller, Channel Channel, int About, Hex Place, IReadOnlyList<int> Reached, Topic Topic = Topic.Contacts) : BattleEvent;

/// <summary>An opponent in plain view is on his radio, or shouting. To whom and about whom is not known. The caller's own side gets <see cref="WordPassed"/>.</summary>
/// <param name="Takes">How many ticks he needs before anybody has heard him. 0 if it is said already.</param>
/// <param name="Calmly">He is only calling round, or answering: nothing in how he stands says that he has seen anybody.</param>
public sealed record SeenCalling(int Caller, Channel Channel, int Takes = 0, bool Calmly = false) : BattleEvent;

/// <summary>
/// The squad overhears the garrison calling round, or somebody being sent to look, from a handset near one of them or on a set of their own. It is the clock
/// a quiet raid goes by: a man who does not answer is asked again, and then somebody comes.
/// </summary>
/// <param name="Listener">Who heard it.</param>
/// <param name="Place">Where the handset seemed to be, or null when he has it on his own set.</param>
/// <param name="Answers">How many answered.</param>
/// <param name="Unanswered">How many did not.</param>
/// <param name="Silent">Those of them the squad has met.</param>
/// <param name="Where">For somebody sent to look: where to.</param>
public sealed record RadioTalk(Topic Topic, int Listener, Hex? Place, double Blur, int Answers, int Unanswered, IReadOnlyList<int> Silent, Hex? Where = null) : BattleEvent;

/// <summary>A man who had no idea of anybody has just seen one of them, and stares. Whatever he does about it he begins <paramref name="Ticks"/> from now: until then there is time to stop him.</summary>
public sealed record Stared(int Soldier, int Whom, int Ticks) : BattleEvent;

/// <summary>He was calling, or had his hand on the alarm, and was stopped before it was through. Nobody has heard anything.</summary>
public sealed record CallCutShort(int Caller, Channel Channel) : BattleEvent;

public sealed record ActivityDeclared(int Soldier, Activity Activity, string Reason) : BattleEvent;

/// <summary>Somebody acted out of turn. What came of it follows as its own events.</summary>
public sealed record Reacted(int Soldier, ReactionKind Kind, ReactionAction Action) : BattleEvent;

/// <summary>He had begun to fire out of turn, and when it came to it there was no line any more: he has kept the round and his points.</summary>
public sealed record HeldFire(int Soldier, int Subject) : BattleEvent;

// ---- things ----

/// <summary>
/// A side knows a door stands otherwise than it did. Each side has its own of these, when one of its own saw or heard it move, or later, on
/// seeing how it stands: until then its <see cref="SideView.Field"/> has it as it last knew it.
/// </summary>
/// <param name="By">Who moved it, if that was seen.</param>
/// <param name="FoundSo">Nobody of this side knew when it happened: somebody has just noticed. No movement and no sound to play.</param>
public sealed record DoorMoved(string DoorId, bool Open, bool Forced, int? By, bool FoundSo = false) : BattleEvent
{
    /// <summary>It stands a crack open. <see cref="Open"/> is false then: nobody gets through.</summary>
    public bool Crack { get; init; }
}

/// <summary>The siren goes. Which panel, and whose hand, only if the squad saw it done.</summary>
/// <param name="From">The way the relief will come, by its place's name: "The south road".</param>
public sealed record AlarmRaised(string? PanelId, int? By, int ReliefRound, string? From = null) : BattleEvent;

/// <summary>The lights go out, and with them the energy fence and the alarm.</summary>
/// <param name="By">Whose hand was on the switch, if that was seen.</param>
/// <param name="ReliefRound">When the relief team will come to see why the station does not answer. Null if this brings it no sooner.</param>
/// <param name="From">The way it will come.</param>
public sealed record PowerCut(int? By, int? ReliefRound = null, string? From = null) : BattleEvent;

public sealed record AlarmCut(string PanelId, int By) : BattleEvent;

public sealed record ReliefArrived(IReadOnlyList<int> Soldiers, string? From = null) : BattleEvent;

// ---- the mission ----

/// <summary>Somebody has worked at the core in its stand. Once nothing is left <see cref="CoreTaken"/> comes with it.</summary>
/// <param name="Left">Points of work still to do.</param>
public sealed record CoreLoosened(int By, int Left) : BattleEvent;

/// <summary>Somebody has started on the locked stand. He has the core as his next turn begins (<see cref="CoreTaken"/>), if he is still up and at it.</summary>
public sealed record CoreUnlocking(int By) : BattleEvent;

public sealed record CoreTaken(int By) : BattleEvent;

/// <summary>The core is out of its stand, and with it the relay falls silent: its hum stops and the lamps on the sets go out.</summary>
/// <param name="By">Who has lifted it. The garrison is not told that, nor where he is.</param>
/// <param name="Noticed">Those of the garrison who notice at once. The squad is not told who they are, only that it will be noticed.</param>
public sealed record RelaySilent(int? By, IReadOnlyList<int> Noticed) : BattleEvent;

/// <summary>He has got to where he was sent, and has not done what he was to do there: somebody new is in sight, he was hit, or it is not as he thought. For his own side.</summary>
/// <param name="Saw">Who has come into sight, if that is why.</param>
public sealed record StoppedBefore(int Soldier, Order Then, int? Saw) : BattleEvent;

/// <summary>What an order of theirs is about.</summary>
public enum Said
{
    /// <summary>To close a way out.</summary>
    Close,

    /// <summary>To go after us.</summary>
    Follow,

    /// <summary>To go somewhere: where whoever leads takes us to be.</summary>
    GoTo,
}

/// <summary>One thing that was ordered, in the words of whoever leads. It names no place of anybody.</summary>
/// <param name="ExitId">For <see cref="Said.Close"/>: which way out.</param>
/// <param name="Where">For the others: from where, or where to, by a landmark.</param>
/// <param name="People">How many are told to. 0 if he does not say.</param>
public sealed record OrderSaid(Said What, string? ExitId, string? Where, int People);

/// <summary>
/// What the squad has heard them order in their turn, once the alarm goes or the relay is silent: on the radio if one of ours has a set or is near a handset, by voice if he is near
/// enough. Only what was said. No answers, and nothing of whether anybody went or got there.
/// </summary>
/// <param name="Listener">Which of ours heard it.</param>
public sealed record OrdersHeard(int Round, Channel Channel, int Listener, IReadOnlyList<OrderSaid> Orders) : BattleEvent;

public sealed record CoreDropped(Hex Place) : BattleEvent;

public sealed record SoldierLeft(int Soldier, string ExitId, bool WithCore) : BattleEvent;

public sealed record MissionEnded(Verdict Verdict) : BattleEvent;
