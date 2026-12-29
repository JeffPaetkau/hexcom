using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>One soldier's picture on the screen. <see cref="BattleHud.Views"/>.</summary>
/// <param name="Id">The <see cref="QuarterView.Id"/> of the man it is of.</param>
/// <param name="At">Where it is now, in shares of the screen; the last in the list lies on top.</param>
/// <param name="Camera">What draws it, in a viewport of its own or not. Null once there is nothing to see through him.</param>
/// <param name="Whole">0 for a quarter, 1 for the whole screen, and between them while it grows or shrinks.</param>
public readonly record struct ViewFrame(string Id, Rect2 At, Camera3D? Camera, float Whole);

public enum Signal { Live, Down, Out }

/// <summary>What stands in the frame of one soldier's picture.</summary>
public sealed record QuarterView
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public int Hp { get; init; }
    public int HpMax { get; init; } = 1;

    /// <summary>A word or two of how he is: "overwatch", "under fire", "crouching".</summary>
    public string State { get; init; } = "";

    /// <summary>That word is bad news.</summary>
    public bool Grave { get; init; }
    public Signal Signal { get; init; }

    /// <summary>What he has just seen or heard, in words, and which of the two. Null when it is quiet.</summary>
    public string? Notices { get; init; }
    public bool ByEar { get; init; }

    /// <summary>Those of <see cref="HudState.Enemies"/> he has in view himself: only they are named in his picture.</summary>
    public IReadOnlyList<string> Sees { get; init; } = Array.Empty<string>();
}

/// <summary>
/// While others act: a frame round each of the four pictures with who it is and how he is, and a small name over whomever he sees. There is nothing to press
/// here; panels come with the whole picture. A man who is down leaves a dark one, and that is said once and quietly.
/// </summary>
public partial class Quarters : HudPart
{
    private const float Foot = 30f;
    private readonly Dictionary<string, (string? What, float Age)> _news = new();
    private readonly Dictionary<string, float> _dark = new();

    public Quarters() => Slide = Vector2.Zero;

    public override bool Solid => false;

    protected override bool OverViews => true;

    protected override bool Wants(HudState s) => true;

    public override void Arrange(Vector2 screen)
    {
        Home = new Rect2(Vector2.Zero, screen);
        Glass.Visible = false;
    }

    internal void Pass(float seconds) { Animate(seconds); Dirty(); }

    // People walk and pictures grow.
    protected override bool Animate(float delta)
    {
        foreach (var q in State.Quarters)
        {
            var was = _news.GetValueOrDefault(q.Id);
            _news[q.Id] = was.What == q.Notices ? (was.What, was.Age + delta) : (q.Notices, 0);
            _dark[q.Id] = q.Signal == Signal.Live ? 0 : Mathf.Min(1, _dark.GetValueOrDefault(q.Id, 1f) + delta / 0.5f);
        }
        return true;
    }

    protected override void Paint()
    {
        if (!Hud.Split) return;
        foreach (var frame in Hud.Views)
        {
            var at = new Rect2(frame.At.Position * Home.Size, frame.At.Size * Home.Size);
            // Its own frame has gone by the time the panels come.
            var here = 1 - Mathf.SmoothStep(0.1f, 0.7f, frame.Whole);
            if (State.Quarters.FirstOrDefault(q => q.Id == frame.Id) is not { } q) continue;
            // One that grows covers the others, and their words would stand on it: they go as soon as it begins.
            if (Hud.Views.Any(o => o.Id != frame.Id && o.Whole > frame.Whole)) here *= 1 - Mathf.SmoothStep(0f, 0.12f, Hud.Views.Max(v => v.Whole));
            // There is no picture under a dark one, so it stays dark to the last corner the growing one leaves of it.
            if (q.Signal != Signal.Live) PaintBlack(q, at, Hud.Views.Where(o => o.Id != frame.Id && o.Whole > frame.Whole).Select(o => new Rect2(o.At.Position * Home.Size, o.At.Size * Home.Size)).FirstOrDefault());
            if (here < 0.01f) continue;
            if (q.Signal != Signal.Live) PaintDark(q, at, here);
            else
            {
                if (frame.Camera is { } camera && IsInstanceValid(camera)) PaintPeople(q, frame, at, camera, here);
                PaintFoot(q, at, here);
            }
            PaintEdge(q, at, here);
        }
        if (Hud.Views.All(v => v.Whole <= 0.02f)) PaintHurry();
    }

    private void PaintEdge(QuarterView q, Rect2 at, float here)
    {
        // A dark seam between pictures, and a hair inside it. It lights up for a moment with what he has just noticed.
        this.Outline(at, new Color(Dark, 0.9f * here), 3);
        // Nothing happens any more to one who is down or gone.
        if (q.Signal != Signal.Live) return;
        var age = _news.GetValueOrDefault(q.Id).Age;
        var lit = q.Notices is null ? 0 : 1 - Mathf.SmoothStep(0.8f, 2.2f, age);
        this.Outline(at.Grow(-2.5f), Hair.Lerp(q.Grave ? Red : Amber, 0.85f * lit).Fade(here), 1 + lit);
    }

    private void PaintFoot(QuarterView q, Rect2 at, float here)
    {
        var foot = new Rect2(at.Position.X + 2, at.End.Y - Foot - 2, at.Size.X - 4, Foot);
        DrawRect(foot, new Color(Dark, 0.62f * here));
        var share = q.Hp / (float)Math.Max(1, q.HpMax);
        var y = foot.Position.Y + 5;
        var x = foot.Position.X + 12;
        this.Words(new Vector2(x, y), q.Name, Strong, 18, Ink.Fade(here));
        x += HudStyle.Width(q.Name, Strong, 18) + 14;
        var tint = OfHealth(share) == Ink ? Ours : OfHealth(share);
        if (Slate) this.Strokes(new Vector2(x, foot.GetCenter().Y - 5), 10, Mathf.CeilToInt(10 * share), tint.Fade(here), 7, 10, 3);
        else
        {
            DrawRect(new Rect2(x, foot.GetCenter().Y - 2, 70, 4), new Color(1, 1, 1, 0.16f * here));
            DrawRect(new Rect2(x, foot.GetCenter().Y - 2, 70 * share, 4), tint.Fade(here));
        }
        x += 84;
        this.Words(new Vector2(x, y + 1), q.State, Body, 16, (q.Grave ? Red : Soft).Fade(here));
        if (q.Notices is not { } what) return;
        var wide = HudStyle.Width(what, Strong, 16);
        this.Icon(q.ByEar ? "ear" : "eye", new Vector2(foot.End.X - 14 - wide - 14, foot.GetCenter().Y), 17, Amber.Fade(here));
        this.WordsRight(new Vector2(foot.End.X - 12, y + 1), what, Strong, 16, Amber.Fade(here));
    }

    private void PaintBlack(QuarterView q, Rect2 at, Rect2 over)
    {
        var black = new Color(0.02f, 0.022f, 0.024f, _dark.GetValueOrDefault(q.Id, 1f));
        var gone = at.Intersection(over);
        if (!gone.HasArea()) { DrawRect(at, black); return; }
        // The growing one covers a corner or a side of it: what is above or below that, and what is left beside it.
        foreach (var rest in new[]
                 {
                     new Rect2(at.Position, new Vector2(at.Size.X, gone.Position.Y - at.Position.Y)), new Rect2(at.Position.X, gone.End.Y, at.Size.X, at.End.Y - gone.End.Y),
                     new Rect2(at.Position.X, gone.Position.Y, gone.Position.X - at.Position.X, gone.Size.Y), new Rect2(gone.End.X, gone.Position.Y, at.End.X - gone.End.X, gone.Size.Y),
                 })
            if (rest.HasArea()) DrawRect(rest, black);
    }

    private void PaintDark(QuarterView q, Rect2 at, float here)
    {
        var dark = _dark.GetValueOrDefault(q.Id, 1f);
        var mid = at.GetCenter();
        this.WordsMid(mid + new Vector2(0, -24), q.Name, Strong, 20, Soft.Fade(dark * here));
        this.WordsMid(mid + new Vector2(0, 2), q.Signal == Signal.Down ? "no signal" : "out", Body, 17, (q.Signal == Signal.Down ? Red.Lerp(Soft, 0.35f) : Faint).Fade(dark * here));
    }

    private void PaintPeople(QuarterView q, ViewFrame frame, Rect2 at, Camera3D camera, float here)
    {
        var (roof, floor) = (Mathf.Max(at.Position.Y, BattleHud.Ceiling) + 24, at.End.Y - Foot - 6);
        var taken = new List<Rect2>();
        var helmet = Hud.Helmet(camera, at, q.Id);
        foreach (var enemy in State.Enemies.Where(e => q.Sees.Contains(e.Id)))
        {
            if (!BattleHud.Put(camera, at, (Hud.Locate?.Invoke(enemy.Id) ?? enemy.At) + Vector3.Up * 0.25f, out var on) || !at.HasPoint(on)) continue;
            var colour = enemy.Mind is { } mind ? Of(mind) : Theirs;
            var wide = HudStyle.Width(enemy.Name, Strong, 14);
            var plate = new Rect2(Mathf.Clamp(on.X - wide / 2 - 14, at.Position.X + 6, at.End.X - wide - 36), Mathf.Clamp(on.Y - 26, roof, floor - 18), wide + 28, 18);
            var aside = helmet.Where(h => h.Intersects(plate)).Select(h => h.GetCenter().X < at.GetCenter().X ? h.End.X + 4 : h.Position.X - 4 - plate.Size.X).LastOrDefault();
            if (aside > 0) plate.Position = new Vector2(aside, plate.Position.Y);
            for (var i = 0; i < 5 && taken.Any(t => t.Intersects(plate)); i++) plate.Position += new Vector2(0, plate.Position.Y > roof + 20 ? -20 : 20);
            taken.Add(plate);
            if (aside > 0) DrawLine(on, new Vector2(on.X < plate.Position.X ? plate.Position.X : plate.End.X, plate.GetCenter().Y), colour.Fade(0.75f * here), 1.1f, true);
            DrawRect(plate, new Color(Dark, 0.66f * here));
            this.Fill(Diamond(plate.Position + new Vector2(11, 9), 5.5f), colour.Fade(here));
            this.Words(plate.Position + new Vector2(21, 0), enemy.Name, Strong, 14, Theirs.Fade(here));
        }
    }

    /// <summary>Just under the crossing, where nobody's name and nobody's head is.</summary>
    private void PaintHurry()
    {
        const string hold = "Hold", rest = "to hurry", key = "Space";
        var wide = HudStyle.Width(hold, Body, 15) + HudStyle.Width(key, Body, 14) + HudStyle.Width(rest, Body, 15) + 58;
        var plate = new Rect2(Home.Size.X / 2 - wide / 2, Home.Size.Y / 2 + 6, wide, 28);
        DrawRect(plate, new Color(Dark, 0.86f));
        this.Outline(plate, Hair);
        var x = plate.Position.X + 12;
        this.Words(new Vector2(x, plate.Position.Y + 5), hold, Body, 15, Soft);
        x += HudStyle.Width(hold, Body, 15) + 11;
        this.Key(new Vector2(x, plate.Position.Y + 5), key, Ink);
        this.WordsRight(new Vector2(plate.End.X - 12, plate.Position.Y + 5), rest, Body, 15, Soft);
    }
}
