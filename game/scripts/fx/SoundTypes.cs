namespace Hexcom.Game.Fx;

/// <summary>Everything that can be heard once. Each has one or more takes, picked at random and never the same twice running.</summary>
public enum Cue
{
    // Weapons: one trigger pull each. The rifle and the SMG are given per round, so a burst follows the picture.
    Smg, Rifle, Marksman, EnergyCarbine, EnergyRifle, Reload, Cooling, DryFire, GrenadeThrow, Grenade, SmokePop, Ricochet, RoundPassing,

    // What is hit.
    HitConcrete, HitMetal, HitDirt, HitGlass, HitBody, HitArmour, HitField, HitWood, GlassBreak,

    // Feet and bodies.
    StepDirt, StepConcrete, StepMetal, CrouchStep, BodyFall, Vault, Cloth,

    // The place.
    DoorOpen, DoorShut, AlarmPanel, RadioOurs, RadioTheirs, Shout, DropShip, DataCore,

    // The interface.
    Hover, Select, Confirm, Refuse, EndTurn, YourTurn, TheirTurn, Noticed, Reaction, Objective, Victory, Defeat,
}

/// <summary>Everything that goes on until it is told to stop.</summary>
public enum Loop { Wind, Generator, AlarmSiren, FieldHum, DropShipIdle }

/// <summary>What the music should feel like. The two layers play together and only their levels change.</summary>
public enum Mood { Silent, Calm, Combat }

public enum Volume { Master, Effects, Music, Interface }
