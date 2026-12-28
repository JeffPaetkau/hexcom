using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Rules.Battles;
using Side = Hexcom.Rules.Side;

namespace Hexcom.Game.Play;

// With a picture for each of ours: everybody is in those pictures, and only those, whose owner sees him.
public sealed partial class Cast
{
    private IReadOnlyList<(int Own, uint Bit, bool Covered)>? _views;
    private readonly Dictionary<Actor, (IFigure Figure, uint Layers)> _layered = new();

    /// <summary>
    /// Of each picture: whose it is, the bit of what is to be in it, and whether he is not to be in his own, being looked out of. Null when there is one
    /// picture for all. To be told every frame.
    /// </summary>
    public IReadOnlyList<(int Own, uint Bit, bool Covered)>? Views
    {
        set
        {
            var other = _views is null != value is null;
            _views = value;
            if (other)
            {
                Look(true);
                _stage.Touch();
            }
            if (value is null && _layered.Count == 0) return;
            foreach (var actor in _actors.Values)
            {
                var layers = value is null ? SiteView.PlainLayer : value.Where(v => Within(v.Own, v.Covered, actor)).Aggregate(0u, (all, v) => all | v.Bit);
                if (_layered.TryGetValue(actor, out var was) && was == (actor.Figure, layers)) continue;
                _layered[actor] = (actor.Figure, layers);
                foreach (var part in actor.Figure.Node.FindChildren("*", nameof(VisualInstance3D), true, false)) ((VisualInstance3D)part).Layers = layers;
            }
            if (value is null) _layered.Clear();
        }
    }

    private bool Within(int own, bool covered, Actor actor)
        => actor.Side == Side.Player ? actor.Id != own || !covered : actor.Down || _stage.ContactOf(own, actor.Id) is { InView: true };
}
