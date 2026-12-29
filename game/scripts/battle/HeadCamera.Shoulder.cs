using System;
using Godot;

namespace Hexcom.Game.Play;

// Over which shoulder it looks while he is walked by hand, and how far to that side. Weighed anew in every frame, and only a third of a second ahead, it hopped
// from one shoulder to the other in the doorway, or ran against the frame and was pulled in at once. Here it stays on its side and comes only so much nearer to
// the middle as it has to for getting through behind him, and begins with that a good metre before.
public sealed partial class HeadCamera
{
    /// <summary>So many seconds ahead it looks for what will be in its way, and so fast it goes to the side, metres a second.</summary>
    private const float SeesNarrow = 1.2f, Sidles = 0.8f;

    /// <summary>What he keeps from a wall himself: where his way would take him nearer he will be led off it.</summary>
    private const float HisRoom = 0.335f;

    /// <summary>Room enough behind him.</summary>
    private const float Enough = 0.6f;

    private float _keeps;

    private bool ByHand => Heading is not null && Watch is null && !Aims;

    private float Shoulder()
    {
        var most = Treading ? BesideWalking : Beside;
        var now = _aside.Now < -0.02f ? -1f : 1f;
        var mine = Widest(now, most);
        // Back over the right one, where the weapon is, only out in the open.
        if (now < 0 && mine >= most && Widest(1f, most) >= most) return most;
        if (mine > 0) return now * mine;
        return Widest(-now, most) is > 0 and var other ? -now * other : now * 0.1f;
    }

    /// <summary>How far to that side there is room behind him all the way he will have gone by then, up to a limit; nothing if there is none.</summary>
    private float Widest(float side, float most)
    {
        for (var i = 9; i >= 2; i--)
            if (Fits(side * most * i / 9f)) return most * i / 9f;
        return 0f;
    }

    // The way he goes just now, and the way he looks: led round an edge he goes aside of that for a moment, and then on along it.
    private bool Fits(float aside) => Fits(aside, _way) && (_way.Length() <= 0.3f || _way.Normalized().Dot(Ahead(_yaw.Now)) < 0.7f || Fits(aside, Ahead(_yaw.Now) * _way.Length()));

    private bool Fits(float aside, Vector3 way)
    {
        var yaw = _yaw.Now + _glance.Now;
        var (here, right, led) = (Anchor(), Right(yaw), Vector3.Zero);
        var until = way.Length() > 0.3f ? SeesNarrow : 0f;
        for (var ahead = 0f; ahead <= until; ahead += 0.12f)
        {
            var at = here + way * ahead + led;
            if (_solids.Inside(at).Depth > 0) continue;
            // Aside only: along his way he goes as he does.
            if (ahead > 0 && _solids.Away(at + Vector3.Down * _tall.Now, HisRoom) is var off && off.Length() > 0.01f)
            {
                var across = new Vector3(-way.Z, 0, way.X).Normalized();
                led += across * off.Dot(across);
                at = here + way * ahead + led;
            }
            if (Behind(at, right, yaw, aside) < Enough) return false;
        }
        return true;
    }
}
