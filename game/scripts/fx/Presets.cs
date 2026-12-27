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
    private static readonly Color Soot = new(0.085f, 0.08f, 0.078f);

    public static readonly Spray MuzzleSparks = new(Stuff.Spark, 4) { Spread = 0.10f, Speed = new(6f, 16f), Life = new(0.03f, 0.08f), Drag = 6f, Size = new(0.003f, 0.005f), Streak = 0.014f, Power = 2f };
    public static readonly Spray MuzzleGas = new(Stuff.Puff, 4) { Spread = 0.08f, Speed = new(1f, 5f), Life = new(0.35f, 0.9f), Drag = 7f, Gravity = -0.3f, Size = new(0.06f, 0.55f), Thick = 0.30f, Tint = new(0.58f, 0.57f, 0.55f) };
    public static readonly Spray Wisp = new(Stuff.Puff, 14) { Spread = 0.03f, Speed = new(0.10f, 0.3f), Life = new(0.9f, 1.9f), Drag = 0.8f, Gravity = -0.25f, Births = 0.9f, Scatter = 0.008f, Size = new(0.012f, 0.16f), Thick = 0.26f, Growth = 0.9f, SwellIn = 0.15f, Tint = new(0.60f, 0.60f, 0.60f) };
    public static readonly Spray StepDust = new(Stuff.Puff, 6) { Ring = true, Speed = new(0.2f, 0.7f), Life = new(0.4f, 0.9f), Drag = 3f, Gravity = -0.05f, Size = new(0.05f, 0.24f), Thick = 0.22f, Tint = Earth };

    public static readonly Spray SmokeJet = new(Stuff.Puff, 22) { Spread = 0.55f, Speed = new(1.5f, 6f), Life = new(0.5f, 1.2f), Drag = 4f, Gravity = -0.3f, Births = 0.35f, Scatter = 0.05f, Size = new(0.10f, 0.8f), Thick = 0.6f, Tint = new(0.78f, 0.79f, 0.80f) };

    public static readonly Spray Molten = new(Stuff.Spark, 7) { Spread = 0.7f, Speed = new(1f, 4f), Life = new(0.15f, 0.45f), Drag = 1.2f, Size = new(0.004f, 0.008f), Streak = 0.02f, Power = 2f };
    public static readonly Spray Scorched = new(Stuff.Puff, 8) { Spread = 0.05f, Speed = new(0.2f, 0.5f), Life = new(0.7f, 1.6f), Drag = 1f, Gravity = -0.35f, Births = 0.6f, Scatter = 0.03f, Size = new(0.03f, 0.22f), Thick = 0.26f, Tint = new(0.40f, 0.40f, 0.42f) };

    public static readonly Spray GlassShards = new(Stuff.Shard, 60) { Spread = 0.35f, Speed = new(0.6f, 5f), Life = new(1.2f, 2.6f), Drag = 0.5f, Size = new(0.02f, 0.11f), Bounce = 0.2f, Shine = 1f, Tint = new(0.32f, 0.42f, 0.44f) };
    public static readonly Spray GlassGlitter = new(Stuff.Spark, 40) { Spread = 0.4f, Speed = new(0.6f, 5f), Life = new(0.3f, 0.9f), Drag = 0.8f, Size = new(0.004f, 0.009f), Streak = 0.008f, Power = 0.7f, Hot = new(0.95f, 1f, 1f), Cool = new(0.5f, 0.75f, 0.85f) };

    public static readonly Spray Downwash = new(Stuff.Puff, 96) { Ring = true, Speed = new(5f, 13f), Life = new(1.2f, 2.6f), Drag = 1.3f, Gravity = -0.35f, Scatter = 1.2f, Size = new(0.7f, 2.8f), Thick = 0.75f, SwellIn = 0.15f, Tint = Dust };
    public static readonly Spray DownwashGrit = new(Stuff.Chip, 60) { Ring = true, Speed = new(5f, 14f), Life = new(0.6f, 1.4f), Drag = 1.2f, Scatter = 0.8f, Size = new(0.01f, 0.03f), Tint = Earth };

    /// <summary>The bursts of an impact, and whether each goes straight out of the surface or leans upwards.</summary>
    public static IReadOnlyList<(Spray Spray, bool Straight)> Of(Surface surface) => Hits[(int)surface];

    private static readonly (Spray, bool)[][] Hits =
    {
        // Concrete: a pale jet, grit, and dust that hangs after it.
        new[]
        {
            (new Spray(Stuff.Puff, 9) { Spread = 0.10f, Speed = new(0.8f, 5.5f), Life = new(0.35f, 1.0f), Drag = 5f, Gravity = 0.2f, Size = new(0.04f, 0.38f), Thick = 0.62f, Tint = Pale }, true),
            (new Spray(Stuff.Chip, 14) { Spread = 0.35f, Speed = new(1.5f, 6f), Life = new(0.5f, 1.2f), Drag = 0.6f, Size = new(0.008f, 0.032f), Tint = Pale }, true),
            (new Spray(Stuff.Puff, 5) { Spread = 0.3f, Speed = new(0.2f, 1.2f), Life = new(1.0f, 2.4f), Drag = 2.5f, Gravity = 0.03f, Size = new(0.10f, 0.60f), Thick = 0.20f, SwellIn = 0.12f, Tint = Pale }, true),
        },
        // Metal: a spit of sparks, gone at once, flakes of paint, hardly any smoke.
        new[]
        {
            (new Spray(Stuff.Spark, 12) { Spread = 0.45f, Speed = new(3f, 13f), Life = new(0.05f, 0.24f), Drag = 2.5f, Size = new(0.003f, 0.007f), Streak = 0.018f, Power = 3.5f, Bounce = 0.4f }, true),
            (new Spray(Stuff.Chip, 8) { Spread = 0.4f, Speed = new(1f, 4.5f), Life = new(0.5f, 1.1f), Drag = 0.8f, Size = new(0.005f, 0.018f), Shape = new(1f, 0.2f, 1f), Tint = new(0.22f, 0.23f, 0.21f) }, true),
            (new Spray(Stuff.Puff, 4) { Spread = 0.1f, Speed = new(0.4f, 1.6f), Life = new(0.4f, 0.9f), Drag = 4f, Gravity = -0.3f, Size = new(0.03f, 0.2f), Thick = 0.22f, Tint = new(0.45f, 0.45f, 0.47f) }, true),
        },
        // Dirt: a spout that falls back, and clods.
        new[]
        {
            (new Spray(Stuff.Puff, 12) { Spread = 0.05f, Speed = new(1f, 6.5f), Life = new(0.4f, 1.1f), Drag = 4f, Gravity = 2.2f, Size = new(0.05f, 0.40f), Thick = 0.70f, Tint = Earth * 1.3f }, false),
            (new Spray(Stuff.Puff, 4) { Spread = 0.3f, Speed = new(0.2f, 0.9f), Life = new(1.0f, 2.2f), Drag = 2.5f, Gravity = 0.02f, Size = new(0.10f, 0.60f), Thick = 0.22f, SwellIn = 0.12f, Tint = Dust }, false),
            (new Spray(Stuff.Chip, 18) { Spread = 0.22f, Speed = new(1.5f, 6f), Life = new(0.6f, 1.3f), Drag = 0.5f, Size = new(0.010f, 0.045f), Bounce = 0.1f, Tint = Earth * 0.8f }, false),
        },
        // Glass that holds: glitter and a few splinters.
        new[]
        {
            (new Spray(Stuff.Spark, 12) { Spread = 0.45f, Speed = new(1f, 7f), Life = new(0.12f, 0.4f), Drag = 1.5f, Size = new(0.003f, 0.006f), Streak = 0.010f, Power = 0.8f, Hot = new(0.95f, 1f, 1f), Cool = new(0.5f, 0.75f, 0.85f) }, true),
            (new Spray(Stuff.Shard, 10) { Spread = 0.45f, Speed = new(0.8f, 3.5f), Life = new(0.6f, 1.3f), Size = new(0.01f, 0.035f), Shine = 1f, Tint = new(0.32f, 0.42f, 0.44f) }, true),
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
            (new Spray(Stuff.Chip, 6) { Spread = 0.5f, Speed = new(1f, 4f), Life = new(0.5f, 1f), Size = new(0.008f, 0.022f), Tint = new(0.18f, 0.2f, 0.2f) }, true),
        },
        // An energy fence: a few pale sparks; the ripple is separate.
        new[]
        {
            (new Spray(Stuff.Spark, 8) { Spread = 0.9f, Speed = new(0.8f, 4f), Life = new(0.08f, 0.3f), Drag = 3f, Gravity = 1f, Size = new(0.003f, 0.006f), Streak = 0.02f, Power = 2f, Hot = new(0.9f, 0.97f, 1f), Cool = new(0.6f, 0.72f, 0.8f) }, true),
        },
        // Wood and plastic: splinters.
        new[]
        {
            (new Spray(Stuff.Chip, 18) { Spread = 0.35f, Speed = new(1.5f, 6f), Life = new(0.5f, 1.2f), Drag = 0.8f, Size = new(0.008f, 0.03f), Shape = new(0.35f, 3f, 0.35f), Tint = new(0.36f, 0.27f, 0.18f) }, true),
            (new Spray(Stuff.Puff, 5) { Spread = 0.12f, Speed = new(0.5f, 3f), Life = new(0.3f, 0.7f), Drag = 5f, Size = new(0.03f, 0.24f), Thick = 0.45f, Tint = new(0.45f, 0.38f, 0.30f) }, true),
        },
    };

    /// <summary>
    /// The layers of a grenade: a scrap of fire that is gone in a tenth of a second, the ground jumping in a ring as the pressure goes over it, earth thrown up in
    /// fingers that fall back, clods, a skirt of dust, and brown smoke that hangs and drifts.
    /// </summary>
    public static void Blast(float s, Action<Spray, Vector3> spray)
    {
        spray(new Spray(Stuff.Puff, 9) { Spread = 0.8f, Speed = new(2f * s, 8f * s), Life = new(0.25f, 0.6f), Drag = 7f, Gravity = -0.6f, Scatter = 0.15f * s, Size = new(0.30f * s, 0.95f * s), Growth = 0.35f, Thick = 0.95f, SwellIn = 0.01f, Tint = Soot, Heat = 5f, Cooling = 45f }, Vector3.Up);
        spray(new Spray(Stuff.Spark, 18) { Spread = 0.95f, Speed = new(8f * s, 24f * s), Life = new(0.06f, 0.28f), Drag = 2.5f, Size = new(0.004f, 0.009f), Streak = 0.016f, Power = 3.5f, Bounce = 0.3f }, Vector3.Up);
        spray(new Spray(Stuff.Puff, 40) { Ring = true, Speed = new(24f * s, 29f * s), Life = new(0.5f, 1.0f), Drag = 4.5f, Gravity = 0f, Scatter = 0.1f, Size = new(0.12f * s, 0.75f * s), Thick = 0.55f, SwellIn = 0.03f, Tint = Pale }, Vector3.Up);
        spray(new Spray(Stuff.Puff, 26) { Spread = 0.42f, Speed = new(4f * s, 15f * s), Life = new(0.7f, 1.6f), Drag = 2.6f, Gravity = 7f, Scatter = 0.2f * s, Size = new(0.14f * s, 0.62f * s), Thick = 0.90f, SwellIn = 0.01f, Tint = Earth * 0.75f }, Vector3.Up);
        spray(new Spray(Stuff.Chip, 80) { Spread = 0.6f, Speed = new(3f * s, 13f * s), Life = new(0.9f, 2.2f), Drag = 0.4f, Size = new(0.012f, 0.075f), Bounce = 0.2f, Tint = Earth * 0.7f }, Vector3.Up);
        spray(new Spray(Stuff.Puff, 26) { Ring = true, Speed = new(3f * s, 13f * s), Life = new(2.5f, 6f), Drag = 3.6f, Gravity = -0.03f, Scatter = 0.3f, Size = new(0.35f * s, 1.6f * s), Thick = 0.60f, SwellIn = 0.03f, Tint = Pale.Lerp(Dust, 0.5f) }, Vector3.Up);
        spray(new Spray(Stuff.Puff, 18) { Spread = 0.45f, Speed = new(1.0f * s, 7.5f * s), Life = new(5f, 12f), Drag = 2.4f, Gravity = -0.10f, Births = 0.15f, Scatter = 0.5f * s, Size = new(0.6f * s, 2.3f * s), Growth = 0.4f, Thick = 0.55f, SwellIn = 0.02f, Tint = new(0.34f, 0.31f, 0.275f) }, Vector3.Up);
    }
}
