using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Hexcom.Game;

/// <summary>
/// The half of the hangar the reference image does not show, so that the player can turn all the way round him: door wall, side
/// aisle, right wall, roof, floor paint, props and the ship's stern. Written by <c>art/characters/sgt_morgan/scripts/scene/rear.py</c>
/// as <c>rear.glb</c>, <c>rear.json</c> and <c>rear_decals.png</c> beside the set itself; without them the hangar is what it was.
/// </summary>
/// <remarks>
/// <para>
/// Its light is baked into the vertex colours and its surfaces are unshaded, so it costs no lamps and no shadows. It borrows the paints
/// of <c>hangar.glb</c> by name. Nothing of it lies inside the reference camera's view, and none of its few real lamps lights
/// anything that camera sees: they reach the floor's layer (its wet shine) and the ship's hull alone.
/// </para>
/// </remarks>
public static class HangarRear
{
    private const string Folder = "res://characters/hangar/";
    private const uint RearLayer = 32, HullLayer = 64, FloorLayers = 1 | 2 | 4;

    public static bool Exists => ResourceLoader.Exists(Folder + "rear.glb") && FileAccess.FileExists(Folder + "rear.json");

    /// <summary>light = rgb ^ power * peak is what a white surface there sends out; the bumps lean it towards the lamps overhead.</summary>
    private const string Paint = """
        shader_type spatial;
        render_mode unshaded, cull_disabled, shadows_disabled;
        uniform sampler2D base : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D orm : hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D bumps : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform vec3 tone = vec3(1.0);
        uniform float peak = 2.0;
        uniform float power = 3.0;
        uniform float gain = 1.0;
        uniform vec3 bounce = vec3(0.0);
        varying vec3 world;
        varying vec3 facing;
        void vertex() {
            world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            facing = MODEL_NORMAL_MATRIX * NORMAL;
        }
        void fragment() {
            vec3 light = pow(max(COLOR.rgb, vec3(0.0)), vec3(power)) * peak * gain;
            // the glow of the lit floor round him, which the bake leaves out: the more a face looks that way, the more
            float seen = dot(normalize(facing), normalize(vec3(0.0, 2.5, 0.0) - world)) * 0.5 + 0.5;
            light += bounce * mix(0.35, 1.0, seen * seen);
            vec3 o = texture(orm, UV).rgb;
            vec2 b = texture(bumps, UV).xy * 2.0 - 1.0;
            vec3 n = normalize(NORMAL + TANGENT * b.x * 0.9 + BINORMAL * b.y * 0.9);
            vec3 up = normalize((VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz * 0.9 + NORMAL * 0.7);
            float lean = clamp(max(dot(n, up), 0.0) / max(dot(NORMAL, up), 0.25), 0.45, 1.7);
            float sheen = (1.0 - o.g) * pow(1.0 - clamp(dot(n, VIEW), 0.0, 1.0), 4.0) * 0.35;
            ALBEDO = (texture(base, UV).rgb * tone * COLOR.a * mix(1.0, o.r, 0.6) * lean + sheen) * light;
        }
        """;

    private const string Decal = """
        shader_type spatial;
        render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_mix;
        uniform sampler2D base : source_color, filter_linear_mipmap_anisotropic;
        uniform float peak = 2.0;
        uniform float power = 3.0;
        uniform float gain = 1.0;
        void fragment() {
            vec4 c = texture(base, UV);
            ALBEDO = c.rgb * pow(max(COLOR.rgb, vec3(0.0)), vec3(power)) * peak * gain;
            ALPHA = c.a;
        }
        """;

    /// <summary>A sheet a millimetre over the floor that adds the dull part of the light on it.</summary>
    private const string FloorLight = """
        shader_type spatial;
        render_mode unshaded, shadows_disabled, depth_draw_never, blend_add, fog_disabled;
        uniform sampler2D base : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform float peak = 2.0;
        uniform float power = 3.0;
        uniform float gain = 1.0;
        void fragment() { ALBEDO = texture(base, UV).rgb * pow(max(COLOR.rgb, vec3(0.0)), vec3(power)) * peak * gain * COLOR.a; }
        """;

    private const string Flat = """
        shader_type spatial;
        render_mode unshaded, cull_disabled, shadows_disabled;
        uniform vec3 glow;
        void fragment() { ALBEDO = glow; }
        """;

    /// <summary>Lit haze: a disc that always faces the camera and thins out when the camera comes near it.</summary>
    private const string Haze = """
        shader_type spatial;
        render_mode unshaded, shadows_disabled, depth_draw_never, blend_add, fog_disabled;
        uniform vec3 tint;
        uniform float strength;
        varying float far;
        void vertex() {
            MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
            far = smoothstep(3.0, 9.0, length((MODELVIEW_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz));
        }
        void fragment() { ALBEDO = tint * strength * far * pow(max(0.0, 1.0 - length(UV - 0.5) * 2.0), 1.6); }
        """;

    /// <summary>The glow of the floor on things standing free on it, linear.</summary>
    private static readonly Vector3 Bounce = new(0.24f, 0.29f, 0.35f);

    /// <summary>
    /// The set's own crates right of the picture's edge, which no lamp reaches: light added on top, but only on what the reference's camera
    /// does not see, because it looks past it or at its far side. So that view stays as it is to the pixel.
    /// </summary>
    private const string Unseen = """
        shader_type spatial;
        render_mode unshaded, shadows_disabled, blend_add, depth_draw_never, fog_disabled;
        uniform sampler2D base : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D orm : hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform vec3 tone = vec3(1.0);
        uniform vec3 bounce;
        uniform vec3 hero;
        varying vec3 world;
        varying vec3 facing;
        void vertex() {
            world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            facing = MODEL_NORMAL_MATRIX * NORMAL;
        }
        void fragment() {
            vec3 n = normalize(facing);
            vec3 there = world - hero;
            float beside = smoothstep(0.395, 0.425, abs(there.x) / max(-there.z, 0.01));     // the picture ends at 0.39
            float behind = smoothstep(0.02, 0.2, dot(n, normalize(there)));
            float seen = dot(n, normalize(vec3(0.0, 2.5, 0.0) - world)) * 0.5 + 0.5;
            ALBEDO = texture(base, UV).rgb * tone * mix(1.0, texture(orm, UV).r, 0.6) * bounce * mix(0.35, 1.0, seen * seen) * max(beside, behind);
        }
        """;

    private static readonly string[] Dark = ["Set_chest", "Set_case_b_001", "Set_case_a_96"];

    /// <summary>Lights those crates for a player walking round, given where the reference's camera stands.</summary>
    public static void LightUnseen(Node3D set, Vector3 hero)
    {
        Shader shader = new() { Code = Unseen };
        foreach (var mesh in set.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Where(m => Dark.Contains(m.Name.ToString())))
        {
            for (var i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
            {
                if (mesh.GetActiveMaterial(i)?.Duplicate() is not BaseMaterial3D own) continue;
                var tone = own.AlbedoColor.SrgbToLinear();
                var light = new ShaderMaterial { Shader = shader };
                light.SetShaderParameter("base", own.AlbedoTexture);
                light.SetShaderParameter("orm", own.RoughnessTexture);
                light.SetShaderParameter("tone", new Vector3(tone.R, tone.G, tone.B));
                light.SetShaderParameter("bounce", Bounce * (mesh.Name == "Set_chest" ? 0.3f : 0.7f));      // the red chest straddles the picture's edge: half lit, so not bright
                light.SetShaderParameter("hero", hero);
                own.NextPass = light;                           // a copy: the racks wear the same paints
                mesh.SetSurfaceOverrideMaterial(i, own);
            }
        }
    }

    private static Node3D? _header;

    /// <summary>
    /// Whether the player's own camera is looking. One new piece, the beam under the portal's cut-off columns, stands behind him in the
    /// reference's view; the reference's and the film's cameras go without it, so not a pixel of theirs changes when he shifts his weight.
    /// </summary>
    public static bool PlayersView { set { if (GodotObject.IsInstanceValid(_header)) _header!.Visible = value; } }

    /// <summary>Adds the rear half under <paramref name="parent"/>, taking the paints from <paramref name="set"/>.</summary>
    public static void Build(Node3D parent, Node3D set)
    {
        using var doc = JsonDocument.Parse(FileAccess.GetFileAsString(Folder + "rear.json"));
        var data = doc.RootElement;

        var paints = new Dictionary<string, BaseMaterial3D>();
        foreach (var mesh in set.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
        {
            if (mesh.Name.ToString().Contains("dropship")) mesh.Layers |= HullLayer;
            for (var i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
                if (mesh.Mesh.SurfaceGetMaterial(i) is BaseMaterial3D material) paints.TryAdd(material.ResourceName, material);
        }

        var rear = GD.Load<PackedScene>(Folder + "rear.glb").Instantiate<Node3D>();
        rear.Name = "HangarRear";
        parent.AddChild(rear);
        Shader paint = new() { Code = Paint }, decal = new() { Code = Decal }, floor = new() { Code = FloorLight }, flat = new() { Code = Flat };
        var lamps = data.GetProperty("lamps");
        var made = new Dictionary<string, Material>();
        var missing = new SortedSet<string>();
        foreach (var mesh in rear.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
        {
            if (mesh.Name.ToString().Contains("header")) (_header = mesh).Visible = false;
            mesh.Layers = RearLayer;
            mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            var name_ = mesh.Name.ToString();
            if (name_.Contains("floor") && name_.Contains("slab"))
            {
                // The far sheet of the set's own floor carried on, mirrored, over the plain one: an ordinary floor under the ordinary lamps.
                mesh.Layers = FloorLayers;
                for (var i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
                    if (paints.TryGetValue("Set.floor.far", out var slab)) mesh.SetSurfaceOverrideMaterial(i, slab);
                continue;
            }
            var sheet = name_.Contains("floor");
            for (var i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
            {
                var name = mesh.Mesh.SurfaceGetMaterial(i)?.ResourceName ?? "";
                // Crates and drums stand free on the floor, in nobody's lamp: without the floor's glow they were black boxes.
                var prop = name_.Contains("props");
                var key = sheet ? name + "+" : prop ? name + "*" : name;
                if (!made.TryGetValue(key, out var material))
                {
                    made[key] = material = Make(name, sheet);
                    if (prop && material is ShaderMaterial lit && lit.Shader == paint) lit.SetShaderParameter("bounce", Bounce * (name.StartsWith("Set.red") ? 0.35f : 1f));      // red draws the eye off him
                }
                mesh.SetSurfaceOverrideMaterial(i, material);
            }
        }
        if (missing.Count > 0) GD.PushWarning($"rear.glb wants paints that hangar.glb lacks: {string.Join(", ", missing)}");

        foreach (var light in data.GetProperty("lights").EnumerateArray()) parent.AddChild(Lamp(light));
        Shader haze = new() { Code = Haze };
        foreach (var card in data.GetProperty("cards").EnumerateArray())
        {
            var air = new ShaderMaterial { Shader = haze };
            air.SetShaderParameter("tint", Vector(card.GetProperty("colour_linear")));
            air.SetShaderParameter("strength", card.GetProperty("strength").GetSingle());
            parent.AddChild(new MeshInstance3D
            {
                Mesh = new QuadMesh { Size = Vector2.One * 2f * card.GetProperty("radius_m").GetSingle() },
                MaterialOverride = air,
                Layers = RearLayer,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Position = Vector(card.GetProperty("godot_position")),
            });
        }

        Material Make(string name, bool sheet)
        {
            if (lamps.TryGetProperty(name.Replace("Set.", ""), out var lamp))
            {
                var glow = new ShaderMaterial { Shader = flat };
                glow.SetShaderParameter("glow", Vector(lamp.GetProperty("emission_linear")));
                return glow;
            }
            var result = new ShaderMaterial { Shader = sheet ? floor : name is "Set.R.decal" or "Set.label" ? decal : paint };
            result.SetShaderParameter("peak", data.GetProperty("peak").GetSingle());
            result.SetShaderParameter("power", data.GetProperty("power").GetSingle());
            result.SetShaderParameter("gain", data.GetProperty(sheet ? "gain_floor" : "gain").GetSingle());
            if (name == "Set.R.decal")
            {
                result.SetShaderParameter("base", GD.Load<Texture2D>(Folder + "rear_decals.png"));
                result.RenderPriority = 1;
                return result;
            }
            if (!paints.TryGetValue(name, out var like) && !paints.TryGetValue(name.Replace(".edge", ""), out like))
            {
                if (name != "Set.glass") missing.Add(name);
                var dark = new ShaderMaterial { Shader = flat };
                dark.SetShaderParameter("glow", new Vector3(.0010f, .0013f, .0016f));
                return dark;
            }
            result.SetShaderParameter("base", like.AlbedoTexture);
            if (sheet || name == "Set.label") return result;
            var tone = like.AlbedoColor.SrgbToLinear();
            result.SetShaderParameter("tone", new Vector3(tone.R, tone.G, tone.B));
            result.SetShaderParameter("orm", like.RoughnessTexture);
            result.SetShaderParameter("bumps", like.NormalTexture);
            return result;
        }
    }

    private static SpotLight3D Lamp(JsonElement light)
    {
        var lamp = new SpotLight3D
        {
            Name = light.GetProperty("name").GetString() ?? "Rear",
            LightCullMask = light.GetProperty("mask").GetUInt32(),
            LightEnergy = light.GetProperty("energy").GetSingle(),
            LightSpecular = light.GetProperty("specular").GetSingle(),
            LightColor = new Color(light.GetProperty("colour_linear")[0].GetSingle(), light.GetProperty("colour_linear")[1].GetSingle(), light.GetProperty("colour_linear")[2].GetSingle()).LinearToSrgb(),
            SpotRange = light.GetProperty("range").GetSingle(),
            SpotAngle = light.GetProperty("angle").GetSingle(),
            SpotAngleAttenuation = light.GetProperty("edge").GetSingle(),
            SpotAttenuation = 2f,
            ShadowEnabled = false,
        };
        var at = Vector(light.GetProperty("godot_position"));
        lamp.LookAtFromPosition(at, Vector(light.GetProperty("godot_target")), Vector3.Forward);
        return lamp;
    }

    private static Vector3 Vector(JsonElement a) => new(a[0].GetSingle(), a[1].GetSingle(), a[2].GetSingle());
}

/// <summary>
/// How far back the player's camera may stand from him before something of the set is in the way: the benches, rails and racks
/// close by on his right, the portal behind him, and the roof.
/// </summary>
/// <remarks>
/// The boxes round the pieces, not their triangles: a camera between the shelves of a rack is no better than one inside a crate. The
/// allowance changes gradually with the angle (<see cref="PerDegree"/>), looking a little to every side, so the camera is
/// already drawing in before it reaches a rack's edge and does not jump there.
/// </remarks>
public sealed class HangarRoom
{
    private const float Margin = 0.45f, Ceiling = 6.9f, PerDegree = 0.22f;
    private const int Around = 36, Above = 12, Step = 4;           // degrees looked at to each side, above and below

    private readonly List<(Transform3D ToLocal, Aabb Box)> _boxes = [];

    public HangarRoom(Node3D set)
    {
        foreach (var mesh in set.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
        {
            var name = mesh.Name.ToString();
            if (name.Contains("floor") || name.Contains("shell") || name.Contains("truss") || name.Contains("strip")) continue;
            var scale = mesh.GlobalTransform.Basis.Scale;
            var box = mesh.GetAabb();
            var grow = new Vector3(Margin / scale.X, Margin / scale.Y, Margin / scale.Z);
            _boxes.Add((mesh.GlobalTransform.AffineInverse(), new Aabb(box.Position - grow, box.Size + grow * 2f)));
        }
    }

    /// <summary>The longest distance from <paramref name="subject"/> along (yaw, pitch), radians, that keeps the view clear; no more than <paramref name="wanted"/>.</summary>
    public float Allow(Vector3 subject, float yaw, float pitch, float wanted)
    {
        var allowed = wanted;
        for (var y = -Around; y <= Around; y += Step)
        {
            for (var p = -Above; p <= Above; p += Step)
            {
                var ease = PerDegree * Mathf.Sqrt(y * y + p * p);
                if (ease >= allowed) continue;
                var (a, b) = (yaw + Mathf.DegToRad(y), Mathf.Clamp(pitch + Mathf.DegToRad(p), -0.2f, 1.5f));
                var back = new Vector3(-Mathf.Sin(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Cos(a) * Mathf.Cos(b));
                allowed = Mathf.Min(allowed, Clear(subject, back, allowed) + ease);
            }
        }
        return allowed;
    }

    private float Clear(Vector3 from, Vector3 towards, float far)
    {
        if (towards.Y > 1e-3f) far = Mathf.Min(far, Mathf.Max(0f, Ceiling - from.Y) / towards.Y);
        foreach (var (toLocal, box) in _boxes)
        {
            var o = toLocal * from;
            var d = toLocal.Basis * towards;
            float enter = 0f, leave = far;
            var hit = true;
            for (var i = 0; i < 3 && hit; i++)
            {
                float lo = box.Position[i], hi = lo + box.Size[i];
                if (Mathf.Abs(d[i]) < 1e-6f) { hit = o[i] >= lo && o[i] <= hi; continue; }
                var (t0, t1) = ((lo - o[i]) / d[i], (hi - o[i]) / d[i]);
                if (t0 > t1) (t0, t1) = (t1, t0);
                enter = Mathf.Max(enter, t0);
                leave = Mathf.Min(leave, t1);
                hit = enter <= leave;
            }
            // Someone standing inside a box already (the focus panned there) is not held by it.
            if (hit && enter > 0f) far = Mathf.Min(far, enter);
        }
        return far;
    }
}
