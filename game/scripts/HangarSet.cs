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
/// set is on render layer 1, he is on layer 2 and the floor on both and on layer 3 (bit value 4), and each lamp's cull mask
/// in the file says which of them it lights: his own, the set's, or the ones that are only streaks in the wet floor. He has
/// layer 4 (bit value 8) to himself, for the few lamps that must not touch the floor either.
/// </para>
/// </remarks>
public static class HangarSet
{
    private const string Folder = "res://characters/hangar/";
    private const uint SetLayer = 1, FigureLayer = 2, FloorLayer = 4, FigureAlone = 8, SheenCaster = 16;

    /// <summary>The reference image's camera: where it stands, its upward tilt and its vertical field of view, degrees.</summary>
    public readonly record struct HeroCamera(Vector3 Position, float PitchUp, float FieldOfView);

    /// <summary>
    /// <c>--film</c>: everything on, supersampled and with the finest shadow filter, for a frame-locked recording where speed does not matter. Without it the scene is the one to play in:
    /// no more than 1080 lines of 3D however large the window, a light stand-in for his shadows, half the multisampling, no bounced light in
    /// screen space, cheaper lamps where the file has a "live" entry for one, and an even 30 frames a second (<c>--uncapped</c> lifts that).
    /// </summary>
    public static bool Film { get; } = OS.GetCmdlineUserArgs().Contains("--film");

    /// <summary>The most lines the 3D is drawn at when played; a larger window gets it scaled up.</summary>
    private const float LiveLines = 1080f;

    /// <summary>How the enlarged picture is sharpened: 0 is hardest, 2 softest. The engine's 0.2 drew worms in his clipped hair.</summary>
    private const float Sharpness = 1.5f;

    /// <summary>On film the 3D is drawn this much larger each way and shrunk: thin rails and seams stay whole.</summary>
    private const float FilmSupersampling = 1.5f;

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
            mesh.Layers = floor ? SetLayer | FigureLayer | FloorLayer : SetLayer;
            if (name is "Set_floor" or "Set.floor") Polish(mesh, data);
            else if (floor) Seams(mesh);
        }

        if (HangarRear.Exists && !OS.GetCmdlineUserArgs().Contains("--no-rear")) HangarRear.Build(parent, set);
        Room = new HangarRoom(set);

        var figureLamps = new Node3D { Name = "FigureLamps" };
        parent.AddChild(figureLamps);
        foreach (var light in data.GetProperty("lights").EnumerateArray())
        {
            if (Lamp(light) is not { } lamp) continue;
            ((lamp.LightCullMask & (FigureLayer | FigureAlone)) != 0 && (lamp.LightCullMask & SetLayer) == 0 ? figureLamps : parent).AddChild(lamp);
        }
        foreach (var card in data.GetProperty("glow_cards").GetProperty("cards").EnumerateArray()) parent.AddChild(GlowCard(card));
        parent.AddChild(new WorldEnvironment { Name = "HangarAir", Environment = Air(data) });

        parent.GetViewport().Msaa3D = Film ? Viewport.Msaa.Msaa4X : Viewport.Msaa.Msaa2X;
        parent.GetViewport().ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Smaa;      // the lens blur and the glow undo the multisampling along his outline
        parent.GetViewport().PositionalShadowAtlasSize = 8192;
        if (Film)
        {
            RenderingServer.PositionalSoftShadowFilterSetQuality(RenderingServer.ShadowQuality.SoftUltra);
            parent.GetViewport().Scaling3DScale = FilmSupersampling;
        }
        else
        {
            // About 25 ms a frame at 4K on the machine this was tuned on: a 60 Hz screen would show that as a mix of one and two refreshes. Two each is even.
            if (!OS.GetCmdlineUserArgs().Contains("--uncapped")) Engine.MaxFps = 30;
            var window = parent.GetWindow();
            FitLines(window);
            window.SizeChanged += () => FitLines(window);
        }

        var arguments = OS.GetCmdlineUserArgs();
        if (!arguments.Contains("--shot") && !arguments.Contains("--view") && !OS.GetCmdlineArgs().Contains("--write-movie")) Cover(parent);

        var camera = data.GetProperty("camera");
        HangarRear.LightUnseen(set, Vector(camera.GetProperty("godot_position")));
        return (new HeroCamera(Vector(camera.GetProperty("godot_position")),
            camera.GetProperty("pitch_up_deg").GetSingle(), camera.GetProperty("vertical_fov_deg").GetSingle()), figureLamps);
    }

    /// <summary>What keeps the player's camera out of the racks; null without the set.</summary>
    public static HangarRoom? Room { get; private set; }

    /// <summary>True until the cover starts to lift: whoever is behind it waits with his first move.</summary>
    public static bool Covered { get; private set; }

    /// <summary>
    /// A black cover while the first frames compile and upload what they need (0.4 s for the first one alone); it lifts once the picture
    /// has run evenly for a while, so nobody sees him freeze.
    /// </summary>
    private static void Cover(Node3D parent)
    {
        Covered = true;
        var layer = new CanvasLayer { Name = "Cover", Layer = 100 };
        var black = new ColorRect { Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore };
        black.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(black);
        parent.AddChild(layer);

        // Windows opens a program started from another one's terminal behind that one. On top and off again leaves it in front of the ordinary
        // windows; but switching it off gives a full-screen window its frame back, so full screen is set anew.
        var window = parent.GetWindow();
        var mode = window.Mode;
        window.AlwaysOnTop = true;
        window.AlwaysOnTop = false;
        if (mode is Window.ModeEnum.Fullscreen or Window.ModeEnum.ExclusiveFullscreen)
        {
            window.Mode = Window.ModeEnum.Windowed;
            window.Mode = mode;
        }

        window.GrabFocus();

        const int evenFrames = 30;
        const ulong slowest = 45_000, longest = 5_000_000;          // microseconds
        var tree = parent.GetTree();
        ulong first = 0, last = 0;
        var even = 0;
        void Watch()
        {
            var now = Time.GetTicksUsec();
            if (first == 0) first = now;
            even = last != 0 && now - last < slowest ? even + 1 : 0;
            last = now;
            if (even < evenFrames && now - first < longest) return;
            tree.ProcessFrame -= Watch;
            Covered = false;
            if (!GodotObject.IsInstanceValid(layer)) return;
            var fade = layer.CreateTween();
            fade.TweenProperty(black, "color:a", 0f, 0.8f);
            fade.TweenCallback(Callable.From(layer.QueueFree));
        }
        tree.ProcessFrame += Watch;
    }

    /// <summary>The wet floor's shine, trimmed to the picture it was matched to: Godot spreads the same roughness wider and blotchier than Cycles.</summary>
    private static void Polish(MeshInstance3D floor, JsonElement data)
    {
        if (!data.TryGetProperty("floor", out var look)) return;
        for (var i = 0; i < floor.Mesh.GetSurfaceCount(); i++)
        {
            if (floor.GetActiveMaterial(i) is not BaseMaterial3D material) continue;
            material.Roughness = look.GetProperty("roughness").GetSingle();
            material.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic;
            ContactShadow.TakeOn(material);
        }
    }

    /// <summary>The joints and drains in the floor take his boots' contact shadow as the concrete does; copies, since the racks wear the same steel.</summary>
    private static void Seams(MeshInstance3D mesh)
    {
        for (var i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
        {
            if (mesh.GetActiveMaterial(i)?.Duplicate() is not BaseMaterial3D material) continue;
            ContactShadow.TakeOn(material);
            mesh.SetSurfaceOverrideMaterial(i, material);
        }
    }

    private static void FitLines(Window window)
    {
        var scale = Mathf.Min(1f, LiveLines / Mathf.Max(1f, window.Size.Y));
        window.Scaling3DMode = scale < 1f ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear;
        window.Scaling3DScale = scale;
        window.FsrSharpness = Sharpness;
    }

    /// <summary>A bare floor and two lamps instead, seen by the same camera: for judging movement quickly, not looks.</summary>
    public static HeroCamera BuildPlain(Node3D parent)
    {
        parent.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(12f, 12f) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.32f, 0.33f, 0.35f), Roughness = 1f },
        });
        parent.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-48f, 38f, 0f), LightEnergy = 1.6f, ShadowEnabled = true, DirectionalShadowMaxDistance = 14f });
        parent.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-25f, -70f, 0f), LightEnergy = 0.6f });
        parent.AddChild(new WorldEnvironment
        {
            Environment = new Environment
            {
                BackgroundMode = Environment.BGMode.Color,
                BackgroundColor = new Color(0.5f, 0.53f, 0.56f),
                AmbientLightSource = Environment.AmbientSource.Color,
                AmbientLightColor = Colors.White,
                AmbientLightEnergy = 0.55f,
            },
        });
        parent.GetViewport().Msaa3D = Viewport.Msaa.Msaa2X;
        if (!Exists) return new HeroCamera(new Vector3(0f, 0.95f, 4.6f), 0f, 26f);
        using var doc = JsonDocument.Parse(FileAccess.GetFileAsString(Folder + "hangar.json"));
        var camera = doc.RootElement.GetProperty("camera");
        return new HeroCamera(Vector(camera.GetProperty("godot_position")), camera.GetProperty("pitch_up_deg").GetSingle(), camera.GetProperty("vertical_fov_deg").GetSingle());
    }

    /// <summary>
    /// Puts a figure on the layer the hangar's own lamps for him light. His shadows come from the stand-in that characters/morgan/import.gd
    /// set to cast them; on film his real meshes cast them instead, all but his dark reflection in the floor's sheen.
    /// </summary>
    /// <remarks>
    /// Godot redraws a lamp's shadow only when something moves on a layer the lamp lights. The sheen lamps light the floor alone, so without the
    /// floor's layer on the stand-in the reflection stayed where his boots had first stood.
    /// </remarks>
    public static void PlaceFigure(Node3D figure)
    {
        if (!OS.GetCmdlineUserArgs().Contains("--no-contact")) ContactShadow.Add(figure, FloorLayer);
        foreach (var mesh in figure.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
        {
            var name = mesh.Name.ToString();
            var standIn = name.EndsWith("_Shade");
            mesh.Layers = !standIn ? FigureLayer | FigureAlone
                : Film ? FloorLayer | SheenCaster
                : FigureLayer | FigureAlone | FloorLayer | SheenCaster;
            if (Film && !standIn && (name.StartsWith("Morgan_") || name == "Rifle_Mesh")) mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
        }
    }

    /// <summary>One lamp of the file, or null for one the live scene goes without.</summary>
    private static Light3D? Lamp(JsonElement light)
    {
        var godot = light.GetProperty("godot");
        JsonElement live = default;
        var cheaper = !Film && light.TryGetProperty("live", out live);
        if (cheaper && live.TryGetProperty("off", out _)) return null;
        bool Has(string key, out JsonElement value) => (cheaper && live.TryGetProperty(key, out value)) || godot.TryGetProperty(key, out value);
        JsonElement Of(string key) => Has(key, out var value) ? value : throw new System.IO.InvalidDataException($"hangar.json: a lamp lacks {key}");

        Light3D lamp;
        if (Of("node").GetString() == "AreaLight3D")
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
                SpotAngle = Of("spot_angle_deg").GetSingle(),
                SpotAttenuation = 2f,
                SpotRange = 30f,
                SpotAngleAttenuation = Has("spot_angle_attenuation", out var edge) ? edge.GetSingle() : 0.8f,
                LightSize = Of("light_size_m").GetSingle(),
            };
        }
        lamp.Name = light.GetProperty("name").GetString() ?? "Lamp";
        lamp.LightCullMask = light.GetProperty("cull_mask").GetUInt32();
        lamp.LightColor = Colour(light.GetProperty("colour_linear"));
        lamp.LightEnergy = Of("light_energy").GetSingle();
        lamp.ShadowEnabled = Of("shadow").GetBoolean();
        // Optional per lamp (scripts/godot/hangar.py): the lamps on him cast only his own shadow, on him and the floor.
        if (Has("shadow_caster_mask", out var casters)) lamp.ShadowCasterMask = casters.GetUInt32();
        if (Has("shadow_bias", out var bias)) lamp.ShadowBias = bias.GetSingle();
        if (Has("shadow_normal_bias", out var normalBias)) lamp.ShadowNormalBias = normalBias.GetSingle();
        if (Has("shadow_blur", out var blur)) lamp.ShadowBlur = blur.GetSingle();
        if (Has("range", out var range))
        {
            if (lamp is AreaLight3D area) area.AreaRange = range.GetSingle();
            else if (lamp is SpotLight3D spot) spot.SpotRange = range.GetSingle();
        }
        if (Has("specular", out var specular)) lamp.LightSpecular = specular.GetSingle();
        var at = Vector(Of("position"));
        lamp.LookAtFromPosition(at, at + Vector(Of("direction")), Vector(Of("up")));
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
            SsilEnabled = Film,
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
        if (exposure.TryGetProperty("tonemap_agx_white", out var white)) air.Set("tonemap_agx_white", white.GetSingle());
        return air;
    }

    private static Vector3 Vector(JsonElement a) => new(a[0].GetSingle(), a[1].GetSingle(), a[2].GetSingle());

    /// <summary>The file's colours are linear; Godot's colour properties are sRGB.</summary>
    private static Color Colour(JsonElement a) => new Color(a[0].GetSingle(), a[1].GetSingle(), a[2].GetSingle()).LinearToSrgb();
}
