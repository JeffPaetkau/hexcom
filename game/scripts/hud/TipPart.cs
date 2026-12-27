using System.Collections.Generic;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>
/// Top left under the mission: a few words for somebody who has not met this before. It goes by itself, asks for nothing
/// and lets every click through.
/// </summary>
public partial class TipPart : HudPart
{
    private const float W = 340f, Pad = 14f;
    private string _title = "", _text = "";
    private List<string> _lines = new();
    private double _left;
    private HudPhase _phase;
    private int _round;

    /// <summary>What it is about, so that doing it can take it away.</summary>
    public string? Id { get; private set; }

    public TipPart() => Slide = new Vector2(-14, 0);

    public override bool Solid => false;

    // It comes and goes by its own clock, but words about a moment go with the moment.
    protected override bool Wants(HudState s)
    {
        if (_phase == HudPhase.Reaction && s.Phase != HudPhase.Reaction) return false;
        return Wanted && s.Round < _round + 2;
    }

    public void Say(string title, string text, double seconds, string? id)
    {
        (_title, _text, _left, Id) = (title, text, seconds, id);
        (_phase, _round) = (Hud.State.Phase, Hud.State.Round);
        _lines = Break(_text, Body, 15, W - 2 * Pad);
        // A new one comes in afresh, so that it is seen to be a new one.
        Restart();
        Wanted = true;
        Dirty();
    }

    public override void Arrange(Vector2 screen)
    {
        var height = 32f + _lines.Count * 19f + 10f;
        Home = new Rect2(20, Under, W, height);
        Glass.Place(new Rect2(0, 0, W, height));
    }

    private float Under => 16 + Hud.MissionDepth + 14 + Hud.LegendTakes;

    protected override bool Animate(float delta)
    {
        // Nobody reads it behind a page, so its time stands still there.
        if (!Hud.PageOpen) _left -= delta;
        if (_left <= 0) Wanted = false;
        // The mission line above it can grow when the alarm goes, and the range's colours can come between.
        return !Mathf.IsEqualApprox(Home.Position.Y, Under);
    }

    protected override void Paint()
    {
        this.Words(new Vector2(Pad, 8), Fit(_title, Strong, 16, W - 2 * Pad), Strong, 16, Ink);
        for (var i = 0; i < _lines.Count; i++) this.Words(new Vector2(Pad, 31 + i * 19), _lines[i], Body, 15, Soft);
    }
}
