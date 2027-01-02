using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>Bottom middle: what he can do, each with its sign, its name, its key and its price, and a line above it saying what the lit one is.</summary>
public partial class ActionBar : HudPart
{
    internal const float Tall = 74f, Head = 28f;
    private const float Least = 58f, Sign = 32f, Between = 12f;

    protected override bool Wants(HudState s) => s.Actions.Count > 0 && s.Phase is HudPhase.Orders or HudPhase.Busy && s.Turn == HudSide.Ours;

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
        ActionKind.Pace => "H",
        ActionKind.CallIn => "0",
        ActionKind.TakeCore or ActionKind.Use or ActionKind.Door or ActionKind.Window or ActionKind.Leave => "X",
        _ => "",
    };

    /// <summary>What belongs together, for the eye to find it by: shots, the quiet ways, waiting, what is thrown, and what he does with body and hands.</summary>
    private static int Group(ActionKind kind) => KeyOf(kind) switch { "" => 0, "1" or "2" or "3" => 1, "P" or "K" => 2, "4" or "5" => 3, "6" or "7" or "N" => 4, _ => 5 };

    /// <summary>In the order of the keys, whatever order they were given in.</summary>
    private List<ActionView> Ordered()
    {
        static float Rank(ActionKind kind) => KeyOf(kind) switch { "" => -1, "P" => 3.3f, "K" => 3.6f, "N" => 7.5f, "H" => 9.5f, "0" => 10, "X" => 11, var k => k[0] - '0' };
        return State.Actions.OrderBy(a => Rank(a.Kind)).ToList();
    }

    /// <summary>Everything at once in a long row: then each button gives up a little before the row runs into the end of the turn.</summary>
    private float _tight;

    private float WideOf(ActionView a)
    {
        // One width whichever way he stands: a press of its key must not move the row.
        var words = a.Kind is ActionKind.Crouch or ActionKind.Stand ? HudStyle.Width(HudIcons.Short(ActionKind.Stand), Strong, 15) : HudStyle.Width(NameOf(a), Strong, 15);
        return Mathf.Max(Least - 8 * _tight, words + 14 - 4 * _tight);
    }

    private static string Title(string word) => word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word[1..];

    private static string NameOf(ActionView a) => a is { Kind: ActionKind.Pace, Pace: { } pace } ? Title(pace) : a.Word is { } word ? word : HudIcons.Short(a.Kind) + (a.Badge is { } badge ? " ×" + badge.TrimStart('x', '×') : "");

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
        var room = screen.X - BattleHud.Edge - EndTurnButton.W - 14 - (TeamPart.Right(State) + 14);
        _tight = 0;
        var width = WidthOf();
        if (width > room) { _tight = 1; width = WidthOf(); }
        // Middle of the screen, unless it would stand on the squad or on the end of the turn.
        float left = TeamPart.Right(State) + 14, right = screen.X - BattleHud.Edge - EndTurnButton.W - 14 - width;
        var x = Mathf.Max(left, Mathf.Min((screen.X - width) / 2f, right));
        Home = new Rect2(Mathf.Round(x), screen.Y - BattleHud.Edge - Tall - Head, width, Head + Tall);
        Glass.Place(new Rect2(0, Head, width, Tall));
    }

    /// <summary>The line over it is looked through, and a click there is for the ground.</summary>
    public override bool Solid => false;
    public override bool Covers(Vector2 at) => Visible && Wanted && new Rect2(Position + new Vector2(0, Head), Size - new Vector2(0, Head)).HasPoint(at);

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
                DrawRect(new Rect2(x + Between / 2, Head + 10, 1, Tall - 20), Hair);
                x += Between;
            }
            var cell = new Rect2(x, Head, WideOf(action), Tall);
            var selected = action.Id == chosen || (chosen is null && action.Kind == ActionKind.Move);
            var hot = Hot == action.Id || Hud.StanceHeld && action.Kind is ActionKind.Crouch or ActionKind.Stand;
            var refused = action.Refusal is not null;
            if (hot || (selected && told is null)) told = action;
            PaintCell(cell, action, selected, hot, refused);
            var id = action.Id;
            Zone(cell, id, refused ? () => Hud.Refuse(id) : () => Hud.RaiseAction(id));
            x += cell.Size.X;
        }
        if (told is not null && Hud.HeadHot is null) PaintLine(told, Mathf.Min(x, Hud.Cards - 14 - Home.Position.X));
    }

    private void PaintCell(Rect2 cell, ActionView action, bool selected, bool hot, bool refused)
    {
        if (selected || hot) DrawRect(cell.Grow(-1), new Color(1, 1, 1, selected ? 0.11f : 0.06f));
        if (selected) DrawRect(new Rect2(cell.Position.X + 1, cell.End.Y - 3, cell.Size.X - 2, 2), Amber);

        // By the sign first: full when it can be done, warm when it is what he is about to do, and plainly out of it when it cannot.
        var ink = refused ? Faint.Fade(0.42f) : selected ? Amber : Ink;
        var rung = action.Kind == ActionKind.Pace ? Rung(action) : -1;
        if (rung == 2 && !refused) ink = Amber;
        this.Icon(rung < 0 ? HudIcons.Of(action.Kind) : rung == 0 ? "creep" : rung == 1 ? "walk" : "run", new Vector2(cell.GetCenter().X, cell.Position.Y + 19), 27, ink);
        var left = cell.Position + new Vector2(7, Sign);
        this.Words(left + new Vector2(0, 4), NameOf(action), Strong, 15, refused ? Faint.Fade(0.75f) : selected || hot ? Ink : Soft.Lerp(Ink, 0.4f));
        // Seen without pointing at it: what is dangerous must not wait to be asked.
        if (rung >= 0 && refused) this.Icon("lock", new Vector2(cell.End.X - 11, cell.Position.Y + 11), 12, Soft.Fade(0.8f));
        if (action.Danger is not null && !refused) this.Icon("warning", new Vector2(cell.End.X - 11, cell.Position.Y + 11), 12, Amber);
        this.Words(left + new Vector2(0, 22), KeyOf(action.Kind), Strong, 14, refused ? Faint.Fade(0.7f) : Soft);
        // As many strokes as he is fast, where the others have their price.
        if (rung >= 0)
        {
            for (var i = 0; i < 3; i++) DrawRect(new Rect2(cell.End.X - 29 + i * 8, left.Y + 35 - 4 - i * 3, 6, 4 + i * 3), i <= rung ? ink : new Color(1, 1, 1, 0.16f));
            return;
        }
        // A chance is always at somebody: without a target marked on the map it would say nothing.
        if (action.Chance is { } chance && !refused && State.Target is not null) this.WordsRight(new Vector2(cell.End.X - 7, left.Y + 20), Percent(chance), Strong, 15, OfChance(chance));
        else if (action.Cost is { } cost) this.WordsRight(new Vector2(cell.End.X - 7, left.Y + 21), $"{cost}", Body, 14, refused ? Faint.Fade(0.7f) : Soft);
    }

    /// <summary>Which of his paces he has: 0 the slowest, 2 the fastest, and that is the one that is heard.</summary>
    internal static int Rung(ActionView a)
    {
        return a.Pace switch { "sneak" => 0, "run" => 2, _ => 1 };
    }

    /// <summary>Over the row: what the lit one is, what it costs and why it cannot be had.</summary>
    private void PaintLine(ActionView action, float width)
    {
        var name = action.Cost is { } cost ? $"{action.Name}, {cost} AP" : action.Name;
        var rest = action.Refusal ?? action.Detail ?? "";
        var danger = action.Refusal is null ? action.Danger : null;
        var w1 = HudStyle.Width(name, Strong, 16);
        var wd = danger is null ? 0 : 14 + HudStyle.Width(danger, Strong, 15);
        var wp = action.Paces.Sum(p => HudStyle.Width(p, Strong, 15) + 14);
        // No wider than the row: beside it stand the end of the turn and the squad. What is said last is the first to go.
        while (w1 + wp + wd + 12 + HudStyle.Width(rest, Body, 15) > width && rest.TrimEnd('.').LastIndexOf(". ", StringComparison.Ordinal) is > 0 and var stop) rest = rest[..(stop + 1)];
        var w2 = rest.Length > 0 ? 12 + HudStyle.Width(rest, Body, 15) : 0;
        // Beside a danger the detail is the lesser thing, and goes when there is no room for both.
        if (danger is not null && w1 + wp + wd + w2 > 760) w2 = 0;
        var at = new Vector2(Mathf.Round((width - w1 - wp - wd - w2) / 2f), 6);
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
    }
}
