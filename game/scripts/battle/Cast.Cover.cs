using System;
using System.Linq;
using Godot;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Minds;
using Body = Hexcom.Game.Soldiers;
using Side = Hexcom.Rules.Side;

namespace Hexcom.Game.Play;

// Who stands beside something makes use of it: ours always, theirs once they know of us. It is how he looks and nothing else; what it is worth the rules say.
public sealed partial class Cast
{
    /// <summary>Everybody who is not on his way, by where he stands and where the danger is.</summary>
    private void Take()
    {
        foreach (var actor in _actors.Values)
            if (!actor.Down && actor.Showing != Showing.Hidden) actor.Figure.Covers(CoverFor(actor, Hex.At(actor.Feet.X, actor.Feet.Z), actor.Wanted));
    }

    /// <summary>What he takes cover by in a hex, if he does.</summary>
    /// <param name="facing">The way he looks when nothing is known of anybody.</param>
    public Body.Cover? CoverFor(Actor actor, Hex hex, float facing)
    {
        var ours = actor.Side == Side.Player;
        // Somebody who suspects nothing has no reason to.
        if (!ours && _stage.Best(actor.Id)?.Mind is not { } mind) return null;
        else if (!ours && !(_stage.Best(actor.Id)!.Mind is { Alertness: Alertness.Combat } or { Noticed: >= Rung.Alerted })) return null;

        var at = _footing.At(hex);
        var danger = (ours
                ? _stage.Contacts.Where(c => c.Rung >= Rung.Alerted && c.RoundsOld <= 2).Select(c => (At: _footing.At(c.Place), Seen: c.InView))
                : _stage.Own.Where(o => o.InPlay).Select(o => (At: _footing.At(o), Seen: true)))
            .Where(d => d.At.DistanceTo(at) is > 0.5f and < 45f).OrderByDescending(d => d.Seen).ThenBy(d => d.At.DistanceTo(at)).Take(3).ToList();
        var cover = _footing.CoverOf(hex);
        (float Worth, Body.Cover? Best) best = (0, null);
        for (var side = 0; side < 6; side++)
        {
            var kind = cover[side] switch { Rules.Grounds.Cover.Half => Body.CoverKind.Half, Rules.Grounds.Cover.Full => Body.CoverKind.Full, _ => Body.CoverKind.None };
            if (kind == Body.CoverKind.None) continue;
            var bearing = Body.Cover.BearingOf(side);
            var worth = kind == Body.CoverKind.Full ? 1.2f : 1f;
            if (danger.Count == 0) worth += 0.8f - Mathf.Abs(Bearings.Difference(bearing, facing)) / 180f;
            // The nearest counts for most, and nothing helps against somebody on the other side.
            for (var i = 0; i < danger.Count; i++) worth += (Mathf.Abs(Bearings.Difference(bearing, Bearings.From(at, danger[i].At))) is var off && off < 75 ? 2f - off / 75f : -0.5f) / (i + 1);
            if (worth > best.Worth) best = (worth, Body.Cover.Side(kind, side));
        }
        if (best.Best is not null) return best.Best;
        // In the open with somebody about he stands bent and turned to him.
        return danger.Count > 0 && danger[0].Seen ? new Body.Cover(Body.CoverKind.None, Mathf.Round(Bearings.From(at, danger[0].At) / 15f) * 15f) : null;
    }
}
