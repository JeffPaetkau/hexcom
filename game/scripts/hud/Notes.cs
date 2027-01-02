using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>Top left: what we came for, the ways out, the alarm and how long there is.</summary>
public partial class MissionLine : HudPart
{
    public MissionLine() => Slide = new Vector2(-20, 0);

    protected override bool Wants(HudState s) => s.Mission is not null;

    public override bool Solid => false;

    private static bool Trouble(MissionView m) => m.AlarmRaised || m.ReliefIn is not null;

    /// <summary>How far down it reaches, for what stands below it.</summary>
    public static float Depth(MissionView? mission) => mission is null ? 0 : 38 + (mission.Next is null ? 0 : 20) + (Trouble(mission) ? 24 : 0);

    public override void Arrange(Vector2 screen)
    {
        Home = new Rect2(20, 10, 480, Depth(State.Mission));
        Glass.Visible = false;
    }

    protected override void Paint()
    {
        if (State.Mission is not { } m) return;
        // For everything along the top, not only for itself: it is the first of them to be drawn.
        this.ShadeFromTop(new Rect2(-Home.Position.X - Slide.X * (1 - Reveal), -Home.Position.Y, Hud.Screen.X, Trouble(m) ? 110 : 92), 0.8f);
        this.WordsOver(new Vector2(0, 0), m.Title, Body, 14, Soft);
        this.WordsOver(new Vector2(0, 17), Fit(m.Objective, Strong, 17, 470), Strong, 17, Ink);
        var y = 38f;
        if (m.Next is { } next) { this.WordsOver(new Vector2(0, y), Fit(next, m.NextCounts ? Strong : Body, 15, 470), m.NextCounts ? Strong : Body, 15, m.NextCounts ? Ink : Soft); y += 20; }
        if (!Trouble(m)) return;
        var x = m.AlarmRaised ? this.WordsOver(new Vector2(0, y), "Alarm raised", Strong, 15, Red) + 10 : 0;
        var detail = m.ReliefIn switch { null => "", <= 0 => "Relief has arrived", 1 => "Relief next round", var n => $"Relief in {n} rounds" };
        if (detail != "" && m.ReliefFrom is { } from) detail += ", " + from;
        this.WordsOver(new Vector2(x, y), Fit(detail, Body, 15, 470 - x), Body, 15, Ink);
    }
}

/// <summary>Bottom right above the end of turn: the last few things that happened, going faint; L opens the longer list.</summary>
public partial class LogPanel : HudPart
{
    private readonly List<(LogLine Line, double At, double Clock)> _lines = new();
    private double _clock;
    private const float Stamp = 56f;

    /// <summary>Where what was overheard stands, for the tags to keep off: unlike the other lines it stays.</summary>
    internal Rect2 Voice { get; private set; }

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
        var foot = screen.Y - BattleHud.Edge - EndTurnButton.H - 18;
        Home = new Rect2(screen.X - BattleHud.Edge - 300, foot - height, 300, height);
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
        Voice = default;
        if (!Open && State.Overheard is { } heard) Overhear(heard, ref y);
        for (var i = _lines.Count - 1; i >= 0; i--)
        {
            var (line, at, clock) = _lines[i];
            if (line.Listed && !Open) continue;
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
                    DrawRect(line_.GrowIndividual(5, 1, 5, 1), new Color(Dark, 0.34f * alpha));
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

    /// <summary>
    /// Below the rest and not going faint: theirs, and said in their turn, when nobody looks down here; but it is in ours that one goes by it. A voice, in quotation marks, so that
    /// nobody takes it for something the squad has seen.
    /// </summary>
    private void Overhear(OverheardView heard, ref float y)
    {
        var lines = Break($"“{heard.Words}”", Strong, 16, 290);
        var head = $"Overheard, round {heard.Round}";
        y -= lines.Count * 20 + 20;
        var wide = Mathf.Max(lines.Max(l => HudStyle.Width(l, Strong, 16)), HudStyle.Width(head, Body, 13) + 22);
        var all = new Rect2(Home.Size.X - wide, y, wide, lines.Count * 20 + 18);
        DrawRect(all.GrowIndividual(7, 2, 5, 2), new Color(Dark, 0.66f));
        Voice = new Rect2(Home.Position + all.Position, all.Size);
        var left = Home.Size.X - HudStyle.Width(head, Body, 13);
        this.Icon(heard.Radio ? "radio" : "ear", new Vector2(left - 12, y + 8), 14, Amber);
        this.WordsOver(new Vector2(left, y), head, Body, 13, Amber);
        for (var i = 0; i < lines.Count; i++) this.WordsOver(new Vector2(Home.Size.X - HudStyle.Width(lines[i], Strong, 16), y + 17 + i * 20), lines[i], Strong, 16, Ink);
        y -= 6;
    }
}

/// <summary>Below the clock: the word for what has just happened.</summary>
public partial class BannerPart : HudPart
{
    private readonly Queue<Banner> _waiting = new();
    private Banner? _now;
    private float _age;
    private Eased _down;

    private const float Stay = 1.9f;

    /// <summary>Where its words stand while they do: it often speaks of somebody right below it, whose tag has to be read with it.</summary>
    internal Rect2 Said { get; private set; }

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
        Said = default;
        if (_now is not { } banner) return;
        var colour = Of(banner.Kind);
        var alpha = Mathf.Clamp(_age / 0.12f, 0, 1) * (1f - Mathf.Clamp((_age - Stay + 0.25f) / 0.25f, 0, 1));
        var size = banner.Kind == BannerKind.Quiet ? 18 : 22;
        // It is given in capitals, which would shout.
        var said = banner.Title[..1] + banner.Title[1..].ToLowerInvariant();
        var title = HudStyle.Width(said, Title, size);
        var line = banner.Line is null ? 0 : HudStyle.Width(banner.Line, Body, 16);
        var wide = Mathf.Max(title, line);
        Said = new Rect2(Home.Position + new Vector2(mid - wide / 2 - 8, 0), new Vector2(wide + 16, banner.Line is null ? size + 6 : size + 28));
        this.Shade(new Rect2(mid - wide / 2 - 70, -8, wide + 140, (banner.Line is null ? size : size + 24) + 18), 0.8f * alpha);
        this.Words(new Vector2(mid - title / 2f, 2), said, Title, size, colour.Fade(alpha));
        if (banner.Line is { } words) this.WordsMid(new Vector2(mid, size + 8), words, Body, 16, Ink.Fade(alpha));
    }
}
