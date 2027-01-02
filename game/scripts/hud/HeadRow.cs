using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>
/// Over the orders: a head for everybody of theirs the squad sees. Bright with the chance under it where the chosen one has a shot, yellow where that one has no
/// cover from him, grey where there is none, and then it says why when it is pointed at. A click aims.
/// </summary>
public partial class HeadRow : HudPart
{
    private const float Face = 42f, Step = 50f, Said = 22f, Under = 20f, H = Said + Face + Under;

    public override bool Solid => false;

    protected override bool Wants(HudState s) => s.Heads.Count > 0 && s.Phase is HudPhase.Orders or HudPhase.Busy && s.Turn == HudSide.Ours;

    /// <summary>Tab goes through them while he aims, and that is said at the left end; before that it is the key of the next soldier.</summary>
    private float Lead => (State.Target is not null || State.Knife is not null) && State.Heads.Count(h => h.Chance is not null) > 1 ? HudStyle.KeyWidth("Tab") + 8 : 0;

    public override void Arrange(Vector2 screen)
    {
        var width = Lead * 2 + State.Heads.Count * Step;
        Home = new Rect2(Mathf.Round((screen.X - width) / 2), screen.Y - BattleHud.Edge - ActionBar.Tall - ActionBar.Head - 4 - H, width, H);
        Glass.Visible = false;
    }

    protected override void Paint()
    {
        Strength = State.Phase == HudPhase.Busy ? 0.5f : 1f;
        if (Lead > 0)
        {
            DrawRect(new Rect2(0, Said + 11, Lead - 8, 18), new Color(Dark, 0.6f));
            this.Key(new Vector2(0, Said + 11), "Tab", Soft);
        }
        var x = Lead;
        HeadView? told = null;
        foreach (var h in State.Heads)
        {
            var at = new Rect2(x + (Step - Face) / 2, Said, Face, Face);
            var aimed = State.Target?.Id == h.Id;
            var (shot, hot) = (h.Chance is not null, Hot == h.Id || Hud.Pointed == h.Id);
            var colour = !shot ? Faint.Fade(0.75f) : h.Flanked ? Yellow : Theirs;
            DrawRect(new Rect2(at.Position, Face, Face + Under - 1), new Color(Dark, aimed || hot ? 0.88f : 0.7f));
            if (h.Portrait is { } face) Portrait(at.Grow(-2), face, "", shot ? 1f : 0.4f, shot);
            else this.Icon("bust-theirs", at.GetCenter() + new Vector2(0, 2), Face - 8, colour);
            // What he knows, small in the corner: who can be taken unawares is half of the choice.
            if (h.Awareness is { } knows && knows != Awareness.Unaware) { DrawCircle(new Vector2(at.End.X - 6, at.Position.Y + 6), 5.5f, new Color(Dark, 0.8f), true, -1, true); DrawCircle(new Vector2(at.End.X - 6, at.Position.Y + 6), 3.6f, Of(knows), true, -1, true); }
            this.WordsMid(new Vector2(at.GetCenter().X, at.End.Y + 1), shot ? Percent(h.Chance!.Value) : "–", Strong, 16, !shot ? Faint : h.Flanked ? Yellow : Ink);
            var frame = new Rect2(at.Position, Face, Face + Under - 1);
            if (aimed) this.Outline(frame.Grow(1), Ink, 2f); else this.Outline(frame, colour.Fade(hot ? 1f : shot ? 0.55f : 0.25f));
            if (Hot == h.Id || aimed && told is null) told = h;
            var head = h;
            Zone(new Rect2(x, Said - 2, Step, Face + Under + 4), h.Id, () => Hud.RaiseHead(head));
            x += Step;
        }
        if (told is null || Hot is null) return;
        var words = told.Chance is null ? $"{told.Name}: {Lower(told.WhyNot ?? "no shot")}" : told.Flanked ? $"{told.Name}, flanked" : told.Name;
        var wide = HudStyle.Width(words, Strong, 15);
        this.Shade(new Rect2(Home.Size.X / 2 - wide / 2 - 50, -4, wide + 100, 26), 0.8f);
        this.WordsMid(new Vector2(Home.Size.X / 2, 0), words, Strong, 15, told.Chance is null ? Amber : told.Flanked ? Yellow : Ink);
    }

    private static string Lower(string words) => words.Length == 0 ? words : char.ToLowerInvariant(words[0]) + words[1..];
}
