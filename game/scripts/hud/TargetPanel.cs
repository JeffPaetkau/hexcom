using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>Right, while aiming: the chance, large; the sum it comes from; what it does to him; whom of ours it may hit; what it tells everybody else; and Fire.</summary>
public partial class TargetPanel : HudPart
{
    private const float W = 300f, Pad = 16f, Row = 21f, Foot = 62f;
    private TargetView? _shown;

    public TargetPanel() => Slide = new Vector2(26, 0);

    protected override bool Wants(HudState s)
    {
        if (s.Target is not null) _shown = s.Target; // keeps what it said while it slides away
        return s.Target is not null && s.Phase != HudPhase.Reaction && s.Turn == HudSide.Ours;
    }

    public override void Arrange(Vector2 screen)
    {
        var height = _shown is null ? 100 : Lay(false) + Foot;
        Home = new Rect2(screen.X - BattleHud.Edge - W, screen.Y - BattleHud.Edge - EndTurnButton.H - 12 - height, W, height);
        Glass.Place(new Rect2(0, 0, W, height));
    }

    protected override void Paint()
    {
        if (_shown is not { } t) return;
        Lay(true);
        Feet("fire", t.Refusal is null ? "Fire" : null, $"{t.Cost} AP", t.WhyNot is null ? Ink : Amber, () => Hud.RaiseConfirm());
    }

    /// <summary>From the top down, drawn or only measured: then no count of lines can be wrong by one. Returns where the button begins.</summary>
    private float Lay(bool draw)
    {
        var t = _shown!;
        void Say(float x, float y, string words, Font font, int size, Color colour) { if (draw) this.Words(new Vector2(x, y), Fit(words, font, size, W - Pad - x), font, size, colour); }
        void Right(float y, string words, Font font, int size, Color colour) { if (draw) this.WordsRight(new Vector2(W - Pad, y), words, font, size, colour); }
        void Rule(float y) { if (draw) DrawRect(new Rect2(Pad, y, W - 2 * Pad, 1), Hair); }

        if (draw && t.Count > 1)
        {
            Arrow("right", new Vector2(W - 24, 24), 1);
            this.WordsMid(new Vector2(W - 58, 16), $"{t.Index}/{t.Count}", Body, 15, Soft);
            Arrow("left", new Vector2(W - 92, 24), -1);
        }
        if (draw) this.Words(new Vector2(Pad, 10), Fit(t.Name, Strong, 20, t.Count > 1 ? 168 : W - 2 * Pad), Strong, 20, Ink);
        Say(Pad, 34, t.Mode, Body, 15, Soft);
        if (t.Flanked) Say(Pad + 8 + HudStyle.Width(t.Mode, Body, 15), 33, "Flanked", Strong, 16, Yellow);
        var y = 58f;

        if (t.Refusal is { } no)
        {
            foreach (var line in Break(no, Strong, 17, W - 2 * Pad)) { Say(Pad, y + 4, line, Strong, 17, Amber); y += 21; }
            return y + 12;
        }

        // The one figure it is all about, and beside it what a hit does.
        if (draw)
        {
            var tint = t.WhyNot is null ? OfChance(t.Chance) : Amber;
            var wide = this.Words(new Vector2(Pad - 2, y), $"{Mathf.RoundToInt(t.Chance * 100)}", Strong, 66, tint);
            this.Words(new Vector2(Pad + wide + 1, y + 6), "%", Strong, 28, tint);
            if (t.Rounds.Count > 1) this.Words(new Vector2(Pad + wide + 3, y + 36), "first round", Body, 14, Soft);
        }
        if (t.WhyNot is { } why)
        {
            var line = y + 6;
            foreach (var part in Break(why, Strong, 16, 150)) { Right(line, part, Strong, 16, Amber); line += 20; }
        }
        else
        {
            Right(y + 4, t.DamageMin == t.DamageMax ? $"{t.DamageMin}" : $"{t.DamageMin}–{t.DamageMax}", Strong, 28, Ink);
            Right(y + 36, "damage", Body, 15, Soft);
        }
        y += 66;
        if (t.Back is { } back)
        {
            var red = back.Level <= DangerLevel.Found;
            var parts = Break(back.Words, Strong, 17, W - Pad - 21 - 12);
            if (draw) DrawRect(new Rect2(8, y, W - 16, 6 + 20 * parts.Count), (red ? Red : Amber).Fade(0.16f));
            if (draw) this.Icon("warning", new Vector2(Pad + 7, y + 12), 15, red ? Red : Amber);
            if (draw) Named(new Rect2(8, y, W - 16, 6 + 20 * parts.Count), back.Who);
            foreach (var part in parts) { Say(Pad + 21, y + 3, part, Strong, 17, red ? Red : Amber); y += 20; }
            y += 14;
        }
        if (t.Rounds.Count > 1)
        {
            Say(Pad, y, $"{t.Rounds.Count} rounds", Body, 16, Soft);
            Right(y, string.Join("  ", System.Linq.Enumerable.Select(t.Rounds, r => Percent(r))), Strong, 16, Ink);
            y += Row;
        }

        // The weapon stands first, as what the rest is added to and taken from.
        for (var i = 0; i < t.Reasons.Count; i++)
        {
            var reason = t.Reasons[i];
            Say(Pad, y, reason.Label, Body, 16, Soft);
            if (i == 0 && reason.Points is > 0 and var start) Right(y, $"{start}", Strong, 16, Ink);
            else if (reason.Points is { } points) Right(y, points > 0 ? $"+{points}" : points < 0 ? $"−{-points}" : "0", Strong, 16, points > 0 ? Good : points < 0 ? Amber : Faint);
            y += Row;
        }
        y += 5;

        if (t.WhyNot is null && (t.Hp is not null || t.Drops is not null || t.NotAtOnce is not null || t.HitsToDrop is not null))
        {
            Rule(y);
            y += 9;
            if (t is { Hp: { } hp, HpMax: { } max } && max > 0)
            {
                // What he has, what a hit takes for certain, and what it may take.
                if (draw)
                {
                    var bar = new Rect2(Pad, y + 2, W - 2 * Pad - 64, 8);
                    TagLayer.PipsHit(this, bar, hp, t.Drops is null ? t.DamageMin : hp, t.Drops is null ? t.DamageMax : hp, max, Theirs, Red);
                }
                Right(y - 3, $"{hp} of {max}", Strong, 15, Soft);
                y += 19;
            }
            if (t.NotAtOnce is { } not) { Say(Pad, y, not, Strong, 16, Amber); y += Row; }
            if (t.Drops is { } drops) { Say(Pad, y, drops, Strong, 16, Good); y += Row; }
            else if (t.HitsToDrop is { } hits) { Say(Pad, y, Hits(hits, t.HitsToDropAtWorst), Strong, 16, hits <= 1 ? Good : Ink); y += Row; }
            y += 4;
        }

        if (t.InTime is { } time) { Say(Pad, y, QuietPaint.OfTime(time), Strong, 16, time ? Good : Red); y += Row; }
        if (t.Mates is { } mates)
        {
            var parts = Break(mates, Strong, 17, W - 2 * Pad - 21);
            if (draw) DrawRect(new Rect2(8, y, W - 16, 6 + 20 * parts.Count), (t.MatesGrave ? Red : Amber).Fade(0.16f));
            if (draw) this.Icon("warning", new Vector2(Pad + 7, y + 12), 15, t.MatesGrave ? Red : Amber);
            foreach (var part in parts) { Say(Pad + 21, y + 3, part, Strong, 17, t.MatesGrave ? Red : Amber); y += 20; }
            y += 12;
        }

        if (t.Stir is { } stir)
        {
            Rule(y);
            y += 8;
            var at = y;
            if (draw) Named(new Rect2(8, y - 2, W - 16, 22), stir.Who);
            if (draw) this.Stirs(stir, ref at, Pad, W);
            y += QuietPaint.Lines(stir) * 19 + 4;
        }
        else if (t.GivesAway.Count > 0)
        {
            Rule(y);
            y += 8;
            foreach (var away in t.GivesAway) { Say(Pad, y, away.Text, Body, 15, away.Bad ? Amber : Soft); y += 20; }
        }
        return y + 4;
    }

    private static string Hits(int least, int? most)
        => most is { } worst && worst > least ? $"{least} to {worst} hits to kill" : least <= 1 ? "One hit kills" : $"{least} hits to kill";

    private void Arrow(string icon, Vector2 at, int way)
    {
        var box = new Rect2(at - new Vector2(16, 16), new Vector2(32, 32));
        DrawRect(box, new Color(1, 1, 1, Hot == icon ? 0.2f : 0.05f));
        this.Icon(icon, at, 17, Hot == icon ? Ink : Soft);
        Zone(box, icon, () => Hud.RaiseNext(way));
    }
}
