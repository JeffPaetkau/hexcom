using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>
/// The head of the photoreal Sgt. Morgan, made light enough for the game by <c>art/characters/tactical/morgan.py</c>: his face, neck, eyes and what the helmet shows of his
/// hair. He wears what his squad wears, outfit <c>a0</c>. The joints of <see cref="Rig"/> were measured from him, so his skin hangs on the same skeleton, which gets the two
/// bones more that his neck has.
/// </summary>
internal sealed class Morgan
{
    private const string Folder = "res://assets/soldiers/morgan/";
    private static readonly string[] Needed = { "face.res", "neck.res", "hair.res", "fuzz.res", "eye.res", "tear.res", "face_base.webp", "skin.gdshader", "short.tres", "rig.json" };

    private static bool? _there;
    private static Plan? _plan;
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Resource> Kept = new();

    /// <summary>What is the same for every copy of him: his bones by name, where they are, his eyes, and how far his soles are under the floor of his file.</summary>
    private sealed record Plan(string[] Names, Vector3[] Joints, Transform3D EyeL, Transform3D EyeR, float Sole);

    private readonly Skeleton3D _skeleton;
    private readonly int _low, _high;
    private readonly List<MeshInstance3D> _fine = new();
    private Quaternion _bend = new(9, 9, 9, 9);

    public Morgan(Skeleton3D skeleton)
    {
        Plan plan = _plan ??= ReadPlan();
        _skeleton = skeleton;
        Vector3 At(string name) => plan.Joints[Array.IndexOf(plan.Names, name)];
        int Bone(string name, int parent, Vector3 off)
        {
            int bone = skeleton.AddBone(name);
            skeleton.SetBoneParent(bone, parent);
            skeleton.SetBoneRest(bone, new Transform3D(Basis.Identity, off));
            skeleton.SetBonePosePosition(bone, off);
            return bone;
        }

        _low = Bone("Neck2", Rig.Neck, At("neck02") - At("neck01"));
        _high = Bone("Neck3", _low, At("neck03") - At("neck02"));
        var skin = new Skin();
        foreach (string name in plan.Names)
        {
            int bone = name switch
            {
                "neck01" => Rig.Neck, "neck02" => _low, "neck03" => _high, "head" => Rig.Head, "clavicle.L" or "shoulder01.L" => Rig.ClavicleL, "clavicle.R" or "shoulder01.R" => Rig.ClavicleR, _ => Rig.Chest,
            };
            skin.AddBind(bone, new Transform3D(Basis.Identity, -(bone == _low || bone == _high ? At(name) : Rig.Rest[bone])));
        }

        MeshInstance3D Skinned(string name, Material material)
        {
            var m = new MeshInstance3D { Name = name, Mesh = Get<Mesh>(name.ToLowerInvariant() + ".res"), Skin = skin };
            m.SetSurfaceOverrideMaterial(0, material);
            skeleton.AddChild(m);
            m.Skeleton = new NodePath("..");
            return m;
        }

        Solid = new[] { Skinned("Face", Skin("face", 1.33f)), Skinned("Neck", Skin("neck", 1f)) };

        // Hair, brows, stubble and eyes ride on the head; they were made where he stood, looking the other way.
        var head = new BoneAttachment3D { Name = "HeadParts", BoneName = skeleton.GetBoneName(Rig.Head) };
        skeleton.AddChild(head);
        var stood = new Transform3D(new Basis(Vector3.Up, Mathf.Pi), new Vector3(0, plan.Sole, 0) - Rig.Rest[Rig.Head]);
        void Fine(string mesh, Transform3D at, float upTo, params Material[] materials)
        {
            var m = new MeshInstance3D { Name = mesh, Mesh = Get<Mesh>(mesh + ".res"), Transform = at, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = upTo };
            for (int i = 0; i < materials.Length; i++) m.SetSurfaceOverrideMaterial(i, materials[i]);
            head.AddChild(m);
            _fine.Add(m);
        }

        Fine("hair", stood, 0, Get<Material>("short.tres"));
        Fine("fuzz", stood, 16, Get<Material>("fuzz.tres"), Get<Material>("lash.tres"));
        Fine("tear", stood, 9, Get<Material>("tear.tres"));
        Fine("eye", stood * plan.EyeL, 0, Get<Material>("eye_L.tres"));
        Fine("eye", stood * plan.EyeR, 0, Get<Material>("eye_R.tres"));
    }

    /// <summary>His skin: the face, the neck.</summary>
    public MeshInstance3D[] Solid { get; }

    /// <summary>Whether this look is drawn as him: the squad's leader, if his files are there.</summary>
    public static bool Plays(SoldierLook look) => look is { Faction: Faction.Squad, Role: SoldierRole.Leader, StandIn: false } && (_there ??= Needed.All(f => ResourceLoader.Exists(Folder + f) || FileAccess.FileExists(Folder + f)));

    public void ShowFine(bool solid, float transparency)
    {
        foreach (MeshInstance3D m in _fine) { m.Transparency = transparency; m.Visible = solid && transparency < 0.999f; }
    }

    /// <summary>A neck turns along its length and not at one joint.</summary>
    public void Write(PoseSolver s)
    {
        Quaternion bend = (s.Turns[Rig.Neck].Transposed() * s.Turns[Rig.Head]).Orthonormalized().GetRotationQuaternion();
        if (PoseSolver.Same(bend, _bend)) return;
        _bend = bend;
        _skeleton.SetBonePoseRotation(_low, Quaternion.Identity.Slerp(bend, 0.35f));
        _skeleton.SetBonePoseRotation(_high, Quaternion.Identity.Slerp(bend, 0.35f));
    }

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

        return new Plan(r.GetProperty("names").EnumerateArray().Select(e => e.GetString()!).ToArray(), r.GetProperty("joints").EnumerateArray().Select(V).ToArray(), Eye("L"), Eye("R"), r.GetProperty("sole").GetSingle());
    }

    private static T Get<T>(string file) where T : Resource
    {
        if (!Kept.TryGetValue(file, out Resource? r)) Kept[file] = r = GD.Load<T>(Folder + file);
        return (T)r;
    }

    private static ShaderMaterial Skin(string part, float hairGain)
    {
        if (Kept.TryGetValue("skin " + part, out Resource? made)) return (ShaderMaterial)made;
        var m = new ShaderMaterial { Shader = Get<Shader>("skin.gdshader") };
        foreach ((string slot, string file) in new[] { ("albedo_map", "base"), ("normal_map", "normal"), ("gloss_map", "gloss"), ("vis0", "vis0"), ("vis1", "vis1") }) m.SetShaderParameter(slot, Get<Texture2D>($"{part}_{file}.webp"));
        m.SetShaderParameter("gain", new Vector3(1.6f, 1.54f, 1.55f) * (part == "neck" ? 0.6f : 1));
        m.SetShaderParameter("hair_gain", hairGain);
        // Sweat has dried in the dust there: matt, and no red glow at the rim against the sun.
        if (part == "neck") foreach ((string what, float much) in new[] { ("open", 0.7f), ("coat", 0f), ("spec", 0.35f), ("rough_add", 0.2f), ("scatter", 0.45f) }) m.SetShaderParameter(what, much);
        Kept["skin " + part] = m;
        return m;
    }
}
