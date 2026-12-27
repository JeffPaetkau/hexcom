using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>What the two panels for a thing in the hand have in common: their place, the warning, the lines at the end and the button.</summary>
public abstract partial class ThrowPanel : HudPart
{
    protected const float W = 280f, Pad = 14f, Foot = 62f;

    /// <summary>The grenade panels say how surely one falls short from this chance up; less than that is noise.</summary>
    protected const float WorthSaying = 0.1f;

    protected ThrowPanel() => Slide = new Vector2(26, 0);

    protected abstract float HeightOf();

    public override void Arrange(Vector2 screen)
    {
        var height = HeightOf();
        Home = new Rect2(screen.X - 20 - W, screen.Y - 20 - EndTurnButton.TallOf(State) - 14 - height, W, height);
        Glass.Place(new Rect2(0, 0, W, height));
    }

    protected const float RefusedTall = 98f;

    protected static string Titled(string name, bool elsewhere) => elsewhere ? $"{name}, from there" : name;

    protected void PaintRefusal(string no, bool elsewhere)
    {
        this.Words(new Vector2(Pad, 42), Fit(no, Strong, 16, W - 2 * Pad), Strong, 16, Amber);
        PaintKeys(71, elsewhere);
    }

    protected void PaintRule(ref float y)
    {
        DrawRect(new Rect2(Pad, y, W - 2 * Pad, 1), Hair);
        y += 8;
    }

    protected void PaintLine(ref float y, string words, Color colour)
    {
        this.Words(new Vector2(Pad, y), Fit(words, Body, 15, W - 2 * Pad), Body, 15, colour);
        y += 19;
    }

    protected void PaintLeaning(ref float y) => PaintLine(ref y, "Leaning out", Soft);

    protected void PaintAway(ref float y, GivesAway away) => PaintLine(ref y, away.Text, away.Bad ? Amber : Soft);

    /// <summary>From another place it is the walk there that is ordered; he has it in his hand still when he has got there.</summary>
    protected void PaintThrow(int cost, Color edge, bool elsewhere, int? walk)
    {
        var y = Home.Size.Y - 56;
        Order(new Rect2(8, y, W - 16, 27), "throw", elsewhere ? "Go there first" : "Throw", $"{(elsewhere ? walk ?? 0 : cost)} AP", edge, () => Hud.RaiseConfirm());
        if (elsewhere) this.Words(new Vector2(Pad, y + 33), $"then {cost} AP to throw it", Body, 14, Soft);
        else PaintKeys(y + 32, false);
    }

    private void PaintKeys(float y, bool elsewhere)
    {
        if (elsewhere) return;
        var x = Pad + this.Key(new Vector2(Pad, y), "Esc", Faint, 17) + 6;
        x += this.Words(new Vector2(x, y + 1), "back", Body, 14, Soft) + 16;
        x += this.Key(new Vector2(x, y), "Shift", Faint, 17) + 6;
        this.Words(new Vector2(x, y + 1), "from another place", Body, 14, Soft);
    }

    protected static string Ago(int rounds) => rounds == 1 ? "a round ago" : $"{rounds} rounds ago";

    /// <summary>Small chances are said to be small, not to be nothing; and nothing is said, not left out.</summary>
    protected static string Percent(float chance) => chance < 0.005f ? "0%" : chance < 0.05f ? "<5%" : $"{Mathf.RoundToInt(chance * 100)}%";
}
