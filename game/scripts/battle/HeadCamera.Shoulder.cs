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

    /// <summary>So far it keeps from the middle of somebody else: he has let him by and stands there beside the way.</summary>
    private const float OffOthers = 0.4f;

    /// <summary>One of his own is right beside him: between him and a wall it makes do with less.</summary>
    private bool _slim;

    private float _keeps;

    /// <summary>Everybody in the picture, and where his hips are.</summary>
    public Func<System.Collections.Generic.IEnumerable<(Actor Who, Vector3 At)>>? Others { get; init; }

    private readonly System.Collections.Generic.List<Vector3> _near = new();

    private void SeeOthers()
    {
        _near.Clear();
        _slim = false;
        if (Others is null) return;
        foreach (var (who, at) in Others())
        {
            if (ReferenceEquals(who, _him) || at.DistanceSquaredTo(Anchor()) > 12f) continue;
            _near.Add(at);
            _slim |= new Vector2(at.X - Anchor().X, at.Z - Anchor().Z).Length() < 1.2f;
        }
    }

    private bool Meets(Vector3 lens)
    {
        foreach (var at in _near) if (Mathf.Abs(lens.Y - at.Y) < 1.2f && new Vector2(lens.X - at.X, lens.Z - at.Z).Length() < OffOthers) return true;
        return false;
    }

    private bool ByHand => Heading is not null && Watch is null && !Aims;

    private float Shoulder()
    {
        SeeOthers();
        var most = Tosses ? BesideThrow : Treading ? BesideWalking : Beside;
        var now = _aside.Now < -0.02f ? -1f : 1f;
        var mine = Widest(now, most);
        if (Tosses && Lands is { } lands)
        {
            // Over whichever shoulder it is seen to come down; over the one it is at already, if over both or neither.
            var over = Widest(-now, most);
            var turns = over > 0.2f && !Sees(now * mine, lands) && Sees(-now * over, lands);
            return turns ? -now * over : now * Mathf.Max(mine, 0.1f);
        }
        // Back over the right one, where the weapon is, only out in the open.
        if (now < 0 && mine >= most && Widest(1f, most) >= most) return most;
        if (mine > 0) return now * mine;
        return Widest(-now, most) is > 0 and var other ? -now * other : now * (_slim ? 0.02f : 0.1f);
    }

    /// <summary>How far to that side there is room behind him all the way he will have gone by then, up to a limit; nothing if there is none.</summary>
    private float Widest(float side, float most)
    {
        for (var i = 9; i >= 2; i--)
            if (Fits(side * most * i / 9f)) return most * i / 9f;
        return 0f;
    }

    /// <summary>Where he will be: by hand beside a wall he would only run into by going on as he does for the moment.</summary>
    private Vector3 Will(Vector3 goes, float ahead, bool byHand)
    {
        var at = Anchor() + goes * ahead;
        return byHand && ahead > 0 ? at + _solids.Away(at + Vector3.Down * _tall.Now, _slim ? 0.22f : HisRoom) : at;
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
            if (ahead > 0 && _solids.Away(at + Vector3.Down * _tall.Now, _slim ? 0.22f : HisRoom) is var off && off.Length() > 0.01f)
            {
                var across = new Vector3(-way.Z, 0, way.X).Normalized();
                led += across * off.Dot(across);
                at = here + way * ahead + led;
            }
            if (Behind(at, right, yaw, aside) < Enough || _near.Count > 0 && Meets(at + right * aside - Ahead(yaw) * _back.Now)) return false;
        }
        return true;
    }
}
