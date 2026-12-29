using Godot;

namespace Hexcom.Game.Fx;

/// <summary>Everything that can be heard once. Shots have a call of their own, <see cref="Sound.Shot"/>, for they are the sound of the place as much as of the gun.</summary>
public enum Cue
{
    // Hands and weapons.
    Reload, Cooling, DryFire, CaseDrop, GrenadeThrow, Grenade, SmokePop, Ricochet, RoundPassing,

    // What is hit.
    HitConcrete, HitMetal, HitDirt, HitGlass, HitBody, HitArmour, HitField, HitWood, GlassBreak,

    // Feet and bodies.
    StepDirt, StepConcrete, StepMetal, CrouchStep, BodyFall, Vault, Webbing, Hurt, HurtLast,

    // Done so that nobody hears it. A knife is over at once if he had no idea, and a struggle if he had.
    Knife, Struggle, LaidDown, GasPop, Cough, Holster,

    // One of theirs has seen somebody: he catches his breath, he takes the set from his belt, and is stopped in the middle of a word or with his hand on the alarm.
    Gasp, CallBegun, CallCut, Lever,

    // And when nobody has seen anybody: the officer goes round on the radio, somebody is missed, somebody is sent to look.
    RollCall, RollCallMissed, GoAndSee,

    // The place.
    DoorOpen, DoorShut, AlarmPanel, RadioOurs, RadioTheirs, RadioKey, Shout, DropShip, DataCore, Sheet, ChainLink,

    // The interface: one worn switch, and nothing else.
    Tick,
}

/// <summary>What of a falling man touches the ground.</summary>
public enum Part { Knees, Trunk, Limb, Gun }

/// <summary>Everything that goes on until it is told to stop.</summary>
public enum Loop { Wind, Grass, Generator, AlarmSiren, FieldHum, DropShipIdle }

/// <summary>Whether there is fighting, for the low bed under it that a player can switch on. Nothing else is music.</summary>
public enum Mood { Silent, Calm, Combat }

public enum Volume { Master, Effects, Music, Interface }

/// <summary>What the ear has to know of the place. Asked for every sound, so it must be quick.</summary>
public interface IRoom
{
    /// <summary>The building somebody there is in, or null under the sky.</summary>
    string? Inside(Vector3 at);

    /// <summary>How many walls, shut doors and big things stand on the straight line between two places.</summary>
    int Between(Vector3 a, Vector3 b);

    /// <summary>How far off the first thing is that would throw a sound back, going one way on the level; the most asked for if there is none.</summary>
    float Wall(Vector3 from, Vector3 way, float most);

    /// <summary>Whether a pane that is still whole stands on the line: <see cref="Between"/> does not count it.</summary>
    bool Glazed(Vector3 a, Vector3 b);

    /// <summary>
    /// The open door or broken window by which a sound gets most easily from one place to another, how far it is that way and how many walls are still in it;
    /// null if none is near enough to be of use.
    /// </summary>
    (Vector3 At, float Metres, int Walls)? Gap(Vector3 a, Vector3 b);

    /// <summary>For somebody under a roof: the open door or broken window by which most of the open air comes to him.</summary>
    (Vector3 At, float Metres, int Walls)? Hole(Vector3 ear);
}
