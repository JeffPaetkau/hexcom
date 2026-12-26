using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>
/// Top middle: who acts next, of those the squad knows. Every gap carries the same three dots, whoever may be in it,
/// so the strip admits that others exist without saying how many or where.
/// </summary>
public partial class TurnStrip : HudPart
{
    private const float Big = 66f, Small = 44f, BigTall = 76f, Tall = 52f, Gap = 16f, Mark = 30f;
    private string _first = "";
    private Eased _shift;

    public TurnStrip() => Slide = new Vector2(0, -16);

    public override bool Solid => false;

    protected override bool Wants(HudState s) => s.Order.Count > 0;

    private bool ActingFirst => State.Order.Count > 0 && (State.Order[0].Acting || State.Phase is HudPhase.Orders or HudPhase.Busy);

    private float WidthOf()
    {
        var width = 0f;
        for (var i = 0; i < State.Order.Count; i++)
            width += (i == 0 ? (ActingFirst ? Big : Small) : Gap + Small) + (State.Order[i].StartsRound && i > 0 ? Mark : 0);
        return width;
    }

    public override void Arrange(Vector2 screen)
    {
        var width = WidthOf();
        Home = new Rect2(Mathf.Round((screen.X - width) / 2f), 14, width, BigTall + 22);
        Glass.Visible = false;
    }

    protected override bool Animate(float delta)
    {
        // When the first one has acted the rest move up a place, rather than all changing where they stand.
        var first = State.Order.Count > 0 ? State.Order[0].Id : "";
        if (first != _first)
        {
            if (_first != "") _shift.Value = Small + Gap;
            _shift.Goal = 0;
            _first = first;
        }
        return _shift.Step(delta, 12f);
    }

    public override void Settle()
    {
        _first = State.Order.Count > 0 ? State.Order[0].Id : "";
        _shift.Snap(0);
        base.Settle();
    }

    protected override void Paint()
    {
        var x = _shift.Value;
        for (var i = 0; i < State.Order.Count; i++)
        {
            var slot = State.Order[i];
            var acting = i == 0 && ActingFirst;
            if (i > 0)
            {
                if (State.UnknownsMayAct) Dots(new Vector2(x + Gap / 2f, 5 + Tall / 2f));
                x += Gap;
                if (slot.StartsRound)
                {
                    DrawRect(new Rect2(x + 4, 5, 1, Tall), Soft.Fade(0.5f));
                    this.WordsOver(new Vector2(x + 9, 6), "R", Caps, 11, Soft);
                    this.WordsOver(new Vector2(x + 9, 17), $"{State.Round + 1}", Strong, 16, Ink);
                    x += Mark;
                }
            }
            Tile(slot, new Rect2(x, acting ? 0 : 5, acting ? Big : Small, acting ? BigTall : Tall), acting);
            x += acting ? Big : Small;
        }
        if (State.UnknownsMayAct && State.Order.Count > 1)
        {
            // Said once, at the end, for whoever wonders what the dots are.
            const string words = "others unseen may act between";
            var wide = HudStyle.Width(words, Body, 13);
            var at = new Vector2(x - _shift.Value - wide, 5 + Tall + 6);
            Dots(at + new Vector2(-8, 7));
            this.WordsOver(at, words, Body, 13, Soft.Fade(0.8f));
        }
    }

    private void Dots(Vector2 at)
    {
        for (var i = -1; i <= 1; i++) DrawRect(new Rect2(at.X - 1, at.Y + i * 6 - 1, 2, 2), Soft.Fade(0.6f));
    }

    private void Tile(TurnSlot slot, Rect2 at, bool acting)
    {
        var theirs = slot.Side == HudSide.Theirs;
        var colour = slot.ShapeOnly ? Soft : theirs ? Red : Cyan;
        var hot = Hot == slot.Id;
        this.Fill(Cut(at.Grow(2), 0, 10, 0, 10), new Color(Dark, 0.6f));
        Portrait(at, slot.Portrait, slot.Role, theirs && !slot.ShapeOnly, slot.ShapeOnly, acting || hot ? colour : colour.Fade(0.4f), acting ? 10 : 8, acting || hot ? 1f : 0.86f);
        DrawRect(new Rect2(at.Position.X, at.Position.Y, at.Size.X - (acting ? 10 : 8), acting ? 3 : 2), colour);

        // Opposite the badge, and off the face.
        if ((slot.Mark ?? slot.Number?.ToString()) is { Length: > 0 } words)
        {
            var size = acting ? 17 : 14;
            var plate = new Rect2(at.Position + new Vector2(0, acting ? 3 : 2), new Vector2(HudStyle.Width(words, Heavy, size) + 8, size + 2));
            this.Fill(Cut(plate, 0, 0, 5, 0), new Color(Dark, 0.82f));
            this.Words(plate.Position + new Vector2(4, 0), words, Heavy, size, Ink);
        }

        if (State.Squad.Any(t => t.Id == slot.Id && t.CarryingCore))
        {
            this.Outline(Cut(at, 0, acting ? 10 : 8, 0, acting ? 10 : 8), Gold, 2f);
            this.CorePlate(new Rect2(at.GetCenter().X - CorePlateWide / 2f - 1, at.Position.Y - 7, CorePlateWide, 15));
        }

        if (slot.Mind is { } mind) Spot(at, HudIcons.Of(mind), Of(mind));
        else if (slot.Holding) Spot(at, "overwatch", Cyan);

        if (acting || hot)
        {
            var name = slot.ShapeOnly ? "Someone" : slot.Name;
            this.WordsOver(new Vector2(at.GetCenter().X - HudStyle.Width(name, Strong, 15) / 2f, at.End.Y + 5), name, Strong, 15, acting ? Ink : Soft);
        }
        var id = slot.Id;
        Zone(at, id, () => Hud.RaiseClick(id));
    }

    private void Spot(Rect2 at, string icon, Color colour)
    {
        var spot = new Vector2(at.End.X - 5, at.End.Y - 5);
        this.Fill(Hexagon(spot, 10), new Color(Dark, 0.92f));
        this.Outline(Hexagon(spot, 10), colour.Fade(0.75f));
        this.Icon(icon, spot, 13, colour);
    }
}

/// <summary>Top left: what we came for, the ways out, the alarm and how long there is.</summary>
public partial class MissionLine : HudPart
{
    public MissionLine() => Slide = new Vector2(-20, 0);

    protected override bool Wants(HudState s) => s.Mission is not null;

    public override bool Solid => false;

    /// <summary>How far down it reaches, for what stands below it.</summary>
    public static float Depth(MissionView? mission) => mission switch
    {
        null => 0,
        { AlarmRaised: false, ReliefIn: null } => mission.Next is null ? 38 : 58,
        _ => mission.Next is null ? 78 : 98,
    };

    public override void Arrange(Vector2 screen)
    {
        Home = new Rect2(20, 16, Mathf.Max(340, State.Mission is { } m && (m.AlarmRaised || m.ReliefIn is not null) ? Pill(m).All : 0), Depth(State.Mission));
        Glass.Visible = false;
    }

    private static (string Words, string? Detail, float At, float All) Pill(MissionView m)
    {
        var words = m.AlarmRaised ? "Alarm raised" : "Relief on the way";
        var at = 34 + HudStyle.Width(words.ToUpperInvariant(), Caps, 13) + 12;
        var detail = m.ReliefIn switch { null => null, <= 0 => "Relief has arrived", 1 => "Relief next round", var n => $"Relief in {n} rounds" };
        if (detail is not null && m.ReliefFrom is { } from) detail += ", " + from;
        return (words, detail, at, at + (detail is null ? 0 : HudStyle.Width(detail, Strong, 15) + 16));
    }

    protected override void Paint()
    {
        if (State.Mission is not { } m) return;
        this.ShadeFromLeft(new Rect2(-20, -24, 540, m.Next is null ? 84 : 104), 0.66f);
        DrawRect(new Rect2(0, 2, 3, m.Next is null ? 34 : 54), Cyan);
        this.Label(new Vector2(13, 0), $"{m.Title}  ·  Round {State.Round}", Cyan, 12);
        this.WordsOver(new Vector2(13, 16), m.Objective, Strong, 19, Ink);
        if (m.Next is { } next) this.WordsOver(new Vector2(13, 40), next, Body, 15, Soft);

        if (!m.AlarmRaised && m.ReliefIn is null) return;
        var y = m.Next is null ? 50f : 70f;
        var (words, detail, w, all) = Pill(m);
        var box = Cut(new Rect2(0, y, all, 26), 0, 7, 0, 7);
        this.Fill(box, new Color(0.16f, 0.03f, 0.02f, 0.88f));
        this.Outline(box, Red.Fade(0.65f));
        this.Icon("warning", new Vector2(17, y + 13), 16, Red);
        this.Label(new Vector2(32, y + 7), words, Red, 13);
        if (detail is not null) this.Words(new Vector2(w, y + 5), detail, Strong, 15, Ink);
    }
}

/// <summary>Bottom right above the end of turn: the last few things that happened, going faint; L opens the longer list.</summary>
public partial class LogPanel : HudPart
{
    private readonly List<(LogLine Line, double At)> _lines = new();
    private double _clock;

    public bool Open { get; private set; }

    public LogPanel() => Slide = new Vector2(20, 0);

    public override bool Solid => Open;

    protected override bool Wants(HudState s) => Open || (s.Target is null && s.Phase != HudPhase.Reaction);

    public void Add(LogLine line)
    {
        _lines.Add((line, _clock));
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
        Home = new Rect2(screen.X - 20 - 300, screen.Y - 20 - EndTurnButton.TallOf(State) - 18 - height, 300, height);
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
        for (var i = _lines.Count - 1; i >= 0; i--)
        {
            var (line, at) = _lines[i];
            var age = (float)(_clock - at);
            var alpha = Open ? 1f : Mathf.Clamp((12f - age) / 3f, 0f, 1f) * Mathf.Clamp(1f - (_lines.Count - 1 - i) * 0.14f, 0.3f, 1f);
            if (alpha <= 0.02f) break;
            var colour = line.Kind switch { LogKind.Ours => Cyan, LogKind.Theirs => new Color(1f, 0.62f, 0.52f), LogKind.Warning => Amber, _ => Soft };
            var broken = Break(line.Text, Body, 15, Open ? 268 : 290);
            for (var k = broken.Count - 1; k >= 0; k--)
            {
                y -= 20;
                if (y < floor) goto done;
                if (Open) this.Words(new Vector2(16, y), broken[k], Body, 15, colour);
                else this.WordsOver(new Vector2(Home.Size.X - HudStyle.Width(broken[k], Body, 15), y), broken[k], Body, 15, colour.Fade(alpha));
            }
        }
        done:
        if (Open)
        {
            this.Label(new Vector2(16, 14), "What happened", Cyan);
            this.Key(new Vector2(Home.Size.X - 34, 10), "L", Soft);
        }
    }
}

/// <summary>Below the turn order: the word for what has just happened, and a quiet line for as long as others are moving.</summary>
public partial class BannerPart : HudPart
{
    private readonly Queue<Banner> _waiting = new();
    private Banner? _now;
    private float _age;
    private Eased _others, _down;
    private float _pulse;

    private const float Stay = 1.9f;

    public BannerPart() => Slide = Vector2.Zero;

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
        Home = new Rect2(screen.X / 2f - 400, 122 + Mathf.Round(_down.Value), 800, 96);
        Glass.Visible = false;
    }

    protected override bool Animate(float delta)
    {
        _others.Goal = State.Phase == HudPhase.Others && _now is null ? 1 : 0;
        // Who shot whom stands in this place while it is up, and nothing may cover that.
        _down.Goal = Hud.ExchangeDepth;
        var moving = _others.Step(delta, 14f) | _down.Step(delta, 20f);
        _pulse += delta;
        if (_now is not null)
        {
            _age += delta;
            if (_age > (_waiting.Count > 0 ? 1.0f : Stay)) _now = null;
        }
        if (_now is null && _waiting.TryDequeue(out var next)) { _now = next; _age = 0; }
        return moving || _now is not null || _others.Value > 0;
    }

    public override void Settle()
    {
        base.Settle();
        Animate(0);
        _others.Snap(_others.Goal);
        _down.Snap(Hud.ExchangeDepth);
        _age = _now is null ? 0 : 0.4f;
    }

    protected override void Paint()
    {
        const float mid = 400f;
        if (_others.Value > 0.01f)
        {
            var a = _others.Value;
            const string words = "ENEMY MOVES";
            var w = HudStyle.Width(words, Title, 17);
            this.Shade(new Rect2(mid - 210, -12, 420, 48), 0.75f * a);
            this.Words(new Vector2(mid - w / 2f, 2), words, Title, 17, Amber.Fade(a));
            // A light running along a hairline says that time goes by, without saying for whom.
            var run = Mathf.PosMod(_pulse * 0.45f, 1f);
            DrawRect(new Rect2(mid - 110, 25, 220, 1), Amber.Fade(0.25f * a));
            var x = Mathf.Lerp(-110, 80, run);
            DrawRect(new Rect2(mid + x, 25, 30, 1), Amber.Fade(a * Mathf.Sin(run * Mathf.Pi)));
        }

        if (_now is not { } banner) return;
        var colour = Of(banner.Kind);
        var into = 1f - Mathf.Pow(1f - Mathf.Clamp(_age / 0.18f, 0, 1), 3);
        var gone = Mathf.Clamp((_age - Stay + 0.25f) / 0.25f, 0, 1);
        var alpha = into * (1f - gone);
        var big = banner.Kind == BannerKind.Quiet ? 26 : 36;
        var wide = HudStyle.Width(banner.Title, Title, big);
        var tall = banner.Line is null ? big + 18f : big + 40f;
        this.Shade(new Rect2(mid - 400 * into, -14, 800 * into, tall + 28), 0.86f * alpha);
        DrawRect(new Rect2(mid - 210 * into, 0, 420 * into, 1), colour.Fade(0.8f * alpha));
        DrawRect(new Rect2(mid - 210 * into, tall, 420 * into, 1), colour.Fade(0.8f * alpha));
        this.Words(new Vector2(mid - wide / 2f + (1 - into) * 14, 10), banner.Title, Title, big, colour.Fade(alpha));
        if (banner.Line is { } line) this.WordsMid(new Vector2(mid, 10 + big + 3), line, Body, 17, Ink.Fade(alpha));
    }
}
