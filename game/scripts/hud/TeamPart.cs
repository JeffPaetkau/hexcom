using System.Collections.Generic;
using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>
/// Lower left: the four of ours side by side, each with his face, health, points and how he stands. The chosen one is wider and says what he carries. A click
/// chooses; whoever grows under the pointer grows round it, so that the second click of a double one finds him as well.
/// </summary>
public partial class TeamPart : HudPart
{
    internal const float H = 106f;
    private const float Small = 62f, Large = 224f;

    /// <summary>How far to the right it reaches, for the row of orders.</summary>
    internal static float Right(HudState s) => BattleHud.Edge + Wide(s);

    private static float Wide(HudState s) => s.Team.Count * Small + (s.Team.Any(m => m.Id == s.Chosen) ? Large - Small : 0);

    private readonly Dictionary<string, Eased> _points = new();

    public TeamPart() => Slide = new Vector2(-24, 0);

    // It stays in their turn, for that is when it changes, and goes for the question alone.
    protected override bool Wants(HudState s) => s.Team.Count > 0;

    public override void Arrange(Vector2 screen)
    {
        Home = new Rect2(BattleHud.Edge, screen.Y - BattleHud.Edge - H, Wide(State), H);
        Glass.Place(new Rect2(Vector2.Zero, Home.Size));
    }

    protected override bool Animate(float delta)
    {
        var moving = false;
        foreach (var m in State.Team)
        {
            var points = _points.TryGetValue(m.Id, out var known) ? known : new Eased { Value = m.Ap };
            points.Goal = m.Ap;
            moving |= points.Step(delta);
            _points[m.Id] = points;
        }
        return moving;
    }

    public override void Settle()
    {
        foreach (var m in State.Team) _points[m.Id] = new Eased { Value = m.Ap, Goal = m.Ap };
        base.Settle();
    }

    protected override void Paint()
    {
        Strength = State.Turn == HudSide.Theirs ? 0.8f : 1f;
        var x = 0f;
        for (var i = 0; i < State.Team.Count; i++)
        {
            var m = State.Team[i];
            var chosen = m.Id == State.Chosen;
            var cell = new Rect2(x, 0, chosen ? Large : Small, H);
            if (i > 0) DrawRect(new Rect2(x, 6, 1, H - 12), Hair);
            var hot = Hot == m.Id || Hud.OwnHot == m.Id;
            if (chosen || hot) DrawRect(cell.Grow(-1), new Color(1, 1, 1, chosen ? 0.09f : 0.05f));
            if (chosen) DrawRect(new Rect2(x + 1, 0, cell.Size.X - 2, 2.5f), Ours);
            if (chosen) PaintLarge(m, i, cell); else PaintSmall(m, i, cell);
            var id = m.Id;
            Zone(cell, id, m.Down || m.Away ? null : () => Hud.RaiseOwn(id));
            x += cell.Size.X;
        }

        // Over the strip: of the one pointed at, else of the chosen one. First who has half an eye on him.
        var told = State.Team.FirstOrDefault(m => Hot == m.Id || Hud.OwnHot == m.Id) ?? State.Team.FirstOrDefault(m => m.Id == State.Chosen);
        if (told is null || told.Down || told.Away) return;
        var up = -26f;
        if (told.Note is { } note && told.Id == State.Chosen) Over(note, Amber);
        if (!told.Seen && told.HalfSeen is { } half) Over(half, Yellow);

        void Over(string words, Color colour)
        {
            this.Shade(new Rect2(-30, up - 6, HudStyle.Width(words, Strong, 15) + 90, 28), 0.7f);
            this.WordsOver(new Vector2(2, up), words, Strong, 15, colour);
            up -= 21;
        }
    }

    private bool Tired(MemberView m) => !m.CanAct && State.Turn == HudSide.Ours;

    private void PaintFace(MemberView m, int index, Rect2 at)
    {
        var gone = m.Down || m.Away;
        Portrait(at, m.Portrait, m.Role, gone ? 0.3f : Tired(m) ? 0.5f : 1f, true);
        if (m.Down) this.Cross(at.GetCenter(), 13, Red, 2.5f);
        // The key in the corner, on a ground of its own: it has to read on any face.
        var key = $"F{index + 1}";
        DrawRect(new Rect2(at.Position, HudStyle.Width(key, Body, 13) + 7, 16), new Color(Dark, 0.72f));
        this.Words(at.Position + new Vector2(3, 1), key, Body, 13, Soft);
        if (gone) return;
        var y = at.Position.Y + 9;
        foreach (var (icon, colour) in Signs(m))
        {
            DrawRect(new Rect2(at.End.X - 18, y - 9, 18, 18), new Color(Dark, 0.72f));
            this.Icon(icon, new Vector2(at.End.X - 9, y), 13, colour);
            y += 18;
        }
    }

    private static IEnumerable<(string Icon, Color Colour)> Signs(MemberView m)
    {
        yield return m.Seen ? ("eye", Red) : m.HalfSeen is not null ? ("eye", Yellow) : ("eye-closed", Ours);
        if (m.Holds != Hold.None) yield return (m.Holds == Hold.Ambush ? "ambush" : "overwatch", Ink);
        if (m.Holds != Hold.None && m.WithPistol) yield return ("pistol", Ink);
        if (m.Core) yield return ("core", Gold);
    }

    private Color Health(MemberView m) => (float)m.Hp / Mathf.Max(m.HpMax, 1) is var share && share > 0.6f ? Ink : OfHealth(share);

    private void Points(MemberView m, Rect2 at, bool preview)
    {
        var shown = _points.TryGetValue(m.Id, out var p) ? p.Value : m.Ap;
        var most = Mathf.Max(m.ApMax, 1f);
        DrawRect(at, new Color(1, 1, 1, 0.1f));
        DrawRect(new Rect2(at.Position, at.Size.X * Mathf.Clamp(shown / most, 0, 1), at.Size.Y), Ours.Fade(Tired(m) ? 0.5f : 1f));
        if (!preview || State.Preview is not { Spend: > 0 } cost) return;
        // What the order under the pointer would take.
        var from = Mathf.Max(0, m.Ap - cost.Spend) / most;
        DrawRect(new Rect2(at.Position.X + at.Size.X * from, at.Position.Y, at.Size.X * (m.Ap / most - from), at.Size.Y), cost.Spend > m.Ap ? Red : Amber);
    }

    private void PaintSmall(MemberView m, int index, Rect2 cell)
    {
        var x = cell.Position.X;
        PaintFace(m, index, new Rect2(x + 4, 5, Small - 8, 60));
        this.WordsMid(new Vector2(cell.GetCenter().X, 67), Fit(m.Name, Strong, 14, Small - 6), Strong, 14, m.Down || m.Away ? Faint : Ink);
        if (m.Down || m.Away) { this.WordsMid(new Vector2(cell.GetCenter().X, 84), m.Down ? "down" : "out", Body, 14, m.Down ? Red : Soft); return; }
        TagLayer.Pips(this, new Rect2(x + 5, 87, Small - 10, 5), m.Hp, m.HpMax, Health(m));
        Points(m, new Rect2(x + 4, 96, Small - 8, 5), false);
    }

    private void PaintLarge(MemberView m, int index, Rect2 cell)
    {
        const float face = 88f;
        PaintFace(m, index, new Rect2(cell.Position.X + 4, 6, face - 8, H - 11));
        var x = cell.Position.X + face + 3;
        var wide = Large - face - 11;
        this.Words(new Vector2(x, 5), Fit(m.Name, Strong, 18, wide), Strong, 18, Ink);
        var held = m.Holds switch { Hold.Ambush => "ambush", Hold.Overwatch => "overwatch", _ => "" };
        if (held == "" && m.Core) held = "has the core";
        // Its sign is on his picture: the word is there where the name leaves room for it, and never in half.
        if (held != "" && HudStyle.Width(held, Body, 14) < wide - HudStyle.Width(m.Name, Strong, 18) - 8) this.WordsRight(new Vector2(x + wide, 8), held, Body, 14, m.Core && m.Holds == Hold.None ? Gold : Soft);

        const float figures = 30f;
        TagLayer.Pips(this, new Rect2(x + 1, 32, wide - figures, 7), m.Hp, m.HpMax, Health(m));
        this.WordsRight(new Vector2(x + wide, 27), $"{m.Hp}", Strong, 16, Health(m));
        Points(m, new Rect2(x, 49, wide - figures, 9), true);
        var spend = State.Preview is { Spend: > 0 } cost ? cost.Spend : 0;
        this.WordsRight(new Vector2(x + wide, 45), $"{m.Ap - spend}", Strong, 16, spend > m.Ap ? Red : spend > 0 ? Amber : Ink);

        // What he shoots with, then what he throws: a sign and how many, and nothing for what he was never given.
        var at = x;
        if (m.Weapon is { } gun) at += Loaded("kinetic", gun, at) + 12;
        if (m.Pistol is { } second) Loaded("pistol", second, at);
        at = x;
        foreach (var (icon, count) in new[] { ("grenade", m.Grenades), ("smoke", m.Smokes), ("gas", m.Gases) })
        {
            if (count is not { } n) continue;
            var ink = n > 0 ? Ink : Faint.Fade(0.6f);
            this.Icon(icon, new Vector2(at + 7, 93), 14, ink);
            at += 18 + this.Words(new Vector2(at + 17, 85), $"{n}", Strong, 15, ink) + 14;
        }
    }

    /// <summary>Rounds in it over what it holds, and the magazines besides. Returns how wide it was.</summary>
    private float Loaded(string icon, WeaponView gun, float x)
    {
        var low = gun.Family == WeaponFamily.Kinetic && gun.Rounds * 4 <= gun.Magazine;
        this.Icon(icon, new Vector2(x + 7, 74), 14, Soft);
        var said = gun.Family == WeaponFamily.Energy ? gun.ShotsUntilHot is { } left ? $"{left}" : $"{Mathf.RoundToInt(gun.Heat * 100)}% hot" : $"{gun.Rounds}";
        var wide = 17 + this.Words(new Vector2(x + 17, 66), said, Strong, 15, low ? Amber : Ink);
        if (gun.Family == WeaponFamily.Kinetic && gun.Spare is { } spare) wide += 3 + this.Words(new Vector2(x + wide + 3, 67), $"+{spare}", Body, 14, Faint);
        return wide;
    }
}
