using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>Along the top, left of the order of play: the time of night. It runs with everything that is played, and through what is not seen.</summary>
public partial class ClockPart : HudPart
{
    internal static float Left => Slate ? 24f : 400f;
    internal const float W = 136f;

    /// <summary>What it says when the battle's clock is at nought, in seconds: the raid begins at a quarter to five in the morning.</summary>
    private const int Began = 4 * 3600 + 46 * 60 + 20;

    private double _shown = double.NaN;
    private int _second = -1;

    /// <summary>A moment of the battle's clock as the time of night.</summary>
    internal static string Say(double ticks) => Of(Began + (int)(ticks / 10));

    private static string Of(int second) => $"{second / 3600 % 24:00}:{second / 60 % 60:00}:{second % 60:00}";

    public ClockPart() => Slide = new Vector2(0, -12);

    protected override bool OverViews => true;

    public override bool Solid => false;

    protected override bool Wants(HudState s) => s.Order.Count > 0;

    public override void Arrange(Vector2 screen)
    {
        Home = new Rect2(Left, 10, W, 48);
        Glass.Visible = false;
    }

    protected override bool Animate(float delta)
    {
        var now = Hud.Clock;
        // Never by a leap, even where the battle's own clock makes one; but a new battle starts where it starts.
        _shown = double.IsNaN(_shown) || now < _shown - 5 ? now : _shown + (now - _shown) * (1 - Math.Exp(-16 * delta));
        var second = Began + (int)(_shown / 10);
        if (second == _second) return false;
        _second = second;
        return true;
    }

    public override void Settle() { _shown = Hud.Clock; Animate(0); base.Settle(); }

    protected override void Paint()
    {
        var words = Of(_second);
        // Each figure in a place of its own, or the whole would tremble as it runs.
        var x = 0f;
        foreach (var c in words)
        {
            var wide = c == ':' ? 6f : 11.5f;
            this.WordsOver(new Vector2(x + (wide - HudStyle.Width(c.ToString(), Strong, 23)) / 2, 0), c.ToString(), Strong, 23, c == ':' ? Soft : Ink);
            x += wide;
        }
        var end = this.WordsOver(new Vector2(0, 27), $"Round {State.Round}", Body, 15, Soft);
        if (State.Phase == HudPhase.Others) this.WordsOver(new Vector2(end + 8, 27), "enemy moves", Body, 15, Amber);
    }
}

/// <summary>
/// Right of the clock: who acts next, on a rule that slides left as time goes by. Where <see cref="HudState.UnknownsMayAct"/> is set only those the squad knows
/// are in it, and every gap carries the same three dots, whoever may be in it. Otherwise everybody is, those not found yet as plain dim marks.
/// Whoever falls is struck out and folds away: <see cref="Row"/>.
/// </summary>
public partial class TurnStrip : HudPart
{
    /// <summary>Units along the rule for a tick of the battle's clock: a full turn of ten seconds is about the width of a name.</summary>
    private const float Scale = 0.6f;

    private const float RoundMark = 26f, Rule = 37f;
    private float Gap => State.UnknownsMayAct ? 22f : 15f;
    private const string Others = "others unseen may act between";
    private string _first = "";
    private float _shift, _fast;
    private double _clock = double.NaN;

    public TurnStrip()
    {
        Slide = new Vector2(0, -12);
        ClipContents = true;
    }

    protected override bool OverViews => true;

    public override bool Solid => false;

    protected override bool Wants(HudState s)
    {
        Line(s.Order);
        return s.Order.Count > 0;
    }

    private bool ActingFirst => State.Order.Count > 0 && (State.Order[0].Acting || State.Phase is HudPhase.Orders or HudPhase.Busy);

    private static string NoteOf(TurnSlot s, bool core) => core ? "has the core" : s.Holding ? "holding" : s.Mind switch
    {
        null => "", Mind.Unaware => "unaware", Mind.Suspicious => "suspicious", Mind.Searching => "searching", Mind.Alerted => "alert", _ => "on to us",
    };

    private bool HasCore(TurnSlot slot) => State.Squad.Any(t => t.Id == slot.Id && t.CarryingCore);

    // The word once is enough where there is little room: the marks after it are the same mark.
    private string NameOf(TurnSlot s, bool brief) => s.Unfound ? !_tight || !brief && s.Key == _row.FirstOrDefault(p => p.Slot.Unfound)?.Slot.Key ? "Unknown" : "" : s.ShapeOnly ? "Someone" : brief && s.Side == HudSide.Theirs && (s.Mark ?? s.Number?.ToString()) is { } mark ? mark : s.Name;

    /// <summary>The room for the face of one of ours or the sign of one of theirs, before the name.</summary>
    private float SignOf(TurnSlot s, bool brief) => s.Unfound ? NameOf(s, brief) == "" ? 13 : 19 : brief ? 17 : 27;

    private void PaintSign(TurnSlot s, float x, bool brief, Color colour)
    {
        var at = new Vector2(x + (brief ? 6 : 11), brief ? 11 : 17);
        if (s.Unfound) this.Outline(Diamond(new Vector2(x + 6.5f, brief ? 11 : 17), 5.5f), colour, 1.3f);
        else if (s.Side == HudSide.Ours)
        {
            if (brief) this.Icon("stand", at, 15, colour);
            else { var frame = new Rect2(x, 4, 22, 27); Portrait(frame, s.Portrait, s.Role, colour: true); this.Outline(frame, colour.Fade(0.7f)); }
        }
        else if (s.ShapeOnly) { var shape = Diamond(at, brief ? 6 : 10); for (var i = 0; i < 4; i++) this.Dashes(shape[i], shape[(i + 1) % 4], colour, 1.3f, 2.6f, 2f); }
        else if (s.Mind is { } mind && !brief) this.Hostile(at, 10.5f, HudIcons.Of(mind), Of(mind));
        else this.Fill(Diamond(at, brief ? 6 : 8), s.Mind is { } m ? Of(m) : colour);
    }

    private float WideOf(TurnSlot s, bool brief)
        => SignOf(s, brief) + Mathf.Max(HudStyle.Width(NameOf(s, brief), Strong, 16), brief ? 0 : HudStyle.Width(NoteOf(s, HasCore(s)), Body, 13));

    private float WidthOf(bool brief)
    {
        var width = 10f;
        for (var i = 0; i < _row.Count; i++) width += ((i == 0 ? 0 : Gap) + WideOf(_row[i].Slot, brief) + (StartsRound(i) ? RoundMark : 0)) * _row[i].Room;
        return width;
    }

    /// <summary>Theirs by their marks; and of those not found only the first by the word.</summary>
    private bool _brief, _tight;

    public override void Arrange(Vector2 screen)
    {
        var from = Slate ? 572f : ClockPart.Left + ClockPart.W + 12;
        var room = screen.X - 20 - from;
        // By name while there is room for the names; with more of them about, theirs by their marks.
        (_brief, _tight) = (false, false);
        _tight = WidthOf(false) > room;
        _brief = _tight && WidthOf(false) > room;
        // On the slate the rule runs to the edge whoever is on it: the words under its end would lie on the compass otherwise.
        Home = new Rect2(from, 8, Slate ? room : Mathf.Min(room, Mathf.Max(WidthOf(_brief) + 6, 240)), 60);
        Glass.Visible = false;
    }

    protected override bool Animate(float delta)
    {
        var fading = Age(delta);
        var first = State.Order.Count > 0 ? State.Order[0].Key : "";
        if (double.IsNaN(_clock) || Hud.Clock < _clock) _clock = Hud.Clock;
        var by = (float)(Hud.Clock - _clock) * Scale;
        _clock = Hud.Clock;
        if (first != _first)
        {
            // When the first one has acted the rest wait where they stood, and time brings them up.
            if (_first != "") _shift = State.Order.Count > 0 && !_row.Any(p => p.Leaving && p.Slot.Key == _first) ? WideOf(State.Order[0], _brief) + Gap : 0;
            _first = first;
        }
        _fast = Mathf.Lerp(_fast, by, 0.3f);
        var was = _shift;
        // Once somebody is up he stands at the line, however little time it took.
        _shift = Mathf.Max(0, _shift - by);
        if (ActingFirst) _shift = _shift < 0.3f ? 0 : _shift * Mathf.Exp(-12f * delta);
        return fading || by > 0 || was != _shift || _fast > 0.01f;
    }

    public override void Settle()
    {
        _first = State.Order.Count > 0 ? State.Order[0].Key : "";
        (_shift, _fast, _clock) = (0, 0, Hud.Clock);
        base.Settle();
    }

    protected override void Paint()
    {
        PaintRule();
        var x = 10f + _shift;
        for (var i = 0; i < _row.Count; i++)
        {
            var place = _row[i];
            var slot = place.Slot;
            if (place.Leaving) { PaintLeaving(place, x + (i > 0 ? Gap * place.Room : 0)); x += (WideOf(slot, _brief) + (i > 0 ? Gap : 0)) * place.Room; continue; }
            var acting = slot.Key == State.Order[0].Key && ActingFirst;
            if (i > 0)
            {
                if (State.UnknownsMayAct) for (var k = -1; k <= 1; k++) DrawRect(new Rect2(x + Gap / 2f - 1, 17 + k * 5, 1.5f, 1.5f), Soft.Fade(0.7f));
                x += Gap;
                if (StartsRound(i))
                {
                    DrawRect(new Rect2(x, 3, 1, Rule - 3), Soft.Fade(0.5f));
                    this.WordsOver(new Vector2(x + 5, 3), $"{State.Round + 1}", Body, 13, Soft);
                    x += RoundMark;
                }
            }
            var name = NameOf(slot, _brief);
            var note = NoteOf(slot, HasCore(slot));
            var wide = WideOf(slot, _brief);
            var hot = Hot == slot.Id;
            var colour = slot.Unfound ? Faint : slot.ShapeOnly ? Soft : slot.Side == HudSide.Theirs ? Theirs : Ours;
            // Whoever it is, it is his turn: his mark is lit, and nothing else on the screen says so.
            if (slot.Unfound && acting) this.Fill(Diamond(new Vector2(x + 6.5f, _brief ? 11 : 17), 5.5f), Ink);
            PaintSign(slot, x, _brief, slot.Unfound && acting ? Ink : colour);
            var words = x + SignOf(slot, _brief);
            this.WordsOver(new Vector2(words, 1), name, Strong, 16, acting || hot ? Ink : colour);
            var tint = HasCore(slot) ? Gold : slot.Mind is { } mind ? Of(mind) : Soft;
            if (!_brief) this.WordsOver(new Vector2(words, 19), note, Body, 13, slot.Mind == Mind.Unaware ? Faint : tint);
            else if (note != "") DrawRect(new Rect2(x, 21, wide, 2), tint);
            if (acting) DrawRect(new Rect2(x, Rule - 1, wide, 2), Slate ? Ours : Ink);
            var id = slot.Id;
            if (!slot.Unfound) Zone(new Rect2(x - 4, 0, wide + 8, Rule), id, () => Hud.RaiseClick(id));
            x += wide;
        }
        // Said once, for whoever wonders what the dots are.
        if (State.UnknownsMayAct && State.Order.Count > 1) this.WordsOver(new Vector2(Slate ? Home.Size.X - HudStyle.Width(Others, Body, 13) - 4 : 10, Rule + 8), Others, Body, 13, Soft.Fade(0.85f));
        DrawRect(new Rect2(0, 0, 1.5f, Rule + 6), Ink.Fade(0.9f));
    }

    /// <summary>A mark for every second and a longer one for every five, which go by as the clock runs.</summary>
    private void PaintRule()
    {
        DrawRect(new Rect2(0, Rule, Home.Size.X, 1), Soft.Fade(0.4f));
        // Fast, the short ones would only flicker.
        var small = 0.45f * Mathf.Clamp(1.6f - _fast, 0, 1);
        const double second = 10;
        for (var tick = Math.Ceiling(Hud.Clock / second); ; tick++)
        {
            var x = (float)(tick * second - Hud.Clock) * Scale;
            if (x > Home.Size.X) break;
            var whole = (long)tick % 5 == 0;
            if (whole || small > 0.02f) DrawRect(new Rect2(x, Rule + 1, 1, whole ? 5 : 2.5f), Soft.Fade(whole ? 0.7f : small));
        }
    }
}

/// <summary>Top left: what we came for, the ways out, the alarm and how long there is.</summary>
public partial class MissionLine : HudPart
{
    public MissionLine() => Slide = new Vector2(-20, 0);

    protected override bool Wants(HudState s) => s.Mission is not null;

    protected override bool OverViews => true;

    public override bool Solid => false;

    private static bool Trouble(MissionView m) => m.AlarmRaised || m.ReliefIn is not null;

    /// <summary>How far down it reaches, for what stands below it.</summary>
    public static float Depth(MissionView? mission) => mission is null ? 0 : Slate ? 22 + (mission.Next is null ? 0 : 20) + (Trouble(mission) ? 22 : 0) : 38 + (mission.Next is null ? 0 : 20) + (Trouble(mission) ? 24 : 0);

    public override void Arrange(Vector2 screen)
    {
        Home = Slate ? new Rect2(182, 12, 380, Depth(State.Mission)) : new Rect2(20, 10, 360, Depth(State.Mission));
        Glass.Visible = false;
    }

    protected override void Paint()
    {
        if (State.Mission is not { } m) return;
        // For everything along the top, not only for itself: it is the first of them to be drawn.
        this.ShadeFromTop(new Rect2(-Home.Position.X - Slide.X * (1 - Reveal), -Home.Position.Y, Hud.Screen.X, Trouble(m) ? 124 : 108), 0.95f);
        if (Slate) DrawRect(new Rect2(0, 2, 1, 34), Hair.Fade(1.6f));
        if (Slate) DrawSetTransform(new Vector2(14, -17));
        if (!Slate) this.WordsOver(new Vector2(0, 0), m.Title, Body, 14, Soft);
        this.WordsOver(new Vector2(0, 17), Fit(m.Objective, Strong, 17, 366), Strong, 17, Ink);
        var y = 38f;
        if (m.Next is { } next) { this.WordsOver(new Vector2(0, y), Fit(next, Body, 15, 366), Body, 15, Soft); y += 20; }
        if (!Trouble(m)) return;
        var x = m.AlarmRaised ? this.WordsOver(new Vector2(0, y), "Alarm raised", Strong, 15, Red) + 10 : 0;
        var detail = m.ReliefIn switch { null => "", <= 0 => "Relief has arrived", 1 => "Relief next round", var n => $"Relief in {n} rounds" };
        if (detail != "" && m.ReliefFrom is { } from) detail += ", " + from;
        this.WordsOver(new Vector2(x, y), Fit(detail, Body, 15, 366 - x), Body, 15, Ink);
    }
}

/// <summary>Bottom right above the end of turn: the last few things that happened, going faint; L opens the longer list.</summary>
public partial class LogPanel : HudPart
{
    private readonly List<(LogLine Line, double At, double Clock)> _lines = new();
    private double _clock;
    private const float Stamp = 56f;

    /// <summary>Where its lines lie while there are any, for the tags to keep off; nothing once they have gone.</summary>
    internal Rect2 Reach { get; private set; }

    public bool Open { get; private set; }

    public LogPanel() => Slide = new Vector2(20, 0);

    public override bool Solid => Open;

    protected override bool Wants(HudState s) => Open || (s.Target is null && s.Phase != HudPhase.Reaction);

    public void Add(LogLine line)
    {
        _lines.Add((line, _clock, Hud.Clock));
        if (_lines.Count > 200) _lines.RemoveAt(0);
        Dirty();
    }

    public void Toggle()
    {
        Open = !Open;
        Wanted = Wants(State);
        Dirty();
    }

    public override void Arrange(Vector2 screen)
    {
        var height = Open ? Mathf.Min(screen.Y - 330, 420) : 150f;
        // On the slate the last few things stand over the picture from above; the long list takes its place.
        var foot = screen.Y - 20 - EndTurnButton.TallOf(State) - 18 - ((Slate || State.Lands is { Unseen: true }) && !Open ? SlatePlot.Tall + 8 : 0);
        Home = new Rect2(screen.X - 20 - 300, foot - height, 300, height);
        Glass.Visible = Open;
        Glass.Place(new Rect2(0, 0, 300, height));
    }

    protected override bool Animate(float delta)
    {
        _clock += delta;
        return !Open && _lines.Count > 0 && _clock - _lines[^1].At < 14;
    }

    protected override void Paint()
    {
        var y = Home.Size.Y - (Open ? 14 : 2);
        var floor = Open ? 40f : 0f;
        Reach = default;
        for (var i = _lines.Count - 1; i >= 0; i--)
        {
            var (line, at, clock) = _lines[i];
            var age = (float)(_clock - at);
            var alpha = Open ? 1f : Mathf.Clamp((12f - age) / 3f, 0f, 1f) * Mathf.Clamp(1f - (_lines.Count - 1 - i) * 0.14f, 0.3f, 1f);
            if (alpha <= 0.02f) break;
            var colour = line.Kind switch { LogKind.Ours => Ours, LogKind.Theirs => Theirs, LogKind.Warning => Amber, _ => Soft };
            var broken = Break(line.Text, Body, 15, Open ? 268 - Stamp : 290);
            // When it was, as on the clock above: what lies between two of them is what nobody saw.
            if (Open && y - broken.Count * 20 >= floor) this.Words(new Vector2(16, y - broken.Count * 20 + 1), ClockPart.Say(clock), Body, 13, Faint);
            for (var k = broken.Count - 1; k >= 0; k--)
            {
                y -= 20;
                if (y < floor) goto done;
                if (Open) this.Words(new Vector2(16 + Stamp, y), broken[k], Body, 15, colour);
                else
                {
                    var line_ = new Rect2(Home.Size.X - HudStyle.Width(broken[k], Body, 15), y, HudStyle.Width(broken[k], Body, 15), 18);
                    // Over pale concrete an edge round the letters is not enough.
                    if (Slate) DrawRect(line_.GrowIndividual(5, 1, 5, 1), new Color(Dark, 0.6f * alpha));
                    var on = new Rect2(Home.Position + line_.Position, line_.Size);
                    Reach = Reach.HasArea() ? Reach.Merge(on) : on;
                    this.WordsOver(line_.Position, broken[k], Body, 15, colour.Fade(alpha));
                }
            }
        }
        done:
        if (Open)
        {
            this.Words(new Vector2(16, 12), "What happened", Strong, 16, Ink);
            this.Key(new Vector2(Home.Size.X - 34, 10), "L", Soft);
        }
    }
}

/// <summary>Below the turn order: the word for what has just happened.</summary>
public partial class BannerPart : HudPart
{
    private readonly Queue<Banner> _waiting = new();
    private Banner? _now;
    private float _age;
    private Eased _down;

    private const float Stay = 1.9f;

    public BannerPart() => Slide = Vector2.Zero;

    protected override bool OverViews => true;

    public override bool Solid => false;

    protected override bool Wants(HudState s) => true;

    public void Say(Banner banner)
    {
        // The same thing twice in a row is said once.
        if (_now == banner && _age < 0.6f) return;
        _waiting.Enqueue(banner);
        Dirty();
    }

    public void Clear() { _waiting.Clear(); _now = null; }

    public override void Arrange(Vector2 screen)
    {
        Home = new Rect2(screen.X / 2f - 400, BattleHud.Ceiling + 4 + Mathf.Round(_down.Value), 800, 70);
        Glass.Visible = false;
    }

    protected override bool Animate(float delta)
    {
        // Who shot whom stands in this place while it is up, and nothing may cover that.
        _down.Goal = Hud.ExchangeDepth;
        var moving = _down.Step(delta, 20f);
        if (_now is not null)
        {
            _age += delta;
            if (_age > (_waiting.Count > 0 ? 1.0f : Stay)) _now = null;
        }
        if (_now is null && _waiting.TryDequeue(out var next)) { _now = next; _age = 0; }
        return moving || _now is not null;
    }

    public override void Settle()
    {
        base.Settle();
        Animate(0);
        _down.Snap(Hud.ExchangeDepth);
        _age = _now is null ? 0 : 0.4f;
    }

    protected override void Paint()
    {
        const float mid = 400f;
        if (_now is not { } banner) return;
        var colour = Of(banner.Kind);
        var alpha = Mathf.Clamp(_age / 0.12f, 0, 1) * (1f - Mathf.Clamp((_age - Stay + 0.25f) / 0.25f, 0, 1));
        var size = banner.Kind == BannerKind.Quiet ? 18 : 22;
        // It is given in capitals, which would shout.
        var said = banner.Title[..1] + banner.Title[1..].ToLowerInvariant();
        var title = HudStyle.Width(said, Title, size);
        var line = banner.Line is null ? 0 : HudStyle.Width(banner.Line, Body, 16);
        var wide = Mathf.Max(title, line);
        this.Shade(new Rect2(mid - wide / 2 - 70, -8, wide + 140, (banner.Line is null ? size : size + 24) + 18), 0.8f * alpha);
        this.Words(new Vector2(mid - title / 2f, 2), said, Title, size, colour.Fade(alpha));
        if (banner.Line is { } words) this.WordsMid(new Vector2(mid, size + 8), words, Body, 16, Ink.Fade(alpha));
    }
}
