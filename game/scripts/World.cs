using Godot;

namespace Hexcom.Game;

/// <summary>The open sky, the sun and the landscape numbers of the first board, kept for the Morgan showcase, which stands in them.</summary>
internal static class World
{
    /// <summary>Metres the far plane extends each way from the focus.</summary>
    internal const float PlainReach = 20000f;

    /// <summary>Where the far plane sits: only seen beyond the terrain mesh, deep in fog.</summary>
    internal const float FarPlaneHeight = -25f;

    /// <summary>The landscape's seed.</summary>
    internal const int Seed = 7;

    private static readonly Color Horizon = new(0.72f, 0.79f, 0.90f);

    internal static WorldEnvironment BuildSky()
    {
        var sky = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.22f, 0.42f, 0.78f),
            SkyHorizonColor = Horizon,
            SkyCurve = 0.12f,
            // The sky's lower half is never seen directly, the plain covers it, but the fog
            // samples it through a blurred radiance map: a dark ground there bleeds a dark band
            // into the horizon. So it is the horizon colour all the way down.
            GroundBottomColor = Horizon,
            GroundHorizonColor = Horizon,
            SunAngleMax = 3f,
            SunCurve = 0.12f,
            UseDebanding = true,
        };

        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = sky },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightSkyContribution = 1f,
            // Held down so the sun, not the blue sky, decides what colour the ground is.
            AmbientLightEnergy = 0.5f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            TonemapExposure = 1.15f,
            TonemapWhite = 6f,
            FogEnabled = true,
            FogLightColor = Horizon,
            FogDensity = 0.0005f,
            // Fog takes its colour entirely from the sky behind it, so the far plain meets the
            // horizon in exactly the sky's colour rather than a guess at it.
            FogAerialPerspective = 1f,
            FogSkyAffect = 0f,
            FogSunScatter = 0.1f,
        };

        return new WorldEnvironment { Environment = environment };
    }

    /// <summary>Where the sun sits: 38 degrees up, in the south-south-west (bearing 215). Low enough that hills shade.</summary>
    internal static readonly Vector2 DefaultSun = new(38f, 215f);

    /// <param name="sun">Elevation above the horizon and compass bearing of the sun, degrees.</param>
    internal static DirectionalLight3D BuildSun(Vector2 sun)
        => new()
        {
            // A light shines along its -Z. Pitch it down by the elevation, then turn it so the
            // light travels away from the bearing the sun is at.
            RotationDegrees = new Vector3(-sun.X, 180f - sun.Y, 0f),
            LightColor = new Color(1f, 0.96f, 0.90f),
            LightEnergy = 1.8f,
            LightAngularDistance = 0.5f,
            ShadowEnabled = true,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits,
            DirectionalShadowMaxDistance = 300f,
            ShadowBlur = 0.7f,
        };
}
