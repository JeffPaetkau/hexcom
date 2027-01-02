using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>What the three quiet things look like on the ground before they are done.</summary>
public partial class TagLayer
{
    /// <summary>Gas: sallow, so that it is neither smoke, which is pale, nor what wounds, which is red.</summary>
    private static readonly Color Sallow = new(0.80f, 0.82f, 0.47f);

    private void PaintQuiet()
    {
        if (State.Phase != HudPhase.Orders) return;
        if (State.Target is { Heard: > 0 and var far } && State.Squad.FirstOrDefault(s => s.Active) is { } me) PaintHeard(me.Feet ?? Head(me.Id, me.At) with { Y = 0.03f }, far);
        if (State.Target is null && State.Knife is { Refusal: null } knife) PaintKnife(knife);
        if (State.Target is null && State.Gas is { Refusal: null } gas) PaintGas(gas);
    }

    /// <summary>As far as it is heard, with the figure where the ring is best seen.</summary>
    private void PaintHeard(Vector3 at, float far)
    {
        Ring(at, far, Ours.Fade(0.75f), false);
        Vector2? best = null;
        for (var i = 0; i < 24; i++)
        {
            var angle = i * Mathf.Tau / 24;
            if (!See(at + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * far, out var on) || on.X < 60 || on.X > Home.Size.X - 90 || on.Y < 130 || _taken.Any(t => t.Grow(6).HasPoint(on))) continue;
            // To the left, where no panel comes, and low, where it is near.
            if (best is not { } b || on.Y - on.X * 0.4f > b.Y - b.X * 0.4f) best = on;
        }
        if (best is not { } spot) return;
        var words = $"heard {far:0} m";
        var plate = new Rect2(spot.X - 10, spot.Y - 9, HudStyle.Width(words, Body, 14) + 26, 18);
        DrawRect(plate, new Color(Dark, 0.7f));
        this.Icon("ear", new Vector2(plate.Position.X + 10, spot.Y), 12, Ours);
        this.Words(new Vector2(plate.Position.X + 20, spot.Y - 8), words, Body, 14, Soft);
        _taken.Add(plate);
    }

    /// <summary>A hex as the rules lay them, a metre from side to side, with a corner to the east.</summary>
    private static readonly Vector3[] Corners6 = Enumerable.Range(0, 6).Select(i => new Vector3(Mathf.Cos(i * Mathf.Tau / 6), 0, Mathf.Sin(i * Mathf.Tau / 6)) / Mathf.Sqrt(3)).ToArray();

    private Vector2[]? Cell(Vector3 middle, float share)
    {
        var shape = new Vector2[6];
        for (var i = 0; i < 6; i++) if (!See(middle + Corners6[i] * share + Vector3.Up * 0.03f, out shape[i])) return null;
        return shape;
    }

    /// <summary>The places beside him: good where he would not notice, amber where he would, with what the best one costs.</summary>
    private void PaintKnife(KnifeView v)
    {
        foreach (var spot in v.Spots.OrderBy(s => s.Best))
        {
            if (Cell(spot.At, 0.86f) is not { } cell) continue;
            var colour = spot.Unseen ? Good : Amber;
            this.Fill(cell, colour.Fade(spot.Best ? 0.42f : 0.16f));
            this.Outline(cell, colour.Fade(spot.Best ? 1 : 0.55f), spot.Best ? 2f : 1f);
        }
        if (State.Enemies.FirstOrDefault(e => e.Id == v.Id) is { } him) PaintHeard(him.Feet ?? Head(him.Id, him.At) with { Y = 0.03f }, v.Heard);
        if (v.Walk is null || v.Spots.FirstOrDefault(s => s.Best) is not { } best || !See(best.At, out var on)) return;
        var words = $"{best.Cost} AP";
        var plate = new Rect2(on.X - HudStyle.Width(words, Strong, 14) / 2 - 5, on.Y + 12, HudStyle.Width(words, Strong, 14) + 10, 18);
        DrawRect(plate, new Color(Dark, 0.75f));
        this.Words(plate.Position + new Vector2(5, 1), words, Strong, 14, best.Unseen ? Good : Amber);
        _taken.Add(plate);
    }

    /// <summary>The floor it fills with one line round it, and the doors: an arrow through an open one, a bar across one that holds it in.</summary>
    private void PaintGas(GasView v)
    {
        foreach (var door in v.Doors)
        {
            if (!See(door.A + Vector3.Up * 0.05f, out var a) || !See(door.B + Vector3.Up * 0.05f, out var b)) continue;
            if (!door.Open) { DrawLine(a, b, new Color(Dark, 0.7f), 7, true); DrawLine(a, b, Ink, 3.4f, true); continue; }
            var mid = (door.A + door.B) / 2;
            var along = (door.B - door.A).Normalized();
            var through = new Vector3(along.Z, 0, -along.X);
            // Out of the thick of it: towards the side where there is less.
            if ((v.Heart - mid).Dot(through) > 0) through = -through;
            if (See(mid - through * 0.7f, out var from) && See(mid + through * 0.9f, out var to)) Arrow(from, to, Sallow);
        }
    }

    private void Arrow(Vector2 from, Vector2 to, Color colour)
    {
        var way = (to - from).Normalized();
        var side = way.Orthogonal() * 6;
        foreach (var (ink, wide) in new[] { (new Color(Dark, 0.7f), 6f), (colour, 2.6f) })
        {
            DrawLine(from, to, ink, wide, true);
            DrawLine(to, to - way * 9 + side, ink, wide, true); DrawLine(to, to - way * 9 - side, ink, wide, true);
        }
    }

}
