using System;
using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Interface;

// The whole contract between the battle and the interface: plain facts, already decided. Nothing here
// computes a rule. If a number is not in these records the interface does not show it, and a value the
// squad could not know must simply not be put in them: null means "do not show", never "unknown to you".
//
// Build a fresh HudState whenever anything changes and hand it to BattleHud.Show. The interface compares
// it with the last one and animates the difference. Times are in ticks (1 tick = 1 AP = a tenth of a second),
// places in world metres, chances and shares from 0 to 1.

/// <summary>What the player can do at the moment, which decides what is on the screen and what is live.</summary>
public enum HudPhase
{
    /// <summary>One of ours is up and waiting for an order.</summary>
    Orders,

    /// <summary>One of ours is up but an order is being carried out: everything stays, dimmed, and refuses input.</summary>
    Busy,

    /// <summary>Their turn, or the picture of it. The interface shows that it goes on and nothing of who or what.</summary>
    Others,

    /// <summary>An enemy's move is held while the player answers <see cref="HudState.Reaction"/>.</summary>
    Reaction,
}

public enum HudSide { Ours, Theirs }

public enum HudStance { Standing, Crouching }

public sealed record HudState
{
    public HudPhase Phase { get; init; } = HudPhase.Orders;

    public int Round { get; init; } = 1;

    // ---- Our turn and theirs, and the squad: what the screen is built on since 1 January 2027.

    /// <summary>
    /// Whose turn it is, also while <see cref="Phase"/> is Busy or Reaction. When it changes the interface itself lets "Your turn" or "Enemy turn" go over the
    /// screen: change it as the picture gets there and not as the rules do.
    /// </summary>
    public HudSide Turn { get; init; }

    /// <summary>All of ours, always the same and in the same order, whatever has become of them: a hand learns a place. F1 to F4 go by it.</summary>
    public IReadOnlyList<MemberView> Team { get; init; } = Array.Empty<MemberView>();

    /// <summary>The <see cref="MemberView.Id"/> of the one who is given orders. Null while nobody is.</summary>
    public string? Chosen { get; init; }

    /// <summary>Every enemy one of ours sees now, for the row of heads. Keep the order while they stay in sight; Tab goes through those with a chance.</summary>
    public IReadOnlyList<HeadView> Heads { get; init; } = Array.Empty<HeadView>();

    /// <summary>How many of ours can still do something worth doing. Not zero, and End turn asks once more before <see cref="BattleHud.EndTurnPressed"/> comes.</summary>
    public int CanAct { get; init; }

    /// <summary>Nobody of theirs is alerted as far as the squad knows. Going from true to false is the moment it ends, and is shown as one. Null shows nothing.</summary>
    public bool? Hidden { get; init; }

    /// <summary>What ended it, said with that moment: "Sentry 1 saw Reyes". Null when the squad cannot tell.</summary>
    public string? HiddenEndedBy { get; init; }

    // ---- The order under the pointer, and the rest.

    /// <summary>The soldier in the bottom left panel: ours who is up, or the last of ours to act while others do. Null hides the panel.</summary>
    /// <remarks>Of the game before 1 January 2027 and not drawn: goes with Going.cs.</remarks>
    public SoldierView? Soldier { get; init; }

    /// <summary>What the order under the cursor would cost him. Null when nothing is pointed at.</summary>
    public ApPreview? Preview { get; init; }

    /// <summary>The order of play from the one now acting onward, only units the squad knows of.</summary>
    /// <remarks>Of the game before 1 January 2027 and not drawn: goes with Going.cs.</remarks>
    public IReadOnlyList<TurnSlot> Order { get; init; } = Array.Empty<TurnSlot>();

    /// <summary>
    /// Whether to say others may act in between. Keep it on for as long as the squad cannot be sure it has found
    /// everyone; turning it off is itself information. The strip marks every gap alike, so it can give away no number and no place.
    /// </summary>
    /// <remarks>Of the game before 1 January 2027 and not drawn: goes with Going.cs.</remarks>
    public bool UnknownsMayAct { get; init; } = true;

    /// <summary>The action bar from left to right, at most nine; the first gets key 1. Leave refused ones in, with the reason.</summary>
    public IReadOnlyList<ActionView> Actions { get; init; } = Array.Empty<ActionView>();

    /// <summary>The <see cref="ActionView.Id"/> now selected. Null means the default, moving.</summary>
    public string? Selected { get; init; }

    /// <summary>What ending the turn now would bank for reactions, under the End turn button. Null hides the figure.</summary>
    /// <remarks>Of the game before 1 January 2027 and not drawn: goes with Going.cs.</remarks>
    public int? EndTurnBanks { get; init; }

    /// <summary>Ending the turn now goes on with the overwatch he was on.</summary>
    /// <remarks>Of the game before 1 January 2027 and not drawn: goes with Going.cs.</remarks>
    public bool EndTurnKeeps { get; init; }

    /// <summary>What ending the turn as he stands would leave him to: "Sentry 1 has you in his sights". Null draws nothing.</summary>
    /// <remarks>Of the game before 1 January 2027 and not drawn: goes with Going.cs.</remarks>
    public string? EndTurnDanger { get; init; }

    /// <summary>What goes on: "overwatch", "ambush". Given, it says so whether or not <see cref="EndTurnKeeps"/> is set.</summary>
    /// <remarks>Of the game before 1 January 2027 and not drawn: goes with Going.cs.</remarks>
    public string? EndTurnKeepsWhat { get; init; }

    /// <summary>The shot being lined up. Not null means "aiming": the target panel is open and the target's tag shows the chance.</summary>
    public TargetView? Target { get; init; }

    /// <summary>While a grenade is in hand and the cursor is on a place: what it would do there.</summary>
    public BlastView? Blast { get; init; }

    /// <summary>Where what he throws comes down, when it is seen with him. The card says then what the panel would, and the panel comes with Ctrl.</summary>
    public LandView? Lands { get; init; }

    /// <summary>The same for smoke.</summary>
    public SmokeView? Smoke { get; init; }

    /// <summary>The knife in hand: whom he goes for and how it stands.</summary>
    public KnifeView? Knife { get; init; }

    /// <summary>Gas in hand, and the cursor on a place.</summary>
    public GasView? Gas { get; init; }

    /// <summary>Whoever in view can still be stopped at something, the first to be through first.</summary>
    public IReadOnlyList<MomentView> Moments { get; init; } = Array.Empty<MomentView>();

    /// <summary>Set while his range is on the ground.</summary>
    public RangeView? Range { get; init; }

    /// <summary>The hex under the cursor, or null when the cursor is on nothing that can be walked to.</summary>
    public HexView? Hover { get; init; }

    public IReadOnlyList<EnemyTag> Enemies { get; init; } = Array.Empty<EnemyTag>();

    /// <summary>While he is moved by keys: the step the next press takes. </summary>
    /// <remarks>Of the game before 1 January 2027 and not drawn: goes with Going.cs.</remarks>
    public StepView? Step { get; init; }

    public IReadOnlyList<SquadTag> Squad { get; init; } = Array.Empty<SquadTag>();

    /// <summary>All of ours in the order of the squad, whatever has become of them, for the frames round their pictures.</summary>
    /// <remarks>Of the game before 1 January 2027 and not drawn: goes with Going.cs.</remarks>
    public IReadOnlyList<QuarterView> Quarters { get; init; } = Array.Empty<QuarterView>();

    public IReadOnlyList<MarkerView> Markers { get; init; } = Array.Empty<MarkerView>();

    public ReactionView? Reaction { get; init; }

    public MissionView? Mission { get; init; }
}

/// <summary>What one of ours has declared for their turn.</summary>
public enum Hold { None, Overwatch, Ambush }

/// <summary>One of ours at the lower left. What he carries is shown for the chosen one alone, so give it for all.</summary>
public sealed record MemberView
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string Role { get; init; } = "";
    public Texture2D? Portrait { get; init; }

    public int Hp { get; init; }
    public int HpMax { get; init; }
    public int Ap { get; init; }
    public int ApMax { get; init; } = 100;

    /// <summary>He has points for something. Without it his picture is dimmed.</summary>
    public bool CanAct { get; init; } = true;

    /// <summary>Somebody of theirs knows of him, as far as the squad can tell.</summary>
    public bool Seen { get; init; }
    public Hold Holds { get; init; }

    /// <summary>He holds it with the pistol.</summary>
    public bool WithPistol { get; init; }
    public bool Core { get; init; }
    public bool Down { get; init; }

    /// <summary>He is out of the place and safe.</summary>
    public bool Away { get; init; }
    public bool Crouching { get; init; }

    public WeaponView? Weapon { get; init; }
    public WeaponView? Pistol { get; init; }

    /// <summary>What is left of each. Null when he was given none at all.</summary>
    public int? Grenades { get; init; }
    public int? Smokes { get; init; }
    public int? Gases { get; init; }

    /// <summary>One short line more about the chosen one: "Long run: 20 AP fewer next turn".</summary>
    public string? Note { get; init; }
}

/// <summary>The three states of the design. In this order, for the colours: grey, yellow, red.</summary>
public enum Awareness { Unaware, Suspicious, Alerted }

/// <summary>One head in the row of targets: somebody of theirs in the squad's sight, and what the chosen one could do about him.</summary>
public sealed record HeadView
{
    /// <summary>The same as his <see cref="EnemyTag.Id"/>.</summary>
    public required string Id { get; init; }
    public required string Name { get; init; }
    public Texture2D? Portrait { get; init; }

    /// <summary>Of the shot that is chosen, or of the usual one. Null when the chosen man has none: then say why.</summary>
    public float? Chance { get; init; }

    /// <summary>"No line to him", "Out of range", "Not enough points". Shown on hovering.</summary>
    public string? WhyNot { get; init; }

    /// <summary>He has no cover from the chosen one.</summary>
    public bool Flanked { get; init; }
    public Awareness? Awareness { get; init; }
}

/// <summary>Everything about the soldier in the corner panel.</summary>
public sealed record SoldierView
{
    public required string Id { get; init; }
    public required string Name { get; init; }

    /// <summary>Leader, Scout, Gunner, Marksman; also picks the drawn stand-in when there is no <see cref="Portrait"/>.</summary>
    public required string Role { get; init; }

    /// <summary>About 256 px square, head and shoulders. Null draws a stand-in bust.</summary>
    public Texture2D? Portrait { get; init; }

    public int Ap { get; init; }
    public int ApMax { get; init; } = 100;

    /// <summary>AP in one stride, which is what one division of the bar stands for.</summary>
    public int ApPerStride { get; init; } = 5;

    /// <summary>What a stride costs him as he stands now, for the words: creeping costs more than walking.</summary>
    public double StrideCost { get; init; } = 5;

    /// <summary>What he lacks in this turn for having run far in his last, and what he will lack in his next for having run far in this.</summary>
    public int TiredBy { get; init; }
    public int TiresBy { get; init; }

    public int Hp { get; init; }
    public int HpMax { get; init; }
    public HudStance Stance { get; init; }
    public WeaponView? Weapon { get; init; }

    /// <summary>Grenades left. Null when he carries none at all.</summary>
    public int? Grenades { get; init; }

    /// <summary>Smoke grenades left. Null when he carries none at all.</summary>
    public int? Smokes { get; init; }

    /// <summary>Canisters of gas left. Null when he carries none at all.</summary>
    public int? Gases { get; init; }

    /// <summary>The silenced pistol. Null when he has none.</summary>
    public WeaponView? Pistol { get; init; }

    public bool Overwatch { get; init; }

    /// <summary>The arc held in degrees while on overwatch, or null.</summary>
    public int? OverwatchArc { get; init; }

    public bool AmbushSet { get; init; }

    /// <summary>He holds the arc or lies in wait with the pistol, and not with the rifle.</summary>
    public bool WithPistol { get; init; }
    public bool CarryingCore { get; init; }

    /// <summary>Whether they know about him, the same as on his <see cref="SquadTag"/>.</summary>
    public Notice Notice { get; init; }

    /// <summary>What to say of it, where the usual words would claim more than the squad knows.</summary>
    public string? NoticeWords { get; init; }
}

public enum WeaponFamily { Kinetic, Energy }

public sealed record WeaponView
{
    public required string Name { get; init; }
    public WeaponFamily Family { get; init; }

    /// <summary>Kinetic: rounds left and what a full magazine holds.</summary>
    public int Rounds { get; init; }
    public int Magazine { get; init; }

    /// <summary>Kinetic: full magazines left besides, or null when that is not counted.</summary>
    public int? Spare { get; init; }

    /// <summary>Energy: 0 cold, 1 locked until cooled.</summary>
    public float Heat { get; init; }

    /// <summary>Energy: shots before it locks, or null.</summary>
    public int? ShotsUntilHot { get; init; }
}

/// <summary>What an order under the cursor would do to the points.</summary>
/// <param name="Spend">AP it costs. More than he has is drawn in red.</param>
/// <param name="Banked">AP that would go into the bank if the turn ended after it.</param>
public sealed record ApPreview(int Spend, int Banked);

/// <summary>One place in the turn order.</summary>
public sealed record TurnSlot
{
    public required string Id { get; init; }

    private readonly string? _key;

    /// <summary>What he goes by in the row from first to last, where <see cref="Id"/> changes once he is found. The same as that if not set.</summary>
    public string Key { get => _key ?? Id; init => _key = value; }
    public required string Name { get; init; }
    public string Role { get; init; } = "";
    public HudSide Side { get; init; }
    public Texture2D? Portrait { get; init; }

    /// <summary>Somebody known to be there but not made out: drawn as a question mark. Do not use it for those the squad has never noticed.</summary>
    public bool ShapeOnly { get; init; }

    /// <summary>One nobody of ours has found yet. He has his place in the order and that is all: no name, no post, no hint of where. A dim plain mark.</summary>
    public bool Unfound { get; init; }

    /// <summary>
    /// He is out of it. Set it when the picture has shown it, which for one the squad sees is when the body lies on the ground, and leave the slot out or in
    /// afterwards as is easier: the strip strikes him out, folds him away and never brings him back.
    /// </summary>
    public bool Down { get; init; }

    /// <summary>
    /// Two or three characters small on the picture, "S3" for Sentry 3: several kinds share a picture, so a number alone would not tell
    /// them apart. Null draws nothing.
    /// </summary>
    public string? Mark { get; init; }

    /// <summary>The number alone, used where there is no <see cref="Mark"/>.</summary>
    public int? Number { get; init; }

    /// <summary>His state of mind when we know it, for a dot under the portrait. Null otherwise.</summary>
    public Mind? Mind { get; init; }

    /// <summary>
    /// The one acting now: drawn large. Set it on the first slot, or on none when whoever is acting is not known to the squad;
    /// the strip then starts with the next one it does know. While one of ours is up the first slot is taken as acting anyway.
    /// </summary>
    public bool Acting { get; init; }

    /// <summary>True for the first slot of the next round: a round mark is drawn before it.</summary>
    public bool StartsRound { get; init; }

    /// <summary>Ours only: holding overwatch or an ambush.</summary>
    public bool Holding { get; init; }
}

/// <summary>What an action is, which gives it its icon and its letter key.</summary>
public enum ActionKind
{
    Move, SnapShot, StandardShot, AimedShot, Burst, Overwatch, Ambush, Crouch, Stand, Reload, Cool, Grenade,
    Use, Door, TakeCore, Turn, Hide, CallIn, Shout, HoldFire, Melee, Leave, Smoke, Knife, Pistol, Gas,
}

public sealed record ActionView
{
    /// <summary>The caller's own name for it; comes back in <see cref="BattleHud.ActionChosen"/>.</summary>
    public required string Id { get; init; }
    public required ActionKind Kind { get; init; }
    public required string Name { get; init; }

    /// <summary>AP, or null when it depends on where (a move) or is nothing.</summary>
    public int? Cost { get; init; }

    /// <summary>For a shot when there is a target to think of; null otherwise.</summary>
    public float? Chance { get; init; }

    /// <summary>Why it cannot be done now ("no target in view"). Not null greys the button.</summary>
    public string? Refusal { get; init; }

    /// <summary>One plain sentence saying what it does, for the tooltip.</summary>
    public string? Detail { get; init; }

    /// <summary>What doing it would run into: "Sentry 1 has you in his sights". Marked on the button, and said before the detail.</summary>
    public string? Danger { get; init; }

    /// <summary>The ways it can be done that its own key goes through, in that order, and the one that is on. They stand beside the name.</summary>
    public IReadOnlyList<string> Paces { get; init; } = Array.Empty<string>();
    public string? Pace { get; init; }

    /// <summary>A small count on the corner: grenades left, rounds used by a burst.</summary>
    public string? Badge { get; init; }
}

public sealed record TargetView
{
    /// <summary>The <see cref="EnemyTag.Id"/> aimed at.</summary>
    public required string Id { get; init; }
    public required string Name { get; init; }

    /// <summary>He has no cover from the shooter: said in yellow under his name.</summary>
    public bool Flanked { get; init; }

    /// <summary>How the shot is taken: "Aimed shot".</summary>
    public required string Mode { get; init; }
    public int Cost { get; init; }
    public float Chance { get; init; }

    /// <summary>Why it is nothing, beside a chance of 0: "The energy fence stops it". It stands where the damage would.</summary>
    public string? WhyNot { get; init; }

    /// <summary>For a burst, the chance of each round in turn, the first the same as <see cref="Chance"/>; they climb and go wider. Empty for a single shot.</summary>
    public IReadOnlyList<float> Rounds { get; init; } = Array.Empty<float>();

    /// <summary>The sum the chance comes from, the weapon first, as the rules give it: "Standard 77, Half cover -20, Height +10". At most six.</summary>
    public IReadOnlyList<ChanceReason> Reasons { get; init; } = Array.Empty<ChanceReason>();
    public int DamageMin { get; init; }
    public int DamageMax { get; init; }

    /// <summary>His hit points as far as we know them; null when we do not.</summary>
    public int? Hp { get; init; }
    public int? HpMax { get; init; }

    /// <summary>The fewest hits that put him down, every one doing the most it can; null hides the line.</summary>
    public int? HitsToDrop { get; init; }

    /// <summary>The most it can take, every one doing the least. Null or the same number says a single figure.</summary>
    public int? HitsToDropAtWorst { get; init; }

    /// <summary>A hit puts him down, and why, in place of how many it takes: "One hit is enough: he suspects nothing".</summary>
    public string? Drops { get; init; }

    /// <summary>Whom of ours it may hit, by name and how likely: "May hit Reyes 35%". Null hides the line. And whether it is likely enough for red.</summary>
    public string? Mates { get; init; }
    public bool MatesGrave { get; init; }

    /// <summary>Metres to which a quiet shot is heard, drawn on the ground. Null or 0 for one that everybody hears.</summary>
    public float? Heard { get; init; }

    /// <summary>For a quiet shot, who of those known would notice; it takes the place of <see cref="GivesAway"/>.</summary>
    public StirView? Stir { get; init; }

    /// <summary>Whether it lands before he is through with what he is about. Null when he is about nothing.</summary>
    public bool? InTime { get; init; }

    /// <summary>What firing gives away, worst first: "Heard by everyone".</summary>
    public IReadOnlyList<GivesAway> GivesAway { get; init; } = Array.Empty<GivesAway>();

    /// <summary>Why the shot is refused ("behind the wall"). The panel then shows this instead of a chance.</summary>
    public string? Refusal { get; init; }

    /// <summary>Which of how many targets Tab goes round, from 1. Zero hides it.</summary>
    public int Index { get; init; }
    public int Count { get; init; }
}

/// <param name="Label">"Range 18 m", "Low wall", "Crouching", "Aimed".</param>
/// <param name="Points">What it does to the chance in points of a hundred: +15, -30. Null when it only says something.</param>
public sealed record ChanceReason(string Label, int? Points = null);

public enum GiveawayKind { Quiet, Noise, Light }

/// <param name="Text">"Heard by everyone", "Beam seen from here".</param>
/// <param name="Bad">Drawn as a warning rather than a note.</param>
public sealed record GivesAway(GiveawayKind Kind, string Text, bool Bad);

public sealed record HexView
{
    /// <summary>The centre of the hex on the ground.</summary>
    public required Vector3 At { get; init; }

    /// <summary>AP to walk there, or null when he cannot.</summary>
    public int? Cost { get; init; }

    /// <summary>What he would have left there, and whether that is enough for a standard shot.</summary>
    public int? Left { get; init; }
    public bool StillFires { get; init; }
    public int Strides { get; init; }

    /// <summary>What a click does here if it is not to walk: "Open door". It stands where the strides do.</summary>
    public string? Does { get; init; }

    /// <summary>What it is good for, over what it costs: "Kills the siren and the lamps".</summary>
    public string? Gain { get; init; }

    /// <summary>
    /// The corners in the world of the thing <see cref="Does"/> is about: a door, the core, a switch. It is outlined as they lie on the
    /// screen, whatever stands before it, and a thin line joins it to the card. Any number of points; the eight of a box will do.
    /// </summary>
    public IReadOnlyList<Vector3> Thing { get; init; } = Array.Empty<Vector3>();

    /// <summary>AP that would be banked if the turn ended there.</summary>
    public int? Banked { get; init; }

    /// <summary>How many known enemies there are to have cover from, and from how many of them this hex gives it.</summary>
    public int KnownEnemies { get; init; }
    public int CoveredFrom { get; init; }
    public CoverGrade Cover { get; init; }

    /// <summary>How many of the known enemies could see him there.</summary>
    public int SeenBy { get; init; }

    /// <summary>Which ones, by <see cref="EnemyTag.Id"/>: a line goes from the hex to each and their badges light. Empty draws none.</summary>
    public IReadOnlyList<string> Watchers { get; init; } = Array.Empty<string>();

    /// <summary>Why he cannot go there at all this turn, in the place of the price: "Too far by 23 points". Null leaves "Cannot go there".</summary>
    public string? WhyNot { get; init; }

    /// <summary>And which way it would be: "The way goes round by the fence".</summary>
    public string? Way { get; init; }

    /// <summary>With something to throw in hand: whether the throw would clear from there, and what is said of it.</summary>
    public (string Words, bool Clears)? Throw { get; init; }

    /// <summary>What he pays for the way only later: "Long run: 20 AP fewer next turn".</summary>
    public string? Tires { get; init; }

    /// <summary>Why he cannot go, or a warning worth a line ("in his overwatch arc"). Null for neither.</summary>
    public string? Note { get; init; }

    /// <summary>What else the move would risk, a line each: seen on the way, too little left to react.</summary>
    public IReadOnlyList<string> Risks { get; init; } = Array.Empty<string>();

    /// <summary>Who might see him, on the way or there, but only if something holds that the squad cannot know. Quieter than what is known, and not counted in <see cref="SeenBy"/>.</summary>
    public IReadOnlyList<PerhapsSeen> Perhaps { get; init; } = Array.Empty<PerhapsSeen>();

    /// <summary>What he could look past from there without stepping out: "Can lean out round the corner". Null where there is nothing.</summary>
    public string? Leans { get; init; }

    /// <summary>The best shot he would have from there. Null says nothing of shots.</summary>
    public ShotFrom? Shot { get; init; }
}

/// <param name="At">Whom, as it stands in a sentence: "sentry 2".</param>
/// <param name="Note">Smaller, behind it: "glass first", "must turn, 7". With a chance of 0 it is the whole line: "No shot: the energy fence stops it".</param>
public sealed record ShotFrom(float Chance, string At, string? Note = null);

/// <param name="Words">Who and on what condition: "Sentry, if he is looking this way", "Tower watch, if still there".</param>
/// <param name="Id">His <see cref="EnemyTag.Id"/>, for a faint line to him. Null when he has no tag.</param>
public sealed record PerhapsSeen(string Words, string? Id = null);

public enum CoverGrade { None, Low, High }

/// <summary>How much the squad knows about an enemy. Each step includes the ones before.</summary>
public enum Knowledge
{
    /// <summary>Somebody is there.</summary>
    Shape,

    /// <summary>He is one of theirs.</summary>
    Hostile,

    /// <summary>And what he is doing: fill <see cref="EnemyTag.Doing"/>.</summary>
    Doing,

    /// <summary>And what he knows of us: fill <see cref="EnemyTag.Mind"/> and <see cref="EnemyTag.Sureness"/>.</summary>
    Mind,
}

/// <summary>What an enemy knows of us, the rungs of the design in the order they get worse.</summary>
public enum Mind { Unaware, Suspicious, Searching, Alerted, KnowsWhere }

public sealed record EnemyTag
{
    public required string Id { get; init; }

    /// <summary>The top of his head. If <see cref="BattleHud.Locate"/> is set it is asked first, so tags follow a walking figure.</summary>
    public required Vector3 At { get; init; }

    /// <summary>Where he stands, for what is measured along the ground.</summary>
    public Vector3? Feet { get; init; }
    public Knowledge Knowledge { get; init; }

    /// <summary>"Sentry", "Officer". Shown from <see cref="Knowledge.Hostile"/> up.</summary>
    public string Name { get; init; } = "Hostile";

    /// <summary>Two or three words: "On patrol", "Off duty", "Taking cover". Shown from <see cref="Knowledge.Doing"/> up.</summary>
    public string? Doing { get; init; }

    /// <summary>Set only when we know his mind.</summary>
    public Mind? Mind { get; init; }

    /// <summary>How far he is towards knowing where one of us is, 0 to 1: the fill of the badge. Never shown as a number.</summary>
    public float Sureness { get; init; }

    /// <summary>The soldier he has noticed, by <see cref="SquadTag.Id"/>, when known.</summary>
    public string? Noticed { get; init; }

    /// <summary>False when only a squadmate sees him: the tag is drawn lighter, like the outline of the figure.</summary>
    public bool SeenByActive { get; init; } = true;

    /// <summary>Known to hold an overwatch arc.</summary>
    public bool Overwatch { get; init; }

    /// <summary>His health as a share when it can be told; null draws none.</summary>
    public float? Health { get; init; }

    /// <summary>The true figures, for one of theirs in sight. Drawn as pips.</summary>
    public int? Hp { get; init; }
    public int? HpMax { get; init; }

    /// <summary>Which of the three states he is in, when the squad can see it: what he knows is shown over his head.</summary>
    public Awareness? Awareness { get; init; }
}

/// <summary>Whether a soldier of ours has been noticed, as far as the squad knows.</summary>
public enum Notice
{
    /// <summary>No known enemy has a view of him.</summary>
    Hidden,

    /// <summary>In somebody's view, and nobody has noticed yet as far as we know.</summary>
    Exposed,

    /// <summary>Somebody suspects or is looking for him.</summary>
    Suspected,

    /// <summary>Somebody knows where he is.</summary>
    Noticed,
}

public sealed record SquadTag
{
    public required string Id { get; init; }
    public required Vector3 At { get; init; }
    public Vector3? Feet { get; init; }
    public required string Name { get; init; }
    public int Hp { get; init; }
    public int HpMax { get; init; }
    public bool Active { get; init; }
    public bool Down { get; init; }
    public Notice Notice { get; init; }

    /// <summary>The known enemies behind <see cref="Notice"/>: how many is shown on the tag, and lines go to them when it is pointed at.</summary>
    public IReadOnlyList<string> By { get; init; } = Array.Empty<string>();
    public bool Overwatch { get; init; }
    public bool AmbushSet { get; init; }

    /// <summary>As in <see cref="SoldierView.WithPistol"/>.</summary>
    public bool WithPistol { get; init; }
    public bool CarryingCore { get; init; }

    /// <summary>He has had his shot out of turn and gets no other before his own next turn.</summary>
    public bool ShotOut { get; init; }
}

public enum MarkerKind
{
    /// <summary>Something was heard: a place blurred by <see cref="MarkerView.Radius"/>.</summary>
    Sound,

    /// <summary>Something moved, not made out.</summary>
    Movement,

    /// <summary>
    /// An enemy known by name and not in sight, at the best place known. The interface writes over him who he is and how old the news is; the
    /// figure on the ground, and the ring round it, belong to the marks.
    /// </summary>
    LastSeen,

    /// <summary>Where an enemy believes one of ours is.</summary>
    ThinksHere,

    /// <summary>What the mission wants.</summary>
    Objective,

    /// <summary>A way out.</summary>
    Exit,

    /// <summary>Where the relief comes in.</summary>
    Relief,
}

public sealed record MarkerView
{
    /// <summary>What it marks lies there to be seen, and the sign belongs on it; not in the air above, from where nobody can tell where it is.</summary>
    public bool OnGround { get; init; }

    public required string Id { get; init; }
    public required MarkerKind Kind { get; init; }

    /// <summary>For somebody not in sight: he is thought to be crouching.</summary>
    public bool Crouched { get; init; }

    /// <summary>The place on the ground.</summary>
    public required Vector3 At { get; init; }

    /// <summary>Metres it may be out by, drawn as a ring on the ground. Zero draws none.</summary>
    public float Radius { get; init; }

    /// <summary>"Footsteps", "Shot", "Sentry". For <see cref="MarkerKind.ThinksHere"/>, whose belief it is.</summary>
    public string Label { get; init; } = "";

    /// <summary>Rounds old. 0 is this round.</summary>
    public int Age { get; init; }

    /// <summary>For <see cref="MarkerKind.LastSeen"/>: how the last news of him came, as it stands before "2 rounds ago": "seen", "heard", "fired".</summary>
    public string News { get; init; } = "seen";

    /// <summary>For <see cref="MarkerKind.LastSeen"/>: his health as it was when he was last seen, 0 to 1. Null says nothing about it.</summary>
    public float? Health { get; init; }

    /// <summary>1 fresh, towards 0 as it goes stale; the marker fades with it.</summary>
    public float Freshness { get; init; } = 1f;

    /// <summary>For <see cref="MarkerKind.ThinksHere"/>: whose belief, by <see cref="EnemyTag.Id"/>. A thin line joins the two.</summary>
    public string? Whose { get; init; }

    /// <summary>For <see cref="MarkerKind.ThinksHere"/>: right about it, so it is a danger; wrong, so it is a chance.</summary>
    public bool Right { get; init; }
}

/// <summary>One of ours may act during somebody's move. The move is committed and held.</summary>
public sealed record ReactionView
{
    /// <summary>Who may act.</summary>
    public required string ReactorId { get; init; }
    public required string ReactorName { get; init; }
    public string ReactorRole { get; init; } = "";
    public Texture2D? ReactorPortrait { get; init; }

    /// <summary>AP he has for it.</summary>
    public int Bank { get; init; }

    /// <summary>If he fires now he fires no more before his own next turn.</summary>
    public bool OneShot { get; init; }

    /// <summary>How he comes to have the chance: "Overwatch", "Surprise", "Ambush".</summary>
    public required string Why { get; init; }

    public required string MoverId { get; init; }
    public required string MoverName { get; init; }

    /// <summary>What he is doing, in a few words: "Running for the generator".</summary>
    public string MoverDoing { get; init; } = "";

    /// <summary>How long his whole move takes from now.</summary>
    public int MoveTicks { get; init; }

    /// <summary>His move in stretches of how well the reactor would see him, in order, end to end.</summary>
    public IReadOnlyList<MoveSpan> Spans { get; init; } = Array.Empty<MoveSpan>();

    /// <summary>What can be done, soonest first, without holding fire, which the interface always offers itself. At most five.</summary>
    public IReadOnlyList<ReactionOption> Options { get; init; } = Array.Empty<ReactionOption>();
}

public enum Exposure { Open, Partly, Hidden }

/// <param name="Label">"In the open", "Behind the wall"; shown when the stretch is long enough to hold it.</param>
public sealed record MoveSpan(int From, int To, Exposure Exposure, string Label);

public enum Verdict { Good, Doubtful, Bad, Neutral }

public sealed record ReactionOption
{
    /// <summary>Comes back in <see cref="BattleHud.ReactionAnswered"/>.</summary>
    public required string Id { get; init; }
    public required ActionKind Kind { get; init; }
    public required string Name { get; init; }
    public int Cost { get; init; }

    /// <summary>The tick it begins, after any beat of surprise, and the tick it lands.</summary>
    public int Starts { get; init; }
    public int Lands { get; init; }

    /// <summary>The chance at the moment it lands; null for what is not a shot.</summary>
    public float? Chance { get; init; }

    /// <summary>What comes of it, in a few words: "Hits him in the open", "Behind the wall by then".</summary>
    public required string Outcome { get; init; }
    public Verdict Verdict { get; init; } = Verdict.Neutral;

    /// <summary>Exactly one may be suggested; Space takes it. None suggested means Space holds fire.</summary>
    public bool Suggested { get; init; }

    /// <summary>Why it is no use or not to be had ("behind the wall by then"). Not null greys the row and takes its key away.</summary>
    public string? Refusal { get; init; }

    /// <summary>Where the mover will be when it lands, on the ground, so the map can show it too.</summary>
    public Vector3? LandsAt { get; init; }
}

public sealed record MissionView
{
    public required string Title { get; init; }

    /// <summary>The one thing to do now: "Take the data core from the main building".</summary>
    public required string Objective { get; init; }

    /// <summary>A second line: "Then out by the gate, the fence gap or the landing pad".</summary>
    public string? Next { get; init; }

    public bool AlarmRaised { get; init; }

    /// <summary>Rounds until the relief team arrives, when the squad knows; 0 is "here". Null shows nothing.</summary>
    public int? ReliefIn { get; init; }

    /// <summary>Which way they come, to follow a comma: "by the south road".</summary>
    public string? ReliefFrom { get; init; }
}

// Things that happen once are not state. They are said to the interface as they happen, through BattleHud.Announce,
// Pop and AddLog, and it lets them go by itself.

public enum BannerKind
{
    /// <summary>New round, our turn: small and cyan.</summary>
    Quiet,

    /// <summary>Somebody's found, a reaction: amber.</summary>
    Alert,

    /// <summary>Alarm, man down: red.</summary>
    Grave,
}

/// <param name="Title">"CONTACT", "ALARM RAISED".</param>
/// <param name="Line">One short line below, or null.</param>
public sealed record Banner(string Title, string? Line = null, BannerKind Kind = BannerKind.Quiet);

public enum ExchangeResult { Pending, Miss, Hit, Down }

/// <summary>One man's fire at another, through BattleHud.ShowExchange and, when it is known what came of it, UpdateExchange.</summary>
/// <param name="Shooter">"Trooper", or "Somebody unseen": then leave the portrait out, and a shape stands for him.</param>
/// <param name="How">"Overwatch, burst of 3".</param>
/// <param name="Result">"1 of 3 hit, 13 damage", "Missed". Short: it is written large. Not shown while pending.</param>
/// <param name="TargetOurs">Only for a shot at one's own side; otherwise he is on the other one.</param>
public sealed record Exchange(string Shooter, Texture2D? ShooterPortrait, bool ShooterOurs, string Target, Texture2D? TargetPortrait, string How, string Result, ExchangeResult Outcome, bool? TargetOurs = null)
{
    /// <summary>Where he stands who fired, at his chest. Only for one the squad sees: of anybody else say <see cref="CameFrom"/> and nothing more.</summary>
    public Vector3? ShooterAt { get; init; }

    /// <summary>
    /// Where the one is who was fired at, or what the round hit when he is out of sight. Null for a round from somebody unseen that hit nothing: it ends in the air
    /// on its own line, and that place and the man it passed would lead to whoever fired.
    /// </summary>
    public Vector3? TargetAt { get; init; }

    /// <summary>For somebody unseen: which of the eight winds the shot came from, as a bearing. Never finer: the round's own line would lead straight to him.</summary>
    public float? CameFrom { get; init; }
}

public enum PopKind { Damage, Miss, Heal, Note, Killed }

public enum LogKind { Plain, Ours, Theirs, Warning }

public sealed record LogLine(string Text, LogKind Kind = LogKind.Plain);

/// <summary>The screen before the mission.</summary>
public sealed record BriefingView
{
    public required string Title { get; init; }

    /// <summary>"Raid". Small, over the title.</summary>
    public string Kind { get; init; } = "";
    public required string Place { get; init; }

    /// <summary>Two or three sentences.</summary>
    public required string Situation { get; init; }
    public IReadOnlyList<string> Objectives { get; init; } = Array.Empty<string>();

    /// <summary>One of them is always chosen when they have an <see cref="WayIn.Id"/>; a choice raises <see cref="BattleHud.WayChosen"/>.</summary>
    public IReadOnlyList<WayIn> WaysIn { get; init; } = Array.Empty<WayIn>();

    /// <summary>The one chosen when the page opens, by id; the first when it is not given.</summary>
    public string? Way { get; init; }
    public IReadOnlyList<SquadMember> Squad { get; init; } = Array.Empty<SquadMember>();

    /// <summary>What is known of the other side: "Two on the gate", "One in the tower".</summary>
    public IReadOnlyList<string> Opposition { get; init; } = Array.Empty<string>();
    public PlanMap? Plan { get; init; }

    /// <summary>A picture to stand behind the page until the place itself is there, by its file.</summary>
    public string? Behind { get; init; }

    /// <summary>Asked beside the Begin button, such as how hard it is to be. One or two; a change raises <see cref="BattleHud.OptionChanged"/>.</summary>
    public IReadOnlyList<OptionView> Choices { get; init; } = Array.Empty<OptionView>();
}

/// <param name="Mark">The letter it has on the plan, "A", and the key that chooses it.</param>
/// <param name="Note">Under its name in the list: what it is like, in half a dozen words.</param>
/// <param name="Id">"gate". Without it the row only informs and cannot be chosen.</param>
/// <param name="Bargain">One line shown while it is chosen: what it gives and what it costs.</param>
/// <param name="Route">World X and Z from where the squad starts, through the way in, to the objective. Drawn while it is chosen; its first point is marked as the start.</param>
public sealed record WayIn(string Mark, string Name, string Note, string? Id = null, string Bargain = "", IReadOnlyList<Vector2>? Route = null)
{
    /// <summary>How hard it is, 1 to 3, as so many bars at the end of its row. Null draws nothing.</summary>
    public int? Grade { get; init; }

    /// <summary>The same in a word or three, before the bars: "Hardest".</summary>
    public string? GradeWord { get; init; }
}

/// <param name="Role">Said once for all of them where it is the same for all: "Trainee" makes "Four trainees".</param>
/// <param name="Portrait">Head and shoulders. The page takes most of the colour out of it.</param>
public sealed record SquadMember(string Name, string Role, string Weapon, Texture2D? Portrait = null)
{
    /// <summary>What he carries besides, to follow a comma: "a grenade and a smoke grenade each". Said only when it is the same for all.</summary>
    public string Kit { get; init; } = "";

    /// <summary>What sets him apart where the role does not: "leading". Empty for nothing.</summary>
    public string Note { get; init; } = "";
}

public enum PlanKind { Building, Room, Wall, Fence, Road, Pad, Ground, Water, Prop }

/// <summary>One shape on the plan, in world metres looked down on: X is right, Y is the world's Z and goes down the page.</summary>
/// <param name="Closed">Filled area, or an open line such as a fence.</param>
public sealed record PlanShape(PlanKind Kind, IReadOnlyList<Vector2> Points, bool Closed = true, string? Label = null);

/// <remarks>A way in is joined to its row by its letter. A Start is left out while a chosen way draws its own.</remarks>
public enum PlanMarkKind { WayIn, Objective, Start, Exit, Enemy }

public sealed record PlanMark(PlanMarkKind Kind, Vector2 At, string Label);

/// <param name="Bounds">The part of the world to fit in the frame.</param>
public sealed record PlanMap(Rect2 Bounds, IReadOnlyList<PlanShape> Shapes, IReadOnlyList<PlanMark> Marks)
{
    /// <summary>A picture of the place from straight above, by its file, and what of the ground is on it.</summary>
    public (string File, Rect2 Of)? Photo { get; init; }
}

public enum Outcome { Won, Lost, Abandoned }

/// <summary>The screen after it.</summary>
public sealed record DebriefView
{
    public required Outcome Outcome { get; init; }

    /// <summary>"Core taken". The large words.</summary>
    public required string Verdict { get; init; }

    /// <summary>A sentence or two on how it went.</summary>
    public string Summary { get; init; } = "";
    public IReadOnlyList<DebriefSoldier> Squad { get; init; } = Array.Empty<DebriefSoldier>();

    /// <summary>"Rounds" "9". At most eight.</summary>
    public IReadOnlyList<Statistic> Statistics { get; init; } = Array.Empty<Statistic>();

    /// <summary>What the other side knew and did, for the page behind "What they knew". Empty leaves the button out.</summary>
    public IReadOnlyList<AccountRound> Account { get; init; } = Array.Empty<AccountRound>();
}

/// <param name="Headline">The round in a few words: "The patrol hears something". It has to fit one line.</param>
public sealed record AccountRound(int Round, string Headline, IReadOnlyList<AccountLine> Lines);

/// <param name="Words">What he did, without his name: "going to look by the generators".</param>
public sealed record AccountLine(string Who, string Words, AccountMood Mood);

/// <summary>How it stood with him, in the colours and signs of the badges in the battle.</summary>
public enum AccountMood { Calm, Uneasy, Searching, Fighting, Down }

public sealed record DebriefSoldier(string Name, string Role, bool Alive, int Hp, int HpMax, int Shots, int Hits, int Downed, Texture2D? Portrait = null);

public sealed record Statistic(string Label, string Value);

public enum OptionKind { Toggle, Slider, Choice }

/// <summary>One line on the options page. The caller owns what it means; see <see cref="BattleHud.Options"/>.</summary>
/// <param name="Value">0 or 1 for a toggle, 0 to 1 for a slider, the index for a choice.</param>
/// <param name="Details">For a toggle or a choice: a line for each value, shown in place of <paramref name="Detail"/>.</param>
public sealed record OptionView(string Id, string Name, OptionKind Kind, float Value, IReadOnlyList<string>? Choices = null, string? Detail = null, IReadOnlyList<string>? Details = null)
{
    /// <summary>The line to show for the value it has.</summary>
    public string? Said => Details is { } all && Mathf.RoundToInt(Value) is var at && at >= 0 && at < all.Count ? all[at] : Detail;
}

/// <summary>What the range on the ground is of.</summary>
/// <param name="What">The shot and from where: "Standard shot from the end of the move".</param>
/// <param name="Bands">Each colour and what it says, the best first.</param>
public sealed record RangeView(string What, IReadOnlyList<(Color Colour, string Words)> Bands);
