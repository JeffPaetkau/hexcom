using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Godot;

namespace Hexcom.Game.Fx;

/// <summary>
/// Where the dust of a bang goes: not through walls, but round them. It fills as much floor as it would in the open, so along a corridor it goes as far again as the
/// corridor is narrow, and out at whatever door stands open. Worked out a little at a time while the grenade is in the air.
/// </summary>
internal sealed class Spread
{
    /// <summary>Metres to a dot, and the furthest it goes from the bang, by whatever way.</summary>
    private const float Texel = 0.25f, Furthest = 9f;
    private const int Middle = (int)(Furthest / Texel) + 2, Side = 2 * Middle;

    private readonly Func<Vector3, float>? _solid;
    private readonly Func<float, float, float>? _ground;
    private readonly float[] _free = new float[Side * Side], _floor = new float[Side * Side], _way = new float[Side * Side];
    private readonly float _fills;
    private int _row;

    public Vector3 Centre { get; }

    /// <summary>How far the last of it gets, and the corners of the floor it covers.</summary>
    public float Reach { get; private set; }
    public Rect2 Area { get; private set; }

    /// <param name="radius">How far it would get with nothing in its way.</param>
    /// <param name="solid">How deep a place is in something, metres, and below nothing how far from it.</param>
    public Spread(Vector3 centre, float radius, Func<Vector3, float>? solid, Func<float, float, float>? ground)
        => (Centre, _fills, _solid, _ground) = (centre, Mathf.Pi * radius * radius, solid, ground);

    private Vector2 Corner => new Vector2(Centre.X, Centre.Z) - Vector2.One * Middle * Texel;

    /// <summary>A few rows more of the plan.</summary>
    /// <returns>False when it is done.</returns>
    public bool Work(int rows)
    {
        for (; rows > 0 && _row < Side; rows--, _row++)
            for (var x = 0; x < Side; x++)
            {
                var at = Corner + new Vector2(x + 0.5f, _row + 0.5f) * Texel;
                var floor = _ground?.Invoke(at.X, at.Y) - Centre.Y ?? 0f;
                if (Math.Abs(floor) > 1.3f) floor = 0f;
                _floor[_row * Side + x] = floor;
                // At the height of a chest: over a table it goes, and round a cupboard.
                _free[_row * Side + x] = -(_solid?.Invoke(new Vector3(at.X, Centre.Y + floor + 1.2f, at.Y)) ?? -0.6f);
            }
        if (_row < Side) return true;
        if (Reach == 0f) Flood();
        return false;
    }

    private void Flood()
    {
        Array.Fill(_way, 1000f);
        var queue = new PriorityQueue<int, float>();
        var start = Middle * Side + Middle;
        _way[start] = 0f;
        queue.Enqueue(start, 0f);
        var filled = 0f;
        float lowX = Side, lowY = Side, highX = 0, highY = 0;
        while (queue.TryDequeue(out var i, out var far))
        {
            if (far > _way[i]) continue;
            if (filled >= _fills || far > Furthest) { _way[i] = 1000f; continue; }
            filled += Texel * Texel;
            Reach = far;
            var (x, y) = (i % Side, i / Side);
            (lowX, lowY, highX, highY) = (Math.Min(lowX, x), Math.Min(lowY, y), Math.Max(highX, x), Math.Max(highY, y));
            for (var dy = -1; dy <= 1; dy++)
                for (var dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx, ny = y + dy, n = ny * Side + nx;
                    if ((dx | dy) == 0 || nx < 0 || ny < 0 || nx >= Side || ny >= Side || _free[n] < 0.08f) continue;
                    var to = far + Texel * (dx != 0 && dy != 0 ? 1.4142f : 1f);
                    if (to >= _way[n]) continue;
                    _way[n] = to;
                    queue.Enqueue(n, to);
                }
        }
        // Up to the face of the wall, which lies between two dots.
        for (var turn = 0; turn < 2; turn++)
        {
            var was = (float[])_way.Clone();
            for (var y = 1; y < Side - 1; y++)
                for (var x = 1; x < Side - 1; x++)
                {
                    var i = y * Side + x;
                    if (was[i] < 900f || _free[i] >= 0.08f) continue;
                    foreach (var n in new[] { i - 1, i + 1, i - Side, i + Side }) _way[i] = Math.Min(_way[i], was[n] + Texel);
                }
        }
        Reach = Math.Max(Reach, 1f);
        Area = new Rect2(Corner + new Vector2(lowX - 1, lowY - 1) * Texel, new Vector2(highX - lowX + 3, highY - lowY + 3) * Texel);
    }

    /// <summary>How far it is to there by the way the dust goes, metres; a great deal if it never comes there.</summary>
    public float Way(Vector3 at)
    {
        var p = (new Vector2(at.X, at.Z) - Corner) / Texel;
        int x = (int)p.X, y = (int)p.Y;
        return x < 0 || y < 0 || x >= Side || y >= Side ? 1000f : _way[y * Side + x];
    }

    /// <summary>r: metres to the nearest wall, g: the floor over the middle's, b: how far by the way it goes. And where on the ground that lies.</summary>
    public (ImageTexture Plan, Vector4 Lies) Drawn()
    {
        var data = new Half[Side * Side * 4];
        for (var i = 0; i < Side * Side; i++) (data[i * 4], data[i * 4 + 1], data[i * 4 + 2]) = ((Half)_free[i], (Half)_floor[i], (Half)Math.Min(_way[i], 40f));
        using var image = Image.CreateFromData(Side, Side, false, Image.Format.Rgbah, MemoryMarshal.AsBytes(data.AsSpan()));
        return (ImageTexture.CreateFromImage(image), new Vector4(Corner.X, Corner.Y, Side * Texel, Side * Texel));
    }
}

/// <summary>The dust of one bang as a body in the air that light goes into: it shoots out, hangs, and comes apart.</summary>
internal sealed partial class DustCloud : MeshInstance3D, IPiece
{
    private static readonly BoxMesh Unit = new() { Size = Vector3.One };

    /// <summary>How long there is anything of it, and after how long half of it has gone, seconds: under a roof, and in the open, where the wind has it.</summary>
    private const float Lasts = 9f, HalfIn = 1.7f, HalfOut = 1.1f;

    private readonly ShaderMaterial _open = new() { Shader = Projector.Load("fx_dust"), RenderPriority = -1 }, _room = new() { Shader = Projector.Load("fx_dust_room"), RenderPriority = -1 };
    private ShaderMaterial _look;
    private Spread? _spread;
    private float _age, _half;

    public DustCloud()
    {
        Mesh = Unit;
        MaterialOverride = _look = _open;
        CastShadow = ShadowCastingSetting.Off;
        GIMode = GIModeEnum.Disabled;
        Visible = false;
    }

    /// <param name="size">1 for a grenade.</param>
    public void Begin(Spread spread, float size, bool roofed, Color tint, Vector3 wind, float seed, IEnumerable<OmniLight3D> lamps)
    {
        MaterialOverride = _look = roofed ? _room : _open;
        (_spread, _age, _half) = (spread, 0f, roofed ? HalfIn : HalfOut);
        var (plan, lies) = spread.Drawn();
        var high = roofed ? 2.75f : 3.4f * size;
        _look.SetShaderParameter("plan", plan);
        _look.SetShaderParameter("lies", lies);
        _look.SetShaderParameter("billows", SmokeCloud.Billows());
        _look.SetShaderParameter("centre", spread.Centre);
        _look.SetShaderParameter("low", new Vector2(spread.Area.Position.X, spread.Area.Position.Y));
        _look.SetShaderParameter("high", new Vector2(spread.Area.End.X, spread.Area.End.Y));
        _look.SetShaderParameter("reach", spread.Reach);
        _look.SetShaderParameter("height", high);
        _look.SetShaderParameter("roofed", roofed ? 1f : 0f);
        _look.SetShaderParameter(Param.Tint, tint);
        _look.SetShaderParameter("wind", roofed ? Vector3.Zero : wind);
        _look.SetShaderParameter("seed", seed);
        _lamps = roofed ? lamps.OrderBy(l => l.GlobalPosition.DistanceSquaredTo(spread.Centre)).ToArray() : [];
        // Under a roof what light there is comes from above and a little from one side.
        _look.SetShaderParameter("key", roofed ? new Vector3(0.42f, 0.86f, 0.28f).Normalized() : new Vector3(-0.847f, 0.375f, 0.377f));
        var middle = spread.Area.GetCenter();
        GlobalTransform = new Transform3D(Basis.FromScale(new Vector3(spread.Area.Size.X, high + 3f, spread.Area.Size.Y)), new Vector3(middle.X, spread.Centre.Y + high / 2f, middle.Y));
        Visible = true;
        Tick(0f);
    }

    private OmniLight3D[] _lamps = [];
    private readonly Vector4[] _places = new Vector4[6], _shines = new Vector4[6];

    /// <summary>Which lamps burn changes as one looks into a house, and when somebody throws the switch.</summary>
    private void LightUp()
    {
        var n = 0;
        foreach (var lamp in _lamps)
        {
            if (n == _places.Length || !IsInstanceValid(lamp) || !lamp.IsVisibleInTree() || lamp.LightEnergy < 0.01f) continue;
            var (at, hue) = (lamp.GlobalPosition, lamp.LightColor.SrgbToLinear() * lamp.LightEnergy);
            (_places[n], _shines[n++]) = (new Vector4(at.X, at.Y, at.Z, lamp.OmniRange), new Vector4(hue.R, hue.G, hue.B, lamp.OmniAttenuation));
        }
        for (; n < _places.Length; n++) _places[n] = Vector4.Zero;
        _look.SetShaderParameter("lamps", _places);
        _look.SetShaderParameter("shines", _shines);
    }

    /// <summary>How far out it is, as a share of how far it gets: most of the way in a tenth of a second.</summary>
    private float Front => 1f - 0.62f * Mathf.Exp(-_age * 16f) - 0.38f * Mathf.Exp(-_age * 2.4f);

    /// <summary>How much of it has not yet settled or blown away.</summary>
    private float Left(float age) => Mathf.Pow(0.5f, age / _half) * Mathf.SmoothStep(Lasts, Lasts * 0.6f, age);

    /// <summary>How much of the light it takes at a place, to the metre.</summary>
    /// <param name="soon">As it is about to be: what has just gone off is still rising.</param>
    public float Thick(Vector3 at, bool soon)
    {
        return _spread is { } spread ? Thick(spread, at, soon ? 1f : Front, Left(soon ? Math.Max(_age, 0.5f) : _age)) : 0f;
    }

    /// <summary>The same of one that has yet to go off, when it has got as far as it will and before it thins.</summary>
    public static float ToCome(Spread spread, Vector3 at, bool roofed) => Thick(spread, at, 1f, Mathf.Pow(0.5f, 0.5f / (roofed ? HalfIn : HalfOut)));

    private static float Thick(Spread spread, Vector3 at, float front, float left)
    {
        if (at.Y < spread.Centre.Y - 0.5f || at.Y > spread.Centre.Y + 3f) return 0f;
        var out_ = spread.Way(at) / spread.Reach;
        return out_ > front ? 0f : Dense * left * Mathf.Lerp(1.5f, 0.35f, out_);
    }

    /// <summary>As the shader has it on the whole.</summary>
    private const float Dense = 0.55f;

    public bool Tick(float delta)
    {
        _age += delta;
        if (_lamps.Length > 0) LightUp();
        _look.SetShaderParameter(Param.Age, _age);
        _look.SetShaderParameter("front", Front);
        _look.SetShaderParameter("dense", Dense * Left(_age));
        return _age < Lasts;
    }

    public void PutAway() { Visible = false; _spread = null; }
}
