using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>
/// The photoreal Sgt. Morgan, made light enough for the game by <c>art/characters/tactical/morgan.py</c>: his own surfaces, face and hair on
/// 65 of his bones and one more for each knee pad. The joints of <see cref="Rig"/> were measured from him, so a <see cref="PoseSolver"/> made for the others moves him too;
/// the bones between two of its joints take a share of the turn, and his fingers close round the carbine as <see cref="Hands"/> has it.
/// </summary>
internal sealed class Morgan
{
    private const string Folder = "res://assets/soldiers/morgan/";
    private static readonly string[] Needed = { "body.res", "face.res", "neck.res", "rifle.res", "hair.res", "fuzz.res", "eye.res", "tear.res", "worn_base.webp", "worn_orm.webp", "worn_normal.webp", "face_base.webp", "skin.gdshader", "long.tres" };

    private static bool? _there;
    private static Plan? _plan;
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Resource> Kept = new();

    /// <summary>Everything about his bones that is the same for every copy of him.</summary>
    private sealed record Plan(string[] Names, int[] Parents, Vector3[] Joints, Dictionary<string, int> At, Transform3D EyeL, Transform3D EyeR, float Sole);

    private readonly Hands _hands = new(Carbine);
    private readonly Basis[] _turns;
    private readonly Vector3[] _places;
    private readonly List<MeshInstance3D> _fine = new();

    public Morgan()
    {
        Plan plan = _plan ??= ReadPlan();
        _turns = new Basis[plan.Names.Length];
        _places = new Vector3[plan.Names.Length];
        Skeleton = new Skeleton3D { Name = "Skeleton" };
        var skin = new Skin();
        for (int i = 0; i < plan.Names.Length; i++)
        {
            Vector3 off = plan.Parents[i] < 0 ? plan.Joints[i] : plan.Joints[i] - plan.Joints[plan.Parents[i]];
            Skeleton.AddBone(plan.Names[i].Replace('.', '_'));
            Skeleton.SetBoneParent(i, plan.Parents[i]);
            Skeleton.SetBoneRest(i, new Transform3D(Basis.Identity, off));
            Skeleton.SetBonePosePosition(i, off);
            skin.AddBind(i, new Transform3D(Basis.Identity, -plan.Joints[i]));
        }

        MeshInstance3D Skinned(string name, Material material)
        {
            var m = new MeshInstance3D { Name = name, Mesh = Get<Mesh>(name.ToLowerInvariant() + ".res"), Skin = skin };
            m.SetSurfaceOverrideMaterial(0, material);
            Skeleton.AddChild(m);
            m.Skeleton = new NodePath("..");
            return m;
        }

        Worn = Skinned("Body", Cloth("worn"));
        MeshInstance3D face = Skinned("Face", Skin("face", 1.33f)), neck = Skinned("Neck", Skin("neck", 1f));
        Rifle = new MeshInstance3D { Name = "Weapon", Mesh = Get<Mesh>("rifle.res") };
        Rifle.SetSurfaceOverrideMaterial(0, Cloth("rifle"));
        Solid = new[] { Worn, Rifle, face, neck };

        // Hair, brows, stubble and eyes ride on the head; they were made where he stood, looking the other way.
        var head = new BoneAttachment3D { Name = "HeadParts", BoneName = "head" };
        Skeleton.AddChild(head);
        var stood = new Transform3D(new Basis(Vector3.Up, Mathf.Pi), new Vector3(0, plan.Sole, 0) - plan.Joints[plan.At["head"]]);
        void Fine(string mesh, Transform3D at, float upTo, params Material[] materials)
        {
            var m = new MeshInstance3D { Name = mesh, Mesh = Get<Mesh>(mesh + ".res"), Transform = at, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = upTo };
            for (int i = 0; i < materials.Length; i++) m.SetSurfaceOverrideMaterial(i, materials[i]);
            head.AddChild(m);
            _fine.Add(m);
        }

        Fine("hair", stood, 0, Get<Material>("long.tres"), Get<Material>("short.tres"));
        Fine("fuzz", stood, 16, Get<Material>("fuzz.tres"), Get<Material>("lash.tres"));
        Fine("tear", stood, 9, Get<Material>("tear.tres"));
        Fine("eye", stood * plan.EyeL, 0, Get<Material>("eye_L.tres"));
        Fine("eye", stood * plan.EyeR, 0, Get<Material>("eye_R.tres"));
    }

    public Skeleton3D Skeleton { get; }
    public MeshInstance3D Worn { get; }
    public MeshInstance3D Rifle { get; }
    public MeshInstance3D[] Solid { get; }

    /// <summary>His own carbine, measured in his hands in the hero pose; the left hand a little nearer, where every posture can reach it.</summary>
    public static readonly WeaponSpec Carbine = WeaponSpec.Of(WeaponKind.EnergyCarbine) with
    {
        Butt = new(0, 0.002f, 0.194f),
        // Through the tube of his red dot, which wants no particular distance.
        Ring = new(0, 0.154f, -0.040f), Post = new(0, 0.154f, -0.110f), Relief = 0.11f,
        Fingers = "carbine",
        Muzzle = new(0, 0.0844f, -0.640f),
        ForeEnd = new(-0.0223f, 0.0715f, -0.310f),
        Magazine = new(-0.012f, -0.075f, -0.095f),
        Right = new Transform3D(new Basis(new Vector3(-0.2860f, -0.0953f, -0.9535f), new Vector3(-0.0388f, -0.9931f, 0.1110f), new Vector3(-0.9574f, 0.0688f, 0.2804f)).Orthonormalized(), new Vector3(0.0246f, -0.0038f, 0.0188f)),
        Left = new Transform3D(new Basis(new Vector3(0.7106f, -0.4873f, -0.5076f), new Vector3(-0.4231f, 0.2804f, -0.8616f), new Vector3(0.5621f, 0.8270f, -0.0069f)).Orthonormalized(), new Vector3(-0.0119f, 0.0683f, -0.2999f)),
    };

    /// <summary>Whether this look is drawn as him: the squad's leader, if his files are there.</summary>
    public static bool Plays(SoldierLook look) => look is { Faction: Faction.Squad, Role: SoldierRole.Leader, StandIn: false } && (_there ??= Needed.All(f => ResourceLoader.Exists(Folder + f)) && FileAccess.FileExists(Folder + "rig.json"));

    public void ShowFine(bool solid, float transparency)
    {
        foreach (MeshInstance3D m in _fine) { m.Transparency = transparency; m.Visible = solid && transparency < 0.999f; }
    }

    public void Write(PoseSolver s)
    {
        Plan plan = _plan!;
        Array.Clear(_places);
        Quaternion Q(int bone) => s.Turns[bone].GetRotationQuaternion();
        void Set(string name, Basis turn, int joint = -1)
        {
            int i = plan.At[name];
            _turns[i] = turn;
            // The joints the solver placed are where it says, so hands and boots stay where they were put whatever the bones between do.
            _places[i] = joint >= 0 ? s.Joints[joint] : _places[plan.Parents[i]] + _turns[plan.Parents[i]] * (plan.Joints[i] - plan.Joints[plan.Parents[i]]);
        }

        Quaternion spine = Q(Rig.Spine), chest = Q(Rig.Chest), neck = Q(Rig.Neck), head = Q(Rig.Head);
        Set("pelvis", s.Turns[Rig.Pelvis], Rig.Pelvis);
        Set("spine04", s.Turns[Rig.Spine], Rig.Spine);
        Set("spine03", new Basis(spine.Slerp(chest, 0.5f)));
        Set("spine02", s.Turns[Rig.Chest], Rig.Chest);
        Set("spine01", s.Turns[Rig.Chest]);
        Set("neck01", s.Turns[Rig.Neck], Rig.Neck);
        Set("neck02", new Basis(neck.Slerp(head, 0.35f)));
        Set("neck03", new Basis(neck.Slerp(head, 0.70f)));
        Set("head", s.Turns[Rig.Head], Rig.Head);
        for (int side = 0; side < 2; side++)
        {
            string end = side == 0 ? ".L" : ".R";
            int arm = side == 0 ? Rig.ClavicleL : Rig.ClavicleR, leg = side == 0 ? Rig.ThighL : Rig.ThighR;
            Set("clavicle" + end, s.Turns[arm], arm);
            Set("shoulder01" + end, new Basis(Q(arm).Slerp(Q(arm + 1), 0.12f)));

            // A sleeve is wrung along its whole length and not at the joint: each half of a limb takes its part of the turn about its own axis.
            Basis upper = s.Turns[arm + 1], lower = s.Turns[arm + 2], hand = s.Turns[arm + 3];
            Vector3 upperAxis = Rig.Offset(arm + 2).Normalized(), lowerAxis = Rig.Offset(arm + 3).Normalized();
            float shoulder = Twist(s.Turns[arm].Transposed() * upper, upperAxis), wrist = Twist(lower.Transposed() * hand, lowerAxis);
            Set("upperarm01" + end, upper * new Basis(upperAxis, -shoulder * 0.55f), arm + 1);
            Set("upperarm02" + end, upper * new Basis(upperAxis, -shoulder * 0.15f));
            Set("lowerarm01" + end, lower * new Basis(lowerAxis, -wrist * 0.70f), arm + 2);
            Set("lowerarm02" + end, lower * new Basis(lowerAxis, wrist * 0.30f));
            Set("wrist" + end, hand, arm + 3);
            float open = side == 0 ? s.OpenL : s.OpenR;
            for (int f = 0; f < 5; f++)
            for (int k = 0; k < 3; k++)
            {
                Set(Fingers[side][f * 3 + k], hand * new Basis(_hands.Turn(side, f * 3 + k, open, side == 1 ? s.Press : 0)));
            }

            Basis thigh = s.Turns[leg];
            Vector3 thighAxis = Rig.Offset(leg + 1).Normalized();
            float hip = Twist(s.Turns[Rig.Pelvis].Transposed() * thigh, thighAxis);
            Set("upperleg01" + end, thigh * new Basis(thighAxis, -hip * 0.5f), leg);
            Set("upperleg02" + end, thigh);
            Set("lowerleg01" + end, s.Turns[leg + 1], leg + 1);
            Set("lowerleg02" + end, s.Turns[leg + 1]);
            Set("knee" + end, new Basis(Q(leg).Slerp(Q(leg + 1), 0.5f)), leg + 1);          // the knee pad, plate and straps, halfway round the bend
            Set("foot" + end, s.Turns[leg + 2], leg + 2);
            Set("toes" + end, s.Turns[leg + 3], leg + 3);
        }

        for (int i = 0; i < _turns.Length; i++)
        {
            int up = plan.Parents[i];
            Basis back = up < 0 ? Basis.Identity : _turns[up].Transposed();
            Skeleton.SetBonePosePosition(i, up < 0 ? _places[i] : back * (_places[i] - _places[up]));
            Skeleton.SetBonePoseRotation(i, (back * _turns[i]).Orthonormalized().GetRotationQuaternion());
        }
    }

    /// <summary>How far a turn goes about an axis, radians.</summary>
    private static float Twist(Basis turn, Vector3 axis)
    {
        Quaternion q = turn.Orthonormalized().GetRotationQuaternion();
        return Mathf.Wrap(2 * Mathf.Atan2(new Vector3(q.X, q.Y, q.Z).Dot(axis), q.W), -Mathf.Pi, Mathf.Pi);
    }

    private static readonly string[][] Fingers = new[] { "L", "R" }.Select(s => Enumerable.Range(0, 15).Select(i => $"finger{i / 3 + 1}-{i % 3 + 1}.{s}").ToArray()).ToArray();

    private static Plan ReadPlan()
    {
        using JsonDocument doc = JsonDocument.Parse(FileAccess.GetFileAsString(Folder + "rig.json"));
        JsonElement r = doc.RootElement;
        Vector3 V(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
        Transform3D Eye(string side)
        {
            JsonElement e = r.GetProperty("eyes").GetProperty(side), b = e.GetProperty("axes");
            Vector3 Column(int i) => new(b[0][i].GetSingle(), b[1][i].GetSingle(), b[2][i].GetSingle());
            return new Transform3D(new Basis(Column(0), Column(1), Column(2)), V(e.GetProperty("at")) / 1000f);
        }

        string[] names = r.GetProperty("names").EnumerateArray().Select(e => e.GetString()!).ToArray();
        return new Plan(names, r.GetProperty("parents").EnumerateArray().Select(e => e.GetInt32()).ToArray(), r.GetProperty("joints").EnumerateArray().Select(V).ToArray(),
            names.Select((n, i) => (n, i)).ToDictionary(p => p.n, p => p.i), Eye("L"), Eye("R"), r.GetProperty("sole").GetSingle());
    }

    private static T Get<T>(string file) where T : Resource
    {
        if (!Kept.TryGetValue(file, out Resource? r)) Kept[file] = r = GD.Load<T>(Folder + file);
        return (T)r;
    }

    private static ShaderMaterial Cloth(string sheet)
    {
        if (Kept.TryGetValue("cloth " + sheet, out Resource? made)) return (ShaderMaterial)made;
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/soldiers/morgan.gdshader") };
        foreach (string slot in new[] { "base", "orm", "normal" }) m.SetShaderParameter(slot == "normal" ? "relief" : slot, Get<Texture2D>($"{sheet}_{slot}.webp"));
        m.SetShaderParameter("print_", GD.Load<Texture2D>("res://assets/soldiers/squad_print.webp"));
        m.SetShaderParameter("webbing", SoldierBody.Webbing(Faction.Squad));
        if (sheet == "rifle") m.SetShaderParameter("dressed", 0f);
        Kept["cloth " + sheet] = m;
        return m;
    }

    private static ShaderMaterial Skin(string part, float hairGain)
    {
        if (Kept.TryGetValue("skin " + part, out Resource? made)) return (ShaderMaterial)made;
        var m = new ShaderMaterial { Shader = Get<Shader>("skin.gdshader") };
        foreach ((string slot, string file) in new[] { ("albedo_map", "base"), ("normal_map", "normal"), ("gloss_map", "gloss"), ("vis0", "vis0"), ("vis1", "vis1") }) m.SetShaderParameter(slot, Get<Texture2D>($"{part}_{file}.webp"));
        m.SetShaderParameter("gain", new Vector3(1.6f, 1.54f, 1.55f));
        m.SetShaderParameter("hair_gain", hairGain);
        Kept["skin " + part] = m;
        return m;
    }
}
