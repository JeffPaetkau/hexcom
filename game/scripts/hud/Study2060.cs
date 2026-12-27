using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>
/// The other proposal for about 2060, <c>--look visor</c>: nothing framed and everything tied to the place it is about. A picture only: nothing on it can be
/// clicked. The slate was preferred and is in the parts themselves (<see cref="SlateHand"/>); this file goes when that is settled.
/// </summary>
public partial class Study2060 : HudPart
{
    private static readonly Color Ice = new(0.60f, 0.85f, 0.89f), Clear = new(0.90f, 0.945f, 0.95f), Mist = new(0.72f, 0.79f, 0.81f), Night = new(0.025f, 0.036f, 0.042f);

    private Camera3D _eye = null!;
    private readonly List<Rect2> _taken = new();

    public override bool Solid => false;
    protected override bool Wants(HudState s) => Look == "visor";
    public override void Arrange(Vector2 screen) { Home = new Rect2(Vector2.Zero, screen); Glass.Visible = false; }
    protected override bool Animate(float delta) => true;

    protected override void Paint()
    {
        if (GetViewport().GetCamera3D() is not { } eye || State.Soldier is null) return;
        _eye = eye;
        _taken.Clear();
        Visor();
    }

    // ---- Tools

    private static readonly Dictionary<int, Font> Even = new();

    /// <summary>Every figure as wide as the next, so that a number that runs does not tremble.</summary>
    private static Font F(int weight)
    {
        if (Even.TryGetValue(weight, out var made)) return made;
        var names = TextServerManager.GetPrimaryInterface();
        var font = (FontVariation)Face(weight).Duplicate();
        font.OpentypeFeatures = new Godot.Collections.Dictionary { { names.NameToTag("tnum"), 1 }, { names.NameToTag("zero"), 1 } };
        return Even[weight] = font;
    }

    private float T(float x, float y, string text, int size, Color colour, int weight = 480)
    {
        var baseline = new Vector2(x, y + Mathf.Round(size * 0.80f));
        DrawStringOutline(F(weight), baseline, text, HorizontalAlignment.Left, -1, size, 5, new Color(Night, 0.72f * colour.A));
        DrawString(F(weight), baseline, text, HorizontalAlignment.Left, -1, size, colour);
        return W(text, size, weight);
    }

    private void TR(float x, float y, string text, int size, Color colour, int weight = 480) => T(x - W(text, size, weight), y, text, size, colour, weight);
    private void TM(float x, float y, string text, int size, Color colour, int weight = 480) => T(x - W(text, size, weight) / 2, y, text, size, colour, weight);
    private static float W(string text, int size, int weight = 480) => HudStyle.Width(text, F(weight), size);
    private void L(Vector2 a, Vector2 b, Color colour, float width = 1.1f) => DrawLine(a, b, colour, width, true);
    private void H(float x, float y, float wide, Color colour, float width = 1f) => DrawRect(new Rect2(x, y, wide, width), colour);
    private void V(float x, float y, float tall, Color colour, float width = 1f) => DrawRect(new Rect2(x, y, width, tall), colour);

    private bool See(Vector3 at, out Vector2 on)
    {
        on = default;
        if (_eye.IsPositionBehind(at)) return false;
        on = _eye.UnprojectPosition(at);
        return on.X > 0 && on.Y > 0 && on.X < Home.Size.X && on.Y < Home.Size.Y;
    }

    private static float Bearing(Vector3 way) => Mathf.PosMod(Mathf.RadToDeg(Mathf.Atan2(way.X, -way.Z)), 360);
    private float Ahead => Bearing(-_eye.GlobalTransform.Basis.Z);
    private Vector3 Me => State.Squad.FirstOrDefault(s => s.Active)?.At ?? State.Squad[0].At;
    private static float Far(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    /// <summary>The figure of somebody on the screen, from his head to his feet.</summary>
    private Rect2? Body(string id, Vector3 at)
    {
        var top = Hud.Locate?.Invoke(id) ?? at + Vector3.Up * 1.8f;
        if (!See(top, out var a) || !See(at, out var b)) return null;
        var tall = Mathf.Max(b.Y - a.Y, 16);
        return new Rect2(a.X - tall * 0.3f, a.Y - 3, tall * 0.6f, tall + 6);
    }

    private void Corners(Rect2 r, Color colour, float leg, float width = 1.3f)
    {
        foreach (var (x, y) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
        {
            var at = r.Position + new Vector2(x * r.Size.X, y * r.Size.Y);
            L(at, at + new Vector2(x == 0 ? leg : -leg, 0), colour, width);
            L(at, at + new Vector2(0, y == 0 ? leg : -leg), colour, width);
        }
    }

    /// <summary>A place for words beside something, tied to it by a hair line with one bend.</summary>
    private Vector2 Tie(Vector2 to, Vector2 size, Color colour)
    {
        foreach (var (dx, dy) in new[] { (26, -34), (-26, -34), (26, -66), (-26, -66), (30, -98), (-30, -98), (34, 6), (-34, 6), (34, 40), (-34, 40), (34, -130), (-34, -130), (40, 74), (-40, 74) })
        {
            var box = new Rect2(dx > 0 ? to.X + dx : to.X + dx - size.X, to.Y + dy - size.Y / 2, size);
            if (box.Position.X < 12 || box.End.X > Home.Size.X - 12 || box.Position.Y < 74 || box.End.Y > Home.Size.Y - 120 || _taken.Any(t => t.Intersects(box.Grow(3)))) continue;
            _taken.Add(box);
            if (Look == "visor") this.Shade(new Rect2(box.Position, box.Size).GrowIndividual(26, 12, 30, 12), 0.62f);
            var near = new Vector2(dx > 0 ? box.Position.X - 5 : box.End.X + 5, box.GetCenter().Y);
            var bend = new Vector2(near.X - Mathf.Sign(dx) * 8, near.Y);
            L(to, bend, colour.Fade(0.75f)); L(bend, near, colour.Fade(0.75f));
            V(dx > 0 ? box.Position.X - 5 : box.End.X + 4, box.Position.Y, box.Size.Y, colour.Fade(0.85f), 1.3f);
            return box.Position;
        }
        return new Vector2(-1000, 0);
    }

    private static string Words(Mind mind) => mind switch { Mind.Unaware => "unaware", Mind.Suspicious => "suspicious", Mind.Searching => "searching", Mind.Alerted => "alert", _ => "on to us" };

    /// <summary>What is left of something, a stroke for each part of it.</summary>
    private void Strokes(float x, float y, int count, int full, Color colour, float step, float tall, float width = 1.6f)
    {
        for (var i = 0; i < count; i++) V(x + i * step, y + (i < full ? 0 : tall * 0.6f), i < full ? tall : tall * 0.4f, i < full ? colour : Mist.Fade(0.4f), width);
    }

    /// <summary>Heard, and not seen: open rings over the ground, wide where the place is vague, broken on the side that nobody heard.</summary>
    private void Heard(Vector3 at, float vague, Color colour, bool moved)
    {
        for (var ring = 1; ring <= 3; ring++)
        {
            Vector2? before = null;
            var reach = Mathf.Max(vague, 1.6f) * ring / 3f;
            for (var i = 0; i <= 48; i++)
            {
                var angle = i * Mathf.Tau / 48;
                Vector2? now = See(at + new Vector3(Mathf.Cos(angle) * reach, 0.05f, Mathf.Sin(angle) * reach), out var on) ? on : null;
                var open = moved ? i % 4 < 2 : i % 12 is >= 2 and <= 9;
                if (open && now is { } b && before is { } a) L(a, b, colour.Fade(1.05f - 0.25f * ring), 1.4f);
                before = now;
            }
        }
    }

    /// <summary>The way to the one aimed at, measured on the ground he would have to cross.</summary>
    private void Measure(Vector3 from, Vector3 to, Color colour)
    {
        var far = Far(from, to);
        var way = (to - from) with { Y = 0 };
        var side = way.Normalized().Cross(Vector3.Up) * 0.55f;
        if (See(from, out var a) && See(to, out var b)) L(a, b, colour.Fade(0.4f));
        for (var m = 1; m < far; m++)
        {
            var at = from.Lerp(to, m / far) + Vector3.Up * 0.05f;
            var great = m % 5 == 0;
            if (See(at - side * (great ? 1 : 0.4f), out var p) && See(at + side * (great ? 1 : 0.4f), out var q))
            {
                L(p, q, colour.Fade(great ? 0.95f : 0.5f), great ? 1.5f : 1f);
                if (great && m < far - 3 && !_taken.Any(t => t.Grow(12).HasPoint(q))) TM(q.X + (q.X - p.X) * 0.4f, q.Y - 6 + (q.Y - p.Y) * 0.4f, $"{m}", 13, colour);
            }
        }
    }

    private TagsOf Tag(EnemyTag e, float metres) => new(e.Name, e.Mind is { } m ? Words(m) : e.Doing ?? "", $"{metres:0} m", e.Mind is { } mind ? HudStyle.Of(mind) : Theirs);

    private readonly record struct TagsOf(string Name, string Note, string Range, Color Colour);

    // ---- One: the visor

    private void Visor()
    {
        var (w, h) = (Home.Size.X, Home.Size.Y);
        var s = State.Soldier!;
        var level = _eye.GlobalTransform.Basis.Z.Y < 0.45f;
        this.ShadeFromTop(new Rect2(0, 0, w, 96), 0.62f);
        DrawSetTransform(new Vector2(0, h), 0, new Vector2(1, -1));
        this.ShadeFromTop(new Rect2(0, 0, w, 190), 0.72f);
        DrawSetTransform(Vector2.Zero);

        Heading(w / 2, 20, 560, true);
        if (level) Level(w, h);

        // What we are here for, and the time.
        if (State.Mission is { } m)
        {
            T(28, 18, m.Objective, 18, Clear, 560);
            T(28, 41, m.AlarmRaised ? m.ReliefIn is { } n ? n > 0 ? $"Alarm. Relief in {n}" : "Relief is here" : "Alarm" : m.Next ?? "", 15, m.AlarmRaised ? Red : Mist);
        }
        TR(w - 28, 16, ClockPart.Say(Hud.Clock), 24, Clear, 520);
        TR(w - 28, 43, $"Round {State.Round}", 15, Mist);
        Queue(28, 104);

        World(false);

        // Him, bare on the glass: what he has left as a measured rule, and the rest as things that can be counted.
        var y = h - 122;
        T(28, y, s.Name, 23, Clear, 580);
        this.Icon(s.Stance == HudStance.Crouching ? "crouch" : "stand", new Vector2(40 + W(s.Name, 23, 580) + 8, y + 11), 21, Ice);
        T(28, y + 31, $"{s.Ap}", 40, Clear, 520);
        T(33 + W($"{s.Ap}", 40, 520), y + 48, "AP", 15, Mist);
        if (State.Preview is { } p) T(66 + W($"{s.Ap}", 40, 520), y + 45, $"{s.Ap - p.Spend} left", 18, Amber, 520);
        Rule(28, y + 82, 330, s, 9);
        var x = 235f;
        Pulse(x, y + 4, 96, 22, (float)s.Hp / Math.Max(1, s.HpMax));
        T(x + 102, y + 4, $"{s.Hp}", 18, OfHealth((float)s.Hp / Math.Max(1, s.HpMax)), 560);
        if (s.Weapon is { } g) { this.Icon("kinetic", new Vector2(x + 7, y + 45), 15, Ice); Strokes(x + 20, y + 37, g.Magazine, g.Rounds, Clear, 5.2f, 15); T(x + 102, y + 36, $"{g.Rounds}", 18, Clear, 560); }

        Bar(w / 2, h - 88, false);
        TR(w - 28, h - 74, "End turn", 19, Clear, 560);
        if (State.EndTurnBanks is { } banks) TR(w - 28, h - 50, $"{banks} saved", 15, Mist);
        H(w - 128, h - 80, 100, Ice.Fade(0.8f)); V(w - 29, h - 80, 7, Ice, 1.4f);
    }

    /// <summary>A tape of the compass, with everything known on it at its bearing: he turns his head, and it runs.</summary>
    private void Heading(float x, float y, float wide, bool marks)
    {
        const float across = 100;
        float At(float bearing) => x + Mathf.Wrap(bearing - Ahead, -180, 180) / across * wide;
        float Dim(float at) => Mathf.Clamp((wide / 2 - Mathf.Abs(at - x)) / 60, 0, 1);
        for (var d = 0; d < 360; d += 5)
        {
            var at = At(d);
            if (Mathf.Abs(at - x) > wide / 2) continue;
            var great = d % 30 == 0;
            V(at, y + 18, great ? 9 : d % 10 == 0 ? 6 : 3.5f, Mist.Fade(Dim(at) * (great ? 1 : 0.7f)));
            if (great) TM(at, y - 1, d switch { 0 => "N", 90 => "E", 180 => "S", 270 => "W", _ => $"{d:000}" }, 15, (d % 90 == 0 ? Clear : Mist).Fade(Dim(at)), d % 90 == 0 ? 600 : 480);
        }
        H(x - wide / 2 + 30, y + 17, wide - 60, Mist.Fade(0.35f));
        this.Fill(new[] { new Vector2(x, y + 14), new Vector2(x - 5, y + 6), new Vector2(x + 5, y + 6) }, Ice);
        TM(x, y - 17, $"{Ahead:000}", 15, Ice, 600);
        if (!marks) return;
        foreach (var e in State.Enemies)
            if (At(Bearing(e.At - Me)) is var at && Dim(at) > 0) { this.Fill(Diamond(new Vector2(at, y + 35), 5), (e.Mind is { } mind ? HudStyle.Of(mind) : Theirs).Fade(Dim(at))); TM(at, y + 42, $"{Far(e.At, Me):0}", 13, Mist.Fade(Dim(at))); }
        foreach (var k in State.Markers)
        {
            var at = At(Bearing(k.At - Me));
            if (Dim(at) <= 0) continue;
            if (k.Kind is MarkerKind.Objective or MarkerKind.Exit) this.Icon(k.Kind == MarkerKind.Exit ? "leave" : "core", new Vector2(at, y + 35), 13, (k.Kind == MarkerKind.Exit ? Ice : Gold).Fade(Dim(at)));
            // A sound has no place, but it has a direction, and as much of the tape as that is uncertain.
            else if (k.Kind is MarkerKind.Sound or MarkerKind.Movement)
            {
                var half = Mathf.RadToDeg(Mathf.Atan(Mathf.Max(k.Radius, 1.8f) / Mathf.Max(Far(k.At, Me), 2))) / across * wide;
                H(at - half, y + 34, half * 2, Clear.Fade(0.8f * Dim(at)), 1.6f); V(at - half, y + 31, 7, Clear.Fade(0.8f * Dim(at))); V(at + half, y + 31, 7, Clear.Fade(0.8f * Dim(at)));
            }
            else if (k.Kind == MarkerKind.LastSeen) this.Outline(Diamond(new Vector2(at, y + 35), 5), Theirs.Fade(0.7f * Dim(at)), 1.2f);
        }
    }

    private void Level(float w, float h)
    {
        var (x, y) = (w / 2, h / 2);
        var tilt = Mathf.RadToDeg(Mathf.Asin(Mathf.Clamp(-_eye.GlobalTransform.Basis.Z.Y, -1, 1)));
        foreach (var side in new[] { -1, 1 })
        {
            var at = x + side * 430;
            L(new Vector2(at, y), new Vector2(at + side * 46, y), Ice.Fade(0.75f));
            for (var i = -4; i <= 4; i++) V(at + (side > 0 ? -1 : 0), y + i * 14 - 0.5f, 1.2f, Mist, side * (i % 2 == 0 ? 9 : 5) * (i == 0 ? 0 : 1));
        }
        T(x + 482, y - 8, $"{tilt:+0;-0;0}°", 14, Ice);
    }

    /// <summary>Who comes next, down the side, on a rule that runs upwards as the time goes.</summary>
    private void Queue(float x, float y)
    {
        this.ShadeFromLeft(new Rect2(0, y - 14, 300, State.Order.Take(9).Count() * 25 + 34), 0.6f);
        V(x, y, State.Order.Take(9).Count() * 25 + 6, Mist.Fade(0.45f));
        foreach (var (slot, i) in State.Order.Take(9).Select((o, i) => (o, i)))
        {
            var top = y + 4 + i * 25;
            var ours = slot.Side == HudSide.Ours;
            H(x, top + 9, i == 0 ? 14 : 8, i == 0 ? Ice : Mist.Fade(0.8f), i == 0 ? 2 : 1);
            if (!ours) this.Fill(Diamond(new Vector2(x + 23, top + 9.5f), 5), slot.Mind is { } mind ? HudStyle.Of(mind) : Theirs);
            else this.Icon("stand", new Vector2(x + 23, top + 9), 14, i == 0 ? Clear : Ice);
            var end = T(x + 35, top, slot.ShapeOnly ? "Someone" : slot.Name, 16, i == 0 ? Clear : ours ? Ice : Theirs, i == 0 ? 600 : 480);
            if (slot.StartsRound && i > 0) T(x + 43 + end, top + 2, $"round {State.Round + 1}", 13, Mist);
        }
    }

    /// <summary>His points as a measure: a mark for five, a longer one for each quarter, warm for what the order in hand would take.</summary>
    private void Rule(float x, float y, float wide, SoldierView s, float tall)
    {
        var left = s.Ap - (State.Preview?.Spend ?? 0);
        for (var a = 0; a <= s.ApMax; a += 5)
        {
            var at = x + wide * a / s.ApMax;
            var great = a % 25 == 0;
            V(at, y + (great ? 0 : tall * 0.4f), great ? tall : tall * 0.6f, a <= left ? Ice : a <= s.Ap ? Amber : Mist.Fade(0.45f), 1.4f);
        }
        H(x, y + tall, wide * Mathf.Max(left, 0) / s.ApMax, Ice, 2.4f);
        if (s.Ap > left) H(x + wide * left / s.ApMax, y + tall, wide * (s.Ap - left) / s.ApMax, Amber, 2.4f);
        H(x + wide * s.Ap / s.ApMax, y + tall + 0.7f, wide * (s.ApMax - s.Ap) / s.ApMax, Mist.Fade(0.4f));
    }

    /// <summary>His heart, for how he looks: the rules know no pulse, only what he has left.</summary>
    private void Pulse(float x, float y, float wide, float tall, float share)
    {
        var points = new List<Vector2>();
        var beat = Mathf.Lerp(20, 46, share);
        for (var i = 0f; i <= wide; i += 1.5f)
        {
            var t = i % beat / beat * 46;
            var up = t switch { > 12 and < 15 => (t - 12) / 3 * -0.18f, >= 18 and < 20 => (t - 18) / 2 * 0.95f, >= 20 and < 22.5f => 0.95f - (t - 20) / 2.5f * 1.35f, >= 22.5f and < 24.5f => -0.4f + (t - 22.5f) / 2 * 0.4f, >= 29 and < 36 => Mathf.Sin((t - 29) / 7 * Mathf.Pi) * 0.2f, _ => 0f };
            points.Add(new Vector2(x + i, y + tall * (0.62f - up * 0.6f)));
        }
        DrawPolyline(points.ToArray(), OfHealth(share) == Ink ? Ice : OfHealth(share), 1.3f, true);
    }

    private void Bar(float middle, float y, bool slate)
    {
        const float cell = 74;
        var all = State.Actions;
        var x = middle - all.Count * cell / 2;
        if (!slate) for (var i = 0; i <= all.Count; i++) V(x + i * cell, y - 4, 5, Mist.Fade(0.6f));
        if (!slate) H(x, y - 4, all.Count * cell, Mist.Fade(0.4f));
        foreach (var (a, i) in all.Select((a, i) => (a, i)))
        {
            var mid = x + (i + 0.5f) * cell;
            var on = State.Selected == a.Id;
            var no = a.Refusal is not null;
            var ink = no ? Mist.Fade(0.42f) : on ? Amber : Clear;
            this.Icon(HudIcons.Of(a.Kind), new Vector2(mid, y + 18), 27, ink);
            TM(mid, y + 36, HudIcons.Short(a.Kind), 15, ink, on ? 600 : 500);
            var key = ActionBar.KeyOf(a.Kind);
            TM(mid, y + 54, a.Chance is { } c && !no ? Percent(c) : a.Cost is { } cost ? $"{cost}" : "–", 14, no ? Mist.Fade(0.42f) : a.Chance is null ? Mist : OfChance(a.Chance.Value), 520);
            T(x + i * cell + 5, y + 2, key, 12, Mist.Fade(no ? 0.4f : 0.75f));
            if (on) { H(x + i * cell + 4, y - 4, cell - 8, Amber, 2.4f); }
        }
    }

    /// <summary>Everything that belongs to a place, tied to it.</summary>
    private void World(bool plates)
    {
        var target = State.Target;
        foreach (var e in State.Enemies.OrderByDescending(e => e.Id == target?.Id))
        {
            if (Body(e.Id, e.At) is not { } body) continue;
            var on = target?.Id == e.Id;
            var t = Tag(e, Far(e.At, Me));
            Corners(body.Grow(on ? 5 : 2), t.Colour, Mathf.Clamp(body.Size.X * 0.28f, 5, 12), on ? 1.8f : 1.2f);
            _taken.Add(body);
            var wide = Mathf.Max(W(t.Name, 17, 600) + 12 + W(t.Range, 16), W(t.Note, 15));
            var size = on ? new Vector2(Mathf.Max(wide, 176), 96) : new Vector2(wide, 40);
            var at = Tie(new Vector2(body.End.X + (on ? 5 : 2), body.Position.Y), size, t.Colour);
            if (at.X < 0) continue;
            if (plates) DrawRect(new Rect2(at, size).GrowIndividual(5, 3, 7, 4), new Color(Night, 0.72f));
            var end = T(at.X + 3, at.Y, t.Name, 17, Clear, 600);
            T(at.X + 13 + end, at.Y + 1, t.Range, 16, Ice);
            T(at.X + 3, at.Y + 19, t.Note, 15, t.Colour);
            if (e.Health is { } left) Strokes(at.X + 3, at.Y + 37, 10, Mathf.CeilToInt(left * 10), Theirs, 5, 5, 3.4f);
            if (!on) continue;
            T(at.X + 3, at.Y + 46, $"{Mathf.RoundToInt(target!.Chance * 100)}", 42, OfChance(target.Chance), 520);
            T(at.X + 7 + W($"{Mathf.RoundToInt(target.Chance * 100)}", 42, 520), at.Y + 48, "%", 18, OfChance(target.Chance));
            T(at.X + 78, at.Y + 50, $"{target.DamageMin}–{target.DamageMax} damage", 15, Mist);
            T(at.X + 78, at.Y + 69, target.HitsToDrop == 1 ? "one hit drops him" : $"{target.HitsToDrop} hits drop him", 15, Mist);
        }

        foreach (var s in State.Squad)
        {
            if (Body(s.Id, s.At) is not { } body) continue;
            _taken.Add(body);
            var watched = s.Notice >= Notice.Suspected;
            var size = new Vector2(W(s.Name, 16, 540) + (s.CarryingCore ? 22 : 0) + (s.Overwatch ? 20 : 0) + 6, 25);
            var at = Tie(new Vector2(body.GetCenter().X, body.Position.Y), size, watched ? HudStyle.Of(s.Notice) : Ice);
            if (at.X < 0) continue;
            if (plates) DrawRect(new Rect2(at, size).GrowIndividual(5, 2, 5, 3), new Color(Night, 0.72f));
            var x = at.X + 3 + T(at.X + 3, at.Y, s.Name, 16, s.Active ? Clear : Ice, s.Active ? 620 : 520) + 11;
            if (s.CarryingCore) { this.Icon("core", new Vector2(x, at.Y + 8), 15, Gold); x += 19; }
            if (s.Overwatch) this.Icon("overwatch", new Vector2(x, at.Y + 8), 15, Clear);
            Strokes(at.X + 3, at.Y + 20, 10, Mathf.CeilToInt(10f * s.Hp / Math.Max(1, s.HpMax)), watched ? HudStyle.Of(s.Notice) : Ice, 4.6f, 4, 3f);
        }

        if (target is not null && State.Enemies.FirstOrDefault(e => e.Id == target.Id) is { } aimed) Measure(Me, aimed.At, Amber);

        foreach (var k in State.Markers)
        {
            var place = k.Kind is MarkerKind.Objective or MarkerKind.Exit or MarkerKind.Relief;
            if (k.Kind == MarkerKind.ThinksHere) continue;
            if (k.Kind is MarkerKind.Sound or MarkerKind.Movement) Heard(k.At, k.Radius, Clear.Fade(Mathf.Lerp(0.5f, 1, k.Freshness)), k.Kind == MarkerKind.Movement);
            if (!See(k.At + Vector3.Up * (place ? 1.4f : k.Kind == MarkerKind.LastSeen ? 1.7f : 0.1f), out var on)) continue;
            var colour = k.Kind switch { MarkerKind.Objective => Gold, MarkerKind.Exit => Ice, MarkerKind.Relief => Red, MarkerKind.LastSeen => Theirs.Fade(0.85f), _ => Clear };
            var name = k.Label;
            var note = place ? $"{Far(k.At, Me):0} m" : k.Kind == MarkerKind.LastSeen ? $"{k.News} {(k.Age == 0 ? "now" : k.Age == 1 ? "a round ago" : $"{k.Age} rounds ago")}" : $"{Far(k.At, Me):0} m ±{Mathf.Max(k.Radius, 1.8f):0}";
            if (k.Kind == MarkerKind.LastSeen && Body(k.Id, k.At) is { } gone)
            {
                var r = gone.Grow(1);
                foreach (var (a, b) in new[] { (r.Position, r.Position + new Vector2(r.Size.X, 0)), (r.Position + new Vector2(r.Size.X, 0), r.End), (r.End, r.Position + new Vector2(0, r.Size.Y)), (r.Position + new Vector2(0, r.Size.Y), r.Position) }) this.Dashes(a, b, colour.Fade(0.7f), 1.1f, 3, 4);
            }
            var size = new Vector2(Mathf.Max(W(name, 15, 560), W(note, 14)) + (place ? 20 : 2), 34);
            var at = Tie(on, size, colour);
            if (at.X < 0) continue;
            if (plates) DrawRect(new Rect2(at, size).GrowIndividual(5, 2, 5, 3), new Color(Night, 0.66f));
            if (place) this.Icon(k.Kind == MarkerKind.Exit ? "leave" : k.Kind == MarkerKind.Relief ? "relief" : "core", new Vector2(at.X + 11, at.Y + 9), 15, colour);
            T(at.X + (place ? 22 : 3), at.Y, name, 15, colour, 560);
            T(at.X + (place ? 22 : 3), at.Y + 17, note, 14, Mist);
        }
    }
}
