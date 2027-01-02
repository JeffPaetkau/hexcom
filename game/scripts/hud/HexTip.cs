using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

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
        return s.Hover is not null && s.Target is null && s.Choice is null && s.Phase == HudPhase.Orders;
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

    /// <summary>More than this is not read before the click.</summary>
    private const int Most = 4;

    /// <summary>The worst first, then what the place is worth. His cover is said by the shields on the ground.</summary>
    private List<Line> Lines()
    {
        var lines = new List<Line>();
        if (_shown is not { } h) return lines;
        var risks = h.Risks.Concat(h.Runs is { } runs ? new[] { new Danger(runs, DangerLevel.Minor) } : Array.Empty<Danger>()).OrderBy(r => r.Level).ToList();
        void Say(Func<DangerLevel, bool> which)
        {
            foreach (var risk in risks.Where(r => which(r.Level))) lines.Add(new(risk.Words, risk.Level switch { DangerLevel.Deadly or DangerLevel.Found => Red, DangerLevel.Noticed => Yellow, _ => Amber }));
        }
        if (h.Exit is { } exit) lines.Add(new(exit.Words, exit.Can ? Good : Amber));
        if (h.Way is { } way) lines.Add(new(way, Soft));
        Say(l => l <= DangerLevel.Found);
        if (h.Throw is { } thrown) lines.Add(new(thrown.Words, thrown.Clears ? Good : Amber));
        if (h.Note is { } note) lines.Add(new(note, Amber));
        Say(l => l is DangerLevel.Grave or DangerLevel.Noticed);
        if (h.Gain is { } gain) lines.Add(new(gain, Good));
        Say(l => l == DangerLevel.Minor);
        if (lines.Count > Most) lines.RemoveRange(Most, lines.Count - Most);

        Line? shot = h.Shot switch
        {
            null => null,
            { Chance: < 0.005f } no => new(no.Note ?? "No shot from there", Soft),
            var s => new($"{Percent(s.Chance)} at {s.At} from there", Ink, s.Note),
        };
        // As many as can be read before the click: of those who only might see him most are left out, and the shot where the dangers fill the card.
        if (shot is { } best && lines.Count < Most) lines.Add(best);
        if (h.Leans is { } leans && lines.Count < Most) lines.Add(new(leans, Good));
        if (h.BeforeDoor && lines.Count < Most) lines.Add(new("In front of a door: no cover from there", Soft));
        var maybe = Math.Min(h.Perhaps.Count, Most - lines.Count);
        for (var i = 0; i < maybe; i++) lines.Add(new(h.Perhaps[i].Words, Soft, i == maybe - 1 && h.Perhaps.Count > maybe ? $"and {h.Perhaps.Count - maybe} more" : null));
        return lines;
    }

    /// <summary>Said only when he would run there, and the line that says what it costs has found no room: it is what one forgets to have set.</summary>
    private string? Running => _shown is { Cost: not null, Does: null } h && (h.Runs is not { } runs || Lines().All(l => l.Words != runs)) && State.Actions.FirstOrDefault(a => a.Kind == ActionKind.Pace) is { Pace: not null } pace && ActionBar.Rung(pace) == 2 ? "running" : null;

    private const string Cannot = "Cannot go there";

    private Vector2 Tall()
    {
        var lines = Lines();
        var width = _shown?.Does is { } does ? 80f + HudStyle.Width(does, Strong, 15) : _shown is { Cost: null } no ? 24f + HudStyle.Width(no.WhyNot ?? Cannot, Strong, 15) : 112f;
        if (Running is { } running) width += 10 + HudStyle.Width(running, Strong, 15);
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
            if (Running is { } running) this.Words(new Vector2(15 + wide + HudStyle.Width("AP", Body, 14) + 10, 9), running, Strong, 15, Amber);
            if (h.Does is { } does) this.WordsRight(new Vector2(Home.Size.X - 12, 9), does, Strong, 15, Ink);
            // What is left is what the next thing is weighed by: plain while it is enough for a shot.
            else if (h.Left is { } left) this.WordsRight(new Vector2(Home.Size.X - 12, 9), $"{left} left", Strong, 15, h.StillFires ? Good : Amber);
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
