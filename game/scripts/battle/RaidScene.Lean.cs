using System;
using System.Linq;
using Godot;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.Play;

// The shot in the player's hand, as the two it is about: whoever has to lean out for it does, and so does the one whose head is all there is to hit.
public partial class RaidScene
{
    private ShotPlan? _posedFor;
    private Vector3? _hisHead;

    private void PoseForTheShot()
    {
        if (_intent is not { Open: true, Mode: Mode.Aim, Target: { } id, FireMode: { } mode } || _survey.Active is not { } me
            || _cast.Of(id) is not { Down: false } target || _cast.Of(me.Id) is not { } shooter) return;
        if (_survey.Plan(new FireOrder(id, mode.Name)).Shot is not { } shot || shot is { LeansTo: null, AtLeaning: false }) return;

        var eye = shot.LeansTo?.ToVector() ?? _footing.At(me.Hex) + Vector3.Up * (float)Body.EyeHeight(me.Stance);
        if (shot.LeansTo is not null) _cast.Pose(shooter, target.Chest, eye);
        if (!shot.AtLeaning || target.Showing == Showing.Hidden) return;
        if (!ReferenceEquals(shot, _posedFor)) (_posedFor, _hisHead) = (shot, HeadOut(id, eye));
        if (_hisHead is { } head) _cast.Pose(target, shooter.Chest, head);
    }

    /// <summary>Which of the places he could lean to is in the open from an eye. The rules say that he leans, not where to.</summary>
    private Vector3? HeadOut(int enemy, Vector3 eye)
    {
        if (_stage.Best(enemy) is not { } contact) return null;
        var open = _referee.View.Field.LeansFrom(contact.Place, contact.Stance).Select(s => s.ToVector()).Where(h => !Blocked(eye, h)).ToList();
        return open.Count > 0 ? open[0] : null;
    }

    private bool Blocked(Vector3 from, Vector3 to)
    {
        var parts = (int)(from.DistanceTo(to) / 0.08f) + 1;
        for (var i = 1; i < parts; i++)
            if (Inside(from.Lerp(to, i / (float)parts)) > 0f) return true;
        return false;
    }

    /// <summary>How deep a place is inside a wall or something standing on the ground, metres; 0 in the open.</summary>
    internal float Inside(Vector3 at)
    {
        var p = new Point(at.X, at.Z);
        var above = at.Y - _site.GroundAt(at.X, at.Z);
        var deepest = 0.0;
        foreach (var w in _site.Site.Walls)
            if (w.Matter is Matter.Solid or Matter.Light && above > w.Foot && above < w.Top)
                deepest = Math.Max(deepest, Math.Min(w.Top - above, w.Thickness / 2 - Plan.DistanceTo(w.A, w.B, p)));
        foreach (var o in _site.Site.Props)
            if (at.Y - _site.GroundAt((float)o.Centre.X, (float)o.Centre.Z) is var up && up < o.Height && Plan.ToLocal(o.Centre, o.TurnDegrees, p) is var (along, across))
                deepest = Math.Max(deepest, Math.Min(o.Height - up, Math.Min(o.Width / 2 - Math.Abs(along), o.Depth / 2 - Math.Abs(across))));
        return (float)deepest;
    }
}
