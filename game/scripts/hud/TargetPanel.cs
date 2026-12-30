using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>Right, while aiming: the chance, why it is that, what it does to him and what it tells everybody else.</summary>
public partial class TargetPanel : HudPart
{
    private const float W = 280f, Pad = 14f;
    private TargetView? _shown;
    private Eased _chance;

    public TargetPanel() => Slide = new Vector2(26, 0);

    protected override bool Wants(HudState s)
    {
        if (s.Target is not null) _shown = s.Target; // keeps what it said while it slides away
        return s.Target is not null && s.Phase != HudPhase.Reaction;
    }

    public override void Arrange(Vector2 screen)
    {
        var height = HeightOf();
        Home = new Rect2(screen.X - 20 - W, screen.Y - 20 - EndTurnButton.TallOf(State) - 14 - height, W, height);
        Glass.Place(new Rect2(0, 0, W, height));
    }

    private float HeightOf()
    {
        if (_shown is not { } t) return 100;
        var height = 56f;
        if (t.Refusal is not null) return height + 54 + 34;
        height += 50 + (t.Reasons.Count + (t.Rounds.Count > 1 ? 1 : 0) + (t.InTime is null ? 0 : 1) + (t.Mates is null ? 0 : 1)) * 19 + 14;
        height += t.Drops is not null ? 26 : t.Hp is not null ? 44 : t.HitsToDrop is not null ? 26 : -6;
        height += t.Stir is not null ? QuietPaint.Lines(t.Stir) * 19 + 10 : t.GivesAway.Count > 0 ? t.GivesAway.Count * 19 + 10 : 0;
        return height + 66;
    }

    protected override bool Animate(float delta)
    {
        if (_shown is null) return false;
        // Right at once: a chance caught sliding from the last one is a wrong chance, and says something else than the tag and the bar.
        if (_chance.Value == _shown.Chance) return false;
        _chance.Snap(_shown.Chance);
        return true;
    }

    public override void Settle()
    {
        Animate(0);
        _chance.Snap(_chance.Goal);
        base.Settle();
    }

    protected override void Paint()
    {
        if (_shown is not { } t) return;
        const float pad = Pad;
        this.Words(new Vector2(pad, 9), Fit(t.Name, Strong, 18, 180), Strong, 18, Ink);
        this.Words(new Vector2(pad, 30), t.Mode, Body, 15, Soft);
        if (t.Count > 1)
        {
            const float right = W - 12;
            Arrow("right", new Vector2(right - 7, 19), 1);
            this.WordsMid(new Vector2(right - 34, 12), $"{t.Index} of {t.Count}", Body, 14, Soft);
            Arrow("left", new Vector2(right - 61, 19), -1);
        }
        var y = 56f;

        if (t.Refusal is { } no)
        {
            this.Words(new Vector2(pad, y + 10), Fit(no, Strong, 16, W - 2 * pad), Strong, 16, Amber);
            Foot(t, Home.Size.Y - 38);
            return;
        }

        var tint = OfChance(t.Chance);
        var wide = this.Words(new Vector2(pad - 1, y + 2), $"{Mathf.RoundToInt(_chance.Value * 100)}", Strong, 40, tint);
        this.Words(new Vector2(pad + wide + 2, y + 5), "%", Strong, 19, tint);
        this.Words(new Vector2(pad + wide + 3, y + 24), t.Rounds.Count > 1 ? "first round" : "to hit", Body, 14, Soft);
        // The damage beside it: the two numbers a shot is weighed by.
        var damage = t.DamageMin == t.DamageMax ? $"{t.DamageMin}" : $"{t.DamageMin}–{t.DamageMax}";
        if (t.WhyNot is { } why)
        {
            // What it would do does not matter when it does not get there.
            var left = pad + wide + 58;
            var lines = Break(why, Strong, 15, W - pad - left);
            for (var i = 0; i < lines.Count && i < 3; i++) this.Words(new Vector2(left, y + (lines.Count > 2 ? 0 : 7) + i * 18), lines[i], Strong, 15, Amber);
        }
        else
        {
            this.WordsRight(new Vector2(W - pad, y + 5), damage, Strong, 19, Ink);
            this.WordsRight(new Vector2(W - pad, y + 24), "damage", Body, 14, Soft);
        }
        y += 50;

        if (t.Rounds.Count > 1)
        {
            // The big figure is the first round's alone, and the others are worse.
            this.Words(new Vector2(pad, y), $"{t.Rounds.Count} rounds, climbing", Body, 15, Soft);
            var x = W - pad;
            for (var i = t.Rounds.Count - 1; i >= 0; i--)
            {
                var words = $"{Mathf.RoundToInt(t.Rounds[i] * 100)}" + (i == t.Rounds.Count - 1 ? "%" : "");
                this.WordsRight(new Vector2(x, y), words, Strong, 15, OfChance(t.Rounds[i]));
                x -= HudStyle.Width(words, Strong, 15) + 11;
            }
            y += 19;
        }
        if (t.InTime is { } time)
        {
            this.Words(new Vector2(pad, y), QuietPaint.OfTime(time), Strong, 15, time ? Good : Red);
            y += 19;
        }
        if (t.Mates is { } mates)
        {
            this.Words(new Vector2(pad, y), Fit(mates, Strong, 15, W - 2 * pad), Strong, 15, t.MatesGrave ? Red : Amber);
            y += 19;
        }
        foreach (var reason in t.Reasons)
        {
            this.Words(new Vector2(pad, y), Fit(reason.Label, Body, 15, reason.Points is null ? W - 2 * pad : 200), Body, 15, Soft);
            if (reason.Points is { } points)
            {
                var colour = points > 0 ? Good : points < 0 ? Amber : Faint;
                this.WordsRight(new Vector2(W - pad, y), points > 0 ? $"+{points}" : points < 0 ? $"−{-points}" : "0", Strong, 15, colour);
            }
            y += 19;
        }
        y += 6;
        if (t.Drops is not null || t.Hp is not null || t.HitsToDrop is not null) DrawLine(new Vector2(pad, y), new Vector2(W - pad, y), Hair, 1);
        y += 8;

        if (t.Drops is { } drops) this.Words(new Vector2(pad, y + 1), Fit(drops, Strong, 15, W - 2 * pad), Strong, 15, Good);
        else if (t.HitsToDrop is { } hits)
            this.Words(new Vector2(pad, y + 1), Hits(hits, t.HitsToDropAtWorst), Strong, 15, Ink);
        if (t.Drops is null && t.Hp is { } hp && t.HpMax is { } max && max > 0)
        {
            this.WordsRight(new Vector2(W - pad, y + 2), $"{hp} HP", Body, 15, Soft);
            var bar = new Rect2(pad, y + 24, W - 2 * pad, 4);
            float Part(float points) => bar.Size.X * points / max;
            DrawRect(bar, new Color(1, 1, 1, 0.09f));
            // What he would have left after a hit, then what hangs on luck, then what is sure to go.
            var least = Mathf.Max(0, hp - t.DamageMin);
            var most = Mathf.Max(0, hp - t.DamageMax);
            DrawRect(new Rect2(bar.Position.X + Part(most), bar.Position.Y, Part(least - most), 4), Red.Fade(0.55f));
            DrawRect(new Rect2(bar.Position.X + Part(least), bar.Position.Y, Part(hp - least), 4), Red.Fade(0.24f));
            DrawRect(new Rect2(bar.Position, Part(most), 4), Red);
            DrawRect(new Rect2(bar.Position.X + Part(least) - 1, bar.Position.Y - 3, 1.5f, 10), Ink);
        }
        y += t.Drops is not null ? 26 : t.Hp is not null ? 44 : t.HitsToDrop is not null ? 26 : -6;

        if (t.Stir is { } stir)
        {
            DrawLine(new Vector2(pad, y - 3), new Vector2(W - pad, y - 3), Hair, 1);
            y += 6;
            this.Stirs(stir, ref y, pad, W);
        }
        else if (t.GivesAway.Count > 0)
        {
            DrawLine(new Vector2(pad, y - 3), new Vector2(W - pad, y - 3), Hair, 1);
            y += 6;
            foreach (var away in t.GivesAway)
            {
                this.Words(new Vector2(pad, y), Fit(away.Text, Body, 15, W - 2 * pad), Body, 15, away.Bad ? Amber : Soft);
                y += 19;
            }
        }
        Foot(t, Home.Size.Y - 56);
    }

    private static string Hits(int least, int? most)
        => most is { } worst && worst > least ? $"{least} to {worst} hits to kill" : least <= 1 ? "One hit kills" : $"{least} hits to kill";

    private void Foot(TargetView t, float y)
    {
        if (t.Refusal is not null)
        {
            this.Words(new Vector2(Pad + 6 + this.Key(new Vector2(Pad, y + 5), "Esc", Faint, 17), y + 6), "back", Body, 14, Soft);
            return;
        }
        var box = new Rect2(8, y, W - 16, 27);
        Order(box, "fire", "Fire", $"{t.Cost} AP", t.WhyNot is null ? Ink : Amber, () => Hud.RaiseConfirm());
        y += 32;
        var x = Pad;
        if (t.Count > 1) { x += this.Key(new Vector2(x, y), "Tab", Faint, 17) + 6; x += this.Words(new Vector2(x, y + 1), "next target", Body, 14, Soft) + 14; }
        x += this.Key(new Vector2(x, y), "Esc", Faint, 17) + 6;
        this.Words(new Vector2(x, y + 1), "back", Body, 14, Soft);
    }

    private void Arrow(string icon, Vector2 at, int way)
    {
        this.Icon(icon, at, 14, Hot == icon ? Ink : Soft);
        Zone(new Rect2(at - new Vector2(13, 13), new Vector2(26, 26)), icon, () => Hud.RaiseNext(way));
    }
}

/// <summary>By the cursor: what the hex under it is worth.</summary>
public partial class HexTip : HudPart
{
    private HexView? _shown;
    private Vector2 _off;
    private int _corner = -1;
    private bool _snap = true;

    public HexTip() => Slide = new Vector2(0, 5);

    public override bool Solid => false;

    protected override bool Wants(HudState s)
    {
        if (s.Hover is not null) _shown = s.Hover;
        return s.Hover is not null && s.Step is null && s.Target is null && s.Phase == HudPhase.Orders;
    }

    private Vector2[] _hull = Array.Empty<Vector2>();
    private Rect2? _around;

    /// <summary>The outline of the thing pointed at as the camera has it now, on the screen.</summary>
    private void Look()
    {
        _hull = Array.Empty<Vector2>();
        _around = null;
        if (_shown is not { Thing: { Count: > 2 } corners } || Hud.Lens is not { } camera) return;
        var points = new Vector2[corners.Count];
        for (var i = 0; i < points.Length; i++)
        {
            if (!BattleHud.Put(camera, new Rect2(Vector2.Zero, Hud.Screen), corners[i], out points[i])) return;
        }
        _hull = Geometry2D.ConvexHull(points);
        var box = new Rect2(_hull[0], Vector2.Zero);
        foreach (var p in _hull) box = box.Expand(p);
        _around = box;
    }

    /// <summary>Drawn with the card, over everything on the ground: this and nothing else is what the click is for.</summary>
    private void PaintThing()
    {
        if (_hull.Length < 3 || _around is not { } box) return;
        var shape = new Vector2[_hull.Length];
        for (var i = 0; i < shape.Length; i++) shape[i] = _hull[i] - Position;
        // Close to a door its foot lies under the bar: the lines end where the interface begins.
        var lines = new List<Vector2[]> { shape };
        foreach (var panel in Hud.Furniture())
        {
            if (panel.Encloses(Home)) continue;
            var (at, end) = (panel.Position - Position, panel.End - Position);
            var edge = new[] { at, new Vector2(end.X, at.Y), end, new Vector2(at.X, end.Y) };
            // A scrap left between a panel and the edge of the screen says nothing.
            lines = lines.SelectMany(line => Geometry2D.ClipPolylineWithPolygon(line, edge)).Where(line => line.Length > 2 || line.Length == 2 && line[0].DistanceTo(line[1]) > 14f).ToList();
        }
        foreach (var line in lines) DrawPolyline(line, new Color(Dark, 0.5f), 3.5f, true);
        foreach (var line in lines) DrawPolyline(line, Ink, 1.4f, true);
        // From the side of the card that faces it to the nearest of its outline.
        var card = new Rect2(Vector2.Zero, Home.Size);
        var middle = box.GetCenter() - Position;
        var from = new Vector2(Mathf.Clamp(middle.X, card.Position.X, card.End.X), Mathf.Clamp(middle.Y, card.Position.Y, card.End.Y));
        var to = middle;
        var least = float.MaxValue;
        for (var i = 1; i < shape.Length; i++)
        {
            var near = Geometry2D.GetClosestPointToSegment(from, shape[i - 1], shape[i]);
            if (near.DistanceTo(from) < least) (least, to) = (near.DistanceTo(from), near);
        }
        if (card.HasPoint(to) || least < 3) return;
        DrawLine(from, to, new Color(Dark, 0.5f), 3f, true);
        DrawLine(from, to, Ink, 1.1f, true);
    }

    protected override bool Animate(float delta)
    {
        Look();
        var goal = Corner(Tall());
        _off = _snap ? goal : _off.Lerp(goal, 1f - Mathf.Exp(-22f * delta));
        _snap = Reveal < 0.3f;
        return true; // it follows the cursor
    }

    public override void Settle() { _snap = true; base.Settle(); }

    /// <summary>
    /// Which side of the cursor it stands on: the one that hides least of the man who is moving, his tag and the way he will go, and
    /// after that of the others. It keeps its side until another is clearly better.
    /// </summary>
    private Vector2 Corner(Vector2 size)
    {
        var screen = Hud.Screen;
        var cursor = Hud.Cursor;
        var man = Hud.Tags.Mover;
        var best = Vector2.Zero;
        var least = float.MaxValue;
        var chosen = 0;
        for (var i = 0; i < 4; i++)
        {
            var off = new Vector2(i % 3 == 0 ? 22 : -22 - size.X, i < 2 ? 20 : -20 - size.Y);
            // Beside a thing and clear of it, wherever on it the cursor is, so that the line between them is seen.
            if (_around is { } clear)
                off = new Vector2(i % 3 == 0 ? clear.End.X + 34 : clear.Position.X - 34 - size.X, i < 2 ? clear.GetCenter().Y + 8 : clear.GetCenter().Y - 8 - size.Y) - cursor;
            var at = new Rect2(cursor + off, size);
            var cost = i * 250f - (i == _corner ? 700f : 0);
            var kept = at.Intersection(new Rect2(12, 12, screen - new Vector2(24, 24)));
            cost += (at.Area - kept.Area) * 40;
            foreach (var other in Hud.Tags.Taken) cost += at.Intersection(other).Area;
            foreach (var body in Hud.Tags.Bodies()) cost += at.Intersection(body).Area * 0.7f;
            if (man is { } m)
            {
                cost += at.Intersection(m).Area * 20;
                for (var step = 1; step < 10; step++) if (at.HasPoint(cursor.Lerp(m.GetCenter(), step / 10f))) cost += 260;
            }
            if (cost < least) (least, best, chosen) = (cost, off, i);
        }
        _corner = chosen;
        // A door seen from close by may leave no room beside it: then over it, but never off the screen.
        return _around is null ? best : (cursor + best).Clamp(new Vector2(12, 12), screen - size - new Vector2(12, 12)) - cursor;
    }

    private readonly record struct Line(string Words, Color Colour, string? Tail = null)
    {
        public float Width => 12 + HudStyle.Width(Words, Body, 15) + (Tail is null ? 0 : 8 + HudStyle.Width(Tail, Body, 13)) + 12;
    }

    /// <summary>More than this is not read before the click. Dangers are never dropped for it.</summary>
    private const int Most = 5;

    /// <summary>What he runs into first, then what the place is worth, then what only may be, then what is said elsewhere too.</summary>
    private List<Line> Lines()
    {
        var lines = new List<Line>();
        if (_shown is not { } h) return lines;
        if (h.KnownEnemies > 0 && h.SeenBy > 0) lines.Add(new(h.KnownEnemies == 1 ? "In his sight" : $"In sight of {h.SeenBy} of {h.KnownEnemies}", Amber));
        if (h.Way is { } way) lines.Add(new(way, Soft));
        if (h.Throw is { } thrown) lines.Add(new(thrown.Words, thrown.Clears ? Good : Amber));
        if (h.Gain is { } gain) lines.Add(new(gain, Good));
        if (h.Note is { } note) lines.Add(new(note, Amber));
        if (h.Tires is { } tires) lines.Add(new(tires, Amber));
        foreach (var risk in h.Risks) lines.Add(new(risk, Amber));

        var covered = h.Cover != CoverGrade.None && h.CoveredFrom > 0;
        if (h.KnownEnemies > 0)
        {
            var from = h.KnownEnemies == 1 ? "" : h.CoveredFrom == h.KnownEnemies ? " from all" : $" from {h.CoveredFrom} of {h.KnownEnemies}";
            lines.Add(!covered ? new("No cover", Amber) : h.Cover == CoverGrade.Low ? new("Some cover" + from, Ink) : new("Full cover" + from, Good));
        }
        if (h.Leans is { } leans) lines.Add(new(leans, Good));
        Line? shot = h.Shot switch
        {
            null => null,
            { Chance: < 0.005f } no => new(no.Note ?? "No shot from there", Soft),
            var s => new($"{Percent(s.Chance)} at {s.At} from there", Ink, s.Note),
        };
        Line? hidden = h.KnownEnemies > 0 && h.SeenBy == 0 && h.Perhaps.Count == 0 ? new("Out of their sight", Good) : null;
        Line? banked = h.Banked is { } bank && h.Cost is not null ? new(bank > 0 ? $"{bank} saved for reactions" : "Nothing saved for reactions", bank > 0 ? Soft : Faint) : null;
        var maybe = Math.Min(h.Perhaps.Count, 3);

        // Dropped in this order: the bank, which his own panel says as well; all but one who only might see him; and that he is
        // out of sight, where full cover says as much.
        int Count() => lines.Count + (shot is null ? 0 : 1) + (hidden is null ? 0 : 1) + (banked is null ? 0 : 1) + maybe;
        if (Count() > Most) banked = null;
        while (Count() > Most && maybe > 1) maybe--;
        if (Count() > Most && covered && h.Cover == CoverGrade.High && h.CoveredFrom == h.KnownEnemies) hidden = null;

        if (hidden is { } a) lines.Add(a);
        if (shot is { } b) lines.Add(b);
        for (var i = 0; i < maybe; i++)
            lines.Add(new(h.Perhaps[i].Words, Soft.Fade(0.72f), i == maybe - 1 && h.Perhaps.Count > maybe ? $"and {h.Perhaps.Count - maybe} more" : null));
        if (banked is { } c) lines.Add(c);
        return lines;
    }

    private const string Cannot = "Cannot go there";

    private Vector2 Tall()
    {
        var lines = Lines();
        var width = _shown?.Does is { } does ? 80f + HudStyle.Width(does, Strong, 15) : _shown is { Cost: null } no ? 24f + HudStyle.Width(no.WhyNot ?? Cannot, Strong, 15) : 120f;
        foreach (var line in lines) width = Mathf.Max(width, line.Width);
        var height = 32f + lines.Count * 18 + (lines.Count > 0 ? 6 : 0);
        return new Vector2(width, height);
    }

    public override void Arrange(Vector2 screen)
    {
        var size = Tall();
        Home = new Rect2((Hud.Cursor + _off).Round(), size);
        Glass.Place(new Rect2(Vector2.Zero, size));
    }

    protected override void Paint()
    {
        if (_shown is not { } h) return;
        PaintThing();
        if (h.Cost is { } cost)
        {
            var wide = this.Words(new Vector2(12, 6), $"{cost}", Strong, 19, Ink);
            this.Words(new Vector2(15 + wide, 10), "AP", Body, 14, Soft);
            if (h.Does is { } does) this.WordsRight(new Vector2(Home.Size.X - 12, 9), does, Strong, 15, Ink);
            else if (h.Strides > 0) this.WordsRight(new Vector2(Home.Size.X - 12, 10), h.Strides == 1 ? "1 stride" : $"{h.Strides} strides", Body, 14, Soft);
        }
        else this.Words(new Vector2(12, 9), h.WhyNot ?? Cannot, Strong, 15, h.WhyNot is null ? Amber : Soft);
        var y = 32f;
        foreach (var line in Lines())
        {
            var wide = this.Words(new Vector2(12, y), line.Words, Body, 15, line.Colour);
            if (line.Tail is { } tail) this.Words(new Vector2(20 + wide, y + 2), tail, Body, 13, Faint);
            y += 18;
        }
    }
}
