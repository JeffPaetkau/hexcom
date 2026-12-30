using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>
/// The hand of the slate (<c>--look slate</c>), what the men of about 2060 would carry: edges that are measures, strokes that can be counted, one cool accent
/// beside the warm one. The parts are the same as ever and answer the same keys and clicks; they only stand elsewhere and are drawn with these.
/// </summary>
internal static class SlateHand
{
    /// <summary>A hair line with a mark for every ten units, and a longer one for every fifty.</summary>
    public static void Measured(this CanvasItem on, Vector2 at, float wide, bool ticks, float strength = 0.5f)
    {
        on.DrawRect(new Rect2(at, wide, 1), Ours.Fade(strength));
        if (!ticks) return;
        for (var x = 0f; x < wide; x += 10) on.DrawRect(new Rect2(at.X + x, at.Y, 1, x % 50 == 0 ? 6 : 3), Ours.Fade(strength * (x % 50 == 0 ? 1 : 0.6f)));
    }

    /// <summary>What is left of something, a stroke for each part of it.</summary>
    public static void Strokes(this CanvasItem on, Vector2 at, int count, int full, Color colour, float step, float tall, float width)
    {
        for (var i = 0; i < count; i++)
            on.DrawRect(new Rect2(at.X + i * step, at.Y + (i < full ? 0 : tall * 0.6f), width, i < full ? tall : tall * 0.4f), i < full ? colour : Faint.Fade(0.45f * colour.A));
    }

    public static void Corners(this CanvasItem on, Rect2 r, Color colour, float leg, float width = 1.3f)
    {
        foreach (var (x, y) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
        {
            var at = r.Position + new Vector2(x * r.Size.X, y * r.Size.Y);
            on.DrawLine(at, at + new Vector2(x == 0 ? leg : -leg, 0), colour, width, true);
            on.DrawLine(at, at + new Vector2(0, y == 0 ? leg : -leg), colour, width, true);
        }
    }

    /// <summary>A field of the range as it lies on the ground: the surer the shot, the closer the strokes.</summary>
    public static void Hatched(CanvasItem on, Rect2 at, Color colour, int close)
    {
        on.Outline(at, colour);
        var gap = close switch { >= 4 => 2.5f, 3 => 4f, 2 => 6.5f, _ => 99f };
        for (var x = gap; x < at.Size.X * 2; x += gap)
        {
            var (a, b) = (Mathf.Min(x, at.Size.X), Mathf.Max(0, x - at.Size.X));
            on.DrawLine(at.Position + new Vector2(b, x - b), at.Position + new Vector2(a, x - a), colour.Fade(0.8f), 1, true);
        }
    }

    public static float Bearing(Vector3 way) => Mathf.PosMod(Mathf.RadToDeg(Mathf.Atan2(way.X, -way.Z)), 360);
    public static float Far(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    /// <summary>The least anything heard is out by: nobody places a sound better.</summary>
    public const float Vague = 1.8f;

    /// <summary>Whether its place is too uncertain for a point: anything heard, and a man known by name as well when he only gave himself away from afar.</summary>
    public static bool Blurred(MarkerView k) => k.Kind is MarkerKind.Sound or MarkerKind.Movement || (k.Kind == MarkerKind.LastSeen && k.Radius > Vague);

    // ---- The pages

    /// <summary>The measured edge that what is written on a page stands along.</summary>
    public static void Edge(CanvasItem on, Vector2 at, float tall)
    {
        on.DrawRect(new Rect2(at, 1.4f, tall), Ours.Fade(0.7f));
        for (var y = 0f; y < tall; y += 8) on.DrawRect(new Rect2(at.X, at.Y + y, y % 40 == 0 ? 10 : 5, 1), Ours.Fade(y % 40 == 0 ? 0.8f : 0.4f));
    }


    /// <summary>The column of words: no box, a measured edge.</summary>
    internal static void Column(CanvasItem on, Rect2 at)
    {
        on.DrawRect(at, new Color(Dark, 0.5f));
        on.DrawRect(new Rect2(at.Position, 1.4f, at.Size.Y), Ours.Fade(0.7f));
        for (var y = 0f; y < at.Size.Y; y += 8) on.DrawRect(new Rect2(at.Position.X, at.Position.Y + y, y % 40 == 0 ? 10 : 5, 1), Ours.Fade(y % 40 == 0 ? 0.8f : 0.4f));
    }

    /// <summary>The plan as a chart: metres along its edges, and rings round what they came for.</summary>
    internal static void Chart(CanvasItem on, Rect2 frame, PlanMap plan, Func<Vector2, Vector2> place, float scale)
    {
        for (var m = -200; m <= 200; m += 2)
        {
            var (x, y) = (place(new Vector2(m, 0)).X, place(new Vector2(0, m)).Y);
            var (great, tall) = (m % 20 == 0, m % 20 == 0 ? 11f : m % 10 == 0 ? 7f : 3.5f);
            var ink = Ours.Fade(great ? 0.9f : 0.5f);
            if (x > frame.Position.X + 4 && x < frame.End.X - 4)
            {
                on.DrawRect(new Rect2(x, frame.Position.Y, 1, tall), ink); on.DrawRect(new Rect2(x, frame.End.Y - tall, 1, tall), ink);
                if (great && x < frame.End.X - 40) on.WordsOver(new Vector2(x + 4, frame.End.Y - 18), $"{m + 100}", Face(480), 13, Ours);
            }
            if (y > frame.Position.Y + 4 && y < frame.End.Y - 4)
            {
                on.DrawRect(new Rect2(frame.Position.X, y, tall, 1), ink); on.DrawRect(new Rect2(frame.End.X - tall, y, tall, 1), ink);
                if (great && y < frame.End.Y - 30) on.WordsOver(new Vector2(frame.Position.X + 5, y + 3), $"{m + 100}", Face(480), 13, Ours);
            }
        }
        if (plan.Marks.FirstOrDefault(k => k.Kind == PlanMarkKind.Objective) is not { } goal) return;
        var mid = place(goal.At);
        foreach (var r in new[] { 10, 20, 30 })
        {
            for (var i = 0; i < 72; i++) on.DrawArc(mid, r * scale, i * Mathf.Tau / 72, (i + 0.5f) * Mathf.Tau / 72, 4, Ours.Fade(0.5f), 1, true);
            on.WordsOver(mid + new Vector2(r * scale + 4, -7), $"{r}", Face(480), 13, Ours);
        }
        var box = new Rect2(mid - new Vector2(13, 13), new Vector2(26, 26));
        foreach (var (x, y) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
        {
            var at = box.Position + new Vector2(x, y) * 26;
            on.DrawLine(at, at + new Vector2(x == 0 ? 7 : -7, 0), Gold, 1.5f, true); on.DrawLine(at, at + new Vector2(0, y == 0 ? 7 : -7), Gold, 1.5f, true);
        }
    }

    /// <summary>The way in, with every five metres of it marked and every twenty told.</summary>
    internal static void Route(CanvasItem on, List<Vector2> line, float scale, List<Rect2> taken)
    {
        on.DrawPolyline(line.ToArray(), new Color(Dark, 0.7f), 4.5f, true);
        on.DrawPolyline(line.ToArray(), Amber, 1.6f, true);
        var (gone, next) = (0f, 5f);
        for (var i = 1; i < line.Count; i++)
        {
            var (a, b) = (line[i - 1], line[i]);
            var far = a.DistanceTo(b) / scale;
            var across = (b - a).Normalized().Orthogonal();
            for (; next <= gone + far; next += 5)
            {
                var at = a.Lerp(b, (next - gone) / far);
                var great = next % 20 == 0;
                on.DrawLine(at - across * (great ? 6 : 3), at + across * (great ? 6 : 3), Amber, great ? 1.6f : 1.1f, true);
                if (!great) continue;
                var words = $"{next:0} m";
                var spot = at + new Vector2(-HudStyle.Width(words, Face(560), 13) / 2, 9);
                if (line.Any(l => l.DistanceTo(at) < 22)) spot = at + new Vector2(-HudStyle.Width(words, Face(560), 13) - 18, -10);
                on.WordsOver(spot, words, Face(560), 13, Amber);
                taken.Add(new Rect2(spot, HudStyle.Width(words, Face(560), 13), 14));
            }
            gone += far;
        }
        on.DrawCircle(line[0], 4, Amber, true, -1, true);
    }
}

/// <summary>The instrument along the foot: only its ground. Who is up, what he can do and the end of his turn lie on it, each a part of its own.</summary>
public partial class SlateFoot : HudPart
{
    internal const float Tall = 104f;

    public SlateFoot() => Slide = new Vector2(0, 24);

    protected override bool Wants(HudState s) => Slate && s.Soldier is not null && s.Phase != HudPhase.Reaction;

    public override void Arrange(Vector2 screen)
    {
        Home = new Rect2(0, screen.Y - Tall, screen.X, Tall);
        Glass.Place(new Rect2(Vector2.Zero, Home.Size));
    }

    protected override void Paint() => DrawRect(new Rect2(SoldierPanel.Broad - 4, 14, 1, Tall - 28), Hair);
}

/// <summary>Under the order of play: which way the picture looks, and everything the squad knows of at its bearing from the man who is up.</summary>
public partial class SlateTape : HudPart
{
    private const float W = 480f, H = 40f, Across = 100f;
    private float _shown = -1;
    private float? _shot;
    private float _since;

    /// <summary>The wind a shot from somebody unseen came from, for as long as it is marked on the picture.</summary>
    internal void Shot(Exchange e, bool known) { if (!known || _shot is not null) (_shot, _since) = (e.CameFrom, 0); }

    internal void Clear() => _shot = null;

    public SlateTape() => Slide = new Vector2(0, -12);

    public override bool Solid => false;

    protected override bool Wants(HudState s) => Slate && s.Soldier is not null;

    public override void Arrange(Vector2 screen)
    {
        Home = new Rect2(Mathf.Round((screen.X - W) / 2), 58, W, H);
        Glass.Visible = false;
    }

    protected override bool Animate(float delta)
    {
        var shot = _shot is not null;
        if (shot && (_since += delta) > TagLayer.ShotStays) _shot = null;
        // It is drawn again only when he has turned.
        if (GetViewport().GetCamera3D() is not { } eye) return shot;
        var way = -eye.GlobalTransform.Basis.Z;
        var now = SlateHand.Bearing(way) + way.Y * 1000;
        if (Mathf.Abs(now - _shown) < 0.05f) return shot;
        _shown = now;
        return true;
    }

    protected override void Paint()
    {
        if (GetViewport().GetCamera3D() is not { } eye || State.Squad.Count == 0) return;
        var way = -eye.GlobalTransform.Basis.Z;
        var ahead = SlateHand.Bearing(way);
        var me = (State.Squad.FirstOrDefault(s => s.Active) ?? State.Squad[0]).At;
        const float x = W / 2;
        float At(float bearing) => x + Mathf.Wrap(bearing - ahead, -180, 180) / Across * W;
        float Dim(float at) => Mathf.Clamp((W / 2 - Mathf.Abs(at - x)) / 50, 0, 1);

        this.Shade(new Rect2(-40, -10, W + 80, H + 22), 0.72f);
        for (var d = 0; d < 360; d += 5)
        {
            var at = At(d);
            if (Dim(at) <= 0) continue;
            var great = d % 30 == 0;
            DrawRect(new Rect2(at, 18, 1, great ? 8 : d % 10 == 0 ? 5 : 3), Soft.Fade(Dim(at) * (great ? 1 : 0.7f)));
            // The figure in the middle has the room to itself.
            if (great && Mathf.Abs(at - x) > 32) this.WordsMid(new Vector2(at, 1), d switch { 0 => "N", 90 => "E", 180 => "S", 270 => "W", _ => $"{d:000}" }, d % 90 == 0 ? Strong : Body, 14, (d % 90 == 0 ? Ink : Soft).Fade(Dim(at)));
        }
        DrawRect(new Rect2(30, 17, W - 60, 1), Soft.Fade(0.35f));
        this.WordsMid(new Vector2(x, 0), $"{Mathf.PosMod(Mathf.RoundToInt(ahead), 360):000}", Strong, 16, Ours);
        DrawRect(new Rect2(x - 0.7f, 15, 1.6f, 12), Ours);

        const float row = 33;
        foreach (var k in State.Markers)
        {
            var at = At(SlateHand.Bearing(k.At - me));
            if (Dim(at) <= 0 && !SlateHand.Blurred(k)) continue;
            if (k.Kind is MarkerKind.Objective or MarkerKind.Exit) this.Icon(k.Kind == MarkerKind.Exit ? "leave" : "core", new Vector2(at, row), 13, (k.Kind == MarkerKind.Exit ? Ours : Gold).Fade(Dim(at)));
            else if (SlateHand.Blurred(k))
            {
                // A sound has no place, but it has a direction, and as much of the tape as that is uncertain.
                var half = Mathf.RadToDeg(Mathf.Atan(Mathf.Max(k.Radius, SlateHand.Vague) / Mathf.Max(SlateHand.Far(k.At, me), 2))) / Across * W;
                // It ends with the tape, and has a stroke across its end only where that is its end.
                float left = Mathf.Max(at - half, 12), right = Mathf.Min(at + half, W - 12);
                if (right - left < 2) continue;
                var ink = (k.Kind == MarkerKind.LastSeen ? Theirs : Ink).Fade(0.8f);
                DrawRect(new Rect2(left, row, right - left, 1.5f), ink);
                if (left > 12) DrawRect(new Rect2(left, row - 3, 1, 7), ink);
                if (right < W - 12) DrawRect(new Rect2(right, row - 3, 1, 7), ink);
            }
            else if (k.Kind == MarkerKind.LastSeen) this.Outline(Diamond(new Vector2(at, row), 5), Theirs.Fade(0.7f * Dim(at)), 1.2f);
        }
        foreach (var e in State.Enemies)
            if (At(SlateHand.Bearing(e.At - me)) is var at && Dim(at) > 0) this.Fill(Diamond(new Vector2(at, row), 5.5f), (e.Mind is { } mind ? Of(mind) : e.Knowledge == Knowledge.Shape ? Soft : Theirs).Fade(Dim(at)));

        if (_shot is { } wind)
            for (var d = -22; d <= 22; d += 2)
                if (At(wind + d) is var at && Dim(at) > 0) DrawRect(new Rect2(at, 19, 2.5f, 5), Red.Fade(Dim(at) * TagLayer.ShotFades(_since)));

        // Behind a man's shoulder, how far up or down he looks as well.
        if (way.Y < -0.45f) return;
        var tilt = Mathf.RadToDeg(Mathf.Asin(Mathf.Clamp(way.Y, -1, 1)));
        DrawRect(new Rect2(W + 8, 17, 14, 1), Soft.Fade(0.6f));
        DrawRect(new Rect2(W + 8, 17 - Mathf.Clamp(tilt, -20, 20) * 0.5f, 14, 1.6f), Ours);
        this.WordsOver(new Vector2(W + 28, 9), $"{tilt:+0;−0;0}°", Body, 14, Soft);
    }
}

/// <summary>
/// Over the end of the turn: the ground from straight above, north up, with the man who is up in the middle. It knows what the squad knows and nothing else:
/// who is seen, who was, and what was heard, as wide as the place of that is uncertain. The panel about a target takes its place while there is one.
/// </summary>
public partial class SlatePlot : HudPart
{
    internal const float Broad = 248f, Tall = 242f;
    private const float Metres = 52f, MetresToThrow = 16f;

    private (string File, Rect2 Of)? _ground;
    private Texture2D? _above;
    private bool _asked;

    public SlatePlot() => Slide = new Vector2(24, 0);

    /// <summary>The picture of the place from above, and what of the ground it shows.</summary>
    public (string File, Rect2 Of)? Ground
    {
        set
        {
            (_ground, _above, _asked) = (value, null, false);
        }
    }

    protected override bool Wants(HudState s) 
        => s.Soldier is not null && s.Phase != HudPhase.Reaction && s.Target is null && s.Knife is null && !Hud.LogOpen
            && (s.Lands is { Unseen: true } || Slate && s.Blast is null && s.Smoke is null && s.Gas is null) && !(s.Lands is not null && Input.IsKeyPressed(Key.Ctrl));

    public override void Arrange(Vector2 screen)
    {
        Home = new Rect2(screen.X - 20 - Broad, screen.Y - (Slate ? SlateFoot.Tall : 20 + EndTurnButton.TallOf(State)) - 14 - Tall, Broad, Tall);
        Glass.Place(new Rect2(Vector2.Zero, Home.Size));
        Glass.Edge = new Color(0, 0, 0, 0);
    }

    // They walk on it and the picture turns.
    protected override bool Animate(float delta) => true;

    protected override void Paint()
    {
        // Fetched when it is first wanted, which may be in the middle of a raid.
        if (!_asked && _ground is { } first) _asked = ResourceLoader.LoadThreadedRequest(first.File) == Error.Ok;
        if (_asked && _above is null && _ground is { } wanted && ResourceLoader.LoadThreadedGetStatus(wanted.File) == ResourceLoader.ThreadLoadStatus.Loaded) _above = ResourceLoader.LoadThreadedGet(wanted.File) as Texture2D;
        if (State.Squad.Count == 0) return;
        Vector3 Now(string id, Vector3 at) => Hud.Locate?.Invoke(id) ?? at;
        var active = State.Squad.FirstOrDefault(s => s.Active) ?? State.Squad[0];
        // Where he throws to is what is wanted, and nearer: whom it would catch there.
        var lands = State.Lands is { Unseen: true } to ? to : null;
        var me = lands is not null ? lands.At : Now(active.Id, active.At);
        var scale = Broad / (lands is not null ? MetresToThrow : Metres);
        var all = new Rect2(Vector2.Zero, Home.Size);
        var mid = all.GetCenter();
        Vector2 On(Vector3 p) => mid + new Vector2(p.X - me.X, p.Z - me.Z) * scale;
        if (_ground is { } g && _above is not null)
        {
            var per = _above.GetSize() / g.Of.Size;
            var part = new Rect2(new Vector2(me.X, me.Z) - all.Size / scale / 2, all.Size / scale).Intersection(g.Of);
            if (part.HasArea()) DrawTextureRectRegion(_above, new Rect2(mid + (part.Position - new Vector2(me.X, me.Z)) * scale, part.Size * scale), new Rect2((part.Position - g.Of.Position) * per, part.Size * per), new Color(0.44f, 0.54f, 0.57f));
        }
        if (lands is not null)
        {
            var ink = lands.Goes ? Amber : Red;
            var hand = On(lands.From);
            var off = hand - mid;
            // No further than the edge of it.
            hand = mid + off * Mathf.Min(1, Mathf.Min((all.Size.X / 2 - 4) / Mathf.Max(Mathf.Abs(off.X), 0.01f), (all.Size.Y / 2 - 4) / Mathf.Max(Mathf.Abs(off.Y), 0.01f)));
            this.Dashes(hand, mid, ink.Fade(0.8f), 1.5f, 5, 4);
            DrawCircle(mid, lands.Radius * scale, ink.Fade(0.16f));
            DrawArc(mid, lands.Radius * scale, 0, Mathf.Tau, 64, ink, 2, true);
        }
        else foreach (var r in new[] { 10, 20 })
        {
            DrawArc(mid, r * scale, 0, Mathf.Tau, 64, Ours.Fade(0.4f), 1, true);
            this.WordsOver(new Vector2(mid.X + r * scale * 0.71f + 3, mid.Y + r * scale * 0.71f - 5), $"{r}", Body, 13, Ours);
        }
        // Where the picture on the screen looks.
        if (lands is null && GetViewport().GetCamera3D() is { } eye)
            foreach (var side in new[] { -1, 1 })
            {
                var a = Mathf.DegToRad(SlateHand.Bearing(-eye.GlobalTransform.Basis.Z) + side * eye.Fov * 0.8f);
                this.Dashes(mid, mid + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * Broad * 0.47f, Ink.Fade(0.5f), 1, 3, 3);
            }

        // An open ring, as much of it as lies on the plot: a wide one must not be lost for coming over the edge.
        void Within(Vector2 on, float wide, Color ink, float thick)
        {
            var room = all.Grow(-3);
            var last = on + Vector2.FromAngle(0.4f) * wide;
            for (var i = 1; i <= 36; i++)
            {
                var next = on + Vector2.FromAngle(0.4f + 4.6f * i / 36) * wide;
                if (room.HasPoint(last) && room.HasPoint(next)) DrawLine(last, next, ink, thick, true);
                last = next;
            }
        }

        foreach (var k in State.Markers)
        {
            var on = On(k.At);
            if (k.Kind is MarkerKind.Objective or MarkerKind.Exit)
            {
                // Beyond the edge it stands on the edge, on the side where it lies.
                var room = all.Grow(-14);
                var far = !room.HasPoint(on);
                if (far) { var out_ = on - mid; on = mid + out_ * Mathf.Min(room.Size.X / 2 / Mathf.Max(Mathf.Abs(out_.X), 0.01f), room.Size.Y / 2 / Mathf.Max(Mathf.Abs(out_.Y), 0.01f)); }
                this.Icon(k.Kind == MarkerKind.Exit ? "leave" : "core", on, 14, (k.Kind == MarkerKind.Exit ? Ours : Gold).Fade(far ? 0.65f : 1));
                continue;
            }
            if (SlateHand.Blurred(k))
            {
                var wide = Mathf.Max(k.Radius, SlateHand.Vague) * scale;
                var ink = (k.Kind == MarkerKind.LastSeen ? Theirs : Ink).Fade(Mathf.Lerp(0.5f, 1, Mathf.Clamp(k.Freshness, 0, 1)));
                Within(on, wide, ink, 1.3f); Within(on, wide / 2, ink.Fade(0.6f), 1.1f);
            }
            else if (k.Kind == MarkerKind.LastSeen && all.Grow(-8).HasPoint(on)) this.Outline(Diamond(on, 5), Theirs.Fade(0.85f), 1.3f);
        }
        foreach (var e in State.Enemies)
        {
            var on = On(e.Knowledge == Knowledge.Shape ? e.At : Now(e.Id, e.At));
            if (!all.Grow(-8).HasPoint(on)) continue;
            if (e.Knowledge == Knowledge.Shape) this.Outline(Diamond(on, 5.5f), Soft, 1.4f); else this.Fill(Diamond(on, 5.5f), e.Mind is { } mind ? Of(mind) : Theirs);
        }
        foreach (var o in State.Squad)
        {
            var on = On(Now(o.Id, o.At));
            if (!all.Grow(-6).HasPoint(on)) continue;
            if (o.Down) { this.Cross(on, 3.5f, Red); continue; }
            DrawCircle(on, o.Active ? 5 : 3.8f, new Color(Dark, 0.8f), true, -1, true);
            DrawCircle(on, o.Active ? 4 : 2.8f, o.CarryingCore ? Gold : o.Active ? Ink : Ours, true, -1, true);
        }
        this.Corners(all, Ours, 12, 1.5f);
        for (var i = 1; i < 10; i++) { DrawRect(new Rect2(Broad * i / 10, 0, 1, 4), Ours.Fade(0.6f)); DrawRect(new Rect2(0, Tall * i / 10, 4, 1), Ours.Fade(0.6f)); }
        this.WordsMid(new Vector2(mid.X, 6), "N", Strong, 13, Ink);
    }
}
