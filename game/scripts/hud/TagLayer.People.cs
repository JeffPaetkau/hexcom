using System;
using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

// What stands over people: who he is, how well he is, and of one of theirs what he knows.
public partial class TagLayer
{
    /// <summary>More pips than this cannot be told apart, and one then stands for several points.</summary>
    private const int MostPips = 13;

    private const float PipWide = 4.4f, PipGap = 1.4f, PipTall = 5f;

    /// <summary>How many pips a health bar has, and how many of them are full: never none for one who lives.</summary>
    internal static (int All, int Full) PipsOf(int hp, int most)
    {
        var each = Mathf.Max(1, Mathf.CeilToInt(most / (float)MostPips));
        return (Mathf.CeilToInt(most / (float)each), Mathf.CeilToInt(Mathf.Max(hp, 0) / (float)each));
    }

    /// <summary>The same as wide as there is room.</summary>
    internal static void Pips(CanvasItem on, Rect2 at, int hp, int most, Color colour)
    {
        if (most <= 0) return;
        var (all, full) = PipsOf(hp, most);
        var step = (at.Size.X + 1.2f) / all;
        on.DrawRect(at.Grow(1), new Color(Dark, 0.72f * colour.A));
        for (var i = 0; i < all; i++) on.DrawRect(new Rect2(at.Position.X + i * step, at.Position.Y, step - 1.2f, at.Size.Y), i < full ? colour : new Color(1, 1, 1, 0.13f * colour.A));
    }

    /// <summary>The same with what a hit takes in red: full where it is certain, faint where it is the luck of the shot.</summary>
    internal static void PipsHit(CanvasItem on, Rect2 at, int hp, int least, int worst, int most, Color kept, Color lost, float still = 1)
    {
        if (most <= 0) return;
        var (all, full) = PipsOf(hp, most);
        var (sure, safe) = (PipsOf(Mathf.Max(0, hp - least), most).Full, PipsOf(Mathf.Max(0, hp - worst), most).Full);
        var step = (at.Size.X + 1.2f) / all;
        on.DrawRect(at.Grow(1), new Color(Dark, 0.72f));
        for (var i = 0; i < all; i++)
            on.DrawRect(new Rect2(at.Position.X + i * step, at.Position.Y, step - 1.2f, at.Size.Y), i >= full ? new Color(1, 1, 1, 0.1f) : i < safe ? kept : new Color(1, 1, 1, 0.1f).Lerp(lost.Fade(i < sure ? 0.5f : 1f), still));
    }

    private static float PipsWide(int most) => PipsOf(0, most).All * (PipWide + PipGap) - PipGap;

    // ---- Theirs

    /// <summary>The wiring of the game before gives his mind in five rungs.</summary>
    private static Awareness? StateOf(EnemyTag e) => e.Awareness ?? e.Mind switch { null => null, Mind.Unaware => Awareness.Unaware, Mind.Suspicious or Mind.Searching => Awareness.Suspicious, _ => Awareness.Alerted };

    private void PaintEnemies()
    {
        var shown = new System.Collections.Generic.List<(EnemyTag Tag, Vector2 At, float Away)>();
        foreach (var enemy in State.Enemies)
        {
            var head = Head(enemy.Id, enemy.At);
            var seen = See(head, out var at);
            if (seen && OnScreen(at)) shown.Add((enemy, at, _camera!.GlobalPosition.DistanceTo(head)));
            else if (State.Target?.Id == enemy.Id || StateOf(enemy) is >= Awareness.Suspicious || State.Reaction?.MoverId == enemy.Id) Pointer(head, enemy.Name, StateOf(enemy) is { } s ? Of(s) : Theirs, enemy.Id);
        }

        // The ones that matter most choose their seat first.
        foreach (var (enemy, at, _) in shown.OrderByDescending(e => Weight(e.Tag)).ThenBy(e => e.Away)) PaintEnemy(enemy, at);
    }

    private bool Meant(EnemyTag e) => State.Target?.Id == e.Id || Hot == e.Id || State.Reaction?.MoverId == e.Id || Hud.HeadHot == e.Id;

    private float Weight(EnemyTag e) => (Meant(e) ? 100 : 0) + (int)(StateOf(e) ?? 0) * 10 + (e.Doing is null ? 0 : 1);

    private void PaintEnemy(EnemyTag e, Vector2 head)
    {
        var state = StateOf(e);
        if (!_memory.TryGetValue(e.Id, out var memory)) _memory[e.Id] = memory = new Memory { State = state };
        if (memory.State != state) (memory.State, memory.Changed) = (state, 0);

        var meant = Meant(e);
        var moment = State.Moments.FirstOrDefault(m => m.Id == e.Id);
        var doing = moment is { } m ? $"{char.ToLowerInvariant(m.Words[0])}{m.Words[1..]}, {m.Seconds:0.0} s" : e.Doing is { Length: > 0 } d ? char.ToLowerInvariant(d[0]) + d[1..] : "";
        // Of one who has noticed nothing what he does is only said when he is pointed at: the post would be full of words.
        if (moment is null && !meant && !Hud.More && state is null or Awareness.Unaware) doing = moment is null ? "" : doing;
        var name = e.Knowledge == Knowledge.Shape ? "Somebody" : e.Name;
        var grave = moment is { Grave: true };

        const float sign = 18f;
        var left = e.ShotLeft != ShotLeft.No ? 13f : 0f;
        var (hp, most) = e.HpMax is { } full ? (e.Hp ?? full, full) : e.Health is { } share ? (Mathf.CeilToInt(share * 10), 10) : (0, 0);
        var pips = most > 0 ? PipsWide(most) : 0;
        var level = 2;
        if (!meant && moment is null)
            while (level > 1 && !Room(e.Id, Anchor(Shape(level)), Shape(level), true, 24)) { level--; _memory[e.Id].Bare = 0; }

        Rect2 Shape(int at)
        {
            var words = at == 0 ? 0 : HudStyle.Width(name, Strong, 15) + (at == 2 && doing != "" ? 7 + HudStyle.Width(doing, Body, 14) : 0);
            var wide = Mathf.Max(sign + words + left, pips) + 10;
            var tall = 19f + (pips > 0 ? 9 : 0);
            return new Rect2(-wide / 2, -tall, wide, tall);
        }
        Vector2 Anchor(Rect2 box) => new(Mathf.Clamp(head.X, 6 + box.Size.X / 2, Home.Size.X - 6 - box.Size.X / 2), Mathf.Max(head.Y - 9, 8 + box.Size.Y));

        var shape = Shape(level);
        var seat = Seat(e.Id, Anchor(shape), shape, out _, true).Round();
        var plate = new Rect2(seat + shape.Position, shape.Size);
        var colour = state is { } known ? Of(known) : Soft;
        var strength = e.SeenByActive || meant ? 1f : 0.9f;

        DrawRect(plate, new Color(Dark, meant ? 0.8f : 0.62f));
        if (plate.End.Y < head.Y - 16 || Mathf.Abs(seat.X - head.X) > 14) DrawLine(new Vector2(Mathf.Clamp(head.X, plate.Position.X + 4, plate.End.X - 4), plate.End.Y), head + new Vector2(0, -2), colour.Fade(0.6f), 1f, true);

        var says = level == 0 ? 0 : HudStyle.Width(name, Strong, 15) + (level == 2 && doing != "" ? 7 + HudStyle.Width(doing, Body, 14) : 0);
        var x = Mathf.Round(seat.X - (sign + says + left) / 2);
        Know(new Vector2(x + (level == 0 ? sign / 2 : 7), plate.Position.Y + 9.5f), state, colour.Fade(strength), memory.Changed);
        if (level > 0)
        {
            var end = x + sign + this.Words(new Vector2(x + sign, plate.Position.Y + 1), name, Strong, 15, (state is >= Awareness.Suspicious ? colour : meant ? Ink : Soft).Fade(strength));
            // His shot out of turn is still in him: one round beside his name.
            if (left > 0) { this.Icon("round", new Vector2(end + 8, plate.Position.Y + 9.5f), 12, Theirs.Fade(e.ShotLeft == ShotLeft.Perhaps ? 0.38f : strength)); end += left; }
            if (level == 2 && doing != "") this.Words(new Vector2(end + 7, plate.Position.Y + 2), doing, Body, 14, grave ? Red : moment is not null ? Yellow : Soft);
        }
        if (pips > 0) Pips(this, new Rect2(Mathf.Round(seat.X - pips / 2), plate.End.Y - 8, pips, PipTall), hp, most, Theirs.Fade(strength));
        if (meant && State.Target?.Id == e.Id) this.Outline(plate, Ink.Fade(0.8f));

        var id = e.Id;
        Zone(plate, id, () => Hud.RaiseClick(id));
        // His body answers as well as his tag.
        Zone(Body_(id, e.At, head), id, () => Hud.RaiseClick(id));
    }

    /// <summary>A man as he stands on the screen, for the click: never so small that it has to be aimed.</summary>
    private Rect2 Body_(string id, Vector3 at, Vector2 head)
    {
        var tall = See(Head(id, at) + Vector3.Down * 1.7f, out var foot) ? Mathf.Clamp(foot.Y - head.Y, 26, 400) : 40;
        var half = Mathf.Max(12, tall * 0.24f);
        return new Rect2(head.X - half, head.Y - 6, 2 * half, tall + 8);
    }

    /// <summary>What he knows, as one sign. It is small and grey while that is nothing; a ring leaves it when it changes, which is the one bit of motion here that asks to be looked at.</summary>
    private void Know(Vector2 at, Awareness? state, Color colour, float changed)
    {
        switch (state)
        {
            case null: break;
            case Awareness.Unaware: this.Icon("eye", at, 12, colour); break;
            default:
                this.Fill(Diamond(at, 9), colour);
                this.Icon(state == Awareness.Suspicious ? "question" : "exclaim", at, 11, new Color(Dark, colour.A));
                break;
        }
        if (changed >= 0.7f || state is null) return;
        var t = changed / 0.7f;
        this.Outline(Diamond(at, 9 + 18 * (1 - (1 - t) * (1 - t))), colour.Fade(1 - t), 1.6f);
    }

    // ---- Ours

    private void PaintSquad()
    {
        // The chosen one first: where they stand close together it is the others' tags that make way.
        foreach (var s in State.Squad.OrderByDescending(s => s.Active).ThenByDescending(s => Hot == s.Id))
        {
            var head = Head(s.Id, s.At);
            if (!See(head, out var on) || !OnScreen(on)) continue;
            var member = State.Team.FirstOrDefault(t => t.Id == s.Id);
            var hot = Hot == s.Id;
            if (s.Down)
            {
                var spot = on + new Vector2(0, -14);
                this.Cross(spot, 4, Red);
                Under(new Rect2(spot.X + 9, spot.Y - 7, HudStyle.Width(s.Name, Strong, 14), 16), 1);
                this.Words(spot + new Vector2(9, -7), s.Name, Strong, 14, Soft);
                _taken.Add(new Rect2(spot + new Vector2(-6, -9), new Vector2(18 + HudStyle.Width(s.Name, Strong, 14), 18)));
                continue;
            }

            var mark = s.CarryingCore ? "core" : s.AmbushSet ? "ambush" : s.Overwatch ? "overwatch" : "";
            var signs = mark == "" ? 0 : 18f;
            var pips = PipsWide(s.HpMax);
            Rect2 Shape() { var wide = Mathf.Max(HudStyle.Width(s.Name, Strong, 14) + signs, pips) + 8; return new Rect2(-wide / 2, -25, wide, 25); }
            Vector2 Anchor() => new(Mathf.Clamp(on.X, 6 + Shape().Size.X / 2, Home.Size.X - 6 - Shape().Size.X / 2), on.Y - 9);
            Rect2 body = default;
            if (s.Active)
            {
                body = Body_(s.Id, s.At, on);
                _taken.Add(body);
            }
            var shape = Shape();
            var seat = Seat(s.Id, Anchor(), shape, out _, true).Round();
            var plate = new Rect2(seat + shape.Position, shape.Size);
            if (s.Active) Mover = plate.Merge(body).Grow(5);

            DrawRect(plate, new Color(Dark, s.Active || hot ? 0.74f : 0.42f));
            if (plate.End.Y < on.Y - 16 || Mathf.Abs(seat.X - on.X) > 14) DrawLine(new Vector2(Mathf.Clamp(on.X, plate.Position.X + 4, plate.End.X - 4), plate.End.Y), on, Ours.Fade(0.6f), 1f, true);
            var wide = HudStyle.Width(s.Name, Strong, 14) + signs;
            var x = Mathf.Round(seat.X - wide / 2);
            x += this.Words(new Vector2(x, plate.Position.Y + 1), s.Name, Strong, 14, s.Active || hot ? Ink : member is { CanAct: false } ? Faint : Ours);
            if (mark != "") this.Icon(mark, new Vector2(x + 11, plate.Position.Y + 9), 13, s.CarryingCore ? Gold : Ink);
            Pips(this, new Rect2(Mathf.Round(seat.X - pips / 2), plate.End.Y - 7, pips, 4), s.Hp, s.HpMax, (float)s.Hp / Mathf.Max(s.HpMax, 1) is var share && share > 0.6f ? Ours : OfHealth(share));

            var id = s.Id;
            Zone(plate, id, () => Hud.RaiseOwn(id));
            Zone(Body_(id, s.At, on), id, () => Hud.RaiseOwn(id));
        }
    }

    // ---- Those not in sight

    /// <summary>
    /// Over the figure of a man who is not in sight: his name and how old the news is, and nothing with a frame, so that it is never taken for a living
    /// one. Where there is no room the age goes first; the name stays.
    /// </summary>
    private void PaintAbsent(MarkerView m)
    {
        if (!See(m.At + Vector3.Up * (m.Crouched ? 1.5f : 2.05f), out var on) || !OnScreen(on)) return;
        var (first, second) = Tell(m);
        var hot = Hot == m.Id || Hud.More;
        var colour = Soft.Fade(Mathf.Lerp(0.7f, 1f, Mathf.Clamp(m.Freshness, 0, 1)));
        const float mark = 17;
        float name = HudStyle.Width(first, Strong, 14), told = mark + HudStyle.Width(second, Body, 13), wide = Mathf.Max(name, told);
        var full = new Rect2(-wide / 2f - 2, -30, wide + 4, 30);
        var both = hot || Room("m:" + m.Id, on, full, true);
        var shape = both ? full : new Rect2(-name / 2f - 2, -16, name + 4, 16);
        var at = Seat("m:" + m.Id, on, shape, out _, true).Round();
        if (at.DistanceTo(on) > 14) DrawLine(new Vector2(Mathf.Clamp(on.X, at.X - 8, at.X + 8), at.Y + 1), on, colour.Fade(0.4f), 1, true);
        Under(shape with { Position = at + shape.Position }, 1);
        this.Words(new Vector2(at.X - name / 2f, at.Y + shape.Position.Y), first, Strong, 14, colour);
        if (both)
        {
            this.Icon(HudIcons.OfNews(m.News), new Vector2(at.X - told / 2f + 6.5f, at.Y - 8), 13, colour);
            this.Words(new Vector2(at.X - told / 2f + mark, at.Y - 15), second, Body, 13, colour);
        }
        if (See(m.At, out var foot)) Zone(new Rect2(on.X - 10, on.Y, 20, Mathf.Max(12, foot.Y - on.Y)), m.Id, null);
    }
}
