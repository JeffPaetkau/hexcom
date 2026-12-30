using Godot;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// A friend lets somebody by: out of his place by the ticks the rules give, there for as long as the other needs, and back again.
public sealed partial class Playback
{
    private void Yield(MadeRoom made)
    {
        if (_cast.Of(made.Soldier) is not { Down: false } friend) return;
        var aside = (made.Aside.ToVector() - made.Home.ToVector()) with { Y = 0 };
        Along(made.At, made.Back, share =>
        {
            var tick = share * made.Back;
            var gone = tick < made.Returns ? tick / Mathf.Max(1, made.There) : (made.Back - tick) / Mathf.Max(1, made.Back - made.Returns);
            friend.Yields = aside * Mathf.Clamp(gone, 0f, 1f);
        }, () => friend.Yields = Vector3.Zero);
    }
}
