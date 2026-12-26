using System;
using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>Bottom left: who is up, his points and what the order under the cursor would leave of them, his health and his weapon.</summary>
public partial class SoldierPanel : HudPart
{
    private const float W = 416f, H = 186f;
    private Eased _ap, _hp, _spend, _bank;
    private string? _who;

    public SoldierPanel() => Slide = new Vector2(-24, 0);

    protected override bool Wants(HudState s) => s.Soldier is not null && s.Phase != HudPhase.Reaction;

    public override void Arrange(Vector2 screen)
    {
        Home = new Rect2(20, screen.Y - 20 - H, W, H);
        Glass.Place(new Rect2(0, 0, W, H));
        Glass.Cut = new Vector4(0, 16, 0, 16);
    }

    protected override bool Animate(float delta)
    {
        if (State.Soldier is not { } s) return false;
        (_ap.Goal, _hp.Goal) = (s.Ap, s.Hp);
        _spend.Goal = State.Preview?.Spend ?? 0;
        _bank.Goal = State.Preview?.Banked ?? 0;
        if (_who != s.Id) { _who = s.Id; _ap.Snap(s.Ap); _hp.Snap(s.Hp); _spend.Snap(0); _bank.Snap(0); }
        Strength = State.Phase == HudPhase.Others ? 0.62f : 1f;
        return _ap.Step(delta) | _hp.Step(delta) | _spend.Step(delta, 22f) | _bank.Step(delta, 22f);
    }

    public override void Settle()
    {
        Animate(0);
        _ap.Snap(_ap.Goal); _hp.Snap(_hp.Goal); _spend.Snap(_spend.Goal); _bank.Snap(_bank.Goal);
        base.Settle();
    }

    protected override void Paint()
    {
        if (State.Soldier is not { } s) return;

        Portrait(new Rect2(12, 12, 90, 104), s.Portrait, s.Role, false, false, Cyan.Fade(0.45f), 12);

        if (s.CarryingCore)
        {
            this.Outline(Cut(new Rect2(12, 12, 90, 104), 0, 12, 0, 12), Gold, 2.2f);
            this.CorePlate(new Rect2(26, 95, 76, 21));
        }

        const float x = 118f;
        this.Words(new Vector2(x, 11), s.Name, Strong, 25, Ink);
        this.Label(new Vector2(x + 1, 38), s.Role, Cyan, 13);

        var crouched = s.Stance == HudStance.Crouching;
        this.Icon(crouched ? "crouch" : "stand", new Vector2(W - 26, 25), 24, Soft);
        this.WordsRight(new Vector2(W - 44, 19), crouched ? "CROUCHING" : "STANDING", Caps, 12, Soft);

        PaintHealth(s, new Vector2(x, 62));
        if (s.Weapon is { } weapon) PaintWeapon(s, weapon, new Vector2(x, 82));

        DrawLine(new Vector2(12, 126), new Vector2(W - 12, 126), Hair, 1);
        PaintPoints(s, 134);
        PaintChips(s);
    }

    private void PaintHealth(SoldierView s, Vector2 at)
    {
        var share = s.HpMax > 0 ? _hp.Value / s.HpMax : 0;
        var colour = OfHealth(share);
        this.Icon("health", at + new Vector2(6, 5), 12, colour);
        var bar = new Rect2(at.X + 20, at.Y + 1, 200, 8);
        DrawRect(bar, new Color(1, 1, 1, 0.09f));
        DrawRect(new Rect2(bar.Position, bar.Size.X * share, bar.Size.Y), colour);
        // A soldier with few points is counted, one with many is measured.
        var parts = s.HpMax <= 12 ? s.HpMax : 4;
        for (var i = 1; i < parts; i++)
            DrawRect(new Rect2(bar.Position.X + bar.Size.X * i / parts - 1, bar.Position.Y, 2, bar.Size.Y), new Color(Dark, 0.9f));
        var end = this.Words(new Vector2(bar.End.X + 10, at.Y - 4), $"{s.Hp}", Strong, 17, colour);
        this.Words(new Vector2(bar.End.X + 12 + end, at.Y - 1), $"/ {s.HpMax}", Body, 14, Faint);
    }

    private void PaintWeapon(SoldierView s, WeaponView w, Vector2 at)
    {
        var kinetic = w.Family == WeaponFamily.Kinetic;
        var hot = kinetic ? w.Rounds == 0 : w.Heat >= 1f;
        this.Icon(kinetic ? "kinetic" : "energy", at + new Vector2(6, 9), 15, hot ? Red : Soft);
        this.Words(at + new Vector2(20, 0), Fit(w.Name, Strong, 17, s.Smokes is null ? 200 : 166), Strong, 17, Ink);
        var right = W - 14;
        Count("smoke", s.Smokes);
        Count("grenade", s.Grenades);

        void Count(string icon, int? left)
        {
            if (left is not { } n) return;
            this.WordsRight(new Vector2(right, at.Y), $"{n}", Strong, 17, n > 0 ? Ink : Faint);
            this.Icon(icon, new Vector2(right - 20, at.Y + 9), 19, n > 0 ? Soft : Faint);
            right -= 44;
        }

        var bar = new Rect2(at.X + 20, at.Y + 23, 200, 7);
        if (kinetic)
        {
            var low = w.Magazine > 0 && w.Rounds <= w.Magazine / 4f;
            var count = Mathf.Max(w.Magazine, 1);
            var pitch = bar.Size.X / count;
            for (var i = 0; i < count; i++)
                DrawRect(new Rect2(bar.Position.X + i * pitch, bar.Position.Y, Mathf.Max(pitch - 1.6f, 1.2f), bar.Size.Y),
                    i < w.Rounds ? (low ? Amber : Soft) : new Color(1, 1, 1, 0.1f));
            var end = this.Words(new Vector2(bar.End.X + 10, bar.Position.Y - 5), $"{w.Rounds}", Strong, 16, low ? Amber : Ink);
            this.Words(new Vector2(bar.End.X + 12 + end, bar.Position.Y - 3), w.Spare is { } spare ? $"/ {w.Magazine}  +{spare}" : $"/ {w.Magazine}", Body, 14, Faint);
        }
        else
        {
            DrawRect(bar, new Color(1, 1, 1, 0.09f));
            var cool = new Color(0.55f, 0.75f, 0.8f);
            const int cells = 24;
            for (var i = 0; i < cells; i++)
            {
                if ((i + 0.5f) / cells > w.Heat) break;
                var t = (float)i / cells;
                DrawRect(new Rect2(bar.Position.X + i * bar.Size.X / cells, bar.Position.Y, bar.Size.X / cells - 1.5f, bar.Size.Y), cool.Lerp(Orange, Mathf.SmoothStep(0.35f, 0.9f, t)));
            }
            var words = hot ? "Must cool" : w.ShotsUntilHot is { } left ? left == 1 ? "1 shot left" : $"{left} shots left" : "Heat";
            this.Words(new Vector2(bar.End.X + 10, bar.Position.Y - 4), words, Body, 15, hot ? Red : Soft);
        }
    }

    /// <summary>
    /// The points as strides. An order under the cursor says "100 → 38" and hatches what it would take, so that nothing looks
    /// spent before it is; what would go into the bank is underlined.
    /// </summary>
    private void PaintPoints(SoldierView s, float y)
    {
        var preview = State.Preview;
        var after = _ap.Value - _spend.Value;
        var over = preview is not null && preview.Spend > s.Ap;

        // The figure is right at once, as the one beside it is; only the bar slides.
        var x = 12f + this.Words(new Vector2(12, y - 2), $"{s.Ap}", Heavy, 30, Cyan);
        x += 4 + this.Words(new Vector2(x + 4, y + 8), "AP", Strong, 15, Cyan);
        var right = new Vector2(W - 14, y + 6);
        if (preview is null)
            this.WordsRight(right, Strides(s), Body, 15, Soft);
        else if (over)
            this.WordsRight(right, $"needs {preview.Spend}", Strong, 16, Red);
        else
        {
            this.Icon("arrow", new Vector2(x + 20, y + 13), 17, Soft);
            var wide = this.Words(new Vector2(x + 36, y - 2), $"{s.Ap - preview.Spend}", Heavy, 30, Ink);
            this.Words(new Vector2(x + 40 + wide, y + 8), "left", Body, 15, Soft);
            var words = preview.Banked > 0 ? $"{preview.Banked} saved for reactions" : "nothing saved for reactions";
            var tint = preview.Banked > 0 ? Ink : Faint;
            this.WordsRight(right, words, Body, 15, tint);
            this.Icon("bank", new Vector2(right.X - HudStyle.Width(words, Body, 15) - 12, right.Y + 8), 15, tint);
        }

        var bar = new Rect2(12, y + 30, W - 12 - 17, 13);
        var cells = Mathf.Max(1, s.ApMax / Mathf.Max(1, s.ApPerStride));
        var pitch = bar.Size.X / cells;
        for (var i = 0; i < cells; i++)
        {
            // Each stride a slanted cell, so the bar reads as steps and not as a thing that drains smoothly.
            var middle = (i + 0.5f) * s.ApPerStride;
            var cell = Slant(new Rect2(bar.Position.X + i * pitch, bar.Position.Y, pitch - 2f, bar.Size.Y));
            if (middle <= after) this.Fill(cell, Cyan);
            else if (middle <= _ap.Value)
            {
                var tint = over ? Red : Amber;
                this.Fill(cell, tint.Fade(0.22f));
                this.Outline(cell, tint.Fade(0.85f));
            }
            else this.Fill(cell, new Color(1, 1, 1, 0.085f));
        }
        if (_bank.Value > 1f)
            DrawRect(new Rect2(bar.Position.X, bar.End.Y + 3, bar.Size.X * _bank.Value / s.ApMax, 2), Ink.Fade(0.75f));
    }

    private static Vector2[] Slant(Rect2 r) => new[]
    {
        new Vector2(r.Position.X + 3, r.Position.Y), new Vector2(r.End.X + 3, r.Position.Y),
        new Vector2(r.End.X, r.End.Y), new Vector2(r.Position.X, r.End.Y),
    };

    private static string Strides(SoldierView s)
    {
        var n = (int)(s.Ap / System.Math.Max(1, s.StrideCost) + 0.001);
        return $"{n} {(n == 1 ? "stride" : "strides")} this turn";
    }

    private void PaintChips(SoldierView s)
    {
        var at = new Vector2(0, -29);
        void Add(string icon, string words, Color colour) => at.X += Chip(at, icon, words, colour) + 6;
        if (s.Overwatch) Add("overwatch", s.OverwatchArc is { } arc ? $"Overwatch {arc}°" : "Overwatch", Cyan);
        if (s.AmbushSet) Add("ambush", "Ambush set", Cyan);
        // The same words as over the enemy, and his name where there is one: what matters is who.
        var by = State.Squad.FirstOrDefault(t => t.Id == s.Id)?.By ?? Array.Empty<string>();
        var who = by.Count == 1 ? State.Enemies.FirstOrDefault(e => e.Id == by[0])?.Name : null;
        switch (s.Notice)
        {
            case Notice.Hidden: Add("eye-closed", s.NoticeWords ?? "No watcher in sight", Of(Notice.Hidden)); break;
            case Notice.Exposed: Add("eye", s.NoticeWords ?? "In view, not noticed", Of(Notice.Exposed)); break;
            case Notice.Suspected: Add("eye", s.NoticeWords ?? (who is not null ? $"{who} is suspicious" : by.Count > 1 ? $"{by.Count} are suspicious" : "They suspect"), Of(Notice.Suspected)); break;
            default: Add("eye-lock", s.NoticeWords ?? (who is not null ? $"{who} is on to {s.Name}" : by.Count > 1 ? $"{by.Count} are on to {s.Name}" : $"They are on to {s.Name}"), Of(Notice.Noticed)); break;
        }
    }
}
