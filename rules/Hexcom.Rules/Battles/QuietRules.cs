namespace Hexcom.Rules.Battles;

/// <summary>
/// Putting somebody out of it without the whole station hearing. All on trial, and each with a switch of its own: with a switch off nobody has the thing,
/// and what it did is as it was before.
/// </summary>
public sealed record QuietRules
{
    // ---- the knife ----

    public bool Knife { get; init; } = true;

    /// <summary>What it costs, turning to him included.</summary>
    public double KnifeAp { get; init; } = 25;

    /// <summary>How near he must be: the next hex and no further, on ground of about the same height.</summary>
    public double KnifeReach { get; init; } = 1.2;

    public double KnifeStep { get; init; } = 0.7;

    /// <summary>From how far off he may go for him in one with the last step, at the price of the step: the next hex but one.</summary>
    public double KnifeStepIn { get; init; } = 2.1;

    /// <summary>How far the struggle is heard, and the man going down.</summary>
    public double Struggle { get; init; } = 3.5;

    public double Fall { get; init; } = 6;

    /// <summary>The chance against somebody on his toes from behind him, from the side, and in front while he still stares.</summary>
    public double FromBehind { get; init; } = 0.75;

    public double FromTheSide { get; init; } = 0.55;
    public double WhileHeStares { get; init; } = 0.5;

    // ---- the quiet pistol ----

    public bool Pistol { get; init; } = true;

    /// <summary>Taking the other weapon in hand. A shot with it has this in its price.</summary>
    public double Draw { get; init; } = 5;

    /// <summary>
    /// How many times its damage an aimed shot does to somebody who suspects nothing, out to <see cref="DeadlyMetres"/>: he stands still and it goes where it
    /// is meant to. Enough to put an ordinary man down.
    /// </summary>
    public double Unsuspecting { get; init; } = 3.2;

    public double DeadlyMetres { get; init; } = 12;

    /// <summary>
    /// The same for any shot with it at somebody who is not ready for it: he has just come face to face with one of them and is not through with staring
    /// and what he does about it, or he has heard a door and has not made anybody out. Across a room he has not begun to look for cover.
    /// </summary>
    public double UnreadyMetres { get; init; } = 8;

    // ---- gas ----

    public bool Gas { get; init; } = true;

    public double GasAp { get; init; } = 30;

    /// <summary>How far it spreads in the open, and at most indoors.</summary>
    public double GasOutdoors { get; init; } = 2.5;

    public double GasIndoors { get; init; } = 8;

    /// <summary>The floor it fills indoors, square metres: a room and the one behind an open door, or two rooms' worth of passage.</summary>
    public double GasFloor { get; init; } = 60;

    public double GasHeight { get; init; } = 2.6;

    /// <summary>Rounds it stands in a closed room, the one it was thrown in included.</summary>
    public int GasRounds { get; init; } = 3;

    /// <summary>The same with a door or a broken window open on it.</summary>
    public int GasRoundsOpen { get; init; } = 2;

    public double CanisterHeard { get; init; } = 8;

    /// <summary>How far coughing is heard.</summary>
    public double CoughHeard { get; init; } = 8;

    /// <summary>What is left of a turn to somebody who can hardly breathe, and of what his eyes are worth.</summary>
    public int CoughingAp { get; init; } = 50;

    public double CoughingEyes { get; init; } = 0.3;

    // ---- the moment of being seen ----

    public bool Moment { get; init; } = true;

    /// <summary>
    /// Ticks somebody who had no idea of anybody stares, or fumbles for his rifle, before he begins to do anything about it out of turn. Everybody else loses
    /// <see cref="ReactionRules.SurpriseDelay"/>.
    /// </summary>
    public int Stares { get; init; } = 20;

    /// <summary>
    /// Ticks it takes one of the garrison to get his handset off his belt and say it, if one of the squad has him in view and so could stop him. It costs no more points than before.
    /// The squad wear theirs on their heads.
    /// </summary>
    public int CallTakes { get; init; } = 25;

    /// <summary>The same for the alarm: the cover, the lever, and holding it down.</summary>
    public int AlarmTakes { get; init; } = 30;

    // ---- the man who is missed ----

    /// <summary>
    /// The officer may call round by radio, and whoever can still speak answers. When he does it, and what he makes of somebody who does not, is for his mind:
    /// <see cref="Minds.MindModel.CallRoundEvery"/>.
    /// </summary>
    public bool RollCall { get; init; } = true;

    /// <summary>How far the squad hears what comes out of a handset on somebody's belt, his who no longer answers it as well.</summary>
    public double HandsetHeard { get; init; } = 8;

    // ---- what the squad is told ----

    /// <summary>They hear a man go down whom they cannot see, within <see cref="Fall"/>: after gas through a door it is all there is to go by.</summary>
    public bool TellsOfFalls { get; init; } = true;

    /// <summary>The plan for opening a door says so if he would have too little left after it to fire at whoever stands behind.</summary>
    public bool WarnsAtDoors { get; init; } = true;
}
