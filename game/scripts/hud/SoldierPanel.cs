using System;
using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>Bottom left: who is up, his points and what the order under the cursor would leave of them, his health and his weapon, and whether he is seen.</summary>
public partial class SoldierPanel : HudPart
{
    internal const float W = 344f, H = 156f;
    private const float Pad = 14f;

    /// <summary>What it has of the slate's instrument, and how far up from twenty above the edge it reaches, on either.</summary>
    internal const float Broad = 394f;
    internal static float Tall => Slate ? SlateFoot.Tall - 20 : H;

    public override bool Solid => !Slate;
    private Eased _ap, _spend, _bank;
    private string? _who;

    public SoldierPanel() => Slide = new Vector2(-24, 0);

    protected override bool Wants(HudState s) => s.Soldier is not null && s.Phase != HudPhase.Reaction;

    public override void Arrange(Vector2 screen)
    {
        Glass.Visible = !Slate;
        if (Slate) { Home = new Rect2(0, screen.Y - SlateFoot.Tall, Broad, SlateFoot.Tall); return; }
        var tall = H + (Quiet ? 20 : 0);
        Home = new Rect2(20, screen.Y - 20 - tall, W, tall);
        Glass.Place(new Rect2(0, 0, W, tall));
    }

    /// <summary>He has something quiet on him, which takes a row more.</summary>
    private bool Quiet => State.Soldier is { } s && (s.Pistol is not null || s.Gases is not null);

    protected override bool Animate(float delta)
    {
        if (State.Soldier is not { } s) return false;
        _ap.Goal = s.Ap;
        _spend.Goal = State.Preview?.Spend ?? 0;
        _bank.Goal = State.Preview?.Banked ?? 0;
        if (_who != s.Id) { _who = s.Id; _ap.Snap(s.Ap); _spend.Snap(0); _bank.Snap(0); }
        Strength = State.Phase == HudPhase.Others ? 0.62f : 1f;
        return _ap.Step(delta) | _spend.Step(delta, 22f) | _bank.Step(delta, 22f);
    }

    public override void Settle()
    {
        Animate(0);
        _ap.Snap(_ap.Goal); _spend.Snap(_spend.Goal); _bank.Snap(_bank.Goal);
        base.Settle();
    }

    protected override void Paint()
    {
        if (State.Soldier is not { } s) return;
        if (Slate) { PaintSlate(s); return; }

        var x = Pad + this.Words(new Vector2(Pad, 10), s.Name, Strong, 20, Ink) + 8;
        // Where they are all the same there is nothing to tell by it.
        if (Hud.RolesDiffer) x += this.Words(new Vector2(x, 15), s.Role.ToLowerInvariant(), Body, 15, Soft) + 8;
        if (s.CarryingCore) this.Words(new Vector2(x, 15), "has the core", Body, 15, Gold);
        var stance = s.Stance == HudStance.Crouching ? "crouching" : "standing";
        this.WordsRight(new Vector2(W - Pad, 15), stance, Body, 15, Soft);
        this.Icon(s.Stance == HudStance.Crouching ? "crouch" : "stand", new Vector2(W - Pad - HudStyle.Width(stance, Body, 15) - 15, 22), 19, Ink);

        PaintPoints(s, 38);
        DrawRect(new Rect2(Pad, 81, W - 2 * Pad, 1), Hair);
        PaintKit(s, 89);
        PaintNotice(s, Quiet ? 152 : 132);
    }

    /// <summary>A row for the man and one for the weapon, in the same columns: what, how much.</summary>
    private void PaintKit(SoldierView s, float y)
    {
        const float count = 154f;
        var share = s.HpMax > 0 ? (float)s.Hp / s.HpMax : 0;
        this.Icon("health", new Vector2(Pad + 7, y + 9), 13, OfHealth(share));
        this.Words(new Vector2(Pad + 21, y), "Health", Body, 15, Soft);
        var x = count + this.Words(new Vector2(count, y), $"{s.Hp}", Strong, 15, OfHealth(share));
        this.Words(new Vector2(x + 3, y), $"/ {s.HpMax}", Body, 15, Faint);

        var right = W - Pad;
        Left("grenade", s.Grenades, 0);
        Left("smoke", s.Smokes, 20);
        Left("gas", s.Gases, 40);
        if (s.Pistol is { } p)
        {
            this.Icon("pistol", new Vector2(Pad + 7, y + 49), 15, p.Rounds > 0 ? Ink : Red);
            this.Words(new Vector2(Pad + 21, y + 40), Fit(p.Name, Body, 15, count - Pad - 29), Body, 15, p.Rounds > 0 ? Soft : Red);
            var end = count + this.Words(new Vector2(count, y + 40), $"{p.Rounds}", Strong, 15, p.Rounds == 0 ? Red : p.Rounds <= p.Magazine / 4f ? Amber : Ink);
            this.Words(new Vector2(end + 3, y + 40), p.Spare is { } spare ? $"/ {p.Magazine}  +{spare}" : $"/ {p.Magazine}", Body, 15, Faint);
        }

        void Left(string what, int? left, float down)
        {
            if (left is not { } n) return;
            this.WordsRight(new Vector2(right, y + down), $"{n}", Strong, 15, n > 0 ? Ink : Faint);
            this.WordsRight(new Vector2(right - 14, y + down), what, Body, 15, n > 0 ? Soft : Faint);
            this.Icon(what, new Vector2(right - 76, y + down + 9), 17, n > 0 ? Ink : Faint.Fade(0.5f));
        }

        if (s.Weapon is not { } w) return;
        y += 20;
        var kinetic = w.Family == WeaponFamily.Kinetic;
        var spent = kinetic ? w.Rounds == 0 : w.Heat >= 1f;
        this.Icon(kinetic ? "kinetic" : "energy", new Vector2(Pad + 7, y + 9), 16, spent ? Red : Ink);
        this.Words(new Vector2(Pad + 21, y), Fit(w.Name, Body, 15, count - Pad - 29), Body, 15, spent ? Red : Soft);
        if (kinetic)
        {
            var low = w.Magazine > 0 && w.Rounds <= w.Magazine / 4f;
            x = count + this.Words(new Vector2(count, y), $"{w.Rounds}", Strong, 15, spent ? Red : low ? Amber : Ink);
            this.Words(new Vector2(x + 3, y), w.Spare is { } spare ? $"/ {w.Magazine}  +{spare}" : $"/ {w.Magazine}", Body, 15, Faint);
        }
        else this.Words(new Vector2(count, y), spent ? "must cool" : w.ShotsUntilHot is { } left ? left == 1 ? "1 shot left" : $"{left} shots left" : $"heat {Percent(w.Heat)}", Strong, 15, spent ? Red : w.Heat > 0.6f ? Amber : Ink);
    }

    /// <summary>
    /// The points as strides. An order under the cursor says "100, 38 left" and leaves what it would take as an outline, so that nothing looks
    /// spent before it is; what would go into the bank is underlined.
    /// </summary>
    private void PaintPoints(SoldierView s, float y)
    {
        var preview = State.Preview;
        var after = _ap.Value - _spend.Value;
        var over = preview is not null && preview.Spend > s.Ap;

        // The figure is right at once, as the one beside it is; only the bar slides.
        var x = Pad + this.Words(new Vector2(Pad, y), $"{s.Ap}", Strong, 24, preview is null ? Ink : Soft);
        x += 4 + this.Words(new Vector2(x + 4, y + 7), "AP", Body, 15, Soft);
        var right = new Vector2(W - Pad, y + 7);
        if (preview is null)
            this.WordsRight(right, Strides(s), Body, 15, Soft);
        else if (over)
            this.WordsRight(right, $"needs {preview.Spend}", Strong, 15, Red);
        else
        {
            var wide = this.Words(new Vector2(x + 14, y), $"{s.Ap - preview.Spend}", Strong, 24, Ink);
            this.Words(new Vector2(x + 18 + wide, y + 7), "left", Body, 15, Soft);
            this.WordsRight(right, preview.Banked > 0 ? $"{preview.Banked} saved for reactions" : "nothing saved for reactions", Body, 15, preview.Banked > 0 ? Soft : Faint);
        }

        var bar = new Rect2(Pad, y + 29, W - 2 * Pad, 5);
        var cells = Mathf.Max(1, s.ApMax / Mathf.Max(1, s.ApPerStride));
        var pitch = bar.Size.X / cells;
        for (var i = 0; i < cells; i++)
        {
            // Each stride a cell, so the bar reads as steps and not as a thing that drains smoothly.
            var middle = (i + 0.5f) * s.ApPerStride;
            var cell = new Rect2(bar.Position.X + i * pitch, bar.Position.Y, pitch - 1.5f, bar.Size.Y);
            if (middle <= after) DrawRect(cell, Ours);
            else if (middle <= _ap.Value) this.Outline(cell, over ? Red : Amber.Fade(0.8f));
            else DrawRect(cell, new Color(1, 1, 1, 0.1f));
        }
        if (_bank.Value > 1f)
            DrawRect(new Rect2(bar.Position.X, bar.End.Y + 3, bar.Size.X * _bank.Value / s.ApMax, 1.5f), Soft);
    }

    private static string Strides(SoldierView s)
    {
        var n = (int)(s.Ap / System.Math.Max(1, s.StrideCost) + 0.001);
        return $"{n} {(n == 1 ? "stride" : "strides")} this turn";
    }

    private void PaintNotice(SoldierView s, float y) => PaintNotice(s, y, Pad, W - Pad, "");

    /// <summary>What running far costs him: as soon as he has done it, and when the points are missing until he has spent the first of the others.</summary>
    private static string? Breath(SoldierView s) => s.TiresBy > 0 ? $"{s.TiresBy} AP fewer next turn" : s.TiredBy > 0 && s.Ap >= s.ApMax - s.TiredBy ? $"{s.TiredBy} AP fewer: he ran far" : null;

    private void PaintNotice(SoldierView s, float y, float left, float right, string otherwise)
    {
        // The same words as over the enemy, and his name where there is one: what matters is who.
        var by = State.Squad.FirstOrDefault(t => t.Id == s.Id)?.By ?? Array.Empty<string>();
        var who = by.Count == 1 ? State.Enemies.FirstOrDefault(e => e.Id == by[0])?.Name : null;
        var words = s.Notice switch
        {
            Notice.Hidden => s.NoticeWords ?? "No watcher in sight",
            Notice.Exposed => s.NoticeWords ?? "In view, not noticed",
            Notice.Suspected => s.NoticeWords ?? (who is not null ? $"{who} is suspicious" : by.Count > 1 ? $"{by.Count} are suspicious" : "They suspect"),
            _ => s.NoticeWords ?? (who is not null ? $"{who} is on to {s.Name}" : by.Count > 1 ? $"{by.Count} are on to {s.Name}" : $"They are on to {s.Name}"),
        };
        this.Seen(new Vector2(left + 5, y + 8), 4.5f, s.Notice);
        var breath = Breath(s);
        var held = breath ?? (s.AmbushSet ? s.WithPistol ? "ambush, pistol" : "ambush set" : s.Overwatch ? (s.OverwatchArc is { } arc ? $"overwatch {arc}°" : "overwatch") + (s.WithPistol ? ", pistol" : "") : otherwise);
        var room = right - left - 17 - (held == "" ? 0 : HudStyle.Width(held, Strong, 15) + 12);
        this.Words(new Vector2(left + 17, y), Fit(words, Body, 15, room), Body, 15, Of(s.Notice));
        if (held != "") this.WordsRight(new Vector2(right, y), held, held == otherwise ? Body : Strong, 15, breath is not null ? Amber : held == otherwise ? Soft : Ours);
    }

    // ---- The same on the slate's instrument

    private void PaintSlate(SoldierView s)
    {
        const float left = 92, right = 376;
        Portrait(new Rect2(18, 16, 62, 76), s.Portrait, s.Role, colour: true);
        var x = left + this.Words(new Vector2(left, 9), s.Name, Strong, 21, Ink) + 14;
        this.Icon(s.Stance == HudStance.Crouching ? "crouch" : "stand", new Vector2(x, 19), 20, Ours);
        x += 14;
        if (s.CarryingCore) this.Icon("core", new Vector2(x + 8, 19), 17, Gold);

        // The figure is right at once; only the measure under it slides.
        var preview = State.Preview;
        var over = preview is not null && preview.Spend > s.Ap;
        var big = preview is null || over ? $"{s.Ap}" : $"{s.Ap - preview.Spend}";
        this.WordsRight(new Vector2(right, 6), big, Strong, 27, over ? Red : preview is null ? Ink : Amber);
        this.WordsRight(new Vector2(right - HudStyle.Width(big, Strong, 27) - 7, 17), over ? $"needs {preview!.Spend} of" : preview is null ? $"{Strides(s).Replace(" this turn", "")}   AP" : $"AP {s.Ap} to", Body, 14, over ? Red : Soft);

        const float y = 37, wide = right - left;
        float At(float ap) => left + wide * ap / Mathf.Max(1, s.ApMax);
        var after = Mathf.Max(0, _ap.Value - _spend.Value);
        for (var a = 0; a <= s.ApMax; a += 5)
        {
            var great = a % 25 == 0;
            DrawRect(new Rect2(At(a), y + (great ? 0 : 4), 1.4f, great ? 9 : 5), a <= after + 0.5f ? Ours : a <= _ap.Value + 0.5f ? over ? Red : Amber : Faint.Fade(0.45f));
        }
        DrawRect(new Rect2(left, y + 9, wide, 1), Faint.Fade(0.4f));
        DrawRect(new Rect2(left, y + 8.5f, At(after) - left, 2.4f), Ours);
        if (_ap.Value > after) DrawRect(new Rect2(At(after), y + 8.5f, At(_ap.Value) - At(after), 2.4f), over ? Red : Amber);

        // What is left of him, plainly, and of what he fires.
        var share = s.HpMax > 0 ? (float)s.Hp / s.HpMax : 0;
        const float kit = 55;
        this.Icon("health", new Vector2(left + 7, kit + 9), 13, share > 0.6f ? Ours : OfHealth(share));
        DrawRect(new Rect2(left + 20, kit + 7, 62, 4), Ink.Fade(0.13f));
        DrawRect(new Rect2(left + 20, kit + 7, 62 * share, 4), share > 0.6f ? Ours : OfHealth(share));
        x = left + 89 + this.Words(new Vector2(left + 89, kit), $"{s.Hp}", Strong, 16, OfHealth(share));
        this.Words(new Vector2(x + 2, kit), $"/{s.HpMax}", Body, 16, Faint);
        if (s.Weapon is { } w) PaintLoad(w, 232, kit, right);

        PaintNotice(s, 79, left, right, preview is { Banked: > 0 } && !over ? $"then {preview.Banked} for reactions" : "");
    }

    private void PaintLoad(WeaponView w, float x, float y, float right)
    {
        var kinetic = w.Family == WeaponFamily.Kinetic;
        var spent = kinetic ? w.Rounds == 0 : w.Heat >= 1f;
        this.Icon(kinetic ? "kinetic" : "energy", new Vector2(x + 7, y + 9), 16, spent ? Red : Ours);
        if (kinetic)
        {
            var low = w.Magazine > 0 && w.Rounds <= w.Magazine / 4f;
            var colour = spent ? Red : low ? Amber : Ink;
            var told = w.Spare is { } spare ? $"+{spare}" : "";
            var room = right - x - 24 - HudStyle.Width($"{w.Rounds}", Strong, 16) - (told == "" ? 0 : HudStyle.Width(told, Body, 15) + 6);
            // A stroke for a round, while a stroke can be told from the next.
            var each = Mathf.Min(5.4f, (room - 4) / Mathf.Max(1, w.Magazine));
            for (var i = 0; i < w.Magazine; i++) DrawRect(new Rect2(x + 20 + i * each, y + (i < w.Rounds ? 2 : 11), each > 3 ? 1.7f : 1.1f, i < w.Rounds ? 15 : 6), i < w.Rounds ? colour : Faint.Fade(0.5f));
            var end = x + 25 + w.Magazine * each;
            end += this.Words(new Vector2(end, y), $"{w.Rounds}", Strong, 16, colour);
            if (told != "") this.Words(new Vector2(end + 6, y + 1), told, Body, 15, Faint);
        }
        else
        {
            DrawRect(new Rect2(x + 20, y + 7, 50, 4), Ink.Fade(0.13f));
            DrawRect(new Rect2(x + 20, y + 7, 50 * Mathf.Clamp(w.Heat, 0, 1), 4), w.Heat > 0.6f ? Amber : Ours);
            this.Words(new Vector2(x + 77, y), spent ? "must cool" : w.ShotsUntilHot is { } n ? n == 1 ? "1 shot" : $"{n} shots" : Percent(w.Heat), Strong, 15, spent ? Red : w.Heat > 0.6f ? Amber : Ink);
        }
    }
}
