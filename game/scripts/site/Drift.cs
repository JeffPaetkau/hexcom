using Godot;

namespace Hexcom.Game.SiteParts;

/// <summary>
/// Dust the wind takes over the yard: a few thin veils a metre or two over the ground, each a few metres wide, going by and gone in some seconds. They are there to be felt and not to
/// be looked at, and hide nobody: a tenth of what is behind them at the most. The wind comes from where the sun stands, so they are seen against the light from most sides.
/// </summary>
internal sealed partial class Drift : GpuParticles3D
{
    /// <summary>Which way it blows, over the plan; the scrub leans with it (site_scrub.gdshader has the same).</summary>
    public static readonly Vector3 Wind = new Vector3(0.86f, 0, -0.51f);

    public Drift()
    {
        Name = "drift";
        Amount = 46;
        Lifetime = 9;
        Preprocess = 9;
        Randomness = 1;
        FixedFps = 30;
        CastShadow = ShadowCastingSetting.Off;
        Layers = 1u << 14;
        VisibilityAabb = new Aabb(new Vector3(-70, -6, -60), new Vector3(140, 20, 120));
        ProcessMaterial = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(52, 0.1f, 44),
            Direction = Wind, Spread = 9, InitialVelocityMin = 1.6f, InitialVelocityMax = 3.4f, Gravity = Vector3.Zero,
            AngleMin = -180, AngleMax = 180, ScaleMin = 0.7f, ScaleMax = 1.6f,
        };
        var look = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/site_drift.gdshader"), RenderPriority = -2 };
        look.SetShaderParameter("noise_map", GD.Load<Texture2D>("res://assets/site/site_noise.png"));
        DrawPass1 = new QuadMesh { Size = Vector2.One, Material = look };
    }
}
