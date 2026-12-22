using System.Linq;
using System.Text.Json;
using Godot;

namespace Hexcom.Game;

/// <summary>
/// The hangar of Sgt. Morgan's reference image as a set to stand him in: the model, its lamps, haze,
/// glow and grade, read from the two files the art scripts export.
/// </summary>
/// <remarks>
/// <para>
/// <c>hangar.glb</c> and <c>hangar.json</c> in <c>res://characters/hangar/</c> are written by
/// <c>art/characters/sgt_morgan/scripts/scene/export_set.py</c> and are not committed. The axes are
/// Godot's: he stands at the origin facing +Z and the reference's camera is at +Z looking back at him.
/// </para>
/// <para>
/// Godot's area lights cannot be narrowed, so the lamps meant for him would flood the racks. The
/// set is on render layer 1, he is on layer 2 and the floor on both, and each lamp's cull mask in the
/// file says which of them it lights.
/// </para>
/// </remarks>
public static class HangarSet
{
    private const string Folder = "res://characters/hangar/";
    private const uint SetLayer = 1, FigureLayer = 2;

    /// <summary>The reference image's camera: where it stands, its upward tilt and its vertical field of view, degrees.</summary>
    public readonly record struct HeroCamera(Vector3 Position, float PitchUp, float FieldOfView);

    public static bool Exists => ResourceLoader.Exists(Folder + "hangar.glb") && FileAccess.FileExists(Folder + "hangar.json");

    /// <summary>
    /// Builds the set under <paramref name="parent"/>. Returns the reference's camera, and the lamps
    /// that light only him, on a node to keep at his feet: left at his mark, he walks out of them into the dark.
    /// </summary>
    public static (HeroCamera Camera, Node3D FigureLamps) Build(Node3D parent)
    {
        using var doc = JsonDocument.Parse(FileAccess.GetFileAsString(Folder + "hangar.json"));
        var data = doc.RootElement;

        var set = GD.Load<PackedScene>(Folder + "hangar.glb").Instantiate<Node3D>();
        set.Name = "Hangar";
        parent.AddChild(set);
        foreach (var mesh in set.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
        {
            var name = mesh.Name.ToString();
            var floor = name.StartsWith("Set_floor") || name.StartsWith("Set.floor");
            mesh.Layers = floor ? SetLayer | FigureLayer : SetLayer;
        }

        var figureLamps = new Node3D { Name = "FigureLamps" };
        parent.AddChild(figureLamps);
        foreach (var light in data.GetProperty("lights").EnumerateArray())
        {
            var lamp = Lamp(light);
            (lamp.LightCullMask == FigureLayer ? figureLamps : parent).AddChild(lamp);
        }
        foreach (var card in data.GetProperty("glow_cards").GetProperty("cards").EnumerateArray()) parent.AddChild(GlowCard(card));
        parent.AddChild(new WorldEnvironment { Name = "HangarAir", Environment = Air(data) });

        parent.GetViewport().Msaa3D = Viewport.Msaa.Msaa4X;
        parent.GetViewport().PositionalShadowAtlasSize = 8192;

        var camera = data.GetProperty("camera");
        return (new HeroCamera(Vector(camera.GetProperty("godot_position")),
            camera.GetProperty("pitch_up_deg").GetSingle(), camera.GetProperty("vertical_fov_deg").GetSingle()), figureLamps);
    }

    /// <summary>Puts a figure on the layer the hangar's own lamps for him light.</summary>
    public static void PlaceFigure(Node figure)
    {
        foreach (var mesh in figure.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
            mesh.Layers = FigureLayer;
    }

    private static Light3D Lamp(JsonElement light)
    {
        var godot = light.GetProperty("godot");
        Light3D lamp;
        if (godot.GetProperty("node").GetString() == "AreaLight3D")
        {
            var size = light.GetProperty("size_m");
            lamp = new AreaLight3D
            {
                AreaSize = new Vector2(size[0].GetSingle(), size[1].GetSingle()),
                AreaAttenuation = 2f,
                AreaNormalizeEnergy = true,
                AreaRange = 30f,
            };
        }
        else
        {
            lamp = new SpotLight3D
            {
                SpotAngle = godot.GetProperty("spot_angle_deg").GetSingle(),
                SpotAttenuation = 2f,
                SpotRange = 30f,
                SpotAngleAttenuation = 0.8f,
                LightSize = godot.GetProperty("light_size_m").GetSingle(),
            };
        }
        lamp.Name = light.GetProperty("name").GetString() ?? "Lamp";
        lamp.LightCullMask = light.GetProperty("cull_mask").GetUInt32();
        lamp.LightColor = Colour(light.GetProperty("colour_linear"));
        lamp.LightEnergy = godot.GetProperty("light_energy").GetSingle();
        lamp.ShadowEnabled = godot.GetProperty("shadow").GetBoolean();
        var at = Vector(godot.GetProperty("position"));
        lamp.LookAtFromPosition(at, at + Vector(godot.GetProperty("direction")), Vector(godot.GetProperty("up")));
        return lamp;
    }

    /// <summary>A soft disc of light in the haze round a lamp, facing the reference's camera.</summary>
    private static MeshInstance3D GlowCard(JsonElement card)
    {
        var material = new ShaderMaterial
        {
            Shader = new Shader
            {
                Code = """
                    shader_type spatial;
                    render_mode blend_add, unshaded, shadows_disabled, depth_draw_never, fog_disabled;
                    uniform vec3 tint;
                    uniform float strength;
                    void fragment() { ALBEDO = tint * strength * pow(max(0.0, 1.0 - length(UV - 0.5) * 2.0), 1.8); }
                    """,
            },
        };
        material.SetShaderParameter("tint", Vector(card.GetProperty("colour_linear")));
        material.SetShaderParameter("strength", card.GetProperty("strength").GetSingle());
        return new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = Vector2.One * 2f * card.GetProperty("radius_m").GetSingle() },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = Vector(card.GetProperty("godot_position")),
        };
    }

    private static Environment Air(JsonElement data)
    {
        var exposure = data.GetProperty("exposure").GetProperty("godot");
        var haze = data.GetProperty("fog");
        var fog = haze.GetProperty("godot");
        var air = new Environment
        {
            BackgroundMode = Environment.BGMode.Color,
            BackgroundColor = Colors.Black,
            AmbientLightSource = Environment.AmbientSource.Color,
            AmbientLightColor = Colour(data.GetProperty("world").GetProperty("godot_ambient_linear")),
            AmbientLightEnergy = 1f,
            TonemapMode = Environment.ToneMapper.Agx,
            TonemapExposure = exposure.GetProperty("tonemap_exposure").GetSingle(),
            SsrEnabled = true,
            SsrMaxSteps = 96,
            SsaoEnabled = true,
            SsilEnabled = true,
            FogEnabled = true,
            FogMode = Environment.FogModeEnum.Depth,
            FogLightColor = Colour(haze.GetProperty("colour_linear")),
            FogLightEnergy = 1f,
            FogDensity = fog.GetProperty("fog_density").GetSingle(),
            FogDepthBegin = fog.GetProperty("fog_depth_begin").GetSingle(),
            FogDepthEnd = fog.GetProperty("fog_depth_end").GetSingle(),
            FogDepthCurve = fog.GetProperty("fog_depth_curve").GetSingle(),
            FogSkyAffect = 0f,
            GlowEnabled = true,
            GlowIntensity = 0.35f,
            GlowBloom = 0f,
            GlowHdrThreshold = 1.5f,
            GlowBlendMode = Environment.GlowBlendModeEnum.Additive,
        };
        air.Set("tonemap_agx_contrast", exposure.GetProperty("tonemap_agx_contrast").GetSingle());
        return air;
    }

    private static Vector3 Vector(JsonElement a) => new(a[0].GetSingle(), a[1].GetSingle(), a[2].GetSingle());

    /// <summary>The file's colours are linear; Godot's colour properties are sRGB.</summary>
    private static Color Colour(JsonElement a) => new Color(a[0].GetSingle(), a[1].GetSingle(), a[2].GetSingle()).LinearToSrgb();
}
