using System;
using Godot;

namespace Hexcom.Game.Play;

// When the one whose eyes the player has is shot down. The lens lets go of his head at once, for turning with it would only make one giddy. It sinks with
// him, a little behind and softly, draws back to where all of him is in the picture, and stays until he has lain still for a second.
public sealed partial class HeadCamera
{
    /// <summary>How low it goes over the floor he fell on, and how far off his trunk it begins and ends, metres.</summary>
    private const float LowAt = 0.6f, CloseAt = 0.6f, FarAt = 1.6f;

    /// <summary>It follows him so far behind, stays so long after he lies still, and waits for that no longer than this, seconds.</summary>
    private const float Trails = 0.15f, StaysWithHim = 1f, FallsAtMost = 4f, RisesIn = 1.5f;

    private Actor? _fallen;
    private bool _letGo;
    private float _falling, _lain, _rising, _off;
    private Vector3 _middle, _side;
    private Glide _lower, _across, _overIt, _round;

    /// <summary>It is with one of ours who has just gone down: nobody else's turn, and nothing else happens, until it has seen him lie.</summary>
    public bool Looking => Holding && _fallen is not null && ReferenceEquals(_fallen, _him) && !_letGo;

    /// <summary>The player has seen enough. Not in the first moment: what he pressed then was for something else.</summary>
    public void EnoughOfHim() => _letGo |= _falling > 0.5f;

    private LensPose LastLook(Actor him, float delta)
    {
        var trunk = him.Figure is SoldierFigure figure ? (figure.Trunk.Hips + figure.Trunk.Neck) / 2f : him.Feet + Vector3.Up * 0.3f;
        if (!ReferenceEquals(_fallen, him))
        {
            Uncover();
            him.Figure.Looks = null;
            (_fallen, _letGo, _falling, _lain, _rising) = (him, false, 0, 0, 0);
            _middle = trunk;
            var from = (_pose.At - trunk) with { Y = 0 };
            _side = from.Length() > 0.05f ? from.Normalized() : -Ahead(_pose.Yaw);
            _off = from.Length();
            (_lower, _across, _overIt, _round) = (new(_pose.At.Y), new(_pose.Yaw), new(_pose.Pitch), new(0));
        }

        _falling += delta;
        if (_falling > FallsAtMost || him.Figure is not SoldierFigure { Lies: false }) _lain += delta;
        if (_lain > StaysWithHim) _letGo = true;

        _middle = _middle.Lerp(trunk, 1 - Mathf.Exp(-delta / Trails));
        _lower.To(Mathf.Max(him.Feet.Y + LowAt, Mathf.Min(_lower.Now, _middle.Y + 0.4f)), 0.5f, delta);
        var eye = _middle with { Y = _lower.Now };

        // Back from him the way it was; where a wall is there, round him to where there is room, the nearest first.
        var goal = 0f;
        for (var turn = 0f; turn <= 180f; turn += 20f)
        {
            if (Room(eye, _side.Rotated(Vector3.Up, Mathf.DegToRad(turn)), FarAt) > FarAt - 0.1f) { goal = turn; break; }
            if (Room(eye, _side.Rotated(Vector3.Up, -Mathf.DegToRad(turn)), FarAt) > FarAt - 0.1f) { goal = -turn; break; }
        }
        _round.To(Mathf.DegToRad(goal), 0.9f, delta);
        var way = _side.Rotated(Vector3.Up, _round.Now);
        var most = Mathf.Lerp(CloseAt, FarAt, Mathf.SmoothStep(0.2f, 1.8f, _falling));
        // Out softly; in as fast as a wall asks for.
        _off = Mathf.Min(Mathf.Lerp(_off, most, 1 - Mathf.Exp(-delta / 0.25f)), Room(eye, way, FarAt));
        var at = eye + way * _off;
        at.Y = Mathf.Max(at.Y, _site.GroundAt(at.X, at.Z) + 0.25f);

        // Nowhere in a jump, whatever room it finds or loses.
        if (_falling > delta) at = (_pose.At with { Y = at.Y }).MoveToward(at, 3.5f * delta);

        // And with none of ours left to go to, slowly up from him.
        if (_letGo)
        {
            _rising = Mathf.Min(1, _rising + delta / RisesIn);
            // Under a roof no higher than the room is.
            var high = ((Fx.IRoom)_solids).Inside(him.Feet + Vector3.Up) is null ? Room(at, Vector3.Up, 6f) : Mathf.Max(0, him.Feet.Y + 2.1f - at.Y);
            at.Y += high * Mathf.SmoothStep(0, 1, _rising);
        }

        var to = _middle - at;
        var flat = new Vector2(to.X, to.Z).Length();
        _across.To(_across.Now + Mathf.AngleDifference(_across.Now, Mathf.Atan2(to.X, -to.Z)), 0.45f, delta, Mathf.DegToRad(220f));
        _overIt.To(Mathf.Min(Mathf.Atan2(-to.Y, Mathf.Max(flat, 0.05f)), Mathf.DegToRad(86f)), 0.45f, delta);
        return new LensPose(at, Mathf.Wrap(_across.Now, -Mathf.Pi, Mathf.Pi), _overIt.Now, FieldOfView, NearPlane);
    }
}
