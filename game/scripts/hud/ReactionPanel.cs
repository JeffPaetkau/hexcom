using System.Collections.Generic;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>
/// The held moment, as small as it can be asked: who of ours may do something and what the other is at, then one button for each answer. What comes of the one
/// that is meant stands under them, and where he will be by then is marked on the ground. The picture is of the two men, and not of this.
/// </summary>
public partial class ReactionPanel : HudPart
{
    private const float Top = 34f, Tall = 50f, Under = 28f, Pad = 12f, Gap = 6f, Least = 112f;
    private ReactionView? _shown;

    public ReactionPanel() => Slide = new Vector2(0, 30);

    protected override bool Wants(HudState s)
    {
        if (s.Reaction is null || s.Phase != HudPhase.Reaction) return false;
        _shown = s.Reaction;
        return true;
    }

    private static string NameOf(ReactionOption o) => o.Kind is ActionKind.SnapShot or ActionKind.StandardShot or ActionKind.AimedShot ? HudIcons.Short(o.Kind) : o.Name;

    private static float WideOf(ReactionOption o) => Mathf.Max(Least, 34 + HudStyle.Width(NameOf(o), Strong, 17) + (o.Chance is null ? 0 : 52) + 14);

    private const float Holds = 124f;

    public override void Arrange(Vector2 screen)
    {
        if (_shown is not { } r) return;
        var width = 2 * Pad + Holds;
        foreach (var o in r.Options) width += WideOf(o) + Gap;
        width = Mathf.Max(width, 2 * Pad + 30 + HudStyle.Width(r.ReactorName + r.Why + r.MoverName + r.MoverDoing, Strong, 17) + (r.OneShot ? 70 : 0));
        const float height = Top + Tall + Under;
        Home = new Rect2(Mathf.Round(Mathf.Max((screen.X - width) / 2, TeamPart.Right(State) + 14)), screen.Y - BattleHud.Edge - height, width, height);
        Glass.Place(new Rect2(0, 0, width, height));
    }

    protected override void Paint()
    {
        if (_shown is not { } r) return;
        var x = Pad + this.Words(new Vector2(Pad, 8), r.ReactorName, Strong, 17, Ours);
        x += this.Words(new Vector2(x, 9), $", {r.Why.ToLowerInvariant()}", Body, 16, Soft) + 14;
        x += this.Words(new Vector2(x, 8), r.MoverName, Strong, 17, Theirs) + 5;
        this.Words(new Vector2(x, 9), r.MoverDoing, Body, 16, Ink);
        this.WordsRight(new Vector2(Home.Size.X - Pad, 9), r.OneShot ? $"{r.Bank} AP, one shot" : $"{r.Bank} AP", Body, 15, Soft);

        ReactionOption? suggested = null, meant = null;
        foreach (var o in r.Options)
        {
            if (o.Suggested) suggested ??= o;
            if (Hot == o.Id) meant = o;
        }
        var left = Pad;
        for (var i = 0; i < r.Options.Count; i++)
        {
            var o = r.Options[i];
            var at = new Rect2(left, Top, WideOf(o), Tall);
            Answer(at, i + 1, o.Id, NameOf(o), $"{o.Cost} AP", o.Chance, o == suggested, o.Refusal is null, () => Hud.RaiseReaction(o.Id));
            left += at.Size.X + Gap;
        }
        Answer(new Rect2(left, Top, Holds, Tall), r.Options.Count + 1, "hold", "Hold fire", "", null, suggested is null, true, () => Hud.RaiseReaction(null));

        var of = Hot == "hold" ? null : meant ?? suggested;
        var (words, colour) = of is null ? ($"The {r.Bank} AP stay saved for the next chance", Soft) : of.Refusal is { } no ? (no, Amber) : ($"{of.Outcome}, in {Seconds(of.Lands)} s", of.Verdict == Verdict.Neutral ? Ink : Of(of.Verdict));
        this.Words(new Vector2(Pad, Top + Tall + 6), Fit(words, Body, 16, Home.Size.X - 2 * Pad), Body, 16, colour);
    }

    private void Answer(Rect2 at, int number, string id, string name, string price, float? chance, bool suggested, bool can, System.Action click)
    {
        var hot = Hot == id && can;
        DrawRect(at, new Color(1, 1, 1, hot ? 0.18f : suggested ? 0.11f : 0.05f));
        this.Outline(at, suggested ? Ink : (hot ? Soft : Faint).Fade(can ? 0.5f : 0.25f), suggested ? 1.6f : 1f);
        this.Words(at.Position + new Vector2(9, 8), $"{number}", Strong, 15, can ? Soft : Faint.Fade(0.6f));
        this.Words(at.Position + new Vector2(25, 7), name, Strong, 17, can ? Ink : Faint.Fade(0.75f));
        if (chance is { } c && can) this.WordsRight(new Vector2(at.End.X - 9, at.Position.Y + 5), Percent(c), Strong, 20, OfChance(c));
        this.Words(at.Position + new Vector2(25, 28), price, Body, 14, can ? Soft : Faint.Fade(0.6f));
        if (suggested) this.WordsRight(new Vector2(at.End.X - 9, at.Position.Y + 29), "Space", Body, 13, Soft);
        Zone(at, id, can ? click : null);
    }
}
