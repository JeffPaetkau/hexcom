using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>Bottom middle: what he can do. One sheet of glass, one cell an action, one line above it saying what the lit one is.</summary>
public partial class ActionBar : HudPart
{
    private const float Cell = 68f, Tall = 64f, Head = 30f, Foot = 20f;

    protected override bool Wants(HudState s) => s.Actions.Count > 0 && s.Phase is HudPhase.Orders or HudPhase.Busy;

    /// <summary>
    /// The key of an action, the same for good whatever else he can do: a hand learns a key and not a place in a row. The thing in
    /// reach comes and goes, so it has a letter and stands last, where it moves nothing.
    /// </summary>
    internal static string KeyOf(ActionKind kind) => kind switch
    {
        ActionKind.SnapShot => "1",
        ActionKind.StandardShot => "2",
        ActionKind.AimedShot or ActionKind.Burst => "3",
        ActionKind.Overwatch => "4",
        ActionKind.Ambush => "5",
        ActionKind.Grenade => "6",
        ActionKind.Smoke => "7",
        ActionKind.Reload or ActionKind.Cool => "8",
        ActionKind.Stand or ActionKind.Crouch => "9",
        ActionKind.CallIn => "0",
        ActionKind.TakeCore or ActionKind.Use or ActionKind.Door or ActionKind.Leave => "X",
        _ => "",
    };

    private static int Group(ActionKind kind) => KeyOf(kind) switch { "" => 0, "1" or "2" or "3" => 1, "4" or "5" => 2, "6" or "7" => 3, "X" => 5, _ => 4 };

    /// <summary>In the order of the keys, whatever order they were given in.</summary>
    private List<ActionView> Ordered()
    {
        static int Rank(ActionKind kind) => KeyOf(kind) switch { "" => -1, "0" => 10, "X" => 11, var k => k[0] - '0' };
        return State.Actions.OrderBy(a => Rank(a.Kind)).ToList();
    }

    private float WidthOf()
    {
        var width = 0f;
        var actions = Ordered();
        for (var i = 0; i < actions.Count; i++)
            width += Cell + (i > 0 && Group(actions[i].Kind) != Group(actions[i - 1].Kind) ? 10 : 0);
        return width;
    }

    public override void Arrange(Vector2 screen)
    {
        var width = WidthOf();
        // Middle of the screen, unless the soldier's panel is in the way.
        var left = Mathf.Max((screen.X - width) / 2f, 20 + 416 + 20);
        Home = new Rect2(Mathf.Round(left), screen.Y - 20 - Foot - Tall - Head, width, Head + Tall + Foot);
        Glass.Place(new Rect2(0, Head, width, Tall));
        Glass.Cut = new Vector4(0, 12, 0, 12);
    }

    public override bool Solid => true;

    protected override void Paint()
    {
        Strength = State.Phase == HudPhase.Busy ? 0.45f : 1f;
        var x = 0f;
        ActionView? told = null;
        var chosen = State.Selected;
        var actions = Ordered();
        for (var i = 0; i < actions.Count; i++)
        {
            var action = actions[i];
            if (i > 0 && Group(action.Kind) != Group(actions[i - 1].Kind))
            {
                DrawLine(new Vector2(x + 5, Head + 12), new Vector2(x + 5, Head + Tall - 12), Hair, 1);
                x += 10;
            }
            var cell = new Rect2(x, Head, Cell, Tall);
            var selected = action.Id == chosen || (chosen is null && action.Kind == ActionKind.Move);
            var hot = Hot == action.Id;
            var refused = action.Refusal is not null;
            if (hot || (selected && told is null)) told = action;
            PaintCell(cell, action, i == 0, i == actions.Count - 1, selected, hot, refused);
            var id = action.Id;
            Zone(cell, id, refused ? () => Hud.Refuse(id) : () => Hud.RaiseAction(id));
            x += Cell;
        }
        if (Hot is { } over) foreach (var action in State.Actions) if (action.Id == over) told = action;
        if (told is not null) PaintLine(told, x);
    }

    private void PaintCell(Rect2 cell, ActionView action, bool first, bool last, bool selected, bool hot, bool refused)
    {
        var colour = refused ? Faint.Fade(0.6f) : selected ? Cyan : hot ? Ink : Soft;
        if (selected)
        {
            this.Fill(Cut(cell.Grow(-1), 0, last ? 12 : 0, 0, first ? 12 : 0), Cyan.Fade(0.15f));
            DrawRect(new Rect2(cell.Position.X + 2, cell.Position.Y, cell.Size.X - 4, 2), Cyan);
        }
        else if (hot) this.Fill(Cut(cell.Grow(-1), 0, last ? 12 : 0, 0, first ? 12 : 0), new Color(1, 1, 1, 0.07f));

        this.Words(cell.Position + new Vector2(7, 5), KeyOf(action.Kind), Strong, 13, refused ? Faint.Fade(0.5f) : selected ? Cyan : Faint);
        this.Icon(HudIcons.Of(action.Kind), cell.Position + new Vector2(Cell / 2f, 29), 29, colour);
        // The name is always there: an icon is only quick for somebody who already knows it.
        this.WordsMid(cell.Position + new Vector2(Cell / 2f, 47), HudIcons.Short(action.Kind), Strong, 13, refused ? Faint.Fade(0.6f) : selected ? Cyan : Soft);
        if (action.Cost is { } cost)
            this.WordsRight(cell.Position + new Vector2(Cell - 7, 5), $"{cost}", Strong, 14, refused ? Faint.Fade(0.6f) : selected ? Cyan : Ink);
        if (action.Badge is { } badge) this.WordsRight(cell.Position + new Vector2(Cell - 7, 30), "×" + badge, Strong, 13, colour);
        // Seen without pointing at it: what is dangerous must not wait to be asked.
        if (action.Danger is not null && !refused) this.Icon("warning", cell.Position + new Vector2(13, 31), 14, Amber);
        // A chance is always at somebody: without a target marked on the map it would say nothing.
        if (action.Chance is { } chance && !refused && State.Target is not null)
        {
            var words = Percent(chance);
            var tint = OfChance(chance);
            this.WordsMid(new Vector2(cell.GetCenter().X, cell.End.Y + 3), words, Strong, 16, new Color(Dark, 0.7f));
            this.WordsOver(new Vector2(cell.GetCenter().X - HudStyle.Width(words, Strong, 16) / 2f, cell.End.Y + 3), words, Strong, 16, tint);
        }
    }

    private void PaintLine(ActionView action, float width)
    {
        var name = action.Cost is { } cost ? $"{action.Name} · {cost} AP" : action.Name;
        var rest = action.Refusal ?? action.Detail ?? "";
        var danger = action.Refusal is null ? action.Danger : null;
        var w1 = HudStyle.Width(name, Strong, 18);
        var wd = danger is null ? 0 : 34 + HudStyle.Width(danger, Strong, 16);
        var w2 = rest.Length > 0 ? 12 + HudStyle.Width(rest, Body, 16) : 0;
        // Beside a danger the detail is the lesser thing, and goes when there is no room for both.
        if (danger is not null && w1 + wd + w2 > 760) w2 = 0;
        var at = new Vector2(Mathf.Round((width - w1 - wd - w2) / 2f), 6);
        // A shade behind the words that fades out at both ends, so that they read over anything without a box.
        this.Shade(new Rect2(at.X - 80, -8, w1 + wd + w2 + 160, Head + 12), 0.8f);
        this.Words(at, name, Strong, 18, action.Refusal is null ? Ink : Soft);
        if (danger is not null)
        {
            this.Icon("warning", at + new Vector2(w1 + 21, 10), 16, Amber);
            this.Words(at + new Vector2(w1 + 34, 1), danger, Strong, 16, Amber);
        }
        if (w2 > 0) this.Words(at + new Vector2(w1 + wd + 12, 1), rest, Body, 16, action.Refusal is null ? Soft : Amber);
    }
}

/// <summary>Bottom right: the end of the turn, on its own key and away from everything else.</summary>
public partial class EndTurnButton : HudPart
{
    private const float Plain = 206f, H = 62f, Band = 24f;

    /// <summary>It grows upwards for a danger, so that the words to press stay where they were; what stands above it asks how tall it is.</summary>
    internal static float TallOf(HudState s) => H + (s.EndTurnDanger is null ? 0 : Band);

    public EndTurnButton() => Slide = new Vector2(20, 0);

    protected override bool Wants(HudState s) => s.Phase is HudPhase.Orders or HudPhase.Busy && s.Soldier is not null;

    public override void Arrange(Vector2 screen)
    {
        var wide = State.EndTurnDanger is { } danger ? Mathf.Clamp(HudStyle.Width(danger, Strong, 15) + 50, Plain, 300) : Plain;
        var tall = TallOf(State);
        Home = new Rect2(screen.X - 20 - wide, screen.Y - 20 - tall, wide, tall);
        Glass.Place(new Rect2(0, 0, wide, tall));
        Glass.Cut = new Vector4(12, 0, 12, 0);
        Glass.Edge = Hot is null ? new Color(0.6f, 0.85f, 0.95f, 0.3f) : Cyan.Fade(0.9f);
        Glass.Tint = Hot is null ? new Color(0.02f, 0.045f, 0.06f, 0.8f) : new Color(0.03f, 0.13f, 0.17f, 0.88f);
    }

    protected override void Paint()
    {
        Strength = State.Phase == HudPhase.Busy ? 0.45f : 1f;
        var (w, top) = (Home.Size.X, 0f);
        if (State.EndTurnDanger is { } danger)
        {
            this.Fill(Cut(new Rect2(0, 0, w, Band), 12, 0, 0, 0), Amber.Fade(0.2f));
            DrawRect(new Rect2(0, Band - 1, w, 1), Amber.Fade(0.6f));
            this.Icon("warning", new Vector2(24, Band / 2f), 15, Amber);
            this.Words(new Vector2(36, 4), Fit(danger, Strong, 15, w - 46), Strong, 15, Amber);
            top = Band;
        }
        var spent = State.Soldier is { } s && s.Ap < s.ApPerStride;
        this.Words(new Vector2(18, top + (State.EndTurnBanks is null ? 22 : 12)), "END TURN", Title, 19, spent || Hot is not null ? Cyan : Ink);
        this.Key(new Vector2(w - 18 - KeyWidth("BKSP", 20), top + 12), "BKSP", Soft, 20);
        if (State.EndTurnBanks is { } bank)
        {
            this.Icon("bank", new Vector2(25, top + 45), 14, bank > 0 ? Soft : Faint);
            this.Words(new Vector2(37, top + 37), (State.EndTurnKeepsWhat ?? (State.EndTurnKeeps ? "overwatch" : null)) is { } what ? $"{what} goes on, {bank} saved" : bank > 0 ? $"{bank} saved for reactions" : "nothing saved for reactions", Body, 14, bank > 0 ? Soft : Faint);
        }
        Zone(new Rect2(Vector2.Zero, Home.Size), "end", () => Hud.RaiseEndTurn());
    }
}
