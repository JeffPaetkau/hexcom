using System;
using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Fx;

/// <summary>Pocks, burns and scorches left where things landed. The oldest go first.</summary>
internal sealed partial class Stains : Node3D
{
    public enum Kind { Pock, Burn, Crack, Scuff, Scorch }

    private const int Most = 64;
    private readonly List<Decal> _all = new();
    private static readonly Texture2D?[] _pictures = new Texture2D?[5];
    private int _next;

    public void Add(Kind kind, Vector3 at, Vector3 normal, float size, RandomNumberGenerator dice)
    {
        Decal decal;
        if (_all.Count < Most) { decal = new Decal(); AddChild(decal); _all.Add(decal); }
        else { decal = _all[_next]; _next = (_next + 1) % Most; }

        decal.TextureAlbedo = _pictures[(int)kind] ??= Draw(kind);
        size *= dice.RandfRange(0.85f, 1.25f);
        decal.Size = new Vector3(size, kind == Kind.Scorch ? 0.8f : 0.2f, size);
        decal.NormalFade = 0f;
        decal.AlbedoMix = 1f; decal.UpperFade = 0.05f; decal.LowerFade = 0.05f;
        var side = (Math.Abs(normal.Y) < 0.9f ? Vector3.Up : Vector3.Right).Cross(normal).Normalized();
        decal.GlobalTransform = new Transform3D(new Basis(side, normal, side.Cross(normal)).Rotated(normal, dice.Randf() * Mathf.Tau), at);
        decal.Visible = true;
    }

    /// <summary>Draw every picture now, not at the first hit.</summary>
    public static void Prepare()
    {
        foreach (var kind in Enum.GetValues<Kind>()) _pictures[(int)kind] ??= Draw(kind);
    }

    public void Clear() { foreach (var decal in _all) decal.Visible = false; }

    /// <summary>Each stain is drawn once from noise: a dark middle, a paler broken rim, ragged edges.</summary>
    private static Texture2D Draw(Kind kind)
    {
        const int side = 128;
        var noise = new FastNoiseLite { Frequency = kind == Kind.Scorch ? 0.035f : 0.06f, FractalOctaves = 4, Seed = 5 + (int)kind };
        var image = Image.CreateEmpty(side, side, true, Image.Format.Rgba8);
        for (var y = 0; y < side; y++)
            for (var x = 0; x < side; x++)
            {
                float u = (x + 0.5f) / side * 2f - 1f, v = (y + 0.5f) / side * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v), a = Mathf.Atan2(v, u), n = noise.GetNoise2D(x, y);
                var ray = noise.GetNoise2D(Mathf.Cos(a) * 40f + 300f, Mathf.Sin(a) * 40f);
                Color c;
                switch (kind)
                {
                    case Kind.Pock:
                        var hole = Mathf.SmoothStep(0.34f, 0.18f, r + n * 0.15f);
                        var rim = Mathf.SmoothStep(0.85f, 0.35f, r + ray * 0.5f + n * 0.2f);
                        c = new Color(0.60f, 0.58f, 0.55f).Lerp(new Color(0.05f, 0.05f, 0.05f), hole);
                        c.A = Mathf.Max(hole, rim * 0.75f);
                        break;
                    case Kind.Burn:
                        c = new Color(0.03f, 0.028f, 0.028f) { A = Mathf.SmoothStep(0.95f, 0.15f, r + ray * 0.35f + n * 0.2f) };
                        break;
                    case Kind.Crack:
                        var lines = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 4.5f + ray * 5f)), 40f) * (1f - r);
                        c = new Color(0.85f, 0.92f, 0.95f) { A = Mathf.Clamp(lines + Mathf.SmoothStep(0.22f, 0.10f, r + n * 0.1f), 0f, 1f) };
                        break;
                    case Kind.Scuff:
                        c = new Color(0.10f, 0.08f, 0.06f) { A = 0.75f * Mathf.SmoothStep(0.9f, 0.1f, r + ray * 0.4f + n * 0.3f) };
                        break;
                    default:
                        // Not a star: a scraped middle, soot in blots round it, and thrown grit that thins out.
                        var blots = n * 0.9f + ray * 0.15f;
                        c = new Color(0.10f, 0.09f, 0.08f).Lerp(new Color(0.30f, 0.27f, 0.235f), Mathf.SmoothStep(0.30f, 0.08f, r + n * 0.2f));
                        c.A = 0.72f * Mathf.SmoothStep(0.85f, 0.10f, r + blots * (0.15f + r * 0.7f));
                        break;
                }
                c.A *= Mathf.SmoothStep(1f, 0.88f, r);
                image.SetPixel(x, y, c);
            }
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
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
