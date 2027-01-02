using System;
using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Fx;

/// <summary>What each burst is made of. All the taste of the effects is in this file.</summary>
internal static class Presets
{
    private static readonly Color Pale = new(0.56f, 0.54f, 0.51f);
    private static readonly Color Earth = new(0.30f, 0.245f, 0.19f);
    private static readonly Color Dust = new(0.46f, 0.39f, 0.31f);
    public static readonly Color Sand = new(0.47f, 0.42f, 0.35f);      // the ground here, as it is under its crust
    public static readonly Color Plaster = new(0.50f, 0.495f, 0.48f);  // what comes off walls and ceilings
    private static readonly Color Soot = new(0.085f, 0.08f, 0.078f);

    public static readonly Spray MuzzleSparks = new(Stuff.Spark, 4) { Spread = 0.10f, Speed = new(6f, 16f), Life = new(0.03f, 0.08f), Drag = 6f, Size = new(0.003f, 0.005f), Streak = 0.014f, Power = 2f };
    /// <summary>The gas behind a round: thin, thrown ahead and to the sides, and gone before one has looked. Its size at the end is that of a hand, not of a ball.</summary>
    public static readonly Spray[] MuzzleGas =
    {
        new(Stuff.Puff, 4) { Spread = 0.012f, Level = 0.6f, Speed = new(2f, 9f), Life = new(0.07f, 0.20f), Drag = 14f, Gravity = -0.2f, Scatter = 0.01f, Size = new(0.018f, 0.10f), Thick = 0.20f, Drawn = 1.6f, SwellIn = 0.02f, Tint = new(0.58f, 0.57f, 0.55f) },
        new(Stuff.Puff, 6) { Ring = true, Level = 0.85f, Speed = new(2f, 6f), Life = new(0.06f, 0.16f), Drag = 15f, Gravity = -0.2f, Scatter = 0.01f, Size = new(0.012f, 0.075f), Thick = 0.20f, Drawn = 1.4f, SwellIn = 0.02f, Tint = new(0.58f, 0.57f, 0.55f) },
    };

    /// <summary>What a room keeps of several rounds.</summary>
    public static readonly Spray Haze = new(Stuff.Puff, 4) { Spread = 0.2f, Level = 0.6f, Speed = new(0.2f, 0.9f), Life = new(0.8f, 1.8f), Drag = 2f, Gravity = -0.08f, Scatter = 0.12f, Size = new(0.10f, 0.42f), Thick = 0.09f, Drawn = 0.8f, SwellIn = 0.25f, Tint = new(0.58f, 0.57f, 0.55f) };
    public static readonly Spray Wisp = new(Stuff.Puff, 8) { Spread = 0.03f, Speed = new(0.10f, 0.3f), Life = new(0.4f, 1.0f), Drag = 0.8f, Gravity = -0.25f, Births = 0.5f, Scatter = 0.006f, Size = new(0.008f, 0.07f), Thick = 0.13f, Growth = 0.9f, SwellIn = 0.15f, Tint = new(0.60f, 0.60f, 0.60f) };
    public static readonly Spray StepDust = new(Stuff.Puff, 6) { Ring = true, Speed = new(0.2f, 0.7f), Life = new(0.4f, 0.9f), Drag = 3f, Gravity = -0.05f, Size = new(0.05f, 0.24f), Thick = 0.22f, Tint = Earth };

    public static readonly Spray SmokeJet = new(Stuff.Puff, 22) { Spread = 0.55f, Speed = new(1.5f, 6f), Life = new(0.5f, 1.2f), Drag = 4f, Gravity = -0.3f, Births = 0.35f, Scatter = 0.05f, Size = new(0.10f, 0.8f), Thick = 0.6f, Tint = new(0.78f, 0.79f, 0.80f) };

    public static readonly Spray GasJet = new(Stuff.Puff, 40) { Ring = true, Speed = new(0.3f, 1.3f), Life = new(1.0f, 2.2f), Drag = 1.6f, Gravity = 0.05f, Births = 3.5f, Scatter = 0.04f, Size = new(0.05f, 0.45f), Thick = 0.13f, Tint = new(0.62f, 0.65f, 0.36f) };

    public static readonly Spray Molten = new(Stuff.Spark, 7) { Spread = 0.7f, Speed = new(1f, 4f), Life = new(0.15f, 0.45f), Drag = 1.2f, Size = new(0.004f, 0.008f), Streak = 0.02f, Power = 2f };
    public static readonly Spray Scorched = new(Stuff.Puff, 4) { Spread = 0.05f, Speed = new(0.2f, 0.5f), Life = new(0.2f, 0.5f), Drag = 1f, Gravity = -0.35f, Births = 0.15f, Scatter = 0.02f, Size = new(0.015f, 0.09f), Thick = 0.22f, Tint = new(0.40f, 0.40f, 0.42f) };

    public static readonly Spray GlassShards = new(Stuff.Shard, 90) { Spread = 0.35f, Speed = new(0.6f, 5f), Life = new(1.2f, 2.6f), Drag = 0.5f, Size = new(0.010f, 0.085f), Shape = new(1f, 0.10f, 1.5f), Bounce = 0.2f, Shine = 1f, Tint = new(0.20f, 0.25f, 0.25f) };

    /// <summary>What a round takes out of a man, and whether at the back: a breath of it, a few drops, and no more.</summary>
    public static readonly (Spray Spray, bool Back)[] Wound =
    {
        (new Spray(Stuff.Puff, 5) { Spread = 0.10f, Speed = new(0.6f, 4.5f), Life = new(0.09f, 0.24f), Drag = 11f, Gravity = 1.5f, Scatter = 0.015f, Size = new(0.018f, 0.10f), Thick = 0.42f, Drawn = 1.0f, SwellIn = 0.01f, Tint = new(0.115f, 0.016f, 0.012f) }, true),
        (new Spray(Stuff.Chip, 14) { Spread = 0.20f, Speed = new(0.8f, 4.5f), Life = new(0.35f, 0.7f), Drag = 0.8f, Scatter = 0.02f, Size = new(0.003f, 0.010f), Bounce = 0f, Tint = new(0.10f, 0.012f, 0.010f) }, true),
        (new Spray(Stuff.Puff, 3) { Spread = 0.14f, Speed = new(0.3f, 1.8f), Life = new(0.07f, 0.16f), Drag = 12f, Scatter = 0.01f, Size = new(0.012f, 0.055f), Thick = 0.34f, SwellIn = 0.01f, Tint = new(0.115f, 0.016f, 0.012f) }, false),
    };
    public static readonly Spray GlassGlitter = new(Stuff.Spark, 40) { Spread = 0.4f, Speed = new(0.6f, 5f), Life = new(0.3f, 0.9f), Drag = 0.8f, Size = new(0.004f, 0.009f), Streak = 0.008f, Power = 0.7f, Hot = new(0.95f, 1f, 1f), Cool = new(0.5f, 0.75f, 0.85f) };

    public static readonly Spray Downwash = new(Stuff.Puff, 96) { Ring = true, Speed = new(5f, 13f), Life = new(1.2f, 2.6f), Drag = 1.3f, Gravity = -0.35f, Scatter = 1.2f, Size = new(0.7f, 2.8f), Thick = 0.75f, SwellIn = 0.15f, Tint = Dust };
    public static readonly Spray DownwashGrit = new(Stuff.Chip, 60) { Ring = true, Speed = new(5f, 14f), Life = new(0.6f, 1.4f), Drag = 1.2f, Scatter = 0.8f, Size = new(0.01f, 0.03f), Tint = Earth };

    /// <summary>The bursts of an impact, and whether each goes straight out of the surface or leans upwards.</summary>
    public static IReadOnlyList<(Spray Spray, bool Straight)> Of(Surface surface) => Hits[(int)surface];

    private static readonly (Spray, bool)[][] Hits =
    {
        // Concrete and plaster: a small jet of its own dust, gone in half a second, and chips that fall: some of the stuff, some of the paint on it.
        new[]
        {
            (new Spray(Stuff.Puff, 8) { Spread = 0.12f, Speed = new(0.8f, 6f), Life = new(0.12f, 0.45f), Drag = 8f, Gravity = 0.6f, Size = new(0.025f, 0.20f), Thick = 0.45f, Drawn = 0.7f, SwellIn = 0.02f, Painted = 0.8f, Tint = Pale * 0.85f }, true),
            (new Spray(Stuff.Chip, 14) { Spread = 0.35f, Speed = new(1.5f, 6f), Life = new(0.8f, 1.6f), Drag = 0.6f, Size = new(0.008f, 0.027f), Bounce = 0.2f, Painted = 0.6f, Tint = Pale }, true),
            (new Spray(Stuff.Chip, 10) { Spread = 0.45f, Speed = new(0.6f, 3.5f), Life = new(0.8f, 1.6f), Drag = 1.2f, Size = new(0.008f, 0.025f), Shape = new(1f, 0.4f, 1f), Bounce = 0.1f, Painted = 1f, Tint = Pale * 0.9f }, true),
        },
        // Metal: a spit of sparks, gone at once, flakes of paint that fall, and a breath of paint dust.
        new[]
        {
            (new Spray(Stuff.Spark, 12) { Spread = 0.45f, Speed = new(3f, 13f), Life = new(0.05f, 0.24f), Drag = 2.5f, Size = new(0.003f, 0.007f), Streak = 0.018f, Power = 3.5f, Bounce = 0.4f }, true),
            (new Spray(Stuff.Chip, 8) { Spread = 0.4f, Speed = new(1f, 4.5f), Life = new(0.8f, 1.5f), Drag = 0.8f, Size = new(0.005f, 0.018f), Shape = new(1f, 0.3f, 1f), Painted = 1f, Tint = new(0.22f, 0.23f, 0.21f) }, true),
            (new Spray(Stuff.Puff, 3) { Spread = 0.15f, Speed = new(0.6f, 3f), Life = new(0.08f, 0.22f), Drag = 9f, Gravity = 0f, Size = new(0.015f, 0.09f), Thick = 0.20f, Drawn = 0.7f, SwellIn = 0.02f, Painted = 0.7f, Tint = new(0.45f, 0.45f, 0.47f) }, true),
        },
        // Dirt: a spout that falls back, and clods.
        new[]
        {
            (new Spray(Stuff.Puff, 12) { Spread = 0.05f, Speed = new(1f, 6.5f), Life = new(0.25f, 0.75f), Drag = 4f, Gravity = 4f, Size = new(0.03f, 0.24f), Thick = 0.65f, Drawn = 0.8f, SwellIn = 0.02f, Tint = Sand }, false),
            (new Spray(Stuff.Puff, 4) { Spread = 0.3f, Speed = new(0.2f, 0.9f), Life = new(0.5f, 1.1f), Drag = 2.5f, Gravity = 0.02f, Size = new(0.06f, 0.34f), Thick = 0.16f, SwellIn = 0.12f, Tint = Sand }, false),
            (new Spray(Stuff.Chip, 18) { Spread = 0.22f, Speed = new(1.5f, 6f), Life = new(0.6f, 1.3f), Drag = 0.5f, Size = new(0.010f, 0.038f), Bounce = 0.1f, Painted = 0.7f, Tint = Sand * 0.65f }, false),
        },
        // Glass that holds: glitter and a few splinters.
        new[]
        {
            (new Spray(Stuff.Spark, 12) { Spread = 0.45f, Speed = new(1f, 7f), Life = new(0.12f, 0.4f), Drag = 1.5f, Size = new(0.003f, 0.006f), Streak = 0.010f, Power = 0.8f, Hot = new(0.95f, 1f, 1f), Cool = new(0.5f, 0.75f, 0.85f) }, true),
            (new Spray(Stuff.Shard, 10) { Spread = 0.45f, Speed = new(0.8f, 3.5f), Life = new(0.6f, 1.3f), Size = new(0.006f, 0.030f), Shape = new(1f, 0.12f, 1.4f), Shine = 1f, Tint = new(0.20f, 0.25f, 0.25f) }, true),
            (new Spray(Stuff.Puff, 3) { Spread = 0.1f, Speed = new(0.4f, 1.6f), Life = new(0.25f, 0.6f), Drag = 5f, Size = new(0.03f, 0.2f), Thick = 0.3f, Tint = new(0.75f, 0.8f, 0.82f) }, true),
        },
        // A body: a dull puff of dust out of cloth, small and soon gone, and nothing else.
        new[]
        {
            (new Spray(Stuff.Puff, 5) { Spread = 0.22f, Speed = new(0.3f, 1.7f), Life = new(0.25f, 0.65f), Drag = 6.5f, Gravity = 0.15f, Size = new(0.03f, 0.20f), Thick = 0.34f, Tint = new(0.40f, 0.36f, 0.30f) }, true),
            (new Spray(Stuff.Puff, 2) { Spread = 0.3f, Speed = new(0.1f, 0.4f), Life = new(0.6f, 1.2f), Drag = 3f, Gravity = 0.05f, Size = new(0.06f, 0.30f), Thick = 0.12f, SwellIn = 0.1f, Tint = new(0.42f, 0.38f, 0.32f) }, false),
        },
        // Armour: grey powder off a broken plate, bits of it, and hardly a spark.
        new[]
        {
            (new Spray(Stuff.Spark, 5) { Spread = 0.6f, Speed = new(2f, 9f), Life = new(0.04f, 0.14f), Drag = 3f, Size = new(0.003f, 0.006f), Streak = 0.016f, Power = 2.5f }, true),
            (new Spray(Stuff.Puff, 5) { Spread = 0.2f, Speed = new(0.5f, 2.2f), Life = new(0.3f, 0.7f), Drag = 5f, Gravity = -0.2f, Size = new(0.04f, 0.24f), Thick = 0.50f, Tint = new(0.42f, 0.41f, 0.40f) }, true),
            (new Spray(Stuff.Chip, 6) { Spread = 0.5f, Speed = new(1f, 4f), Life = new(0.5f, 1f), Size = new(0.008f, 0.021f), Painted = 0.7f, Tint = new(0.18f, 0.2f, 0.2f) }, true),
        },
        // An energy fence: a few pale sparks; the ripple is separate.
        new[]
        {
            (new Spray(Stuff.Spark, 8) { Spread = 0.9f, Speed = new(0.8f, 4f), Life = new(0.08f, 0.3f), Drag = 3f, Gravity = 1f, Size = new(0.003f, 0.006f), Streak = 0.02f, Power = 2f, Hot = new(0.9f, 0.97f, 1f), Cool = new(0.6f, 0.72f, 0.8f) }, true),
        },
        // Wood and plastic: splinters.
        new[]
        {
            (new Spray(Stuff.Chip, 18) { Spread = 0.35f, Speed = new(1.5f, 6f), Life = new(0.5f, 1.2f), Drag = 0.8f, Size = new(0.006f, 0.020f), Shape = new(3f, 0.7f, 0.35f), Painted = 0.5f, Tint = new(0.36f, 0.27f, 0.18f) }, true),
            (new Spray(Stuff.Puff, 5) { Spread = 0.12f, Speed = new(0.5f, 3f), Life = new(0.3f, 0.7f), Drag = 5f, Size = new(0.03f, 0.24f), Thick = 0.45f, Tint = new(0.45f, 0.38f, 0.30f) }, true),
        },
    };

    /// <summary>
    /// What flies out of a grenade besides its dust (<see cref="DustCloud"/>): sparks for a tenth of a second, and what it broke loose. In the open the ground goes up
    /// in fingers that fall back; a floor gives up chips of itself and no more.
    /// </summary>
    public static void Blast(float s, bool roofed, Action<Spray, Vector3> spray)
    {
        spray(new Spray(Stuff.Spark, 22) { Spread = 0.95f, Speed = new(8f * s, 26f * s), Life = new(0.05f, 0.22f), Drag = 2.5f, Size = new(0.003f, 0.007f), Streak = 0.014f, Power = 3.5f, Bounce = 0.3f }, Vector3.Up);
        var stuff = roofed ? Pale * 0.9f : Earth * 0.7f;
        spray(new Spray(Stuff.Chip, 90) { Spread = 0.8f, Speed = new(3f * s, 15f * s), Life = new(0.8f, 2.0f), Drag = 0.5f, Size = new(0.006f, roofed ? 0.030f : 0.045f), Bounce = 0.25f, Tint = stuff }, Vector3.Up);
        if (roofed) return;
        spray(new Spray(Stuff.Puff, 20) { Spread = 0.42f, Speed = new(4f * s, 14f * s), Life = new(0.4f, 0.95f), Drag = 2.8f, Gravity = 8f, Scatter = 0.2f * s, Size = new(0.10f * s, 0.46f * s), Thick = 0.75f, Drawn = 0.9f, SwellIn = 0.01f, Tint = Earth * 0.8f }, Vector3.Up);
    }
}
