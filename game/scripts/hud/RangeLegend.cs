using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>
/// Above the soldier's panel while his range is on the ground: which shot it is for, from where, and what each colour says. The colours are given
/// with it, so they are always the ones on the ground. Behind his head that place is his shoulder's, and it stands under the
/// mission instead: the ground to the right of him is where he walks.
/// </summary>
public partial class RangeLegend : HudPart
{
    private const float W = SoldierPanel.W, H = 54f;

    public RangeLegend() => Slide = new Vector2(-24, 0);

    public override bool Solid => false;

    protected override bool Wants(HudState s) => s.Range is not null && s.Phase == HudPhase.Orders;

    public override void Arrange(Vector2 screen)
    {
        Home = Hud.Shoulder
            ? new Rect2(20, Under, W, H)
            : new Rect2(20, screen.Y - 20 - SoldierPanel.Tall - 8 - H, W, H);
        Glass.Place(new Rect2(0, 0, W, H));
    }

    private float Under => 16 + Hud.MissionDepth + 14;

    // The mission line above it can grow when the alarm goes.
    protected override bool Animate(float delta) => Hud.Shoulder && !Mathf.IsEqualApprox(Home.Position.Y, Under);

    /// <summary>How much of the corner under the mission it takes, for what stands there too.</summary>
    internal float Takes => Wanted && Hud.Shoulder ? H + 8 : 0;

    protected override void Paint()
    {
        if (State.Range is not { } r) return;
        this.Words(new Vector2(14, 7), Fit(r.What, Strong, 15, W - 90), Strong, 15, Ink);
        this.Key(new Vector2(W - 32, 7), "Z", Soft);
        var (x, steps) = (14f, 1);
        foreach (var (colour, words) in r.Bands)
        {
            if (Slate) SlateHand.Hatched(this, new Rect2(x, 34, 10, 10), colour, r.Bands.Count - steps++); else this.Fill(new Rect2(x, 34, 9, 9), colour);
            this.Words(new Vector2(x + 13, 30), words, Body, 14, Soft);
            x += 13 + HudStyle.Width(words, Body, 14) + 12;
        }
    }
}
