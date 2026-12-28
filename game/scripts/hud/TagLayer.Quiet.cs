using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>What the three quiet things look like on the ground before they are done, and the time there is to stop somebody.</summary>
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
        static (int, int) Key(Vector3 p) => (Mathf.RoundToInt(p.X * 10), Mathf.RoundToInt(p.Z * 10));
        var all = v.Cells.Select(Key).ToHashSet();
        bool Filled(Vector3 p) { var (x, z) = Key(p); for (var i = -2; i <= 2; i++) for (var j = -2; j <= 2; j++) if (all.Contains((x + i, z + j))) return true; return false; }
        var strong = v.Thin ? 0.55f : 1;
        foreach (var middle in v.Cells)
        {
            if (Cell(middle, 1) is not { } cell) continue;
            this.Fill(cell, Sallow.Fade(0.2f * strong));
            for (var i = 0; i < 6; i++)
            {
                var side = (Corners6[i] + Corners6[(i + 1) % 6]).Normalized();
                if (!Filled(middle + side)) DrawLine(cell[i], cell[(i + 1) % 6], Sallow.Fade(0.95f * strong), 1.8f, true);
            }
        }
        foreach (var door in v.Doors)
        {
            if (!See(door.A + Vector3.Up * 0.05f, out var a) || !See(door.B + Vector3.Up * 0.05f, out var b)) continue;
            if (!door.Open) { DrawLine(a, b, new Color(Dark, 0.7f), 7, true); DrawLine(a, b, Ink, 3.4f, true); continue; }
            var mid = (door.A + door.B) / 2;
            var along = (door.B - door.A).Normalized();
            var through = new Vector3(along.Z, 0, -along.X);
            // Out of the thick of it: towards the side where there is less.
            var heart = v.Cells.Count == 0 ? mid : v.Cells.Aggregate(Vector3.Zero, (sum, c) => sum + c) / v.Cells.Count;
            if ((heart - mid).Dot(through) > 0) through = -through;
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

    /// <summary>
    /// Somebody who can still be stopped has a ring round his feet that runs out, and under it what he is about and how long there is. It is the one thing on
    /// the screen that must be seen at once, so it is large; and at the edge of the picture if he is outside of it.
    /// </summary>
    private void PaintMoments()
    {
        foreach (var m in State.Moments)
        {
            if (State.Enemies.FirstOrDefault(e => e.Id == m.Id) is not { } him) continue;
            var colour = m.Grave ? Red : Amber;
            var feet = him.Feet ?? Head(him.Id, him.At) + Vector3.Down * 1.8f;
            var seen = See(feet, out var on) && OnScreen(on) && !Hud.Covers(on);
            // Out of the picture nothing else says whose it is.
            var words = $"{(seen ? m.Words : $"{him.Name}: {char.ToLowerInvariant(m.Words[0])}{m.Words[1..]}")}, {m.Seconds:0.0} s";
            var wide = HudStyle.Width(words, Strong, 17) + 22;
            Vector2 at;
            if (seen)
            {
                const int parts = 40;
                Vector2? before = null;
                for (var i = 0; i <= parts; i++)
                {
                    var angle = i * Mathf.Tau / parts - Mathf.Pi / 2;
                    Vector2? now = See(feet + new Vector3(Mathf.Cos(angle), 0.03f, Mathf.Sin(angle)) * new Vector3(0.95f, 1, 0.95f), out var p) ? p : null;
                    if (before is { } a && now is { } b)
                    {
                        DrawLine(a, b, new Color(Dark, 0.6f), 6, true);
                        DrawLine(a, b, i <= parts * m.Share ? colour : colour.Fade(0.22f), 3.4f, true);
                    }
                    before = now;
                }
                at = on + new Vector2(-wide / 2, 20);
            }
            else
            {
                var (spot, way) = Edge(feet);
                Tick(spot - way * 18, way, colour, false);
                at = (spot - way * 40 - new Vector2(wide / 2, 12)).Clamp(new Vector2(20, 110), Home.Size - new Vector2(wide + 20, 150));
            }
            var plate = new Rect2(at, new Vector2(wide, 27));
            DrawRect(plate, new Color(Dark, 0.8f));
            DrawRect(new Rect2(at, new Vector2(3, 27)), colour);
            this.Words(at + new Vector2(12, 3), words, Strong, 17, colour.Lerp(Ink, 0.25f));
            DrawRect(new Rect2(at.X + 3, at.Y + 25, (wide - 3) * Mathf.Clamp(m.Share, 0, 1), 2), colour);
            _taken.Add(plate);
        }
    }
}
