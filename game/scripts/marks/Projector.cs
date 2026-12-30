using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Fx;

/// <summary>
/// One mark: a mesh with its own material that eases in and out and is hidden, costing nothing, when it is out. Most are boxes that
/// project onto the ground inside them.
/// </summary>
internal partial class Projector : MeshInstance3D
{
    private static readonly BoxMesh Unit = new() { Size = Vector3.One };
    private static readonly Dictionary<string, Shader> Shaders = new();

    private float _strength, _wanted;

    public ShaderMaterial Look { get; }

    /// <summary>The name of its shader.</summary>
    public string Kind { get; }

    /// <summary>How quickly it comes and goes, per second.</summary>
    public float Rate { get; set; } = 9f;

    /// <summary>For marks that play once: seconds they last, and how long they have been going.</summary>
    public float Lasts { get; set; }
    public float Age { get; set; }

    public bool Out => _wanted == 0f && _strength == 0f;

    public Projector() : this("mark_ground") { }

    public Projector(string shader, int priority = 0, Mesh? mesh = null)
    {
        Kind = shader;
        Look = new ShaderMaterial { Shader = Load(shader), RenderPriority = priority };
        Mesh = mesh ?? Unit;
        MaterialOverride = Look;
        CastShadow = ShadowCastingSetting.Off;
        GIMode = GIModeEnum.Disabled;
        Visible = false;
    }

    public static Shader Load(string name)
    {
        if (!Shaders.TryGetValue(name, out var shader)) Shaders[name] = shader = GD.Load<Shader>($"res://shaders/{name}.gdshader");
        return shader;
    }

    public new void Set(StringName name, Variant value) => Look.SetShaderParameter(name, value);

    /// <summary>Cover a box of the world.</summary>
    public void Cover(Vector3 centre, Vector3 size)
    {
        GlobalTransform = new Transform3D(Basis.FromScale(size), centre);
    }

    public void Show(bool now = false)
    {
        _wanted = 1f;
        if (now) _strength = 1f;
        Visible = true;
        Set(Param.Strength, _strength);
    }

    public void Fade() => _wanted = 0f;

    /// <summary>Seen from behind somebody's head it may be so many times as wide as the other lines.</summary>
    public float Stout { get; set; } = 1f;

    public void Tick(float delta, float brightness, float slim)
    {
        if (!Visible) return;
        _strength = Mathf.MoveToward(_strength, _wanted, delta * Rate);
        if (Lasts > 0f)
        {
            Age += delta;
            Set(Param.Phase, Mathf.Clamp(Age / Lasts, 0f, 1f));
            if (Age >= Lasts) { _wanted = 0f; _strength = 0f; }
        }
        Set(Param.Strength, _strength);
        Set(Param.Brightness, brightness);
        Set(Param.Slim, slim * Stout);
        if (Out) Visible = false;
    }
}
