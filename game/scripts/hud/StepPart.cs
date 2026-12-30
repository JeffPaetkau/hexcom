using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>The step a key would take, with the camera behind his head. <see cref="HudState.Step"/>.</summary>
public sealed record StepView
{
    /// <summary>The middle of the hex on the ground.</summary>
    public required Vector3 At { get; init; }
    public int? Cost { get; init; }

    /// <summary>He is on his way: <see cref="Cost"/> is what the walk has come to so far, and this is what he has left. Both run with him.</summary>
    public int? Left { get; init; }

    /// <summary>Why it is dearer than the step before it, in a word: "uphill". It stands behind the price.</summary>
    public string? Why { get; init; }

    /// <summary>How far off it is heard, metres.</summary>
    public float? Heard { get; init; }

    /// <summary>Who would see him there, in words: "Sentry 1 might see him". And whether that is certain and not only possible.</summary>
    public string? Danger { get; init; }
    public bool Sure { get; init; }

    /// <summary>It is more than a step and wants the key twice: "W again: climb over".</summary>
    public string? Asks { get; init; }

    /// <summary>The first of the two presses is made: the next one does it.</summary>
    public bool Armed { get; init; }

    /// <summary>Why there is none that way. It stands where the price would.</summary>
    public string? Refusal { get; init; }

    /// <summary>The key before the price; empty for a click.</summary>
    public string Key { get; init; } = "W";

    /// <summary>It belongs to no place on the ground, for the lens is at his eyes: it keeps below the middle of the picture.</summary>
    public bool Middle { get; init; }

    /// <summary>What he could look round or into from here, and with which key, a line each.</summary>
    public IReadOnlyList<string> Looks { get; init; } = Array.Empty<string>();

    /// <summary>The paces he has, from the slowest, by the ids <see cref="BattleHud.PaceChosen"/> gives back, and the one that is on.</summary>
    public IReadOnlyList<(string Id, string Name)> Paces { get; init; } = Array.Empty<(string, string)>();
    public string? Pace { get; init; }
}

/// <summary>
/// At his feet, by the hex he would step on: what the step costs, how far it is heard and who would see him there; under it the pace, which the wheel changes.
/// It keeps to the right of his shoulder and above the row of orders, wherever the hex itself is.
/// </summary>
public partial class StepPart : HudPart
{
    private const float Row = 24f, Pad = 10f;
    private StepView? _shown;

    public StepPart() => Slide = new Vector2(0, 6);

    // Between its zones a click is for whatever is behind it.
    public override bool Solid => false;

    protected override bool Wants(HudState s)
    {
        if (s.Step is not null) _shown = s.Step;
        return s.Step is not null && s.Target is null && (s.Phase == HudPhase.Orders || s.Step.Left is not null && s.Phase == HudPhase.Busy);
    }

    /// <summary>Behind the wheel and the key that do the same.</summary>
    private const float AfterKey = Pad + 43;

    private float PaceWide => _shown is null ? 0 : AfterKey - Pad + _shown.Paces.Sum(p => HudStyle.Width(p.Name, Strong, 15) + 16);
    private float FirstWide => _shown is not { } v ? 0 : v.Refusal is { } no ? HudStyle.Width(no, Body, 15) : 26 + HudStyle.Width($"{v.Cost} AP", Strong, 18) + (v.Left is null ? 0 : 8 + HudStyle.Width("100 left", Body, 15)) + (v.Why is { } why ? 8 + HudStyle.Width(why, Body, 15) : 0) + (v.Heard is { } far ? 44 + HudStyle.Width($"{far:0.#} m", Body, 15) : 0);
    private string? Word => _shown?.Asks ?? _shown?.Danger;

    public override void Arrange(Vector2 screen)
    {
        if (_shown is not { } v) return;
        var both = v.Asks is not null && v.Danger is not null;
        var wide = Pad * 2 + new[] { PaceWide, FirstWide, HudStyle.Width(v.Danger ?? "", Strong, 15), HudStyle.Width(v.Asks ?? "", Strong, 15) }.Concat(v.Looks.Select(l => HudStyle.Width(l, Body, 15))).Max();
        var tall = 8 + Row * ((v.Paces.Count > 1 ? 2 : 1) + (Word is null ? 0 : both ? 2 : 1) + v.Looks.Count);
        var spot = new Vector2(screen.X / 2, screen.Y);
        // On his way it keeps its place: with the ground going by under it nobody could read it.
        if (v.Left is null && !v.Middle && Hud.Lens is { } camera && BattleHud.Put(camera, new Rect2(Vector2.Zero, screen), v.At, out var on)) spot = on;
        var floor = screen.Y - (Slate ? SlateFoot.Tall + 42 : 128) - tall;
        // Beside the hex and not on it: the ring on the ground is what he steps into.
        var (from, to) = (20f, screen.X - 370 - wide);
        var last = to;
        // While he aims a throw the lens looks over him, and his helmet is somewhere below the picture: there is nothing to keep clear of then.
        foreach (var own in Hud.Helmet(screen).Where(h => h.Position.Y < screen.Y))
            if (own.GetCenter().X < screen.X / 2) from = Mathf.Max(from, own.End.X + 16); else to = Mathf.Min(to, own.Position.X - 16 - wide);
        // It may stand before his helmet, but never outside the picture.
        from = Mathf.Min(from, last);
        Home = new Rect2(Mathf.Round(Mathf.Clamp(spot.X + 46, from, Mathf.Max(from, to))), Mathf.Round(Mathf.Clamp(spot.Y - tall / 2, screen.Y * 0.5f, floor)), wide, tall);
        Glass.Place(new Rect2(0, 0, wide, tall));
        Glass.Tint = new Color(Dark, 0.7f);
    }

    protected override bool Animate(float delta) => true;

    protected override void Paint()
    {
        if (_shown is not { } v) return;
        var y = 6f;
        if (v.Refusal is { } no) this.Words(new Vector2(Pad, y + 1), no, Body, 15, Soft);
        else
        {
            if (v.Key != "") this.Key(new Vector2(Pad, y + 1), v.Key, Soft);
            var x = Pad + (v.Key != "" ? 26 : 0);
            this.Words(new Vector2(x, y - 1), $"{v.Cost} AP", Strong, 18, Ink);
            x += HudStyle.Width($"{v.Cost} AP", Strong, 18) + 18;
            if (v.Left is { } left)
            {
                this.Words(new Vector2(x - 10, y + 1), $"{left} left", Body, 15, Soft);
                x += 8 + HudStyle.Width("100 left", Body, 15);
            }
            if (v.Why is { } why)
            {
                this.Words(new Vector2(x - 10, y + 1), why, Body, 15, Soft);
                x += 8 + HudStyle.Width(why, Body, 15);
            }
            if (v.Heard is { } far)
            {
                this.Icon("ear", new Vector2(x + 7, y + 10), 14, Soft);
                this.Words(new Vector2(x + 19, y + 1), $"{far:0.#} m", Body, 15, Soft);
            }
        }
        y += Row;
        if (v.Danger is { } danger) { this.Words(new Vector2(Pad, y), danger, Strong, 15, v.Sure ? Red : Amber); y += Row; }
        if (v.Asks is { } asks) { this.Words(new Vector2(Pad, y), asks, Strong, 15, v.Armed ? Amber : Ink); y += Row; }
        foreach (var look in v.Looks) { this.Words(new Vector2(Pad, y), look, Body, 15, Ink); y += Row; }
        if (v.Paces.Count < 2) return;
        // A wheel, for it is the wheel that does it.
        var wheel = new Rect2(Pad, y + 2, 11, 16);
        this.Outline(wheel, Faint);
        DrawRect(new Rect2(wheel.GetCenter().X - 1, y + 5, 2, 5), Soft);
        this.Key(new Vector2(Pad + 17, y + 1), "H", Faint, 18);
        var from = AfterKey;
        foreach (var (id, name) in v.Paces)
        {
            var wide = HudStyle.Width(name, Strong, 15);
            var on = id == v.Pace;
            this.Words(new Vector2(from, y), name, Strong, 15, on ? Amber : Hot == "pace:" + id ? Ink : Faint);
            if (on) DrawRect(new Rect2(from, y + 19, wide, 1.6f), Amber);
            Zone(new Rect2(from - 7, y - 2, wide + 14, Row), "pace:" + id, () => Hud.RaisePace(id));
            from += wide + 16;
        }
    }
}
