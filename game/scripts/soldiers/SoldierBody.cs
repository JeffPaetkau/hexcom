using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>What is drawn of a soldier: one skinned mesh, one weapon, and the ways of showing him.</summary>
internal sealed class SoldierBody
{
    private const string Folder = "res://assets/soldiers/";
    private static readonly Dictionary<string, Material> Materials = new();
    private static readonly Dictionary<string, Mesh> Meshes = new();

    private readonly Skeleton3D _skeleton;
    private readonly Morgan? _morgan;
    private readonly MeshInstance3D _figure, _gun;
    private readonly SoldierLook _look;
    private readonly MeshInstance3D _under;
    private Node3D? _core;
    private float _fade = 1, _fadeTo = 1, _fadeRate = 1, _heat;
    private float _shown = 1, _shownRate = 1;

    public SoldierBody(Node3D owner, SoldierLook look, WeaponSpec weapon)
    {
        _look = look;
        _morgan = Morgan.Plays(look) ? new Morgan() : null;
        _skeleton = _morgan?.Skeleton ?? Rig.Build();
        owner.AddChild(_skeleton);
        Mesh? man = _morgan != null ? null : Load("man_" + Asset(look)), gun = _morgan != null ? null : Load("gun_" + weapon.Asset);
        if (_morgan != null)
        {
            _figure = _morgan.Worn;
            _gun = _morgan.Rifle;
            Parts = _morgan.Solid;
        }
        else
        {
            _figure = new MeshInstance3D { Name = "Figure", Mesh = man ?? Placeholder.Body(look), Skin = Rig.BuildSkin() };
            _skeleton.AddChild(_figure);
            _figure.Skeleton = new NodePath("..");
            _gun = new MeshInstance3D { Name = "Weapon", Mesh = gun ?? Placeholder.Gun(weapon) };
            Parts = new[] { _figure, _gun };
        }

        owner.AddChild(_gun);
        _under = new MeshInstance3D
        {
            Name = "Contact", Mesh = new PlaneMesh { Size = new Vector2(3.2f, 3.2f) }, MaterialOverride = Shader("contact"), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        owner.AddChild(_under);
        if (man != null) _figure.SetSurfaceOverrideMaterial(0, Solid(look.Faction == Faction.Squad ? "squad" : "enemy"));
        if (gun != null) _gun.SetSurfaceOverrideMaterial(0, Solid("weapons"));
        Color light = look.AccentOrDefault;
        bool ours = look.Faction == Faction.Squad;
        foreach (MeshInstance3D m in Parts)
        {
            m.SetInstanceShaderParameter("accent", light);
            m.SetInstanceShaderParameter("paint", ours ? light.Lerp(new Color(0.02f, 0.62f, 0.80f), 0.6f) : light.Lerp(new Color(0.74f, 0.15f, 0.04f), 0.75f));
            m.SetInstanceShaderParameter("glow", Glow);
            m.SetInstanceShaderParameter("rim", ours ? new Color(0.62f, 0.86f, 1.0f) : new Color(1.0f, 0.44f, 0.22f));
            m.SetInstanceShaderParameter("rim_power", ours ? 0.12f : look.Role == SoldierRole.Trooper ? 0.12f : 0.15f);
            m.SetInstanceShaderParameter("lift", ours ? 0.14f : 0.0f);
            // Without his armour he is a paler man all over: washed fatigues instead of black.
            if (look.Role == SoldierRole.Trooper && m == _figure) m.SetInstanceShaderParameter("wash", new Vector3(8.5f, 6.6f, 5.6f));
        }
        _gun.SetInstanceShaderParameter("stout", 0.011f);
    }

    private float Glow => _look.Faction == Faction.Squad ? 1.9f : 2.0f;

    /// <summary>What takes every way of showing him. Hair and eyes only come and go with the solid man.</summary>
    private MeshInstance3D[] Parts { get; }

    public SoldierHighlight Mode { get; private set; }

    /// <summary>The mesh for a role; named after him but for two.</summary>
    public static string Asset(SoldierLook look) => look.Role switch
    {
        SoldierRole.Trooper => "trooper" + Mathf.PosMod(look.Variant, 3) switch { 1 => "_b", 2 => "_c", _ => "" },
        SoldierRole.Sentry => "guard",
        SoldierRole.Sergeant => "heavy",
        _ => look.Role.ToString().ToLowerInvariant(),
    };

    /// <param name="ground">Height of the floor under him in his own space: not 0 when he is on a ladder or over a wall.</param>
    public void Write(PoseSolver solver, Transform3D gun, float ground)
    {
        if (_morgan != null) _morgan.Write(solver);
        else solver.Write(_skeleton);
        _gun.Transform = gun;
        _under.Position = new Vector3(0, ground + 0.012f, 0);
        Vector3 hips = solver.Joints[Rig.Pelvis], chest = solver.Joints[Rig.Chest] + solver.Turns[Rig.Chest] * new Vector3(0, 0.15f, 0);
        Blot("left", solver.Joints[Rig.FootL] + solver.Turns[Rig.FootL] * new Vector3(0, 0, -0.06f), 0.24f, Rig.AnkleHeight, 0.16f, 0.92f);
        Blot("right", solver.Joints[Rig.FootR] + solver.Turns[Rig.FootR] * new Vector3(0, 0, -0.06f), 0.24f, Rig.AnkleHeight, 0.16f, 0.92f);
        Blot("hips", hips, 0.62f, 0.15f, 1.35f, 0.95f);
        Blot("chest", chest, 0.58f, 0.15f, 1.55f, 0.85f);

        // Darkest when the part touches the ground, gone when it is `reach` above it.
        void Blot(string name, Vector3 at, float size, float rest, float reach, float most)
        {
            float up = Mathf.Clamp((at.Y - ground - rest) / reach, 0, 1);
            _under.SetInstanceShaderParameter(name, new Vector4(at.X, at.Z, size, most * (1 - up)));
        }
    }

    public void Highlight(SoldierHighlight mode, float seconds)
    {
        if (mode == Mode) return;
        Mode = mode;
        bool ours = _look.Faction == Faction.Squad;
        Color c = _look.AccentOrDefault;
        foreach (MeshInstance3D m in Parts)
        {
            m.MaterialOverride = mode == SoldierHighlight.None ? null : Hologram();
            m.CastShadow = mode == SoldierHighlight.None ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off;
            if (mode == SoldierHighlight.None) continue;
            bool ghost = mode == SoldierHighlight.Ghost, faint = mode == SoldierHighlight.Faint;
            Color body = ghost ? c.Lerp(new Color(0.75f, 0.78f, 0.82f), 0.65f) : c.Lerp(ours ? Colors.White : new Color(1, 0.12f, 0.05f), 0.25f);
            m.SetInstanceShaderParameter("tint", body with { A = ghost ? 0.17f : faint ? 0.07f : 0.24f });
            m.SetInstanceShaderParameter("edge", body.Lerp(Colors.White, ghost ? 0f : 0.15f) with { A = ghost ? 0.42f : faint ? 0.5f : 0.95f });
            m.SetInstanceShaderParameter("edge_width", ghost || faint ? 1.4f : 2.8f);
            m.SetInstanceShaderParameter("drift", ghost ? 0f : 1f);
        }

        _morgan?.ShowFine(mode == SoldierHighlight.None, 1 - _fade * _shown);
        _under.Visible = mode == SoldierHighlight.None;
        if (_core != null) _core.Visible = mode == SoldierHighlight.None;
        if (seconds <= 0) return;
        _shown = 0; _shownRate = 1 / seconds;
    }

    public void Fade(float to, float seconds)
    {
        _fadeTo = Mathf.Clamp(to, 0, 1);
        _fadeRate = seconds <= 0 ? 1e6f : 1 / seconds;
        if (seconds <= 0) Advance(1);
    }

    public void Hover(Color? edge)
    {
        foreach (MeshInstance3D m in Parts)
        {
            m.MaterialOverlay = edge == null || Mode != SoldierHighlight.None ? null : Shader("rim");
            if (edge is { } c) { m.SetInstanceShaderParameter("edge", c); m.SetInstanceShaderParameter("edge_width", 2.5f); }
        }
    }

    /// <summary>The data core: a lit canister in a frame, strapped low on his back.</summary>
    public void Carry(bool core)
    {
        if (!core) { _core?.QueueFree(); _core = null; return; }
        if (_core != null) return;
        var hang = new BoneAttachment3D { BoneName = _morgan != null ? "spine04" : "Spine" };
        _skeleton.AddChild(hang);
        _core = hang;
        var frame = new StandardMaterial3D { AlbedoColor = new Color(0.16f, 0.17f, 0.19f), Metallic = 0.6f, Roughness = 0.4f };
        var lit = new StandardMaterial3D { AlbedoColor = Colors.Black, EmissionEnabled = true, Emission = new Color(0.55f, 0.85f, 1f), EmissionEnergyMultiplier = 5 };
        Vector3 at = _morgan != null ? new(0, 0.045f, 0.180f) : new(0, 0.005f, 0.165f);
        void Add(Mesh mesh, Vector3 off, Material m) => hang.AddChild(new MeshInstance3D { Mesh = mesh, Position = at + off, RotationDegrees = new Vector3(0, 0, 90), MaterialOverride = m });
        // What it is strapped to: without it there is air between him and the core.
        hang.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.19f, 0.085f, 0.09f) }, Position = at + new Vector3(0, 0, -0.055f), MaterialOverride = frame });
        Add(new CylinderMesh { TopRadius = 0.050f, BottomRadius = 0.050f, Height = 0.20f, RadialSegments = 20 }, Vector3.Zero, lit);
        foreach (float x in new[] { -0.115f, 0f, 0.115f }) Add(new CylinderMesh { TopRadius = 0.066f, BottomRadius = 0.066f, Height = x == 0 ? 0.025f : 0.05f, RadialSegments = 20 }, new Vector3(x, 0, 0), frame);
    }

    /// <summary>The weapon's cell flares as it fires, and fades.</summary>
    public void Flash() => _heat = 1;

    public void Advance(float dt)
    {
        if (_heat > 0)
        {
            _heat = Mathf.Max(0, _heat - dt * 5);
            _gun.SetInstanceShaderParameter("glow", Glow * (1 + 2.5f * _heat));
        }

        if (_fade == _fadeTo && _shown >= 1) return;
        _fade = Mathf.MoveToward(_fade, _fadeTo, _fadeRate * dt);
        _shown = Mathf.Min(1, _shown + _shownRate * dt);
        float t = 1 - _fade * _shown;
        foreach (MeshInstance3D m in Parts) { m.Transparency = t; m.Visible = t < 0.999f; }
        _under.Transparency = t;
        _morgan?.ShowFine(Mode == SoldierHighlight.None, t);
    }

    private static Mesh? Load(string name)
    {
        if (Meshes.TryGetValue(name, out Mesh? m)) return m;
        string path = Folder + name + ".res";
        if (!ResourceLoader.Exists(path)) return null;
        return Meshes[name] = GD.Load<Mesh>(path);
    }

    private static Material Solid(string sheet)
    {
        if (Materials.TryGetValue(sheet, out Material? made)) return made;
        var m = new ShaderMaterial { Shader = GD.Load<Shader>(Folder + "soldier.gdshader") };
        foreach ((string slot, string file) in new[] { ("base", "base"), ("orm", "orm"), ("relief", "normal") })
        {
            m.SetShaderParameter(slot, GD.Load<Texture2D>($"{Folder}{sheet}_{file}.png"));
        }

        return Materials[sheet] = m;
    }

    private static ShaderMaterial Shader(string name)
    {
        if (Materials.TryGetValue(name, out Material? made)) return (ShaderMaterial)made;
        var m = new ShaderMaterial { Shader = GD.Load<Shader>(Folder + name + ".gdshader") };
        Materials[name] = m;
        return m;
    }

    private static ShaderMaterial Hologram()
    {
        ShaderMaterial depth = Shader("holo_depth"), fill = Shader("hologram"), edge = Shader("edge");
        depth.RenderPriority = 20; fill.RenderPriority = 21; edge.RenderPriority = 22;
        depth.NextPass = fill; fill.NextPass = edge;
        return depth;
    }
}

/// <summary>Boxes on the skeleton, for when a mesh is missing.</summary>
internal static class Placeholder
{
    private static readonly Dictionary<string, Mesh> Made = new();

    public static Mesh Body(SoldierLook look)
    {
        string key = $"{look.Faction}";
        if (Made.TryGetValue(key, out Mesh? made)) return made;
        bool ours = look.Faction == Faction.Squad;
        Color cloth = ours ? new Color(0.42f, 0.38f, 0.31f) : new Color(0.10f, 0.10f, 0.11f), plate = ours ? new Color(0.62f, 0.60f, 0.55f) : new Color(0.20f, 0.19f, 0.19f);
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        void Limb(int bone, Vector3 a, Vector3 b, float w, float d, Color c)
        {
            Vector3 along = b - a;
            Basis turn = PoseSolver.Between(Vector3.Up, along);
            var box = new BoxMesh { Size = new Vector3(w, along.Length(), d) };
            Godot.Collections.Array arrays = box.GetMeshArrays();
            Vector3[] v = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array(), n = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
            foreach (int i in arrays[(int)Mesh.ArrayType.Index].AsInt32Array())
            {
                st.SetColor(c); st.SetNormal(turn * n[i]);
                st.SetBones(new[] { bone, 0, 0, 0 }); st.SetWeights(new[] { 1f, 0, 0, 0 });
                st.AddVertex((a + b) / 2 + turn * v[i]);
            }
        }

        Vector3 R(int i) => Rig.Rest[i];
        Limb(Rig.Pelvis, R(0) + Vector3.Down * 0.08f, R(1), 0.32f, 0.22f, cloth);
        Limb(Rig.Spine, R(1), R(2), 0.30f, 0.22f, cloth);
        Limb(Rig.Chest, R(2), new Vector3(0, 1.56f, 0), 0.40f, 0.30f, plate);
        Limb(Rig.Neck, R(3), R(4), 0.12f, 0.12f, cloth);
        Limb(Rig.Head, R(4), R(4) + Vector3.Up * 0.24f, 0.21f, 0.26f, plate);
        Limb(Rig.Head, R(4) + new Vector3(0, 0.08f, -0.10f), R(4) + new Vector3(0, 0.15f, -0.10f), 0.17f, 0.09f, look.AccentOrDefault);
        foreach (int o in new[] { 5, 10 })
        {
            Limb(o + 1, R(o + 1), R(o + 2), 0.13f, 0.13f, plate); Limb(o + 2, R(o + 2), R(o + 3), 0.10f, 0.10f, cloth);
            Limb(o + 3, R(o + 3), R(o + 4), 0.10f, 0.06f, cloth); Limb(o + 4, R(o + 4), R(o + 4) + Vector3.Down * 0.07f, 0.09f, 0.05f, cloth);
        }

        foreach (int o in new[] { 15, 19 })
        {
            Limb(o, R(o), R(o + 1), 0.18f, 0.18f, cloth); Limb(o + 1, R(o + 1), R(o + 2), 0.13f, 0.14f, cloth);
            float x = R(o + 2).X;
            Limb(o + 2, new Vector3(x, 0.06f, 0.07f), new Vector3(x, 0.06f, -0.16f), 0.11f, 0.12f, plate);
            Limb(o + 3, new Vector3(x, 0.035f, -0.15f), new Vector3(x, 0.035f, -0.26f), 0.10f, 0.07f, plate);
        }

        ArrayMesh mesh = st.Commit();
        mesh.SurfaceSetMaterial(0, new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.8f });
        return Made[key] = mesh;
    }

    public static Mesh Gun(WeaponSpec w)
    {
        if (Made.TryGetValue(w.Asset, out Mesh? made)) return made;
        var st = new SurfaceTool();
        void Box(Vector3 at, Vector3 size) => st.AppendFrom(new BoxMesh { Size = size }, 0, new Transform3D(Basis.Identity, at));
        float y = w.Muzzle.Y;
        Box(new Vector3(0, y, -0.05f), new Vector3(0.05f, 0.08f, 0.32f));
        Box(new Vector3(0, y, (w.Muzzle.Z - 0.2f) / 2), new Vector3(0.025f, 0.025f, -w.Muzzle.Z - 0.2f));
        Box(new Vector3(0, y, w.ForeEnd.Z), new Vector3(0.045f, 0.05f, 0.2f));
        Box(new Vector3(0, 0, 0.01f), new Vector3(0.03f, 0.11f, 0.045f));
        Box(new Vector3(0, w.Butt.Y, w.Butt.Z * 0.75f), new Vector3(0.035f, 0.09f, w.Butt.Z * 0.5f));
        Box(new Vector3(0, w.Magazine.Y + 0.05f, w.Magazine.Z), new Vector3(0.025f, 0.14f, 0.06f));
        ArrayMesh mesh = st.Commit();
        mesh.SurfaceSetMaterial(0, new StandardMaterial3D { AlbedoColor = new Color(0.08f, 0.08f, 0.09f), Roughness = 0.5f, Metallic = 0.4f });
        return Made[w.Asset] = mesh;
    }
}
