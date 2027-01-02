using System;
using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Fx;

/// <summary>Pocks, burns and scorches left where things landed. The oldest go first.</summary>
internal sealed partial class Stains : Node3D
{
    public enum Kind { Pock, Burn, Crack, Scuff, Scorch, Blood, Dent }

    // A scorch is the size of a room and there are few: no hole drives one out.
    private const int Most = 144, Scorches = 16;
    private readonly List<Decal> _burnt = new();
    private int _burns;
    private readonly List<Decal> _all = new();
    private static readonly Texture2D?[] _pictures = new Texture2D?[7];
    private int _next;

    public void Add(Kind kind, Vector3 at, Vector3 normal, float size, RandomNumberGenerator dice)
    {
        Decal decal;
        var (all, most) = kind == Kind.Scorch ? (_burnt, Scorches) : (_all, Most);
        if (all.Count < most)
        {
            decal = new Decal { DistanceFadeEnabled = kind != Kind.Scorch, DistanceFadeBegin = 45f, DistanceFadeLength = 15f };
            AddChild(decal);
            all.Add(decal);
        }
        else if (kind == Kind.Scorch) { decal = all[_burns]; _burns = (_burns + 1) % most; }
        else { decal = all[_next]; _next = (_next + 1) % most; }

        decal.TextureAlbedo = _pictures[(int)kind] ??= Baked.Picture(kind.ToString());
        size *= dice.RandfRange(0.85f, 1.25f);
        decal.Size = new Vector3(size, kind == Kind.Scorch ? 0.8f : 0.4f, size);
        decal.NormalFade = 0f;
        decal.AlbedoMix = 1f; decal.UpperFade = 0.05f; decal.LowerFade = 0.05f;
        var side = (Math.Abs(normal.Y) < 0.9f ? Vector3.Up : Vector3.Right).Cross(normal).Normalized();
        decal.GlobalTransform = new Transform3D(new Basis(side, normal, side.Cross(normal)).Rotated(normal, dice.Randf() * Mathf.Tau), at);
        decal.Visible = true;
    }

    /// <summary>Have every picture on the card now, not at the first hit.</summary>
    public static void Prepare()
    {
        foreach (var kind in Enum.GetValues<Kind>()) _pictures[(int)kind] ??= Baked.Picture(kind.ToString());
    }

    public void Clear()
    {
        foreach (var decal in _all) decal.Visible = false;
        foreach (var decal in _burnt) decal.Visible = false;
        foreach (var pool in _pools) pool.Decal.QueueFree();
        _pools.Clear();
    }

    // ---- what runs out under the fallen --------------------------------------------------------------------------------

    private sealed class Pool { public Decal Decal = null!; public float Wide, Age; }

    private readonly List<Pool> _pools = new();
    private bool _blood = true;

    /// <summary>Whether blood is drawn on the ground.</summary>
    public bool Blood { set { _blood = value; foreach (var pool in _pools) pool.Decal.Visible = value; } }

    /// <summary>Under a man who lies there: dark, never wider than his chest, and a minute in coming. <paramref name="old"/>: it has come.</summary>
    public void Seep(Vector3 at, Vector3 normal, bool old, RandomNumberGenerator dice)
    {
        var decal = new Decal { TextureAlbedo = _pictures[(int)Kind.Blood] ??= Baked.Picture(nameof(Kind.Blood)), TextureOrm = Wet.Value, NormalFade = 0.4f, UpperFade = 0.05f, LowerFade = 0.05f, Visible = _blood };
        AddChild(decal);
        var side = (Math.Abs(normal.Y) < 0.9f ? Vector3.Up : Vector3.Right).Cross(normal).Normalized();
        decal.GlobalTransform = new Transform3D(new Basis(side, normal, side.Cross(normal)).Rotated(normal, dice.Randf() * Mathf.Tau), at);
        var pool = new Pool { Decal = decal, Wide = dice.RandfRange(0.38f, 0.62f), Age = old ? 60 : 0 };
        _pools.Add(pool);
        Grow(pool, 0);
    }

    private static readonly Lazy<Texture2D> Wet = new(() =>
    {
        var image = Image.CreateEmpty(4, 4, false, Image.Format.Rgb8);
        image.Fill(new Color(1f, 0.32f, 0f));
        return ImageTexture.CreateFromImage(image);
    });

    private static void Grow(Pool pool, float step)
    {
        pool.Age += step;
        var much = 1 - Mathf.Exp(-pool.Age / 14f);
        pool.Decal.Size = new Vector3(pool.Wide * (0.25f + 0.75f * much), 0.10f, pool.Wide * (0.25f + 0.75f * much));
        pool.Decal.Modulate = new Color(1, 1, 1, Mathf.SmoothStep(0, 5, pool.Age));
    }

    public void Tick(float real)
    {
        foreach (var pool in _pools) if (pool.Age < 60) Grow(pool, real);
    }
}

/// <summary>A red lamp turning in its glass: a spot that sweeps the walls, the lit air it passes through, and the lens itself.</summary>
internal sealed partial class Alarm : Node3D
{
    private static readonly Color Red = new(1f, 0.10f, 0.05f);
    private readonly Node3D _head = new();
    private readonly ShaderMaterial _lens = new() { Shader = Projector.Load("fx_flash") };
    private float _turn;

    public Alarm()
    {
        AddChild(_head);
        for (var i = 0; i < 2; i++)
        {
            // A spot looks along its -Z. The cone of lit air is a cylinder with its narrow end at the lamp.
            _head.AddChild(new SpotLight3D
            {
                LightColor = Red, LightEnergy = i == 0 ? 5f : 3f, SpotRange = 16f, SpotAngle = 26f, SpotAttenuation = 0.9f,
                RotationDegrees = new Vector3(-14f, i * 180f, 0f), ShadowEnabled = i == 0,
            });
            var look = new ShaderMaterial { Shader = Projector.Load("fx_sweep") };
            look.SetShaderParameter(Param.Tint, Red);
            look.SetShaderParameter(Param.Power, 0.3f);
            var cone = new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.05f, BottomRadius = 1.7f, Height = 6.5f, CapTop = false, CapBottom = false, RadialSegments = 32, Rings = 1 },
                MaterialOverride = look, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            var pivot = new Node3D { RotationDegrees = new Vector3(-8f, i * 180f, 0f) };
            cone.Position = new Vector3(0f, 0f, -3.25f);
            cone.RotationDegrees = new Vector3(90f, 0f, 0f);
            pivot.AddChild(cone);
            _head.AddChild(pivot);
        }
        AddChild(new OmniLight3D { LightColor = Red, LightEnergy = 0.7f, OmniRange = 4f });
        AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = Vector2.One }, MaterialOverride = _lens, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(-Vector3.One, Vector3.One * 2f) });
        _lens.SetShaderParameter(Param.Kind, 2);
        _lens.SetShaderParameter(Param.Size, 0.35f);
        _lens.SetShaderParameter(Param.Tint, Red);
    }

    public void Tick(float delta)
    {
        _turn += delta * Mathf.Tau / 1.7f;
        _head.Rotation = new Vector3(0f, _turn, 0f);
        _lens.SetShaderParameter(Param.Origin, GlobalPosition);
        var towards = GetViewport().GetCamera3D() is { } camera ? camera.GlobalPosition - GlobalPosition : Vector3.Back;
        var facing = Mathf.Abs(new Vector3(-Mathf.Sin(_turn), 0f, -Mathf.Cos(_turn)).Dot(new Vector3(towards.X, 0f, towards.Z).Normalized()));
        _lens.SetShaderParameter(Param.Power, 1.5f + 4f * Mathf.Pow(facing, 12f));
    }
}
