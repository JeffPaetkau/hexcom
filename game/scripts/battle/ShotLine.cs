using Godot;

namespace Hexcom.Game.Play;

/// <summary>A hair-thin line where a round went, long enough to see who shot at whom, for the round itself nobody sees. It is drawn on the picture and does not pretend to be in it.</summary>
public sealed partial class ShotLine : MeshInstance3D
{
    private const float Lasts = 1.4f;

    private static readonly Color OursTint = new(0.86f, 0.90f, 0.92f), TheirsTint = new(0.86f, 0.50f, 0.40f);

    private readonly StandardMaterial3D _paint;
    private readonly float _strength;
    private float _left = Lasts;

    /// <param name="away">How far off the camera is: the line is about as thick on the screen from anywhere.</param>
    public ShotLine(Vector3 from, Vector3 to, bool ours, bool hit, float away)
    {
        var wide = Mathf.Clamp(away * 0.0006f, 0.006f, 0.045f);
        _strength = hit ? 0.55f : 0.3f;
        _paint = Paint();
        _paint.AlbedoColor = (ours ? OursTint : TheirsTint) with { A = _strength };
        CastShadow = ShadowCastingSetting.Off;

        // Two ribbons crossed, so it has the same width from wherever the camera is.
        var along = (to - from).Normalized();
        var side = along.Cross(Vector3.Up);
        side = side.LengthSquared() < 0.001f ? Vector3.Right : side.Normalized();
        var up = side.Cross(along).Normalized();
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        foreach (var off in new[] { side * wide, up * wide })
            foreach (var corner in new[] { from - off, from + off, to + off, from - off, to + off, to - off }) tool.AddVertex(corner);
        Mesh = tool.Commit();
        MaterialOverride = _paint;
    }

    /// <summary>
    /// Its paint. Somebody has to keep one for as long as shots may fall: with the last of its kind the engine drops the shader too, and makes it again,
    /// for a twentieth of a second, at the next shot.
    /// </summary>
    public static StandardMaterial3D Paint() => new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled, DisableFog = true,
    };

    /// <summary>One to keep. The engine makes the shader of a material when it is first asked for, and nobody asks for one that is never worn.</summary>
    public static StandardMaterial3D Kept()
    {
        var paint = Paint();
        paint.GetRid();
        return paint;
    }

    public override void _Process(double delta)
    {
        if ((_left -= (float)delta) <= 0f)
        {
            QueueFree();
            return;
        }
        _paint.AlbedoColor = _paint.AlbedoColor with { A = _strength * Mathf.Min(1f, _left / (Lasts * 0.6f)) };
    }
}
