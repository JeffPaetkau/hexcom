using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>
/// Above the soldier's panel while his range is on the ground: which shot it is for, from where, and what each colour says. The colours are given
/// with it, so they are always the ones on the ground.
/// </summary>
public partial class RangeLegend : HudPart
{
    private const float W = 340f, H = 54f;

    public RangeLegend() => Slide = new Vector2(-24, 0);

    public override bool Solid => false;

    protected override bool Wants(HudState s) => s.Range is not null && s.Phase == HudPhase.Orders;

    public override void Arrange(Vector2 screen)
    {
        Home = new Rect2(BattleHud.Edge, screen.Y - BattleHud.Edge - TeamPart.H - 34 - H, W, H);
        Glass.Place(new Rect2(0, 0, W, H));
    }

    protected override void Paint()
    {
        if (State.Range is not { } r) return;
        this.Words(new Vector2(14, 7), Fit(r.What, Strong, 15, W - 90), Strong, 15, Ink);
        this.Key(new Vector2(W - 32, 7), "Z", Soft);
        var x = 14f;
        foreach (var (colour, words) in r.Bands)
        {
            this.Fill(new Rect2(x, 34, 9, 9), colour);
            this.Words(new Vector2(x + 13, 30), words, Body, 14, Soft);
            x += 13 + HudStyle.Width(words, Body, 14) + 12;
        }
    }
}
