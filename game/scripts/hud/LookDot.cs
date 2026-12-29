using Godot;

namespace Hexcom.Game.Interface;

/// <summary>Where the mouse looks: a small quiet dot in the middle, light with a dark edge so that it is seen on sand and on a black doorway.</summary>
public sealed partial class LookDot : Control
{
    public LookDot()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
        SetAnchorsPreset(LayoutPreset.Center);
    }

    public override void _Draw()
    {
        DrawCircle(Vector2.Zero, 3f, new Color(0, 0, 0, 0.45f), antialiased: true);
        DrawCircle(Vector2.Zero, 1.8f, new Color(1, 1, 1, 0.8f), antialiased: true);
    }
}
