using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>Top middle: the round and the time of night, under it that the squad is hidden, and in their turn that it is theirs, with a light that runs along a line. Nothing of who or what.</summary>
public partial class ClockPart : HudPart
{
    private const float W = 240f;

    /// <summary>What it says when the battle's clock is at nought, in seconds: the raid begins at a quarter to five in the morning.</summary>
    private const int Began = 4 * 3600 + 46 * 60 + 20;

    private double _shown = double.NaN;
    private int _second = -1;
    private float _run;

    /// <summary>A moment of the battle's clock as the time of night.</summary>
    internal static string Say(double ticks) => Of(Began + (int)(ticks / 10));

    private static string Of(int second) => $"{second / 3600 % 24:00}:{second / 60 % 60:00}:{second % 60:00}";

    public ClockPart() => Slide = new Vector2(0, -12);

    public override bool Solid => false;

    protected override bool Wants(HudState s) => s.Team.Count > 0;

    public override void Arrange(Vector2 screen)
    {
        Home = new Rect2(Mathf.Round((screen.X - W) / 2), 8, W, 60);
        Glass.Visible = false;
    }

    protected override bool Animate(float delta)
    {
        var now = Hud.Clock;
        // Never by a leap, even where the battle's own clock makes one; but a new battle starts where it starts.
        _shown = double.IsNaN(_shown) || now < _shown - 5 ? now : _shown + (now - _shown) * (1 - Math.Exp(-16 * delta));
        var second = Began + (int)(_shown / 10);
        if (State.Turn == HudSide.Theirs) _run = (_run + delta / 1.6f) % 1f;
        if (second == _second) return State.Turn == HudSide.Theirs;
        _second = second;
        return true;
    }

    public override void Settle() { _shown = Hud.Clock; _run = 0.55f; Animate(0); base.Settle(); }

    protected override void Paint()
    {
        const float mid = W / 2;
        var round = $"Round {State.Round}";
        var wide = HudStyle.Width(round, Strong, 19);
        const float time = 62f;
        var x = Mathf.Round(mid - (wide + 12 + time) / 2);
        this.WordsOver(new Vector2(x, 0), round, Strong, 19, Ink);
        // Each figure in a place of its own, or the whole would tremble as it runs.
        x += wide + 12;
        foreach (var c in Of(_second))
        {
            var place = c == ':' ? 5f : 8.6f;
            this.WordsOver(new Vector2(x + (place - HudStyle.Width(c.ToString(), Body, 17)) / 2, 2), c.ToString(), Body, 17, Soft);
            x += place;
        }

        var theirs = State.Turn == HudSide.Theirs;
        if (theirs)
        {
            var line = new Rect2(mid - 70, 25, 140, 2);
            DrawRect(line.Grow(1), new Color(Dark, 0.5f));
            DrawRect(line, Theirs.Fade(0.3f));
            var at = line.Position.X + (line.Size.X + 36) * _run - 36;
            var from = Mathf.Max(at, line.Position.X);
            DrawRect(new Rect2(from, line.Position.Y, Mathf.Max(0, Mathf.Min(at + 36, line.End.X) - from), 2), Theirs);
        }
        // Nobody knows of them, and yet somebody is about to: that is not to be read as safe.
        var half = State.Hidden == true && State.Team.Any(m => m is { Down: false, Away: false, HalfSeen: not null });
        var sign = half ? "Half seen" : State.Hidden == true ? "Hidden" : null;
        var words = theirs ? "Enemy turn" : sign;
        if (words is null) return;
        var both = HudStyle.Width(words, Strong, 16) + (sign is null ? 0 : 22);
        var left = Mathf.Round(mid - both / 2);
        if (sign is not null)
        {
            this.Icon(half ? "eye" : "eye-closed", new Vector2(left + 9, 41), 20, new Color(Dark, 0.7f));
            this.Icon(half ? "eye" : "eye-closed", new Vector2(left + 9, 40), 18, half ? Yellow : Ours);
            left += 22;
        }
        this.WordsOver(new Vector2(left, 31), words, Strong, 16, theirs ? Theirs : half ? Yellow : Ours);
    }
}

/// <summary>Bottom right: the end of our turn, large, with how many could still act. While somebody can, it asks once more.</summary>
public partial class EndTurnButton : HudPart
{
    internal const float W = 176f, H = 74f;

    public EndTurnButton() => Slide = new Vector2(20, 0);

    protected override bool Wants(HudState s) => s.Turn == HudSide.Ours && s.Phase is HudPhase.Orders or HudPhase.Busy && s.Actions.Count + s.Team.Count > 0;

    public override void Arrange(Vector2 screen)
    {
        Home = new Rect2(screen.X - BattleHud.Edge - W, screen.Y - BattleHud.Edge - H, W, H);
        Glass.Place(new Rect2(0, 0, W, H));
        Glass.Edge = Hud.EndAsks ? Amber : Hot is null ? Hair : Soft;
    }

    protected override void Paint()
    {
        Strength = State.Phase == HudPhase.Busy && !Hud.EndWished && !Hud.EndAsks ? 0.5f : 1f;
        if (Hot is not null || Hud.EndAsks) DrawRect(new Rect2(1, 1, W - 2, H - 2), Hud.EndAsks ? Amber.Fade(0.16f) : new Color(1, 1, 1, 0.07f));
        // Nobody left to order: this is then the thing to do.
        var due = State.CanAct == 0 && State.Phase == HudPhase.Orders;
        if (due) DrawRect(new Rect2(1, H - 3, W - 2, 2), Ours);
        this.Words(new Vector2(14, 13), Hud.EndAsks ? "End it?" : "End turn", Strong, 24, Hud.EndAsks ? Amber : Ink);
        this.Key(new Vector2(W - 12 - HudStyle.KeyWidth("Bksp"), 16), "Bksp", Soft);
        var said = Hud.EndWished ? "as soon as he is done" : Hud.EndAsks ? State.CanLeave is { } who ? $"{who} can still leave" : "Press again to end it" : State.CanAct switch { 0 => "Nobody can act any more", 1 => "1 can still act", var n => $"{n} can still act" };
        this.Words(new Vector2(14, 45), Fit(said, Body, 15, W - 24), Body, 15, Hud.EndAsks ? Amber : Soft);
        Zone(new Rect2(0, 0, W, H), "end", () => Hud.RaiseEndTurn());
    }
}

/// <summary>Across the picture for a moment: whose turn it is now, and that the squad is no longer hidden.</summary>
public partial class TurnSweep : HudPart
{
    private sealed record Word(string Title, string? Line, Color Colour, bool Found, float Stay);

    private const float In = 0.22f, Out = 0.28f, H = 96f;

    private readonly Queue<Word> _waiting = new();
    private Word? _now;
    private float _age;

    public TurnSweep() => Slide = Vector2.Zero;

    public override bool Solid => false;

    protected override bool Wants(HudState s) => _now is not null || _waiting.Count > 0;

    /// <summary>What has become different between two states that is worth the whole width of the screen.</summary>
    internal void Turned(HudState before, HudState now)
    {
        // Found first: it is the reason why it may be their turn at once.
        if (before.Hidden == true && now.Hidden == false) _waiting.Enqueue(new Word("No longer hidden", now.HiddenEndedBy, Red, true, 1.5f));
        if (now.Team.Count == 0 || (before.Turn == now.Turn && before.Team.Count > 0)) return;
        // A turn that is over before its word has been said is not told any more.
        if (_waiting.Any(w => !w.Found))
        {
            var kept = _waiting.Where(w => w.Found).ToArray();
            _waiting.Clear();
            foreach (var word in kept) _waiting.Enqueue(word);
        }
        _waiting.Enqueue(now.Turn == HudSide.Ours ? new Word("Your turn", $"Round {now.Round}", Ours, false, 0.75f) : new Word("Enemy turn", null, Theirs, false, 0.75f));
    }

    public void Clear() { _waiting.Clear(); _now = null; Wanted = false; }

    public override void Arrange(Vector2 screen)
    {
        Home = new Rect2(0, Mathf.Round(screen.Y * 0.2f), screen.X, H);
        Glass.Visible = false;
    }

    protected override bool Animate(float delta)
    {
        if (Hud.PageOpen) return false;
        _age += delta;
        if (_now is { } n && _age > In + n.Stay + Out) _now = null;
        if (_now is null && _waiting.TryDequeue(out var next)) (_now, _age) = (next, 0);
        if (_now is null) Wanted = false;
        return _now is not null;
    }

    public override void Settle()
    {
        base.Settle();
        Animate(0);
        _age = In + 0.2f;
    }

    protected override void Paint()
    {
        if (_now is not { } n) return;
        static float Ease(float t) { t = Mathf.Clamp(t, 0, 1); return 1 - Mathf.Pow(1 - t, 3); }
        var (into, gone) = (Ease(_age / In), Mathf.Clamp((_age - In - n.Stay) / Out, 0, 1));
        var alpha = into * (1 - gone);
        var (mid, half) = (Home.Size.X / 2, Home.Size.X * 0.5f * into);
        this.Shade(new Rect2(mid - half, 4, 2 * half, H - 8), 0.82f * alpha);
        // Two hairs run out from the middle, and the words go the way the turn goes.
        foreach (var y in new[] { 12f, H - 14f }) this.Shade2(new Rect2(mid - half * 0.7f, y, half * 1.4f, 1.5f), n.Colour.Fade(0.8f * alpha));
        var title = HudStyle.Width(n.Title, Title, 38);
        var x = Mathf.Round(mid - title / 2 + (n.Found ? 0 : (1 - into) * -60 + gone * gone * 60));
        if (n.Found)
        {
            // The eye opens.
            var open = Mathf.Clamp((_age - In) / 0.15f, 0, 1);
            this.Icon(open < 0.5f ? "eye-closed" : "eye", new Vector2(x - 34, 36), 40, n.Colour.Fade(alpha));
        }
        this.Words(new Vector2(x, n.Line is null ? 27 : 17), n.Title, Title, 38, n.Colour.Lerp(Ink, n.Found ? 0.15f : 0.35f).Fade(alpha));
        if (n.Line is { } line) this.WordsMid(new Vector2(mid, 58), line, Body, 19, Ink.Fade(alpha));
    }
}
