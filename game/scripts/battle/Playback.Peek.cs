using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// Heads put out to look. The figure and the lens follow what is noted here.
public sealed partial class Playback
{
    /// <summary>Whoever comes into sight by it is told after it, and drawn while he is on his way out: nothing waits for him to get there.</summary>
    private void Lean(Leaned l)
    {
        Puts(l);
        Along(l.At, l.Ticks, _ => { });
    }

    private void Puts(Leaned l)
    {
        if (_cast.Of(l.Soldier) is not { } him) return;
        (him.Out, him.OutAt) = (l.Eyes?.ToVector(), l.Eyes is null ? null : l.DoorId);
        if (l.Eyes is null && him is { Aiming: false, Down: false }) him.Figure.Aim(null);
    }
}
