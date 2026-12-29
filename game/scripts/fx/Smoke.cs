using System;
using System.Runtime.InteropServices;
using Godot;

namespace Hexcom.Game.Fx;

/// <summary>The plan of a cloud, drawn from the question "is there smoke over this point?": how far inside its edge every place is.</summary>
internal sealed record SmokeShape(float[] Inside, int Side, Rect2 Area)
{
    private const float Fine = 0.125f;

    /// <param name="Texel">Metres to a dot. What is large and only an area can do with fewer, which costs the square of it less.</param>
    public static SmokeShape Of(Vector3 centre, float radius, Func<float, float, bool> over, float Texel = Fine)
    {
        var side = 2 * Mathf.CeilToInt((radius + 7.2f * Texel) / Texel);
        var low = new Vector2(centre.X, centre.Z) - Vector2.One * side * Texel / 2f;
        var raw = new float[side * side];
        for (var y = 0; y < side; y++)
            for (var x = 0; x < side; x++)
                raw[y * side + x] = over(low.X + (x + 0.5f) * Texel, low.Y + (y + 0.5f) * Texel) ? 0.5f : -0.5f;

        // The squares it is told in are half a metre; round them off by about as much.
        var soft = new float[side * side];
        for (var y = 0; y < side; y++)
            for (var x = 0; x < side; x++)
            {
                float sum = 0f, weight = 0f;
                for (var dy = -6; dy <= 6; dy++)
                    for (var dx = -6; dx <= 6; dx++)
                    {
                        var w = Mathf.Exp(-(dx * dx + dy * dy) / 16f);
                        sum += w * raw[Math.Clamp(y + dy, 0, side - 1) * side + Math.Clamp(x + dx, 0, side - 1)];
                        weight += w;
                    }
                soft[y * side + x] = sum / weight;
            }
        return new SmokeShape(Outline.Distances(soft, side, side, Texel), side, new Rect2(low, Vector2.One * side * Texel));
    }
}

/// <summary>One cloud of smoke: it swells up, stands, thins and goes. It does not drift. Or gas, which does the same along the floor.</summary>
internal sealed partial class SmokeCloud : MeshInstance3D
{
    private const float Growing = 1.3f, Creeping = 6.5f, Thinning = 2.5f, Leaving = 2.8f;
    private static readonly BoxMesh Unit = new() { Size = Vector3.One };
    private static readonly Lazy<ImageTexture3D> Noise = new(Boil);

    private readonly ShaderMaterial _look;
    private readonly float _growing;
    private float _age, _grown, _density = 1f, _wanted = 1f, _going;
    private bool _leaving;

    /// <param name="gas">Not smoke but gas, which lies on the floor and takes its time.</param>
    public SmokeCloud(bool gas = false)
    {
        _look = new() { Shader = Projector.Load(gas ? "fx_gas" : "fx_smoke"), RenderPriority = -1 };      // under every mark on the ground
        _growing = gas ? Creeping : Growing;
        Mesh = Unit;
        MaterialOverride = _look;
        CastShadow = ShadowCastingSetting.Off;
        GIMode = GIModeEnum.Disabled;
    }

    /// <summary>Make the noise all clouds are cut from now, not at the first of them.</summary>
    public static ImageTexture3D Billows() => Noise.Value;

    private static ImageTexture3D Boil()
    {
        const int side = 48;
        var noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, Frequency = 0.055f, FractalOctaves = 3, Seed = 23 };
        var layers = noise.GetSeamlessImage3D(side, side, side);
        var billows = new ImageTexture3D();
        billows.Create(layers[0].GetFormat(), side, side, side, false, layers);
        return billows;
    }

    public void Place(Vector3 centre, float radius, float height, Func<float, float, bool> over, Func<float, float, float>? ground, bool thin, bool grown)
    {
        var shape = SmokeShape.Of(centre, radius, over);
        var data = new float[shape.Side * shape.Side * 2];
        float lowest = 0f, highest = 0f;
        for (var y = 0; y < shape.Side; y++)
            for (var x = 0; x < shape.Side; x++)
            {
                var i = y * shape.Side + x;
                var floor = ground?.Invoke(shape.Area.Position.X + (x + 0.5f) * shape.Area.Size.X / shape.Side, shape.Area.Position.Y + (y + 0.5f) * shape.Area.Size.Y / shape.Side) - centre.Y ?? 0f;
                data[i * 2] = shape.Inside[i];
                if (Math.Abs(floor) > 1.3f) floor = 0f;      // on a roof or a deck the ground below is not its floor
                data[i * 2 + 1] = floor;
                if (shape.Inside[i] <= 0f) continue;
                lowest = Math.Min(lowest, floor);
                highest = Math.Max(highest, floor);
            }

        _look.SetShaderParameter("shape", ImageTexture.CreateFromImage(Image.CreateFromData(shape.Side, shape.Side, false, Image.Format.Rgf, MemoryMarshal.AsBytes(data.AsSpan()))));
        _look.SetShaderParameter("floors", new Vector2(lowest, highest));
        _look.SetShaderParameter("billows", Billows());
        _look.SetShaderParameter("area", new Vector4(shape.Area.Position.X, shape.Area.Position.Y, shape.Area.Size.X, shape.Area.Size.Y));
        _look.SetShaderParameter("centre", centre);
        _look.SetShaderParameter("radius", radius);
        _look.SetShaderParameter("height", height);
        GlobalTransform = new Transform3D(Basis.FromScale(new Vector3(shape.Area.Size.X, height + 3f, shape.Area.Size.Y)), centre + Vector3.Up * height / 2f);
        _grown = grown ? 1f : 0f;
        _density = _wanted = thin ? SmokeThin : 1f;
        _age = centre.X * 3.1f + centre.Z * 1.7f;       // so no two look the same
        Tick(0f);
    }

    public const float SmokeThin = 0.4f;

    public void Thin() => _wanted = SmokeThin;

    public void Leave() => _leaving = true;

    /// <returns>False when there is nothing left of it.</returns>
    public bool Tick(float delta)
    {
        _age += delta;
        _grown = Math.Min(1f, _grown + delta / _growing);
        _density = Mathf.MoveToward(_density, _wanted, delta * (1f - SmokeThin) / Thinning);
        if (_leaving) _going += delta / Leaving;
        _look.SetShaderParameter(Param.Age, _age);
        _look.SetShaderParameter("grown", 1f - Mathf.Pow(1f - _grown, 2.6f));       // out fast, then settling
        _look.SetShaderParameter("density", _density);
        _look.SetShaderParameter("going", _going);
        return _going < 1f;
    }
}
