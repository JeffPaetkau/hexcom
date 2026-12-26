using Godot;

namespace Hexcom.Game.Play;

/// <summary>A thin line left hanging where a round went, long enough to see who shot at whom; the tracer itself is gone in a blink.</summary>
public sealed partial class ShotLine : MeshInstance3D
{
    private const float Lasts = 1.8f;

    private static readonly Color OursTint = new(0.45f, 0.9f, 1f), TheirsTint = new(1f, 0.36f, 0.26f);

    private readonly StandardMaterial3D _paint;
    private readonly float _strength;
    private float _left = Lasts;

    /// <param name="away">How far off the camera is: the line is about as thick on the screen from anywhere.</param>
    public ShotLine(Vector3 from, Vector3 to, bool ours, bool hit, float away)
    {
        var wide = Mathf.Clamp(away * 0.0011f, 0.012f, 0.08f);
        _strength = hit ? 0.85f : 0.4f;
        _paint = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled, AlbedoColor = (ours ? OursTint : TheirsTint) with { A = _strength }, DisableFog = true,
        };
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
