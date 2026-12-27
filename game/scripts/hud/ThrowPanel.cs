using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>What the two panels for a thing in the hand have in common: their place, the warning, the lines at the end and the button.</summary>
public abstract partial class ThrowPanel : HudPart
{
    protected const float W = 300f, Pad = 18f, Foot = 66f;

    /// <summary>The grenade panels say how surely one falls short from this chance up; less than that is noise.</summary>
    protected const float WorthSaying = 0.1f;

    protected ThrowPanel() => Slide = new Vector2(26, 0);

    protected abstract float HeightOf();

    protected abstract Color Accent { get; }

    public override void Arrange(Vector2 screen)
    {
        var height = HeightOf();
        Home = new Rect2(screen.X - 20 - W, screen.Y - 20 - EndTurnButton.TallOf(State) - 14 - height, W, height);
        Glass.Place(new Rect2(0, 0, W, height));
        Glass.Cut = new Vector4(16, 0, 16, 0);
        Glass.Bar = new Vector4(0, 0, 2, 0);
        Glass.Accent = Accent.Fade(0.8f);
    }

    protected const float RefusedTall = 48f + 54 + 38;

    protected void PaintRefusal(string no)
    {
        this.Icon("warning", new Vector2(Pad + 10, 66), 20, Amber);
        this.Words(new Vector2(Pad + 28, 57), Fit(no, Strong, 18, 236), Strong, 18, Amber);
        this.Words(new Vector2(Pad + this.Key(new Vector2(Pad, 105), "ESC", Soft) + 8, 106), "Back", Body, 16, Soft);
    }

    protected void PaintRule(ref float y)
    {
        DrawRect(new Rect2(Pad, y, W - 2 * Pad, 1), Hair);
        y += 8;
    }

    protected void PaintLine(ref float y, string icon, string words, Color colour, bool strong)
    {
        this.Icon(icon, new Vector2(Pad + 8, y + 8), 17, colour);
        this.Words(new Vector2(Pad + 25, y), Fit(words, Body, 16, 236), Body, 16, strong ? Ink : Soft);
        y += 22;
    }

    protected void PaintLeaning(ref float y) => PaintLine(ref y, "eye", "Leaning out", Good, false);

    protected void PaintAway(ref float y, GivesAway away)
        => PaintLine(ref y, away.Kind switch { GiveawayKind.Noise => "noise", GiveawayKind.Light => "light", _ => "quiet" }, away.Text, away.Bad ? Amber : Good, away.Bad);

    protected void PaintThrow(int cost, Color edge)
    {
        var y = Home.Size.Y - 60;
        var box = new Rect2(10, y, W - 20, 28);
        var hot = Hot == "throw";
        this.Fill(Cut(box, 7, 0, 7, 0), edge.Fade(hot ? 0.32f : 0.16f));
        this.Outline(Cut(box, 7, 0, 7, 0), edge.Fade(hot ? 1f : 0.55f));
        this.Words(new Vector2(Pad + 11 + this.Key(new Vector2(Pad + 2, y + 5), "SPACE", edge), y + 6), "Throw", Strong, 17, Ink);
        this.WordsRight(new Vector2(W - Pad - 4, y + 6), $"{cost} AP", Strong, 17, edge);
        Zone(box, "throw", () => Hud.RaiseConfirm());
        this.Words(new Vector2(Pad + 6 + this.Key(new Vector2(Pad, y + 36), "ESC", Faint, 16), y + 37), "back out", Body, 14, Soft);
    }

    protected static string Ago(int rounds) => rounds == 1 ? "a round ago" : $"{rounds} rounds ago";

    /// <summary>Small chances are said to be small, not to be nothing; and nothing is said, not left out.</summary>
    protected static string Percent(float chance) => chance < 0.005f ? "0%" : chance < 0.05f ? "<5%" : $"{Mathf.RoundToInt(chance * 100)}%";
}
