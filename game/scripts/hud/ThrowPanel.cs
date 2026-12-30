using System.Collections.Generic;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>It goes in at a shut door, which is opened for it and pulled shut again: what that adds to a throw. The figures of the throw are for the door shut.</summary>
public sealed record DoorThrow
{
    /// <summary>How far the opening is heard, metres; null for a door that stands open already.</summary>
    public float? Heard { get; init; }

    /// <summary>"One of ours would breathe it". Above everything else, for the door hides from him what he does.</summary>
    public string? Warning { get; init; }

    /// <summary>Who could shoot at him while it stands open: "Sentry 1 could shoot through it".</summary>
    public string? Danger { get; init; }

    /// <summary>Nobody has looked in there, so an empty list says nothing.</summary>
    public bool Unseen { get; init; }

    /// <summary>The key that makes an ordinary throw of it.</summary>
    public string Key { get; init; } = "";
}

/// <summary>What the two panels for a thing in the hand have in common: their place, the warning, the lines at the end and the button.</summary>
public abstract partial class ThrowPanel : HudPart
{
    protected const float W = 280f, Pad = 14f, Foot = 62f;

    /// <summary>The grenade panels say how surely one falls short from this chance up; less than that is noise.</summary>
    protected const float WorthSaying = 0.1f;

    /// <summary>From behind his head the card has the short of it, and this is there for as long as Ctrl is held.</summary>
    protected static bool Asked(HudState s) => s.Lands is null || Input.IsKeyPressed(Key.Ctrl);

    protected ThrowPanel() => Slide = new Vector2(26, 0);

    protected abstract float HeightOf();

    public override void Arrange(Vector2 screen)
    {
        var height = HeightOf();
        Home = new Rect2(screen.X - 20 - W, screen.Y - 20 - EndTurnButton.TallOf(State) - 14 - height, W, height);
        Glass.Place(new Rect2(0, 0, W, height));
    }

    protected const float RefusedTall = 98f;

    protected static string Titled(string name, bool elsewhere, DoorThrow? door = null) => door is not null ? $"{name}, in at the door" : elsewhere ? $"{name}, from there" : name;

    protected void PaintRefusal(string no, bool elsewhere, DoorThrow? door = null)
    {
        this.Words(new Vector2(Pad, 42), Fit(no, Strong, 16, W - 2 * Pad), Strong, 16, Amber);
        PaintKeys(71, elsewhere, door);
    }

    private static List<(string Words, Color Colour, string? Icon)> Lines(DoorThrow? d)
    {
        var lines = new List<(string, Color, string?)>();
        if (d?.Warning is { } warning) lines.Add((warning, Red, "exclaim"));
        if (d?.Heard is { } far) lines.Add(($"The door is heard {far:0.#} m", Soft, "ear"));
        if (d?.Danger is { } danger) lines.Add((danger, Amber, "eye"));
        if (d?.Unseen == true) lines.Add(("Nobody has looked in there", Soft, null));
        return lines;
    }

    /// <summary>The room the door takes above the button.</summary>
    protected static float TallOf(DoorThrow? d) => Lines(d) is { Count: > 0 and var n } ? 10 + n * 19 : 0;

    private void PaintDoor(DoorThrow? d)
    {
        var y = Home.Size.Y - 60 - TallOf(d);
        if (TallOf(d) > 0) PaintRule(ref y);
        foreach (var (words, colour, icon) in Lines(d))
        {
            if (icon is not null) this.Icon(icon, new Vector2(Pad + 7, y + 9), 14, colour);
            this.Words(new Vector2(Pad + 20, y), Fit(words, colour == Soft ? Body : Strong, 15, W - 2 * Pad - 20), colour == Soft ? Body : Strong, 15, colour);
            y += 19;
        }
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
    protected void PaintThrow(int cost, Color edge, bool elsewhere, int? walk, DoorThrow? door = null)
    {
        PaintDoor(door);
        var y = Home.Size.Y - 56;
        Order(new Rect2(8, y, W - 16, 27), "throw", elsewhere ? "Go there first" : door is not null ? "Throw in and shut" : "Throw", $"{(elsewhere ? walk ?? 0 : cost)} AP", edge, () => Hud.RaiseConfirm());
        if (elsewhere) this.Words(new Vector2(Pad, y + 33), $"then {cost} AP to throw it", Body, 14, Soft);
        else PaintKeys(y + 32, false, door);
    }

    private void PaintKeys(float y, bool elsewhere, DoorThrow? door)
    {
        if (elsewhere) return;
        var x = Pad + this.Key(new Vector2(Pad, y), "Esc", Faint, 17) + 6;
        x += this.Words(new Vector2(x, y + 1), "back", Body, 14, Soft) + 16;
        if (door is not null)
        {
            x += this.Key(new Vector2(x, y), door.Key, Faint, 17) + 6;
            this.Words(new Vector2(x, y + 1), "ordinary throw", Body, 14, Soft);
            return;
        }
        x += this.Key(new Vector2(x, y), "Shift", Faint, 17) + 6;
        this.Words(new Vector2(x, y + 1), "from another place", Body, 14, Soft);
    }

    protected static string Ago(int rounds) => rounds == 1 ? "a round ago" : $"{rounds} rounds ago";

    /// <summary>Small chances are said to be small, not to be nothing; and nothing is said, not left out.</summary>
    protected static string Percent(float chance) => chance < 0.005f ? "0%" : chance < 0.05f ? "<5%" : $"{Mathf.RoundToInt(chance * 100)}%";
}
