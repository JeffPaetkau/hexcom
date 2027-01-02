using System.Collections.Generic;
using Godot;
using Hexcom.Game.Interface;

namespace Hexcom.Game.Play;

/// <summary>
/// The line between one of ours and whoever he has just seen for the first time, and a frame about the man, over the picture from above. It is there while the camera draws
/// back from him (<see cref="ActionCamera.Joined"/>); with no such picture, because the player wants none, for a moment by itself.
/// </summary>
public sealed partial class Sighting : CanvasLayer
{
    private const float Stays = 1.8f;

    private readonly Canvas _canvas;
    private Actor? _met, _finder;
    private IReadOnlyList<Vector3> _others = System.Array.Empty<Vector3>();
    private float _left;

    public Sighting()
    {
        // Under the interface, which has its tags over the men.
        Layer = 9;
        AddChild(_canvas = new Canvas(this));
    }

    /// <summary>For tests: how plainly it is drawn.</summary>
    public float Shown { get; private set; }

    public void Of(Actor met, Actor? finder, IReadOnlyList<Vector3> others, bool alone)
        => (_met, _finder, _others, _left) = (met, finder, others, alone ? Stays : 0f);

    public void Update(float delta, ActionCamera? action)
    {
        _left = Mathf.Max(0f, _left - delta);
        var shown = Mathf.Max(action?.Joined ?? 0f, Mathf.Min(1f, _left * 3f));
        if (shown == 0f && Shown == 0f) return;
        Shown = shown;
        _canvas.QueueRedraw();
    }

    private sealed partial class Canvas : Control
    {
        private readonly Sighting _all = null!;

        public Canvas() { }
        public Canvas(Sighting all) => (_all, MouseFilter) = (all, MouseFilterEnum.Ignore);

        public override void _Draw()
        {
            if (_all.Shown <= 0f || _all._met is not { } met || GetViewport().GetCamera3D() is not { } lens) return;
            foreach (var other in _all._others) Frame(lens, other + Vector3.Up * 1.75f, other, HudStyle.Theirs.Fade(0.7f * _all.Shown), 1.5f);
            var (top, feet) = (met.Figure.HeadTop, met.Feet);
            if (_all._finder is { } finder && On(lens, finder.Chest) is { } from && On(lens, met.Chest) is { } to)
            {
                // From him to the man, and not over either.
                var (way, length) = ((to - from).Normalized(), from.DistanceTo(to));
                if (length > 60f)
                {
                    this.Dashes(from + way * 16f, to - way * 26f, HudStyle.Dark.Fade(0.5f * _all.Shown), 4f, 9f, 6f);
                    this.Dashes(from + way * 16f, to - way * 26f, HudStyle.Ink.Fade(0.9f * _all.Shown), 2f, 9f, 6f);
                }
                DrawArc(from, 12f, 0, Mathf.Tau, 32, HudStyle.Dark.Fade(0.5f * _all.Shown), 4f, true);
                DrawArc(from, 12f, 0, Mathf.Tau, 32, HudStyle.Ours.Fade(_all.Shown), 2f, true);
            }
            Frame(lens, top, feet, HudStyle.Theirs.Fade(_all.Shown), 2.5f);
        }

        private static Vector2? On(Camera3D lens, Vector3 at) => lens.IsPositionBehind(at) ? null : lens.UnprojectPosition(at);

        /// <summary>Four corners about him, and never so small that they are looked for.</summary>
        private void Frame(Camera3D lens, Vector3 top, Vector3 feet, Color colour, float width)
        {
            if (On(lens, top) is not { } a || On(lens, feet) is not { } b) return;
            var half = Mathf.Max(20f, a.DistanceTo(b) * 0.62f);
            var (middle, arm) = ((a + b) / 2, half * 0.45f);
            foreach (var corner in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) })
            {
                var at = middle + corner * half;
                foreach (var (ink, wide) in new[] { (HudStyle.Dark.Fade(0.5f * colour.A), width + 2f), (colour, width) })
                {
                    DrawLine(at + new Vector2(corner.X * wide / 2, 0), at - new Vector2(corner.X * arm, 0), ink, wide);
                    DrawLine(at, at - new Vector2(0, corner.Y * arm), ink, wide);
                }
            }
        }
    }
}
