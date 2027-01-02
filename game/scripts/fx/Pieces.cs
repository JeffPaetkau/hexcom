using System;
using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Fx;

/// <summary>The kinds of thing a burst is made of; each has its own shader and mesh.</summary>
internal enum Stuff { Spark, Puff, Chip, Shard }

/// <summary>How one burst flies and looks. A preset is one of these; a moment changes where and which way.</summary>
internal sealed record Spray(Stuff Stuff, int Count)
{
    public float Spread { get; init; } = 0.5f;
    public bool Ring { get; init; }

    /// <summary>1 keeps it level: to the sides and ahead, and nothing up or down.</summary>
    public float Level { get; init; }
    public Vector2 Speed { get; init; } = new(1f, 4f);
    public Vector2 Life { get; init; } = new(0.3f, 0.8f);
    public float Drag { get; init; } = 1f;
    public float Gravity { get; init; } = 9.8f;
    public float Births { get; init; }
    public float Scatter { get; init; } = 0.05f;
    public float Bounce { get; init; } = 0.3f;
    public Vector2 Size { get; init; } = new(0.01f, 0.02f);
    public Color Tint { get; init; } = Colors.White;

    /// <summary>How much of the colour of what was hit is in it, 0 to 1.</summary>
    public float Painted { get; init; }

    // Sparks.
    public float Streak { get; init; } = 0.03f;
    public float Power { get; init; } = 6f;
    public Color Hot { get; init; } = new(1f, 0.86f, 0.6f);
    public Color Cool { get; init; } = new(1f, 0.32f, 0.06f);

    // Smoke.
    public float Thick { get; init; } = 0.6f;
    public float Growth { get; init; } = 0.5f;
    public float SwellIn { get; init; } = 0.08f;

    /// <summary>How much longer than wide it is, the way it flies: 0 is a round ball.</summary>
    public float Drawn { get; init; }
    public float Heat { get; init; }
    public float Cooling { get; init; } = 6f;

    // Chips.
    public Vector3 Shape { get; init; } = Vector3.One;
    public float Shine { get; init; }

    public float Lasts => Births + Life.Y;
}

/// <summary>Something of an effect that is going on: it has an age, and it puts itself away.</summary>
internal interface IPiece
{
    /// <summary>Move on; false when it is over.</summary>
    bool Tick(float delta);
    void PutAway();
}

/// <summary>One draw of many small things.</summary>
internal sealed partial class Burst : MultiMeshInstance3D, IPiece
{
    private static readonly Dictionary<(Stuff, int), MultiMesh> Meshes = new();
    private readonly Dictionary<Stuff, ShaderMaterial> _looks = new();
    private readonly Texture2D _noise;
    private ShaderMaterial _look = null!;
    private float _age, _lasts;

    /// <summary>If set, the burst keeps starting from here: smoke from something that moves.</summary>
    public Node3D? Follow { get; set; }

    public Burst(Texture2D noise)
    {
        _noise = noise;
        CastShadow = ShadowCastingSetting.Off;
        CustomAabb = new Aabb(-Vector3.One * 60f, Vector3.One * 120f);
        Visible = false;
    }

    public void Begin(Spray spray, Vector3 at, Vector3 ahead, float ground, float seed, Color? tint, Vector3 wind)
    {
        if (!_looks.TryGetValue(spray.Stuff, out var look))
        {
            look = new ShaderMaterial { Shader = Projector.Load(spray.Stuff switch { Stuff.Spark => "fx_spark", Stuff.Puff => "fx_puff", _ => "fx_chip" }) };
            if (spray.Stuff == Stuff.Puff) look.SetShaderParameter("noise", _noise);
            _looks[spray.Stuff] = look;
        }
        _look = look;
        MaterialOverride = look;
        Multimesh = MeshOf(spray.Stuff, spray.Count);
        GlobalPosition = at;
        Follow = null;

        look.SetShaderParameter("seed", seed);
        look.SetShaderParameter(Param.Origin, at);
        look.SetShaderParameter("ahead", ahead.Normalized());
        look.SetShaderParameter("spread", spray.Spread);
        look.SetShaderParameter("ring", spray.Ring ? 1f : 0f);
        look.SetShaderParameter("level", spray.Level);
        look.SetShaderParameter("speed", spray.Speed);
        look.SetShaderParameter("life", spray.Life);
        look.SetShaderParameter("drag", spray.Drag);
        look.SetShaderParameter("gravity", spray.Gravity);
        look.SetShaderParameter("births", spray.Births);
        look.SetShaderParameter("scatter", spray.Scatter);
        look.SetShaderParameter("bounce", spray.Bounce);
        look.SetShaderParameter("ground", ground);
        look.SetShaderParameter("wind", wind);
        look.SetShaderParameter(Param.Size, spray.Size);
        look.SetShaderParameter(Param.Tint, tint ?? spray.Tint);
        switch (spray.Stuff)
        {
            case Stuff.Spark:
                look.SetShaderParameter("streak", spray.Streak);
                look.SetShaderParameter(Param.Power, spray.Power);
                look.SetShaderParameter("hot", tint is { } t ? t.Lerp(Colors.White, 0.6f) : spray.Hot);
                look.SetShaderParameter("cool", tint ?? spray.Cool);
                break;
            case Stuff.Puff:
                look.SetShaderParameter("thick", spray.Thick);
                look.SetShaderParameter("growth", spray.Growth);
                look.SetShaderParameter("swell_in", spray.SwellIn);
                look.SetShaderParameter("drawn", spray.Drawn);
                look.SetShaderParameter("heat", spray.Heat);
                look.SetShaderParameter("cooling", spray.Cooling);
                break;
            default:
                look.SetShaderParameter("shape", spray.Shape);
                look.SetShaderParameter("shine", spray.Shine);
                look.SetShaderParameter("shapes", spray.Stuff == Stuff.Chip ? 3f : 0f);
                break;
        }

        _age = 0f;
        _lasts = spray.Lasts;
        look.SetShaderParameter(Param.Age, 0f);
        Visible = true;
    }

    public bool Tick(float delta)
    {
        _age += delta;
        _look.SetShaderParameter(Param.Age, _age);
        if (Follow is not null && IsInstanceValid(Follow) && Follow.IsInsideTree()) _look.SetShaderParameter(Param.Origin, Follow.GlobalPosition);
        return _age < _lasts;
    }

    public void PutAway() { Visible = false; Follow = null; }

    /// <summary>
    /// What a chip looks like: three flat broken pieces lying in one another, and the shader keeps one of them for each chip (UV says whose a corner is). Flat the
    /// way of Y, a metre across, every edge at a slant of its own: a box is never what comes off a wall.
    /// </summary>
    internal static ArrayMesh Broken()
    {
        // Round the edge: how far out and at what angle, then how thick it is there.
        (float Out, float At, float Thick)[][] pieces =
        {
            new[] { (0.55f, 0.1f, 0.05f), (0.42f, 1.0f, 0.13f), (0.50f, 2.3f, 0.10f), (0.34f, 3.5f, 0.16f), (0.48f, 4.9f, 0.04f) },
            new[] { (0.62f, 0.3f, 0.03f), (0.30f, 1.7f, 0.12f), (0.52f, 3.3f, 0.07f), (0.26f, 4.8f, 0.14f) },
            new[] { (0.48f, 0.0f, 0.22f), (0.40f, 1.3f, 0.30f), (0.46f, 2.2f, 0.12f), (0.36f, 3.2f, 0.05f), (0.44f, 4.2f, 0.20f), (0.30f, 5.3f, 0.26f) },
        };
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        for (var k = 0; k < pieces.Length; k++)
        {
            var edge = pieces[k];
            Vector3 On(int i, float side, float share) { var e = edge[i % edge.Length]; return new(e.Out * share * Mathf.Cos(e.At), e.Thick * side, e.Out * share * Mathf.Sin(e.At)); }
            void Face(Vector3 a, Vector3 b, Vector3 c)
            {
                var n = (c - a).Cross(b - a).Normalized();
                foreach (var v in new[] { a, b, c }) { tool.SetNormal(n); tool.SetUV(new Vector2(k, 0)); tool.AddVertex(v); }
            }
            for (var i = 0; i < edge.Length; i++)
            {
                // The upper side is the smaller, so the break shows round it.
                Face(On(0, 1, 0.8f), On(i, 1, 0.8f), On(i + 1, 1, 0.8f));
                Face(On(0, -1, 1), On(i + 1, -1, 1), On(i, -1, 1));
                Face(On(i, 1, 0.8f), On(i, -1, 1), On(i + 1, -1, 1));
                Face(On(i, 1, 0.8f), On(i + 1, -1, 1), On(i + 1, 1, 0.8f));
            }
        }
        return tool.Commit();
    }

    private static MultiMesh MeshOf(Stuff stuff, int count)
    {
        if (Meshes.TryGetValue((stuff, count), out var had) && IsInstanceValid(had)) return had;
        Mesh mesh = stuff switch
        {
            Stuff.Chip => Broken(),
            Stuff.Shard => new PrismMesh { Size = new Vector3(1f, 1f, 0.06f) },
            _ => new QuadMesh { Size = Vector2.One },
        };
        var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = count };
        for (var i = 0; i < count; i++) many.SetInstanceTransform(i, Transform3D.Identity);
        return Meshes[(stuff, count)] = many;
    }
}

/// <summary>A flash of light in the air: one quad, for a frame or two.</summary>
internal sealed partial class Flash : MeshInstance3D, IPiece
{
    private static readonly QuadMesh Quad = new() { Size = Vector2.One };
    private readonly ShaderMaterial _look = new() { Shader = Projector.Load("fx_flash") };
    private float _age, _lasts;
    private bool _seen;

    public Flash()
    {
        Mesh = Quad;
        MaterialOverride = _look;
        CastShadow = ShadowCastingSetting.Off;
        CustomAabb = new Aabb(-Vector3.One * 6f, Vector3.One * 12f);
        Visible = false;
    }

    public void Begin(int kind, Vector3 at, Vector3 ahead, float size, float power, float lasts, Color tint, float seed)
    {
        GlobalPosition = at;
        _look.SetShaderParameter(Param.Kind, kind);
        _look.SetShaderParameter(Param.Origin, at);
        _look.SetShaderParameter("ahead", ahead);
        _look.SetShaderParameter(Param.Size, size);
        _look.SetShaderParameter(Param.Power, power);
        _look.SetShaderParameter(Param.Tint, tint);
        _look.SetShaderParameter("seed", seed);
        _look.SetShaderParameter(Param.Age, 0f);
        _age = 0f; _lasts = lasts; _seen = false;
        Visible = true;
    }

    public bool Tick(float delta)
    {
        // Shorter than a frame it may be, but one frame it is there, however fast the battle runs.
        if (!_seen) return _seen = true;
        _age += delta;
        _look.SetShaderParameter(Param.Age, Mathf.Clamp(_age / _lasts, 0f, 1f));
        return _age < _lasts;
    }

    public void PutAway() => Visible = false;
}

/// <summary>A lamp that dies away. The only real lights effects use, so there are never many.</summary>
internal sealed partial class Glow : OmniLight3D, IPiece
{
    private float _age, _lasts, _power, _fade;
    private bool _seen;

    // Not in the air of the rooms: that is smoothed over a dozen frames, and a flash of one frame would hang in it for all of them.
    public Glow() { Visible = false; ShadowEnabled = false; LightVolumetricFogEnergy = 0f; }

    public void Begin(Vector3 at, Color tint, float power, float reach, float lasts, float fade = 2f, bool shadows = false)
    {
        GlobalPosition = at;
        LightColor = tint;
        OmniRange = reach;
        OmniAttenuation = 1.3f;
        ShadowEnabled = shadows;
        _power = power; _lasts = lasts; _fade = fade; _age = 0f; _seen = false;
        LightEnergy = power;
        Visible = true;
    }

    public bool Tick(float delta)
    {
        // Like the flash it belongs to: one frame at full strength, however short it is.
        if (!_seen) return _seen = true;
        _age += delta;
        LightEnergy = _power * Mathf.Pow(Mathf.Max(0f, 1f - _age / _lasts), _fade);
        return _age < _lasts;
    }

    public void PutAway() { Visible = false; LightEnergy = 0f; }
}

/// <summary>A round that burns, or a bolt, on its way: a short streak, there for one to three frames and leaving nothing.</summary>
internal sealed partial class Streak : MeshInstance3D, IPiece
{
    private static readonly QuadMesh Strip = new() { Size = Vector2.One, SubdivideDepth = 12 };
    private readonly ShaderMaterial _look = new() { Shader = Projector.Load("fx_streak") };
    private float _age, _lasts, _speed;
    private bool _seen;

    public Streak()
    {
        Mesh = Strip;
        MaterialOverride = _look;
        CastShadow = ShadowCastingSetting.Off;
        CustomAabb = new Aabb(-Vector3.One * 150f, Vector3.One * 300f);
        Visible = false;
    }

    /// <param name="lasts">Seconds from one end to the other.</param>
    public void Begin(int kind, Vector3 from, Vector3 to, float lasts, float tail, float halfWidth, float power, Color tint)
    {
        GlobalPosition = from;
        _look.SetShaderParameter(Param.Kind, kind);
        _look.SetShaderParameter("from", from);
        _look.SetShaderParameter("to", to);
        _look.SetShaderParameter("tail", tail);
        _look.SetShaderParameter("half_width", halfWidth);
        _look.SetShaderParameter(Param.Power, power);
        _look.SetShaderParameter(Param.Tint, tint);
        _look.SetShaderParameter(Param.Head, 0f);
        _lasts = Math.Max(lasts, 0.001f);
        _speed = from.DistanceTo(to) / _lasts; _age = 0f; _seen = false;
        Visible = true;
    }

    public bool Tick(float delta)
    {
        // Across a room it is there and gone between two frames: then it is seen once, on its way.
        _age = _seen ? _age + delta : Math.Min(delta, _lasts * 0.65f);
        _seen = true;
        _look.SetShaderParameter(Param.Head, _age * _speed);
        return _age < _lasts;
    }

    public void PutAway() => Visible = false;
}

/// <summary>A charged fence lit up where something struck it.</summary>
internal sealed partial class Flare : MeshInstance3D, IPiece
{
    private readonly ShaderMaterial _look = new() { Shader = Projector.Load("fx_pane") };
    private float _age;
    private const float Lasts = 0.35f;

    public Flare(Texture2D noise)
    {
        Mesh = new QuadMesh { Size = Vector2.One };
        MaterialOverride = _look;
        _look.SetShaderParameter("noise", noise);
        CastShadow = ShadowCastingSetting.Off;
        Visible = false;
    }

    public void Begin(Vector3 at, Vector3 normal, float size, Color tint)
    {
        var up = Math.Abs(normal.Y) > 0.95f ? Vector3.Forward : Vector3.Up;
        var side = up.Cross(normal).Normalized();
        GlobalTransform = new Transform3D(new Basis(side * size, normal.Cross(side).Normalized() * size, normal.Normalized()), at + normal * 0.02f);
        _look.SetShaderParameter(Param.Tint, tint);
        _age = 0f;
        _look.SetShaderParameter(Param.Age, 0f);
        Visible = true;
    }

    public bool Tick(float delta)
    {
        _age += delta;
        _look.SetShaderParameter(Param.Age, Mathf.Clamp(_age / Lasts, 0f, 1f));
        return _age < Lasts;
    }

    public void PutAway() => Visible = false;
}

/// <summary>An empty case thrown out of the breech: a small brass thing that spins, bounces once or twice and is gone in a while.</summary>
internal sealed partial class Case : MeshInstance3D, IPiece
{
    private static readonly CylinderMesh Brass = new() { TopRadius = 0.006f, BottomRadius = 0.007f, Height = 0.042f, RadialSegments = 8, Rings = 1 };
    private static readonly StandardMaterial3D Metal = new() { AlbedoColor = new Color(0.72f, 0.52f, 0.24f), Metallic = 0.9f, Roughness = 0.35f };
    private Vector3 _velocity, _spin;
    private float _ground, _age;

    public Case() { Mesh = Brass; MaterialOverride = Metal; CastShadow = ShadowCastingSetting.Off; Visible = false; }

    public void Begin(Vector3 at, Vector3 velocity, float ground, RandomNumberGenerator dice, float size)
    {
        GlobalPosition = at;
        Scale = Vector3.One * size;
        _velocity = velocity;
        _spin = new Vector3(dice.RandfRange(-25f, 25f), dice.RandfRange(-25f, 25f), dice.RandfRange(-25f, 25f));
        _ground = ground + 0.008f; _age = 0f;
        Visible = true;
    }

    public bool Tick(float delta)
    {
        _age += delta;
        _velocity += Vector3.Down * 9.8f * delta;
        var at = GlobalPosition + _velocity * delta;
        if (at.Y < _ground)
        {
            at.Y = _ground;
            _velocity = _velocity.Length() < 0.7f ? Vector3.Zero : new Vector3(_velocity.X * 0.5f, -_velocity.Y * 0.35f, _velocity.Z * 0.5f);
            _spin *= 0.45f;
        }
        GlobalPosition = at;
        if (_velocity != Vector3.Zero) Rotation += _spin * delta;
        return _age < 7f;
    }

    public void PutAway() => Visible = false;
}

/// <summary>Things of one kind to use over and over; the oldest is taken back when too many are out.</summary>
internal sealed class Pool<T> where T : Node3D, IPiece
{
    private readonly Node _parent;
    private readonly Func<T> _make;
    private readonly int _most;
    private readonly Stack<T> _idle = new();
    private readonly List<T> _out = new();

    public Pool(Node parent, int most, Func<T> make) { _parent = parent; _most = most; _make = make; }

    public int Busy => _out.Count;

    public T Take()
    {
        T piece;
        if (_idle.Count > 0) piece = _idle.Pop();
        else if (_out.Count >= _most) { piece = _out[0]; _out.RemoveAt(0); piece.PutAway(); }
        else { piece = _make(); _parent.AddChild(piece); }
        _out.Add(piece);
        return piece;
    }

    public void Tick(float delta)
    {
        for (var i = _out.Count - 1; i >= 0; i--)
        {
            if (_out[i].Tick(delta)) continue;
            _out[i].PutAway();
            _idle.Push(_out[i]);
            _out.RemoveAt(i);
        }
    }

    public void Clear()
    {
        foreach (var piece in _out) { piece.PutAway(); _idle.Push(piece); }
        _out.Clear();
    }
}
