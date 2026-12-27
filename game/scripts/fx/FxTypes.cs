using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Fx;

/// <summary>What a shot, a boot or a splinter meets, as far as the eye and ear care.</summary>
public enum Surface { Concrete, Metal, Dirt, Glass, Body, Armour, Field, Wood }

/// <summary>The weapons as they look and sound. The last two are energy to the eye; to the ear all of them are guns.</summary>
public enum Gun { Smg, Rifle, GuardRifle, Marksman, QuietPistol, EnergyCarbine, EnergyRifle }

/// <summary>Where one round ends up. <paramref name="Normal"/> points away from what was hit; zero means "back at the shooter".</summary>
public readonly record struct Landing(Vector3 At, Surface Surface, Vector3 Normal = default)
{
    /// <summary>A round that hits nothing and carries on past the edge of the picture: no impact is drawn.</summary>
    public bool Lost { get; init; }

    /// <summary>The paint on what it hit: that comes off with the dust and the chips. What stuff the thing is made of, if not set.</summary>
    public Color? Paint { get; init; }

    /// <summary>Panes and fences the round passed on its way, nearest first: each flares or breaks as it goes by.</summary>
    public IReadOnlyList<Passed>? Through { get; init; }
}

/// <summary>Something a round went through on its way.</summary>
public readonly record struct Passed(Vector3 At, Surface Surface, Vector3 Normal, bool Breaks = false);

/// <summary>What the camera may add to itself this frame. Read it every frame; it is zero when nothing is happening.</summary>
public readonly record struct Shake(Vector3 Offset, float RollRadians)
{
    public static readonly Shake None = new(Vector3.Zero, 0f);
}
