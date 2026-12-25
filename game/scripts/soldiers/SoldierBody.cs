using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>What is drawn of a soldier: one skinned mesh, one weapon, and the ways of showing him.</summary>
internal sealed class SoldierBody
{
    private readonly Skeleton3D _skeleton = Rig.Build();
    private readonly MeshInstance3D _figure, _gun;

    public SoldierBody(Node3D owner, SoldierLook look, WeaponSpec weapon)
    {
        owner.AddChild(_skeleton);
        _figure = new MeshInstance3D { Name = "Figure", Mesh = Placeholder.Body(look), Skin = Rig.BuildSkin() };
        _skeleton.AddChild(_figure);
        _figure.Skeleton = new NodePath("..");
        _gun = new MeshInstance3D { Name = "Weapon", Mesh = Placeholder.Gun(weapon) };
        owner.AddChild(_gun);
    }

    public SoldierHighlight Mode { get; private set; }

    public void Write(PoseSolver solver, Transform3D gun)
    {
        solver.Write(_skeleton);
        _gun.Transform = gun;
    }

    public void Highlight(SoldierHighlight mode, float seconds) => Mode = mode;
    public void Fade(float to, float seconds) => _figure.Transparency = _gun.Transparency = 1 - to;
    public void Hover(Color? edge) { }
    public void Carry(bool core) { }
    public void Flash() { }
    public void Advance(float dt) { }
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
