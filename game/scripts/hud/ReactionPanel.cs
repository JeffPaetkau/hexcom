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
    private const float W = 1040f, Top = 132f, Row = 36f, X0 = 334f, X1 = 742f;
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
        var height = Top + rows * Row + 12;
        Home = new Rect2(Mathf.Round((screen.X - W) / 2f), screen.Y - 20 - height, W, height);
        Glass.Place(new Rect2(0, 0, W, height));
        Glass.Cut = new Vector4(18, 0, 18, 0);
        Glass.Bar = new Vector4(0, 2, 0, 0);
        Glass.Accent = Amber;
        Glass.Tint = new Color(0.02f, 0.042f, 0.055f, 0.87f);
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
        Portrait(new Rect2(18, 18, 62, 70), r.ReactorPortrait, r.ReactorRole, false, false, Cyan.Fade(0.5f), 10);
        var x = 96f;
        this.Label(new Vector2(x, 17), r.Why, Amber, 13);
        this.Words(new Vector2(x, 33), Fit(r.ReactorName, Strong, 23, 210), Strong, 23, Ink);
        this.Icon("bank", new Vector2(x + 7, 69), 14, Soft);
        this.Words(new Vector2(x + 19, 61), $"{r.Bank} AP banked", Body, 15, Soft);

        // Who moves and what he is up to, over his own band.
        var wide = this.Words(new Vector2(X0, 16), r.MoverName, Strong, 21, new Color(1f, 0.55f, 0.47f));
        this.Words(new Vector2(X0 + wide + 8, 16), r.MoverDoing, Body, 21, Ink);
        this.WordsRight(new Vector2(W - 20, 20), "HIS MOVE IS SET. ACT DURING IT?", Caps, 12, Faint);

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

    private const float BandTop = 66f, BandTall = 20f;

    private void PaintMove(ReactionView r, Func<float, float> at, float sweep)
    {
        foreach (var s in r.Spans)
        {
            var from = at(s.From);
            var to = Mathf.Lerp(from, at(s.To), sweep);
            var band = new Rect2(from, BandTop, Mathf.Max(to - from - 2, 1), BandTall);
            Color ink;
            switch (s.Exposure)
            {
                case Exposure.Open:
                    DrawRect(band, new Color(1f, 0.55f, 0.32f, 0.95f));
                    ink = new Color(0.12f, 0.03f, 0.01f);
                    break;
                case Exposure.Partly:
                    DrawRect(band, new Color(1f, 0.55f, 0.32f, 0.2f));
                    for (var x = band.Position.X; x < band.End.X; x += 7)
                    {
                        var end = Mathf.Min(x + BandTall * 0.6f, band.End.X);
                        DrawLine(new Vector2(x, band.End.Y), new Vector2(end, band.End.Y - (end - x) / 0.6f), new Color(1f, 0.55f, 0.32f, 0.6f), 1.5f, true);
                    }
                    ink = Ink;
                    break;
                default:
                    DrawRect(band, new Color(1, 1, 1, 0.07f));
                    DrawRect(new Rect2(band.Position.X, band.GetCenter().Y, band.Size.X, 1), Faint.Fade(0.8f));
                    ink = Soft;
                    break;
            }
            // Inside if it fits; the label over a hidden stretch sits above its line.
            var fits = HudStyle.Width(s.Label, Strong, 14) + 12 < at(s.To) - from;
            if (fits && sweep >= 1)
            {
                var spot = new Vector2(band.GetCenter().X, BandTop + 3);
                if (s.Exposure != Exposure.Open)
                    DrawRect(new Rect2(spot.X - HudStyle.Width(s.Label, Strong, 14) / 2f - 5, BandTop, HudStyle.Width(s.Label, Strong, 14) + 10, BandTall), new Color(0.05f, 0.065f, 0.075f, 0.92f));
                this.WordsMid(spot, s.Label, Strong, 14, ink);
            }
        }

        // The clock under it. Seconds, because the points are time and a second means something to anybody.
        var y = BandTop + BandTall + 5;
        var step = r.MoveTicks > 60 ? 20 : 10;
        for (var tick = 0; at(tick) <= X1 + 1; tick += 5)
        {
            var whole = tick % step == 0;
            DrawRect(new Rect2(at(tick), y, 1, whole ? 6 : 3), Soft.Fade(whole ? 0.7f : 0.35f));
            if (whole) this.WordsMid(new Vector2(at(tick), y + 8), tick == 0 ? "now" : $"{tick / 10} s", Body, 13, Faint);
        }
    }

    private void PaintOption(ReactionOption o, int index, float y, Func<float, float> at, bool suggested, float sweep)
    {
        var hot = Hot == o.Id;
        var mid = y + Row / 2f;
        var colour = Of(o.Verdict);
        Ground(new Rect2(10, y + 1, W - 20, Row - 2), suggested, hot);

        KeyFor(index, y, suggested);
        this.Icon(HudIcons.Of(o.Kind), new Vector2(106, mid), 22, suggested || hot ? Ink : Soft);
        this.Words(new Vector2(126, mid - 9), Fit(o.Name, Strong, 18, 130), Strong, 18, Ink);
        this.WordsRight(new Vector2(X0 - 18, mid - 7), $"{o.Cost} AP", Body, 15, Soft);

        // Waiting, then doing, then the moment it lands, and from there straight up to his band.
        var start = at(o.Starts);
        var land = Mathf.Lerp(start, at(o.Lands), sweep);
        if (o.Starts > 0) this.Dashes(new Vector2(at(0), mid), new Vector2(start, mid), Faint.Fade(0.7f), 1, 2, 4);
        DrawRect(new Rect2(start, mid - 1.5f, land - start, 3), colour.Fade(0.65f));
        DrawRect(new Rect2(start, mid - 5, 1.5f, 10), colour.Fade(0.65f));
        if (sweep >= 1)
        {
            DrawRect(new Rect2(land - 0.5f, BandTop - 3, 1, mid - BandTop), colour.Fade(suggested || hot ? 0.95f : 0.4f));
            DrawRect(new Rect2(land - 3, BandTop - 5, 6, 3), colour);
            this.Fill(Diamond(new Vector2(land, mid), 6.5f), colour);
        }

        if (o.Chance is { } chance) this.WordsRight(new Vector2(X1 + 66, mid - 10), Percent(chance), Heavy, 21, colour);
        var words = Fit(o.Outcome, Body, 17, W - 20 - X1 - 84);
        this.Words(new Vector2(X1 + 80, mid - 9), words, suggested ? Strong : Body, 17, o.Verdict == Verdict.Bad ? Soft : Ink);
        var id = o.Id;
        Zone(new Rect2(10, y, W - 20, Row), id, () => Hud.RaiseReaction(id));
    }

    private void PaintHold(ReactionView r, int index, float y, bool suggested)
    {
        var mid = y + Row / 2f;
        Ground(new Rect2(10, y + 1, W - 20, Row - 2), suggested, Hot == "hold");
        KeyFor(index, y, suggested);
        this.Icon("hold", new Vector2(106, mid), 20, Soft);
        this.Words(new Vector2(126, mid - 9), "Hold fire", Strong, 18, Ink);
        this.Words(new Vector2(X0, mid - 8), $"Keeps all {r.Bank} AP for the next chance", Body, 16, Soft);
        Zone(new Rect2(10, y, W - 20, Row), "hold", () => Hud.RaiseReaction(null));
    }

    private void KeyFor(int index, float y, bool suggested)
    {
        var key = $"{index + 1}";
        var at = new Vector2(20, y + (Row - 20) / 2f);
        this.Key(at, key, suggested ? Cyan : Soft, 20);
        if (suggested) this.Key(at + new Vector2(25, 0), "SPACE", Cyan, 20);
    }

    private void Ground(Rect2 at, bool suggested, bool hot)
    {
        if (suggested)
        {
            this.Fill(Cut(at, 0, 8, 0, 8), Cyan.Fade(0.12f));
            this.Outline(Cut(at, 0, 8, 0, 8), Cyan.Fade(0.6f));
        }
        else if (hot) this.Fill(Cut(at, 0, 8, 0, 8), new Color(1, 1, 1, 0.07f));
    }

    private static Vector2[] Diamond(Vector2 at, float r) => new[] { at + new Vector2(0, -r), at + new Vector2(r, 0), at + new Vector2(0, r), at + new Vector2(-r, 0) };
}
