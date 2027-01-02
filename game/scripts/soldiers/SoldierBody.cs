using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>What is drawn of a soldier: one skinned mesh, one weapon, and the ways of showing him.</summary>
internal sealed class SoldierBody
{
    private const string Folder = "res://assets/soldiers/";
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Material> Materials = new();
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Mesh> Meshes = new();

    private readonly Hands _hands;
    private readonly Skeleton3D _skeleton;
    private readonly Morgan? _morgan;
    private readonly MeshInstance3D _figure, _gun;
    private readonly SoldierLook _look;
    private readonly MeshInstance3D _under;
    private Node3D? _core;
    private float _fade = 1, _fadeTo = 1, _fadeRate = 1;
    private float _shown = 1, _shownRate = 1;

    public SoldierBody(Node3D owner, SoldierLook look, WeaponSpec weapon)
    {
        _look = look;
        _owner = owner as Soldier;
        _skeleton = Rig.Build();
        owner.AddChild(_skeleton);
        Mesh? man = Fitting.Man(look.Outfit, Folder + "man_" + look.Outfit + ".res"), gun = Load("gun_" + weapon.Asset);
        _figure = new MeshInstance3D { Name = "Figure", Mesh = man ?? Placeholder.Body(look), Skin = Rig.BuildSkin() };
        _hands = new Hands(weapon);
        Hands.Grow(_skeleton, _figure.Skin);
        Halves(_skeleton, _figure.Skin);
        _skeleton.AddChild(_figure);
        _figure.Skeleton = new NodePath("..");
        _gun = new MeshInstance3D { Name = "Weapon", Mesh = gun ?? Placeholder.Gun(weapon) };
        _morgan = Morgan.Plays(look) ? new Morgan(_skeleton) : null;
        Parts = _morgan == null ? new[] { _figure, _gun } : new[] { _figure, _gun, _morgan.Solid[0], _morgan.Solid[1] };
        owner.AddChild(_gun);
        _under = new MeshInstance3D
        {
            Name = "Contact", Mesh = new PlaneMesh { Size = new Vector2(3.2f, 3.2f) }, MaterialOverride = Shader("contact"), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        owner.AddChild(_under);
        for (int i = 0; man != null && i < man.GetSurfaceCount(); i++) _figure.SetSurfaceOverrideMaterial(i, Solid(Sheets[i], look.Faction));
        _side = look.Faction; _dressed = man != null;
        if (gun != null) _gun.SetSurfaceOverrideMaterial(0, Solid(weapon.Kind is WeaponKind.SquadRifle or WeaponKind.GuardRifle ? "rifles" : "weapons", look.Faction));
        // No two suits come off the bolt alike, or have been washed and crawled in as often.
        _figure.SetInstanceShaderParameter("cut", new Vector2(look.Chance(2), look.Chance(3)));
        _figure.SetInstanceShaderParameter("dusty", 0.25f + 0.75f * look.Chance(4));
        _figure.SetInstanceShaderParameter("washed", Vector3.One.Lerp(new Vector3(1.12f, 1.10f, 1.08f), look.Chance(5)) * (0.94f + 0.08f * look.Chance(6)));
        if (look.Role == SoldierRole.Trooper) _figure.SetInstanceShaderParameter("skin", look.Outfit switch { "off2" => new Vector3(0.27f, 0.18f, 0.17f), "off3" => new Vector3(0.44f, 0.33f, 0.29f), _ => new Vector3(0.51f, 0.42f, 0.38f) });
        _gun.SetInstanceShaderParameter("dusty", 0.15f + 0.5f * look.Chance(4));
        _gun.SetInstanceShaderParameter("stout", 0.004f);
    }

    /// <summary>The joints that have a bone half way round their bend (joints.py, in this order): without one, cloth and plates on a hip or a knee are drawn in towards the joint as it bends.</summary>
    private static readonly (string Name, int Upper, int Lower)[] Joined =
    {
        ("KneeL", Rig.ThighL, Rig.ShinL), ("KneeR", Rig.ThighR, Rig.ShinR), ("HipL", Rig.Pelvis, Rig.ThighL), ("HipR", Rig.Pelvis, Rig.ThighR),
        ("ElbowL", Rig.UpperArmL, Rig.LowerArmL), ("ElbowR", Rig.UpperArmR, Rig.LowerArmR), ("ShoulderL", Rig.ClavicleL, Rig.UpperArmL), ("ShoulderR", Rig.ClavicleR, Rig.UpperArmR),
    };

    private static void Halves(Skeleton3D skeleton, Skin skin)
    {
        foreach ((string name, int upper, int lower) in Joined)
        {
            int bone = skeleton.AddBone(name);
            skeleton.SetBoneParent(bone, upper);
            skeleton.SetBoneRest(bone, new Transform3D(Basis.Identity, Rig.Rest[lower] - Rig.Rest[upper]));
            skeleton.SetBonePosePosition(bone, Rig.Rest[lower] - Rig.Rest[upper]);
            skin.AddBind(bone, new Transform3D(Basis.Identity, -Rig.Rest[lower]));
        }
    }

    private const int FirstHalf = Rig.Count + 2 * Hands.PerHand;
    private readonly Quaternion[] _halves = System.Array.ConvertAll(Joined, _ => Quaternion.Identity);

    /// <summary>The colour of an army's straps, pouches and packs.</summary>
    internal static Color Webbing(Faction side) => side == Faction.Squad ? new Color(0.225f, 0.210f, 0.162f) : new Color(0.205f, 0.210f, 0.160f);

    /// <summary>What takes every way of showing him. Hair and eyes only come and go with the solid man.</summary>
    private MeshInstance3D[] Parts { get; }

    /// <summary>Something small in his right fist, its long side across the palm with the far end at the thumb.</summary>
    public Node3D Hold(int bone, Mesh what) => Hold(bone, what, new Vector3(0, 0, 0.022f), null, false);

    /// <param name="off">From the middle of the palm: along the fingers, across them, out of the palm.</param>
    /// <param name="with">What it belongs to and goes away with.</param>
    /// <param name="upright">Its own y lies across the palm, as a sphere's or a cylinder's does; else its x.</param>
    public Node3D Hold(int bone, Mesh what, Vector3 off, Node3D? with, bool upright)
    {
        Node3D hang = with ?? new BoneAttachment3D { BoneName = _skeleton.GetBoneName(bone) };
        if (with == null) _skeleton.AddChild(hang);
        Transform3D palm = Rig.PalmR;
        Basis across = upright ? palm.Basis : new Basis(palm.Basis.Y, palm.Basis.Z, palm.Basis.X);
        hang.AddChild(new MeshInstance3D { Mesh = what, Transform = new Transform3D(across, palm.Origin - Rig.Rest[bone] + palm.Basis * off) });
        return hang;
    }

    /// <summary>His clothes and all, for measuring.</summary>
    internal MeshInstance3D Figure => _figure;
    internal void Round(bool on) => _hands.Round = on;
    internal MeshInstance3D Gun => _gun;
    internal MeshInstance3D Face => _morgan == null ? _figure : _morgan.Solid[0];

    public SoldierHighlight Mode { get; private set; }

    /// <summary>How much the ground rises under him to his right and to his back, metres a metre.</summary>
    public Vector2 Slope { get; set; }

    /// <param name="ground">Height of the floor under him in his own space: not 0 when he is on a ladder or over a wall.</param>
    public void Write(PoseSolver solver, Transform3D gun, float ground)
    {
        solver.Write(_skeleton);
        _hands.Write(_skeleton, solver.OpenL, solver.OpenR, solver.Press);
        _morgan?.Write(solver);
        for (int i = 0; i < Joined.Length; i++)
        {
            Quaternion half = Quaternion.Identity.Slerp((solver.Turns[Joined[i].Upper].Transposed() * solver.Turns[Joined[i].Lower]).Orthonormalized().GetRotationQuaternion(), 0.5f);
            if (!PoseSolver.Same(half, _halves[i])) _skeleton.SetBonePoseRotation(FirstHalf + i, _halves[i] = half);
        }

        if (Lively && _figure.IsInsideTree()) { Live(solver); Near(); }
        _gun.Transform = gun;
        _under.Position = new Vector3(0, ground + 0.012f, 0);
        if (Slope != _slope) _under.SetInstanceShaderParameter(SlopeName, _slope = Slope);
        Vector3 hips = solver.Joints[Rig.Pelvis], chest = solver.Joints[Rig.Chest] + solver.Turns[Rig.Chest] * new Vector3(0, 0.15f, 0);
        Blot(0, solver.Joints[Rig.FootL] + solver.Turns[Rig.FootL] * new Vector3(0, 0, -0.06f), 0.32f, Rig.AnkleHeight, 0.16f, 0.95f);
        Blot(1, solver.Joints[Rig.FootR] + solver.Turns[Rig.FootR] * new Vector3(0, 0, -0.06f), 0.32f, Rig.AnkleHeight, 0.16f, 0.95f);
        Blot(2, hips, 0.80f, 0.15f, 1.5f, 0.70f);
        Blot(3, chest, 0.72f, 0.15f, 1.6f, 0.55f);

        // Darkest when the part touches the ground, gone when it is `reach` above it.
        void Blot(int which, Vector3 at, float size, float rest, float reach, float most)
        {
            float up = Mathf.Clamp((at.Y - ground - rest) / reach, 0, 1);
            var blot = new Vector4(at.X, at.Z, size, most * (1 - up));
            if ((blot - _blots[which]).LengthSquared() < 1e-6f) return;
            _under.SetInstanceShaderParameter(BlotNames[which], _blots[which] = blot);
        }
    }

    /// <summary><c>--rigid</c> turns it off, to see what it costs.</summary>
    private static readonly bool Lively = !OS.GetCmdlineUserArgs().Contains("--rigid");

    /// <summary>What hangs on him swings a little behind him, and his cloth folds where he bends. One spring for the whole man: his pouches need no bones.</summary>
    private void Live(PoseSolver solver)
    {
        float t = Mathf.Min(_passed, 0.05f);
        _passed = 0;
        Transform3D to = _figure.GlobalTransform;
        Vector3 hung = to * solver.Joints[Rig.Pelvis].Lerp(solver.Joints[Rig.Chest], 0.5f);
        if (t > 0)
        {
            if ((hung - _hung).LengthSquared() > 0.25f) (_lag, _swing) = (hung, Vector3.Zero);
            Vector3 speed = (hung - _hung).LimitLength(0.5f) / t;
            for (int i = 0; i < 3; i++)
            {
                Vector3 there = _hung.Lerp(hung, (i + 1) / 3f);
                _swing += (Stiff * (there - _lag) + Damp * (speed - _swing)) * (t / 3);
                _lag += _swing * (t / 3);
            }

            _hung = hung;
        }

        Vector3 sway = to.Basis.Inverse() * (_lag - hung).LimitLength(0.03f);
        if ((sway - _sway).LengthSquared() > 2.5e-7f) _figure.SetInstanceShaderParameter(SwayName, _sway = sway);
        var bend = new Vector3(Bent(Rig.UpperArmL, Rig.LowerArmL, Rig.HandL), Bent(Rig.UpperArmR, Rig.LowerArmR, Rig.HandR), Mathf.Max(Bent(Rig.ThighL, Rig.ShinL, Rig.FootL), Bent(Rig.ThighR, Rig.ShinR, Rig.FootR)));
        if ((bend - _bend).LengthSquared() > 4e-4f) _figure.SetInstanceShaderParameter(BendName, _bend = bend);

        float Bent(int from, int joint, int end) => Mathf.Clamp((solver.Joints[joint] - solver.Joints[from]).AngleTo(solver.Joints[end] - solver.Joints[joint]) / 1.9f, 0, 1);
    }

    private readonly Vector4[] _soaked = new Vector4[2];
    private static readonly StringName[] SoakNames = { "soaked", "soaked2" };

    /// <summary>Where his cloth is wet, in his own space, and how far.</summary>
    public void Soak(int which, Vector4 stain)
    {
        if ((stain - _soaked[which]).LengthSquared() < 1e-7f) return;
        _figure.SetInstanceShaderParameter(SoakNames[which], _soaked[which] = stain);
    }

    // Three swings a second, dying within two of them.
    private const float Stiff = 400, Damp = 12;
    private static readonly StringName SwayName = "sway", BendName = "bend";
    private float _passed;
    private Vector3 _hung, _lag, _swing, _sway, _bend;

    private static readonly StringName SlopeName = "slope";
    private static readonly StringName[] BlotNames = { "left", "right", "hips", "chest" };
    private readonly Vector4[] _blots = new Vector4[4];
    private Vector2 _slope = new(9, 9);

    public void Highlight(SoldierHighlight mode, float seconds)
    {
        if (mode == Mode) return;
        Mode = mode;
        // Marks on the picture, so they have the two sides' colours, greyed; the man himself has neither.
        Color body = _look.Faction == Faction.Squad ? new Color(0.72f, 0.80f, 0.84f) : new Color(0.84f, 0.62f, 0.54f);
        foreach (MeshInstance3D m in Parts)
        {
            m.MaterialOverride = mode == SoldierHighlight.None ? null : Hologram();
            m.CastShadow = mode == SoldierHighlight.None ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off;
            if (mode == SoldierHighlight.None) continue;
            bool ghost = mode == SoldierHighlight.Ghost, faint = mode == SoldierHighlight.Faint;
            m.SetInstanceShaderParameter("tint", body with { A = ghost ? 0.14f : faint ? 0.06f : 0.22f });
            m.SetInstanceShaderParameter("edge", body with { A = ghost ? 0.30f : faint ? 0.45f : 0.75f });
            m.SetInstanceShaderParameter("edge_width", ghost || faint ? 1.0f : 1.6f);
        }

        Overlay();
        _morgan?.ShowFine(mode == SoldierHighlight.None, 1 - _fade * _shown);
        _under.Visible = mode == SoldierHighlight.None && _fade * _shown > 0.5f;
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
        _hovered = edge != null;
        Overlay();
        foreach (MeshInstance3D m in Parts)
        {
            if (edge is { } c) { m.SetInstanceShaderParameter("edge", c with { A = 0.6f }); m.SetInstanceShaderParameter("edge_width", 1.2f); }
        }
    }

    private static readonly StringName StandsName = "stands";
    private readonly Soldier? _owner;
    private bool _hovered, _whole = true;
    private Color? _through;

    /// <summary>How he shows through what he is behind; null for not at all. Only while he is a solid man.</summary>
    public void Through(Color? tint)
    {
        _through = tint;
        Overlay();
        foreach (MeshInstance3D m in Parts) if (tint is { } c) m.SetInstanceShaderParameter("through", c);
    }

    /// <summary>The line round him is his own shape, swollen, of which his depth hides all but the margin. While he fades he has no depth, and it would stand before him as a white shell.</summary>
    private void Overlay()
    {
        bool solid = Mode == SoldierHighlight.None, line = _hovered && _whole;
        Material? over = !solid ? null : _through != null ? Seen(line) : line ? Shader("rim") : null;
        foreach (MeshInstance3D m in Parts) m.MaterialOverlay = over;
    }

    /// <summary>For the checks: what is drawn over him, and whether he is half gone.</summary>
    internal (bool Any, bool Line, bool Fades) Over
    {
        get
        {
            Material? over = Parts[0].MaterialOverlay;
            bool line = false;
            for (Material? m = over; m != null; m = m.NextPass) line |= m is ShaderMaterial { Shader: { } s } && s.ResourcePath.EndsWith("rim.gdshader");
            return (over != null, line, Parts[0].Transparency > 0);
        }
    }

    /// <summary>The shapes of all before the line round any, and both before what is marked on the ground.</summary>
    private static ShaderMaterial Seen(bool hovered)
    {
        string key = $"through {hovered}";
        if (Materials.TryGetValue(key, out Material? made)) return (ShaderMaterial)made;
        ShaderMaterial Of(string file, int priority) => new() { Shader = GD.Load<Shader>($"{Folder}{file}.gdshader"), RenderPriority = priority };
        ShaderMaterial shape = Of("through", 10), edge = Of("through_edge", 11);
        shape.NextPass = edge;
        if (hovered) edge.NextPass = Of("rim", 12);
        Materials[key] = shape;
        return shape;
    }

    /// <summary>The data core: a drab metal case the size of a lunch box, strapped low on his back, with one small lamp.</summary>
    /// <summary>Something he wears on his back: where, in the chest's frame (see <see cref="PoseSolver.ChestFrame"/>).</summary>
    public Node3D OnBack(Node3D what, Transform3D at)
    {
        var hang = new BoneAttachment3D { BoneName = _skeleton.GetBoneName(Rig.Chest) };
        _skeleton.AddChild(hang);
        what.Transform = new Transform3D(at.Basis, Rig.Shoulders - Rig.Rest[Rig.Chest] + at.Origin);
        hang.AddChild(what);
        return hang;
    }

    public void Carry(bool core)
    {
        if (!core) { _core?.QueueFree(); _core = null; return; }
        if (_core != null) return;
        var hang = new BoneAttachment3D { BoneName = "Spine" };
        _skeleton.AddChild(hang);
        _core = hang;
        var shell = new StandardMaterial3D { AlbedoColor = new Color(0.30f, 0.31f, 0.27f), Metallic = 0.2f, Roughness = 0.62f };
        var strap = new StandardMaterial3D { AlbedoColor = Webbing(_look.Faction).Darkened(0.35f), Roughness = 0.95f, MetallicSpecular = 0.2f };
        var lamp = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.62f, 0.50f), EmissionEnabled = true, Emission = new Color(0.62f, 0.85f, 0.55f), EmissionEnergyMultiplier = 0.8f };
        Vector3 at = _look.Faction == Faction.Squad ? new(0, -0.060f, 0.185f) : new(0, 0.005f, 0.165f);
        void Add(Vector3 off, Vector3 size, Material m) => hang.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, Position = at + off, MaterialOverride = m });
        Add(Vector3.Zero, new Vector3(0.29f, 0.19f, 0.105f), shell);
        Add(new Vector3(0, 0.045f, 0), new Vector3(0.296f, 0.006f, 0.111f), strap);
        foreach (float x in new[] { -0.09f, 0.09f }) Add(new Vector3(x, 0, -0.01f), new Vector3(0.028f, 0.197f, 0.132f), strap);
        Add(new Vector3(0.0f, 0.078f, 0.054f), new Vector3(0.007f, 0.007f, 0.003f), lamp);
    }

    /// <summary>He has fired. Nothing on a rifle shows it but its muzzle, and that is the shot's business.</summary>
    public void Flash() { }

    public void Advance(float dt)
    {
        _passed += dt;
        if (_through != null && _owner != null)
        {
            Vector3 at = _owner.GlobalPosition;
            var stands = new Vector4(at.X, at.Y, at.Z, Mathf.Max(0.5f, _owner.HeadTop.Y - at.Y));
            foreach (MeshInstance3D m in Parts) m.SetInstanceShaderParameter(StandsName, stands);
        }
        if (_fade == _fadeTo && _shown >= 1) return;
        _fade = Mathf.MoveToward(_fade, _fadeTo, _fadeRate * dt);
        _shown = Mathf.Min(1, _shown + _shownRate * dt);
        float t = 1 - _fade * _shown;
        foreach (MeshInstance3D m in Parts) { m.Transparency = t; m.Visible = t < 0.999f; }
        if (_whole != t <= 0) { _whole = t <= 0; Overlay(); }
        // The dark under him does not take part in the fading, and may not stay behind to tell where he is.
        _under.Visible = Mode == SoldierHighlight.None && t < 0.5f;
        _morgan?.ShowFine(Mode == SoldierHighlight.None, t);
    }

    private static Mesh? Load(string name)
    {
        if (Meshes.TryGetValue(name, out Mesh? m)) return m;
        string path = Folder + name + ".res";
        if (!ResourceLoader.Exists(path)) return null;
        return Meshes[name] = GD.Load<Mesh>(path);
    }

    private static readonly string[] Sheets = { "worn", "kit" };
    private readonly Faction _side;
    private readonly bool _dressed;
    private bool _near;

    /// <summary>Weave, creases and pores cost as much as all else on him, and are finer than a pixel from a few metres on: only who stands before the camera wears them. The change is not seen, for they
    /// have faded out by then.</summary>
    private void Near()
    {
        if (!_dressed || _figure.GetViewport() is not { } view || view.GetCamera3D() is not { } eye) return;
        int high = view switch { Window w => w.Size.Y, SubViewport v => v.Size.Y, _ => 1080 };
        float pixel = Mathf.Max(0, eye.GlobalPosition.DistanceTo(_hung) - 0.9f) * 2 * Mathf.Tan(Mathf.DegToRad(eye.Fov) / 2) / Mathf.Max(1, high * view.Scaling3DScale);
        bool near = pixel < (_near ? 0.0064f : 0.0060f);
        if (near == _near) return;
        _near = near;
        for (int i = 0; i < Sheets.Length; i++) _figure.SetSurfaceOverrideMaterial(i, Solid(Sheets[i], _side, near));
    }

    /// <summary><c>--rim 0</c> turns the light along his outline off, to see what it does.</summary>
    private static readonly float Rim = OS.GetCmdlineUserArgs() is var a && System.Array.IndexOf(a, "--rim") is >= 0 and var i && i + 1 < a.Length ? a[i + 1].ToFloat() : 1f;

    private static Material Solid(string sheet, Faction side, bool near = false)
    {
        string key = $"{sheet} {side} {near}";
        if (Materials.TryGetValue(key, out Material? made)) return made;
        var m = new ShaderMaterial { Shader = GD.Load<Shader>(Folder + (near ? "soldier_near.gdshader" : "soldier.gdshader")) };
        foreach ((string slot, string file) in new[] { ("base", "base"), ("orm", "orm"), ("relief", "normal") }) m.SetShaderParameter(slot, GD.Load<Texture2D>($"{Folder}{sheet}_{file}.webp"));
        m.SetShaderParameter("print_", GD.Load<Texture2D>($"{Folder}{(side == Faction.Squad ? "squad" : "enemy")}_print.webp"));
        m.SetShaderParameter("webbing", Webbing(side));
        m.SetShaderParameter("lively", Lively);
        m.SetShaderParameter("creases", GD.Load<Texture2D>(Folder + "creases_normal.webp"));
        if (near) foreach (string fine in new[] { "weave", "crumple", "grain" }) m.SetShaderParameter(fine + "_", GD.Load<Texture2D>(Folder + fine + ".webp"));
        m.SetShaderParameter("slept_in", sheet == "kit" ? 0.45f : 1f);
        m.SetShaderParameter("tone", sheet == "kit" ? 0.72f : 1f);
        // Ours are cloth and dust, with a broad warm edge; theirs hard shells, whose edge is thin and has the colour of the sky.
        m.SetShaderParameter("rim", (side == Faction.Squad ? new Vector3(2.6f, 2.35f, 2.0f) : new Vector3(1.9f, 2.25f, 2.55f)) * Rim);
        m.SetShaderParameter("rim_narrow", side == Faction.Squad ? 2.2f : 3.0f);
        return Materials[key] = m;
    }

    private static ShaderMaterial Shader(string name)
    {
        if (Materials.TryGetValue(name, out Material? made)) return (ShaderMaterial)made;
        var m = new ShaderMaterial { Shader = GD.Load<Shader>(Folder + name + ".gdshader"), RenderPriority = name == "contact" ? -2 : 0 };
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
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Mesh> Made = new();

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
