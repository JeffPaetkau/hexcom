using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>Bottom middle: what he can do, each with its sign, its name, its key and its price, and a line above it saying what the lit one is.</summary>
public partial class ActionBar : HudPart
{
    /// <summary>On the slate: what a cell is wide at the least, and the room over the instrument for the line about the one that is lit.</summary>
    private const float Cell = 66f, Over = 34f;

    private const float Least = 64f, Sign = 28f, Tall = 40f + Sign, Head = 28f, Foot = 0f, Between = 18f;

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
        ActionKind.Pistol => "P",
        ActionKind.Knife => "K",
        ActionKind.Overwatch => "4",
        ActionKind.Ambush => "5",
        ActionKind.Grenade => "6",
        ActionKind.Smoke => "7",
        ActionKind.Gas => "N",
        ActionKind.Reload or ActionKind.Cool => "8",
        ActionKind.Stand or ActionKind.Crouch => "9",
        ActionKind.CallIn => "0",
        ActionKind.TakeCore or ActionKind.Use or ActionKind.Door or ActionKind.Leave => "X",
        _ => "",
    };

    /// <summary>What belongs together, for the eye to find it by: shots, the quiet ways, waiting, what is thrown, and what he does with body and hands.</summary>
    private static int Group(ActionKind kind) => KeyOf(kind) switch { "" => 0, "1" or "2" or "3" => 1, "P" or "K" => 2, "4" or "5" => 3, "6" or "7" or "N" => 4, _ => 5 };

    /// <summary>In the order of the keys, whatever order they were given in.</summary>
    private List<ActionView> Ordered()
    {
        static float Rank(ActionKind kind) => KeyOf(kind) switch { "" => -1, "P" => 3.3f, "K" => 3.6f, "N" => 7.5f, "0" => 10, "X" => 11, var k => k[0] - '0' };
        return State.Actions.OrderBy(a => Rank(a.Kind)).ToList();
    }

    private static float WideOf(ActionView a) => Mathf.Max(Least, HudStyle.Width(NameOf(a), Strong, 15) + 20);

    private static string NameOf(ActionView a) => HudIcons.Short(a.Kind) + (a.Badge is { } badge ? " ×" + badge.TrimStart('x', '×') : "");

    private float WidthOf()
    {
        var width = 0f;
        var actions = Ordered();
        for (var i = 0; i < actions.Count; i++)
            width += WideOf(actions[i]) + (i > 0 && Group(actions[i].Kind) != Group(actions[i - 1].Kind) ? Between : 0);
        return width;
    }

    public override void Arrange(Vector2 screen)
    {
        Glass.Visible = !Slate;
        if (Slate)
        {
            const float from = SoldierPanel.Broad, to = EndTurnButton.Broad;
            Home = new Rect2(from, screen.Y - SlateFoot.Tall - Over, screen.X - from - to, Over + SlateFoot.Tall);
            return;
        }
        var width = WidthOf();
        // Middle of the screen, unless the soldier's panel is in the way.
        var left = Mathf.Max((screen.X - width) / 2f, 20 + SoldierPanel.W + 20);
        Home = new Rect2(Mathf.Round(left), screen.Y - 20 - Foot - Tall - Head, width, Head + Tall + Foot);
        Glass.Place(new Rect2(0, Head, width, Tall));
    }

    /// <summary>The middle of the cells, from where the part stands.</summary>
    internal Vector2 Cells => Slate ? new Vector2(Home.Size.X / 2, Over + SlateFoot.Tall / 2 - 4) : new Vector2(Home.Size.X / 2, Head + Tall / 2);

    /// <summary>While the mouse looks there is no pointer and the row belongs to the keyboard: the key has the place of the sign, and the sign that of the key.</summary>
    private bool ByKey => Hud.Caught;

    private const string Way = "Alt: pointer";

    /// <summary>How the pointer is had, at the end of the row over it, or above the line about the lit one where that needs the room.</summary>
    private void PaintWay(float width, float taken)
    {
        if (!ByKey) return;
        var wide = HudStyle.Width(Way, Body, 14);
        // On the slate the small map stands over the right end.
        var at = new Vector2(Slate ? 4 : width - wide - 4, taken > width - wide - 24 ? -16 : 8);
        this.Shade(new Rect2(at.X - 24, at.Y - 4, wide + 48, 24), 0.7f);
        this.Words(at, Way, Body, 14, Soft);
    }

    // The instrument itself takes the clicks that miss.
    public override bool Solid => !Slate;

    private static float SlateWide(ActionView a) => Mathf.Max(Cell, HudStyle.Width(NameOf(a), Strong, 15) + 14);

    /// <summary>The same row on the instrument: the sign, the name, the price or the chance, and the key in the corner.</summary>
    private void PaintSlate()
    {
        const float top = Over + 14;
        var actions = Ordered();
        bool Apart(int i) => i > 0 && Group(actions[i].Kind) != Group(actions[i - 1].Kind);
        // As wide as the row lets them be: with everything in it there is little to spare.
        var gap = Mathf.Clamp((Home.Size.X - 16 - actions.Sum(SlateWide)) / Mathf.Max(1, Enumerable.Range(0, actions.Count).Count(Apart)), 6, 26);
        float Before(int i) => Apart(i) ? gap : 0;
        var all = actions.Select((a, i) => SlateWide(a) + Before(i)).Sum();
        var x = Mathf.Round((Home.Size.X - all) / 2);
        ActionView? told = null;
        for (var i = 0; i < actions.Count; i++)
        {
            var a = actions[i];
            x += Before(i);
            if (Apart(i)) DrawRect(new Rect2(Mathf.Round(x - gap / 2), top + 4, 1, 48), Hair);
            var cell = new Rect2(x, Over + 2, SlateWide(a), SlateFoot.Tall - 6);
            var (selected, hot, refused) = (a.Id == State.Selected || (State.Selected is null && a.Kind == ActionKind.Move), Hot == a.Id, a.Refusal is not null);
            if (hot || (selected && told is null)) told = a;
            var ink = refused ? Faint.Fade(0.5f) : selected ? Amber : Ink;
            if (hot) DrawRect(cell.GrowIndividual(-1, 0, -1, 0), Ours.Fade(0.09f));
            if (selected) DrawRect(new Rect2(x + 4, Over - 1, cell.Size.X - 8, 2.6f), Amber);
            var mid = cell.GetCenter().X;
            if (ByKey) this.WordsMid(new Vector2(mid, top + 1), KeyOf(a.Kind), Strong, 30, ink);
            else this.Icon(HudIcons.Of(a.Kind), new Vector2(mid, top + 17), 27, ink);
            this.WordsMid(new Vector2(mid, top + 37), NameOf(a), Strong, 15, refused ? Faint.Fade(0.75f) : selected ? Amber : hot ? Ink : Ink.Lerp(Soft, 0.5f));
            if (a.Chance is { } chance && !refused && State.Target is not null) this.WordsMid(new Vector2(mid, top + 57), Percent(chance), Strong, 15, OfChance(chance));
            else if (a.Cost is { } cost) this.WordsMid(new Vector2(mid, top + 57), $"{cost}", Body, 15, refused ? Faint.Fade(0.6f) : Soft);
            if (ByKey) this.Icon(HudIcons.Of(a.Kind), new Vector2(x + 12, top + 3), 15, Faint.Fade(refused ? 0.6f : 1));
            else this.Words(new Vector2(x + 5, top - 5), KeyOf(a.Kind), Body, 14, Faint.Fade(refused ? 0.7f : 1));
            if (a.Danger is not null && !refused) this.Icon("warning", new Vector2(cell.End.X - 10, top + 3), 13, Amber);
            var id = a.Id;
            Zone(cell, id, refused ? () => Hud.Refuse(id) : () => Hud.RaiseAction(id));
            x += cell.Size.X;
        }
        PaintWay(Home.Size.X, told is null ? 0 : PaintLine(told, Home.Size.X));
    }

    protected override void Paint()
    {
        Strength = State.Phase == HudPhase.Busy ? 0.45f : 1f;
        if (Slate) { PaintSlate(); return; }
        var x = 0f;
        ActionView? told = null;
        var chosen = State.Selected;
        var actions = Ordered();
        for (var i = 0; i < actions.Count; i++)
        {
            var action = actions[i];
            if (i > 0 && Group(action.Kind) != Group(actions[i - 1].Kind))
            {
                DrawRect(new Rect2(x + Between / 2, Head + 10, 1, Tall - 20), Hair);
                x += Between;
            }
            var cell = new Rect2(x, Head, WideOf(action), Tall);
            var selected = action.Id == chosen || (chosen is null && action.Kind == ActionKind.Move);
            var hot = Hot == action.Id;
            var refused = action.Refusal is not null;
            if (hot || (selected && told is null)) told = action;
            PaintCell(cell, action, selected, hot, refused);
            var id = action.Id;
            Zone(cell, id, refused ? () => Hud.Refuse(id) : () => Hud.RaiseAction(id));
            x += cell.Size.X;
        }
        if (Hot is { } over) foreach (var action in State.Actions) if (action.Id == over) told = action;
        PaintWay(x, told is null ? 0 : PaintLine(told, x));
    }

    private void PaintCell(Rect2 cell, ActionView action, bool selected, bool hot, bool refused)
    {
        if (selected || hot) DrawRect(cell.Grow(-1), new Color(1, 1, 1, selected ? 0.11f : 0.06f));
        if (selected) DrawRect(new Rect2(cell.Position.X + 1, cell.End.Y - 3, cell.Size.X - 2, 2), Amber);

        // By the sign first: full when it can be done, warm when it is what he is about to do, and plainly out of it when it cannot.
        var ink = refused ? Faint.Fade(0.42f) : selected ? Amber : Ink;
        if (ByKey) this.WordsMid(new Vector2(cell.GetCenter().X, cell.Position.Y + 2), KeyOf(action.Kind), Strong, 28, ink);
        else this.Icon(HudIcons.Of(action.Kind), new Vector2(cell.GetCenter().X, cell.Position.Y + 18), 25, ink);
        var left = cell.Position + new Vector2(10, Sign);
        this.Words(left + new Vector2(0, 4), NameOf(action), Strong, 15, refused ? Faint.Fade(0.75f) : selected || hot ? Ink : Soft.Lerp(Ink, 0.4f));
        // Seen without pointing at it: what is dangerous must not wait to be asked.
        if (action.Danger is not null && !refused) this.Icon("warning", new Vector2(cell.End.X - 11, cell.Position.Y + 11), 12, Amber);
        if (ByKey) this.Icon(HudIcons.Of(action.Kind), left + new Vector2(7, 30), 15, Faint.Fade(refused ? 0.6f : 1f));
        else this.Words(left + new Vector2(0, 21), KeyOf(action.Kind), Body, 14, Faint.Fade(refused ? 0.7f : 1f));
        // A chance is always at somebody: without a target marked on the map it would say nothing.
        if (action.Chance is { } chance && !refused && State.Target is not null) this.WordsRight(new Vector2(cell.End.X - 10, left.Y + 20), Percent(chance), Strong, 15, OfChance(chance));
        else if (action.Cost is { } cost) this.WordsRight(new Vector2(cell.End.X - 10, left.Y + 21), $"{cost}", Body, 14, refused ? Faint.Fade(0.7f) : Soft);
    }

    /// <summary>Says how far to the right it goes.</summary>
    private float PaintLine(ActionView action, float width)
    {
        var name = action.Cost is { } cost ? $"{action.Name}, {cost} AP" : action.Name;
        var rest = action.Refusal ?? action.Detail ?? "";
        var danger = action.Refusal is null ? action.Danger : null;
        var w1 = HudStyle.Width(name, Strong, 16);
        var wd = danger is null ? 0 : 14 + HudStyle.Width(danger, Strong, 15);
        var w2 = rest.Length > 0 ? 12 + HudStyle.Width(rest, Body, 15) : 0;
        var wp = action.Paces.Sum(p => HudStyle.Width(p, Strong, 15) + 14);
        // Beside a danger the detail is the lesser thing, and goes when there is no room for both.
        if (danger is not null && w1 + wp + wd + w2 > 760) w2 = 0;
        var at = new Vector2(Mathf.Round((width - w1 - wp - wd - w2) / 2f), 6);
        var end = at.X + w1 + wp + wd + w2;
        // A shade behind the words that fades out at both ends, so that they read over anything without a box.
        this.Shade(new Rect2(at.X - 80, -8, w1 + wp + wd + w2 + 160, Head + 12), 0.8f);
        this.Words(at, name, Strong, 16, action.Refusal is null ? Ink : Soft);
        foreach (var pace in action.Paces)
        {
            var (from, wide, on) = (at.X + w1 + 14, HudStyle.Width(pace, Strong, 15), pace == action.Pace);
            this.Words(new Vector2(from, at.Y + 1), pace, Strong, 15, on ? Amber : Faint);
            if (on) DrawRect(new Rect2(from, at.Y + 20, wide, 1.6f), Amber);
            w1 += wide + 14;
        }
        if (danger is not null)
        {
            this.Words(at + new Vector2(w1 + 14, 1), danger, Strong, 15, Amber);
        }
        if (w2 > 0) this.Words(at + new Vector2(w1 + wd + 12, 1), rest, Body, 15, action.Refusal is null ? Soft : Amber);
        return end;
    }
}

/// <summary>Bottom right: the end of the turn, on its own key and away from everything else.</summary>
public partial class EndTurnButton : HudPart
{
    private const float Plain = 172f, H = 48f, Band = 24f;

    /// <summary>What it has of the slate's instrument.</summary>
    internal const float Broad = 150f;

    /// <summary>It grows upwards for a danger, so that the words to press stay where they were; what stands above it asks how tall it is.</summary>
    internal static float TallOf(HudState s) => Slate ? SlateFoot.Tall - 20 : H + (s.EndTurnDanger is null ? 0 : Band);

    public EndTurnButton() => Slide = new Vector2(20, 0);

    protected override bool Wants(HudState s) => s.Phase is HudPhase.Orders or HudPhase.Busy && s.Soldier is not null;

    private string? Kept() => State.EndTurnBanks is not { } bank ? null
        : (State.EndTurnKeepsWhat ?? (State.EndTurnKeeps ? "overwatch" : null)) is { } what ? $"{what} goes on, {bank} saved" : bank > 0 ? $"{bank} saved for reactions" : "nothing saved for reactions";

    public override bool Solid => !Slate;

    private void PaintSlate()
    {
        var tall = Home.Size.Y;
        if (Hot is not null) DrawRect(new Rect2(1, 2, Broad - 1, tall - 6), Ours.Fade(0.09f));
        DrawRect(new Rect2(0, 14, 1, tall - 28), Hair);
        // The key and the words change places as on the bar.
        this.Words(new Vector2(16, Hud.Caught ? 9 : 14), Hud.Caught ? "Bksp" : "End turn", Strong, Hud.Caught ? 26 : 19, Ink);
        this.Words(new Vector2(16, 82), Hud.Caught ? "End turn" : "Bksp", Hud.Caught ? Strong : Body, Hud.Caught ? 15 : 14, Hud.Caught ? Soft : Faint);
        var y = 38f;
        if (State.EndTurnDanger is { } danger) foreach (var line in Break(danger, Strong, 15, Broad - 22)) { this.Words(new Vector2(16, y), line, Strong, 15, Amber); y += 17; }
        if (Kept() is { } kept)
            foreach (var line in Break(kept, Body, 15, Broad - 22)) { if (y < 72) this.Words(new Vector2(16, y), line, Body, 15, State.EndTurnBanks > 0 ? Ours : Faint); y += 18; }
        Zone(new Rect2(Vector2.Zero, Home.Size), "end", () => Hud.RaiseEndTurn());
    }

    public override void Arrange(Vector2 screen)
    {
        Glass.Visible = !Slate;
        if (Slate) { Home = new Rect2(screen.X - Broad, screen.Y - SlateFoot.Tall, Broad, SlateFoot.Tall); return; }
        var wide = Mathf.Clamp(Mathf.Max(HudStyle.Width(State.EndTurnDanger ?? "", Strong, 15), HudStyle.Width(Kept() ?? "", Body, 14)) + 28, Plain, 300);
        var tall = TallOf(State);
        Home = new Rect2(screen.X - 20 - wide, screen.Y - 20 - tall, wide, tall);
        Glass.Place(new Rect2(0, 0, wide, tall));
        Glass.Edge = Hot is null ? Hair : Soft;
    }

    protected override void Paint()
    {
        Strength = State.Phase == HudPhase.Busy && !Hud.EndWished ? 0.45f : 1f;
        if (Slate) { PaintSlate(); return; }
        var (w, top) = (Home.Size.X, 0f);
        if (State.EndTurnDanger is { } danger)
        {
            this.Words(new Vector2(14, 5), Fit(danger, Strong, 15, w - 28), Strong, 15, Amber);
            DrawRect(new Rect2(0, Band, w, 1), Hair);
            top = Band;
        }
        if (Hud.Caught)
        {
            this.Words(new Vector2(14, top + (Kept() is null ? 10 : 1)), "Bksp", Strong, 25, Ink);
            this.WordsRight(new Vector2(w - 14, top + 9), "End turn", Strong, 15, Soft);
        }
        else
        {
            this.Words(new Vector2(14, top + (Kept() is null ? 15 : 7)), "End turn", Strong, 17, Ink);
            this.WordsRight(new Vector2(w - 14, top + 10), "Bksp", Body, 14, Faint);
        }
        if (Kept() is { } kept) this.Words(new Vector2(14, top + 27), kept, Body, 14, State.EndTurnBanks > 0 ? Soft : Faint);
        Zone(new Rect2(Vector2.Zero, Home.Size), "end", () => Hud.RaiseEndTurn());
    }
}
