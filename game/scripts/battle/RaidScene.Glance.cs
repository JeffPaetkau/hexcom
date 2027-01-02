namespace Hexcom.Game.Play;

// A card names enemies who may be off the screen. The camera stays where it is, for the card is about what is seen now, and goes there when it is asked to.
public partial class RaidScene
{
    /// <summary>The player points at a name on a card: over there, and with null back. Where he is, is what the squad knows, which may not be true any more.</summary>
    private void Glance(string? unit)
    {
        if (unit is null || !int.TryParse(unit, out var id)) _eye.Glance(null);
        else if (_cast.Of(id) is { Showing: not Showing.Hidden } seen) _eye.Glance(seen.Feet);
        else if (_stage.Best(id) is { } known) _eye.Glance(_footing.At(known.Place));
    }
}
