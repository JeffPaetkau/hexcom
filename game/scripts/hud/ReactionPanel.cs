using System;
using System.Collections.Generic;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>
/// The held moment: his move drawn once as a band of time, and under it, on the same time, what each answer would take
/// and where on his move it lands. The eye goes straight up from a landing to what he is doing then.
/// </summary>
public partial class ReactionPanel : HudPart
{
    private const float W = 1040f, Top = 66f, Row = 24f, Pad = 16f, NameX = 66f, X0 = 300f, X1 = 680f;
    private ReactionView? _shown;
    private float _age;

    public ReactionPanel() => Slide = new Vector2(0, 30);

    protected override bool Wants(HudState s)
    {
        if (s.Reaction is not null && s.Phase == HudPhase.Reaction)
        {
            if (_shown is null || _shown.MoverId != s.Reaction.MoverId || _shown.ReactorId != s.Reaction.ReactorId) _age = 0;
            _shown = s.Reaction;
            return true;
        }
        return false;
    }

    public override void Arrange(Vector2 screen)
    {
        var rows = (_shown?.Options.Count ?? 0) + 1;
        var height = Top + rows * Row + 9;
        // Behind his head it moves off the helmet, as far as the picture lets it.
        var left = Hud.Shoulder ? Mathf.Min(BattleHud.PastHelmet, screen.X - W - 20) : (screen.X - W) / 2f;
        Home = new Rect2(Mathf.Round(left), screen.Y - (Slate ? 4 : 20) - height, W, height);
        // On the slate it is what the instrument along the foot turns into.
        Glass.Place(Slate ? new Rect2(-Home.Position.X, 0, screen.X, height + 4) : new Rect2(0, 0, W, height));
        Glass.Tint = new Color(Dark, 0.84f);
    }

    protected override bool Animate(float delta)
    {
        _age += delta;
        return _age < 0.6f;
    }

    public override void Settle() { _age = 1; base.Settle(); }

    protected override void Paint()
    {
        if (_shown is not { } r) return;
        // Who may act and how he comes to it; the question is what is under it.
        var x = Pad + this.Words(new Vector2(Pad, 8), r.ReactorName, Strong, 18, Ink) + 8;
        this.Words(new Vector2(x, 11), r.Why.ToLowerInvariant(), Body, 15, Amber);
        this.Words(new Vector2(Pad, 31), r.OneShot ? $"{r.Bank} AP, one shot" : $"{r.Bank} AP saved for this", Body, 15, Soft);

        // Who moves and what he is up to, over his own band.
        var wide = this.Words(new Vector2(X0, 8), r.MoverName, Strong, 18, Theirs);
        this.Words(new Vector2(X0 + wide + 6, 8), r.MoverDoing, Body, 18, Ink);

        var last = r.MoveTicks;
        foreach (var o in r.Options) last = Math.Max(last, o.Lands);
        var span = Mathf.Max(last * 1.03f, 5f);
        float At(float tick) => X0 + (X1 - X0) * tick / span;
        var sweep = Mathf.Clamp(_age / 0.25f, 0, 1);

        PaintMove(r, At, sweep);

        var suggested = -1;
        for (var i = 0; i < r.Options.Count; i++) if (r.Options[i].Suggested) { suggested = i; break; }

        for (var i = 0; i < r.Options.Count; i++) PaintOption(r.Options[i], i, Top + i * Row, At, i == suggested, sweep);
        PaintHold(r, r.Options.Count, Top + r.Options.Count * Row, suggested < 0);
    }

    private const float BandTop = 32f, BandTall = 14f;

    private void PaintMove(ReactionView r, Func<float, float> at, float sweep)
    {
        // The whole move first, as out of sight; the stretches where he shows go on top.
        var all = new Rect2(at(0), BandTop, Mathf.Max((at(r.MoveTicks) - at(0)) * sweep - 2, 1), BandTall);
        DrawRect(all, new Color(1, 1, 1, 0.07f));
        DrawRect(new Rect2(all.Position.X, all.GetCenter().Y, all.Size.X, 1), Faint.Fade(0.8f));
        foreach (var s in r.Spans)
        {
            var from = at(s.From);
            var to = Mathf.Lerp(from, at(s.To), sweep);
            var band = new Rect2(from, BandTop, Mathf.Max(to - from - 2, 1), BandTall);
            Color ink;
            switch (s.Exposure)
            {
                case Exposure.Open:
                    DrawRect(band, Theirs.Fade(0.85f));
                    ink = Dark;
                    break;
                case Exposure.Partly:
                    DrawRect(band, Theirs.Fade(0.18f));
                    for (var x = band.Position.X; x < band.End.X; x += 7)
                    {
                        var end = Mathf.Min(x + BandTall * 0.6f, band.End.X);
                        DrawLine(new Vector2(x, band.End.Y), new Vector2(end, band.End.Y - (end - x) / 0.6f), Theirs.Fade(0.5f), 1f, true);
                    }
                    ink = Ink;
                    break;
                default:
                    ink = Soft;
                    break;
            }
            // Inside if it fits; the label over a hidden stretch sits above its line.
            var fits = HudStyle.Width(s.Label, Strong, 13) + 12 < at(s.To) - from;
            if (fits && sweep >= 1)
            {
                var spot = new Vector2(band.GetCenter().X, BandTop + 1);
                if (s.Exposure != Exposure.Open)
                    DrawRect(new Rect2(spot.X - HudStyle.Width(s.Label, Strong, 13) / 2f - 5, BandTop, HudStyle.Width(s.Label, Strong, 13) + 10, BandTall), new Color(Dark, 0.9f));
                this.WordsMid(spot, s.Label, Strong, 13, ink);
            }
        }

        // The clock under it. Seconds, because the points are time and a second means something to anybody.
        var y = BandTop + BandTall + 2;
        var step = r.MoveTicks > 60 ? 20 : 10;
        for (var tick = 0; at(tick) <= X1 + 1; tick += 5)
        {
            var whole = tick % step == 0;
            DrawRect(new Rect2(at(tick), y, 1, whole ? 5 : 3), Soft.Fade(whole ? 0.7f : 0.35f));
            if (whole) this.WordsMid(new Vector2(at(tick), y + 4), tick == 0 ? "now" : $"{tick / 10} s", Body, 13, Faint);
        }
    }

    private void PaintOption(ReactionOption o, int index, float y, Func<float, float> at, bool suggested, float sweep)
    {
        var hot = Hot == o.Id;
        var mid = y + Row / 2f;
        var off = o.Refusal is not null;
        var colour = off ? Faint.Fade(0.8f) : Of(o.Verdict);
        hot &= !off;
        Ground(new Rect2(8, y + 1, W - 16, Row - 2), suggested, hot);

        if (!off) KeyFor(index, y, suggested);
        this.Words(new Vector2(NameX, mid - 8), Fit(o.Name, Strong, 16, X0 - NameX - 66), Strong, 16, off ? Faint : Ink);
        this.WordsRight(new Vector2(X0 - 14, mid - 8), $"{o.Cost} AP", Body, 15, off ? Faint : Soft);

        // Waiting, then doing, then the moment it lands, and from there straight up to his band.
        var start = at(o.Starts);
        var land = Mathf.Lerp(start, at(o.Lands), sweep);
        if (o.Starts > 0) this.Dashes(new Vector2(at(0), mid), new Vector2(start, mid), Faint.Fade(0.7f), 1, 2, 4);
        DrawRect(new Rect2(start, mid - 0.5f, land - start, 1.5f), colour.Fade(0.7f));
        DrawRect(new Rect2(start, mid - 4, 1, 8), colour.Fade(0.7f));
        if (sweep >= 1)
        {
            DrawRect(new Rect2(land - 0.5f, BandTop - 3, 1, mid - BandTop), colour.Fade(suggested || hot ? 0.95f : 0.4f));
            DrawRect(new Rect2(land - 2.5f, mid - 2.5f, 5, 5), colour);
        }

        if (o.Chance is { } chance && !off) this.WordsRight(new Vector2(X1 + 56, mid - 9), Percent(chance), Strong, 17, colour);
        // What it is called is on the left already: say here only what comes of it.
        var outcome = o.Refusal ?? o.Outcome;
        var said = string.Equals(outcome.Trim().TrimEnd('.'), o.Name, StringComparison.OrdinalIgnoreCase);
        var words = said ? "" : Fit(outcome, Body, 16, W - Pad - X1 - 70);
        this.Words(new Vector2(X1 + 70, mid - 8), words, Body, 16, off ? Faint : o.Verdict == Verdict.Bad ? Soft : Ink);
        if (off) return;
        var id = o.Id;
        Zone(new Rect2(8, y, W - 16, Row), id, () => Hud.RaiseReaction(id));
    }

    private void PaintHold(ReactionView r, int index, float y, bool suggested)
    {
        var mid = y + Row / 2f;
        Ground(new Rect2(8, y + 1, W - 16, Row - 2), suggested, Hot == "hold");
        KeyFor(index, y, suggested);
        this.Words(new Vector2(NameX, mid - 8), "Hold fire", Strong, 16, Ink);
        this.Words(new Vector2(X0, mid - 8), $"All {r.Bank} AP stay saved for the next chance", Body, 15, Soft);
        Zone(new Rect2(8, y, W - 16, Row), "hold", () => Hud.RaiseReaction(null));
    }

    private void KeyFor(int index, float y, bool suggested)
    {
        this.Words(new Vector2(Pad, y + (Row - 15) / 2f), $"{index + 1}", Body, 14, suggested ? Ink : Faint);
        if (suggested) this.Words(new Vector2(Pad + 13, y + (Row - 13) / 2f), "Space", Body, 13, Soft);
    }

    private void Ground(Rect2 at, bool suggested, bool hot)
    {
        if (suggested || hot) DrawRect(at, new Color(1, 1, 1, suggested ? 0.1f : 0.06f));
        if (suggested) this.Outline(at, Soft.Fade(0.5f));
    }
}
