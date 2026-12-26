using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>
/// Above the soldier's panel while his range is on the ground: which shot it is for, from where, and what each colour says. The colours are given
/// with it, so they are always the ones on the ground.
/// </summary>
public partial class RangeLegend : HudPart
{
    private const float W = 416f, H = 66f;

    public RangeLegend() => Slide = new Vector2(-24, 0);

    public override bool Solid => false;

    protected override bool Wants(HudState s) => s.Range is not null && s.Phase == HudPhase.Orders;

    public override void Arrange(Vector2 screen)
    {
        // The soldier's panel carries his marks above it.
        Home = new Rect2(20, screen.Y - 20 - 186 - 36 - H, W, H);
        Glass.Place(new Rect2(0, 0, W, H));
        Glass.Cut = new Vector4(0, 12, 0, 12);
    }

    protected override void Paint()
    {
        if (State.Range is not { } r) return;
        this.Words(new Vector2(14, 9), Fit(r.What, Strong, 16, W - 90), Strong, 16, Ink);
        this.Key(new Vector2(W - 34, 10), "Z", Soft);
        var x = 14f;
        foreach (var (colour, words) in r.Bands)
        {
            this.Fill(Cut(new Rect2(x, 41, 14, 10), 0, 3, 0, 3), colour);
            this.Words(new Vector2(x + 19, 36), words, Body, 15, Soft);
            x += 19 + HudStyle.Width(words, Body, 15) + 14;
        }
    }
}
