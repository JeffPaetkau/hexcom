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
            if (!actor.Down && actor.Showing != Showing.Hidden) actor.Figure.Covers(actor.Works ? null : CoverFor(actor, Hex.At(actor.Feet.X, actor.Feet.Z), actor.Wanted));
    }

    /// <summary>What he takes cover by in a hex, if he does.</summary>
    /// <param name="facing">The way he looks when nothing is known of anybody.</param>
    public Body.Cover? CoverFor(Actor actor, Hex hex, float facing)
    {
        var ours = actor.Side == Side.Player;
        // Somebody who suspects nothing has no reason to.
        if (!ours && _stage.Best(actor.Id)?.Mind.Awareness != Awareness.Alerted) return null;

        // Who watches a way looks along it, whatever stands beside him: with his back to a wall he would seem to watch the other one. Only over something low before him he keeps behind it.
        if (ours && _stage.OwnOf(actor.Id) is { } own && (own.Held ?? own.GoesOn?.Arc) is { } arc)
        {
            var before = _footing.CoverOf(hex);
            var low = Enumerable.Range(0, 6).Where(side => before[side] >= Rules.Grounds.Cover.Half && !before.Tall(side)).Select(side => (Side: side, Off: Mathf.Abs(Bearings.Difference(Body.Cover.BearingOf(side), (float)arc.Bearing))))
                .Where(o => o.Off < 45).OrderBy(o => o.Off).Select(o => (int?)o.Side).FirstOrDefault();
            return low is { } over ? Body.Cover.Side(Body.CoverKind.Half, over) : new Body.Cover(Body.CoverKind.None, (float)arc.Bearing);
        }

        var at = _footing.At(hex);
        var danger = (ours
                ? _stage.Contacts.Where(c => c.Rung >= Rung.Alerted && c.RoundsOld <= 2).Select(c => (At: _footing.At(c.Place), Seen: c.InView))
                : _stage.Arrived.Where(o => o.InPlay).Select(o => (At: _footing.At(o), Seen: true)))
            .Where(d => d.At.DistanceTo(at) is > 0.5f and < 45f).OrderByDescending(d => d.Seen).ThenBy(d => d.At.DistanceTo(at)).Take(3).ToList();
        var cover = _footing.CoverOf(hex);
        (float Worth, Body.Cover? Best) best = (0, null);
        for (var side = 0; side < 6; side++)
        {
            // How he takes to it goes by how high it is, and not by how much of him it hides; a corner that hides only a quarter he leaves alone.
            var kind = cover[side] < Rules.Grounds.Cover.Half ? Body.CoverKind.None : cover.Tall(side) ? Body.CoverKind.Full : Body.CoverKind.Half;
            if (kind == Body.CoverKind.None) continue;
            var bearing = Body.Cover.BearingOf(side);
            var worth = 0.8f + 0.1f * (int)cover[side];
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
