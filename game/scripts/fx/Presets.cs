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

    public static readonly Spray MuzzleSparks = new(Stuff.Spark, 8) { Spread = 0.10f, Speed = new(6f, 18f), Life = new(0.04f, 0.13f), Drag = 6f, Size = new(0.004f, 0.008f), Streak = 0.018f, Power = 5f };
    public static readonly Spray MuzzleGas = new(Stuff.Puff, 4) { Spread = 0.08f, Speed = new(1f, 5f), Life = new(0.25f, 0.6f), Drag = 7f, Gravity = -0.4f, Size = new(0.04f, 0.26f), Thick = 0.20f, Tint = new(0.62f, 0.62f, 0.62f) };
    public static readonly Spray Wisp = new(Stuff.Puff, 14) { Spread = 0.03f, Speed = new(0.10f, 0.3f), Life = new(0.9f, 1.9f), Drag = 0.8f, Gravity = -0.25f, Births = 0.9f, Scatter = 0.008f, Size = new(0.012f, 0.16f), Thick = 0.26f, Growth = 0.9f, SwellIn = 0.15f, Tint = new(0.66f, 0.67f, 0.70f) };
    public static readonly Spray StepDust = new(Stuff.Puff, 6) { Ring = true, Speed = new(0.2f, 0.7f), Life = new(0.4f, 0.9f), Drag = 3f, Gravity = -0.05f, Size = new(0.05f, 0.24f), Thick = 0.22f, Tint = Earth };

    public static readonly Spray SmokeJet = new(Stuff.Puff, 22) { Spread = 0.55f, Speed = new(1.5f, 6f), Life = new(0.5f, 1.2f), Drag = 4f, Gravity = -0.3f, Births = 0.35f, Scatter = 0.05f, Size = new(0.10f, 0.8f), Thick = 0.6f, Tint = new(0.78f, 0.79f, 0.80f) };

    public static readonly Spray Molten = new(Stuff.Spark, 14) { Spread = 0.7f, Speed = new(1f, 5f), Life = new(0.25f, 0.8f), Drag = 1.2f, Size = new(0.006f, 0.014f), Streak = 0.03f, Power = 4f };
    public static readonly Spray Scorched = new(Stuff.Puff, 8) { Spread = 0.05f, Speed = new(0.2f, 0.5f), Life = new(0.7f, 1.6f), Drag = 1f, Gravity = -0.35f, Births = 0.6f, Scatter = 0.03f, Size = new(0.03f, 0.22f), Thick = 0.26f, Tint = new(0.40f, 0.40f, 0.42f) };

    public static readonly Spray GlassShards = new(Stuff.Shard, 60) { Spread = 0.35f, Speed = new(0.6f, 5f), Life = new(1.2f, 2.6f), Drag = 0.5f, Size = new(0.02f, 0.11f), Bounce = 0.2f, Shine = 1f, Tint = new(0.32f, 0.42f, 0.44f) };
    public static readonly Spray GlassGlitter = new(Stuff.Spark, 40) { Spread = 0.4f, Speed = new(0.6f, 5f), Life = new(0.3f, 0.9f), Drag = 0.8f, Size = new(0.004f, 0.009f), Streak = 0.008f, Power = 1.6f, Hot = new(0.95f, 1f, 1f), Cool = new(0.5f, 0.75f, 0.85f) };

    public static readonly Spray Downwash = new(Stuff.Puff, 96) { Ring = true, Speed = new(5f, 13f), Life = new(1.2f, 2.6f), Drag = 1.3f, Gravity = -0.35f, Scatter = 1.2f, Size = new(0.7f, 2.8f), Thick = 0.75f, SwellIn = 0.15f, Tint = Dust };
    public static readonly Spray DownwashGrit = new(Stuff.Chip, 60) { Ring = true, Speed = new(5f, 14f), Life = new(0.6f, 1.4f), Drag = 1.2f, Scatter = 0.8f, Size = new(0.01f, 0.03f), Tint = Earth };

    /// <summary>The bursts of an impact, and whether each goes straight out of the surface or leans upwards.</summary>
    public static IReadOnlyList<(Spray Spray, bool Straight)> Of(Surface surface) => Hits[(int)surface];

    private static readonly (Spray, bool)[][] Hits =
    {
        // Concrete: a pale jet, grit, a few short sparks.
        new[]
        {
            (new Spray(Stuff.Puff, 9) { Spread = 0.10f, Speed = new(0.8f, 5.5f), Life = new(0.35f, 1.0f), Drag = 5f, Gravity = 0.2f, Size = new(0.04f, 0.38f), Thick = 0.62f, Tint = Pale }, true),
            (new Spray(Stuff.Chip, 14) { Spread = 0.35f, Speed = new(1.5f, 6f), Life = new(0.5f, 1.2f), Drag = 0.6f, Size = new(0.008f, 0.032f), Tint = Pale }, true),
            (new Spray(Stuff.Spark, 7) { Spread = 0.4f, Speed = new(3f, 10f), Life = new(0.06f, 0.2f), Drag = 3f, Size = new(0.004f, 0.008f), Power = 5f }, true),
        },
        // Metal: a shower of sparks that bounce, hardly any smoke.
        new[]
        {
            (new Spray(Stuff.Spark, 34) { Spread = 0.55f, Speed = new(2f, 13f), Life = new(0.15f, 0.65f), Drag = 1.6f, Size = new(0.005f, 0.012f), Streak = 0.028f, Power = 8f, Bounce = 0.5f }, true),
            (new Spray(Stuff.Spark, 10) { Spread = 0.15f, Speed = new(8f, 20f), Life = new(0.05f, 0.14f), Drag = 4f, Size = new(0.006f, 0.012f), Streak = 0.022f, Power = 9f }, true),
            (new Spray(Stuff.Puff, 4) { Spread = 0.1f, Speed = new(0.4f, 1.6f), Life = new(0.4f, 0.9f), Drag = 4f, Gravity = -0.3f, Size = new(0.03f, 0.2f), Thick = 0.22f, Tint = new(0.45f, 0.45f, 0.47f) }, true),
        },
        // Dirt: a spout that falls back, and clods.
        new[]
        {
            (new Spray(Stuff.Puff, 12) { Spread = 0.05f, Speed = new(1f, 6.5f), Life = new(0.4f, 1.1f), Drag = 4f, Gravity = 2.2f, Size = new(0.05f, 0.40f), Thick = 0.75f, Tint = Earth * 1.3f }, false),
            (new Spray(Stuff.Chip, 18) { Spread = 0.22f, Speed = new(1.5f, 6f), Life = new(0.6f, 1.3f), Drag = 0.5f, Size = new(0.010f, 0.045f), Bounce = 0.1f, Tint = Earth * 0.8f }, false),
        },
        // Glass that holds: glitter and a few splinters.
        new[]
        {
            (new Spray(Stuff.Spark, 22) { Spread = 0.45f, Speed = new(1f, 7f), Life = new(0.15f, 0.55f), Drag = 1.5f, Size = new(0.004f, 0.008f), Streak = 0.012f, Power = 2.2f, Hot = new(0.95f, 1f, 1f), Cool = new(0.5f, 0.75f, 0.85f) }, true),
            (new Spray(Stuff.Shard, 10) { Spread = 0.45f, Speed = new(0.8f, 3.5f), Life = new(0.6f, 1.3f), Size = new(0.01f, 0.035f), Shine = 1f, Tint = new(0.32f, 0.42f, 0.44f) }, true),
            (new Spray(Stuff.Puff, 3) { Spread = 0.1f, Speed = new(0.4f, 1.6f), Life = new(0.25f, 0.6f), Drag = 5f, Size = new(0.03f, 0.2f), Thick = 0.3f, Tint = new(0.75f, 0.8f, 0.82f) }, true),
        },
        // A body: a dark puff, no more than is needed to read it as a hit.
        new[]
        {
            (new Spray(Stuff.Puff, 7) { Spread = 0.14f, Speed = new(0.5f, 3.4f), Life = new(0.2f, 0.55f), Drag = 6f, Gravity = 1.5f, Size = new(0.03f, 0.22f), Thick = 0.7f, Tint = new(0.20f, 0.028f, 0.022f) }, true),
            (new Spray(Stuff.Chip, 9) { Spread = 0.3f, Speed = new(0.8f, 3.5f), Life = new(0.35f, 0.7f), Drag = 0.6f, Size = new(0.006f, 0.016f), Tint = new(0.16f, 0.018f, 0.015f), Shine = 0.25f }, true),
        },
        // Armour: a bright star of sparks and a scrap of smoke.
        new[]
        {
            (new Spray(Stuff.Spark, 26) { Spread = 0.8f, Speed = new(2f, 10f), Life = new(0.12f, 0.45f), Drag = 2.5f, Size = new(0.006f, 0.013f), Streak = 0.026f, Power = 8f, Bounce = 0.4f }, true),
            (new Spray(Stuff.Puff, 5) { Spread = 0.2f, Speed = new(0.5f, 2.2f), Life = new(0.3f, 0.7f), Drag = 5f, Gravity = -0.2f, Size = new(0.04f, 0.24f), Thick = 0.42f, Tint = new(0.35f, 0.35f, 0.37f) }, true),
            (new Spray(Stuff.Chip, 6) { Spread = 0.5f, Speed = new(1f, 4f), Life = new(0.5f, 1f), Size = new(0.008f, 0.022f), Tint = new(0.18f, 0.2f, 0.2f) }, true),
        },
        // An energy fence: blue sparks; the ripple is separate.
        new[]
        {
            (new Spray(Stuff.Spark, 16) { Spread = 0.9f, Speed = new(0.8f, 5f), Life = new(0.15f, 0.5f), Drag = 3f, Gravity = 1f, Size = new(0.005f, 0.01f), Streak = 0.03f, Power = 5f, Hot = new(0.9f, 0.97f, 1f), Cool = new(0.2f, 0.6f, 1f) }, true),
        },
        // Wood and plastic: splinters.
        new[]
        {
            (new Spray(Stuff.Chip, 18) { Spread = 0.35f, Speed = new(1.5f, 6f), Life = new(0.5f, 1.2f), Drag = 0.8f, Size = new(0.008f, 0.03f), Shape = new(0.35f, 3f, 0.35f), Tint = new(0.36f, 0.27f, 0.18f) }, true),
            (new Spray(Stuff.Puff, 5) { Spread = 0.12f, Speed = new(0.5f, 3f), Life = new(0.3f, 0.7f), Drag = 5f, Size = new(0.03f, 0.24f), Thick = 0.45f, Tint = new(0.45f, 0.38f, 0.30f) }, true),
        },
    };

    /// <summary>The layers of an explosion: fire, sparks, clods, a skirt of dust along the ground and a column of smoke.</summary>
    public static void Blast(float s, Action<Spray, Vector3> spray)
    {
        spray(new Spray(Stuff.Puff, 18) { Spread = 0.75f, Speed = new(1.5f * s, 6.5f * s), Life = new(0.45f, 0.95f), Drag = 5f, Gravity = -1.6f, Scatter = 0.25f * s, Size = new(0.42f * s, 1.4f * s), Growth = 0.35f, Thick = 0.95f, SwellIn = 0.01f, Tint = Soot, Heat = 11f, Cooling = 9f }, Vector3.Up);
        spray(new Spray(Stuff.Spark, 80) { Spread = 0.95f, Speed = new(4f * s, 19f * s), Life = new(0.25f, 1.0f), Drag = 1.8f, Size = new(0.007f, 0.018f), Streak = 0.03f, Power = 9f, Bounce = 0.35f }, Vector3.Up);
        spray(new Spray(Stuff.Chip, 60) { Spread = 0.6f, Speed = new(3f * s, 11f * s), Life = new(0.9f, 2.0f), Drag = 0.4f, Size = new(0.015f, 0.085f), Bounce = 0.2f, Tint = Earth * 0.75f }, Vector3.Up);
        spray(new Spray(Stuff.Puff, 34) { Ring = true, Speed = new(5f * s, 14f * s), Life = new(1.2f, 2.8f), Drag = 3.4f, Gravity = -0.15f, Scatter = 0.3f, Size = new(0.3f * s, 1.25f * s), Thick = 0.9f, SwellIn = 0.03f, Tint = Dust }, Vector3.Up);
        spray(new Spray(Stuff.Puff, 14) { Spread = 0.12f, Speed = new(2.5f * s, 9f * s), Life = new(0.6f, 1.4f), Drag = 3f, Gravity = 3f, Size = new(0.2f * s, 0.85f * s), Thick = 0.8f, SwellIn = 0.02f, Tint = Earth * 0.8f }, Vector3.Up);
        spray(new Spray(Stuff.Puff, 20) { Spread = 0.16f, Speed = new(0.6f, 3.2f * s), Life = new(1.6f, 3.6f), Drag = 1.6f, Gravity = -0.75f, Births = 0.45f, Scatter = 0.35f * s, Size = new(0.45f * s, 1.7f * s), Thick = 0.80f, SwellIn = 0.10f, Tint = new(0.19f, 0.18f, 0.172f) }, Vector3.Up);
    }
}
