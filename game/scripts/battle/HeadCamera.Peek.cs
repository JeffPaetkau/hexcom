using Godot;

namespace Hexcom.Game.Play;

// He puts his head out to look: the lens leaves his shoulder and goes to his eyes, where the rules have them, for only from there does the player see what he sees.
public sealed partial class HeadCamera
{
    /// <summary>Seconds out, or back.</summary>
    private const float OutSeconds = 0.3f;

    /// <summary>At the gap of a door it looks closer: from as near as his eye the gap is a third of a wide picture, and this makes it half.</summary>
    private const float GapView = 34f;

    /// <summary>His body takes longer to come back than the lens. Until then it goes by where he stood upright.</summary>
    private const float Straightens = 1f;

    /// <summary>The corners of the houses are drawn a hand's breadth thicker than the rules have them, and his eye would be in the plaster. So much further it goes, metres,
    /// and then the drawn edge hides as much as the one that counts.</summary>
    private const float Post = 0.1f;

    /// <summary>With the wall right beside it, it shows things from nearer.</summary>
    private const float NearOut = 0.02f;

    private float _outs, _restFor, _slit;
    private Vector3 _eyes;
    private (Vector3 Stand, Vector3 Head, bool Low)? _rest;

    /// <summary>How far out it is, 0 to 1.</summary>
    internal float Outs => _outs;

    /// <summary>
    /// Where his body is, and not where the rules have his feet: those go from hex to hex in straight lines, at full speed from the first frame to the last,
    /// and a lens on them starts, stops and turns every corner with a jolt. His body gathers way and slows down as a man does.
    /// </summary>
    private Vector3 Stands(Actor him) => _rest is { } r ? him.Feet + r.Stand : him.Figure.Node.GlobalPosition;

    private Vector3 Head(Actor him) => _rest is { } r ? him.Feet + r.Head : HisHead(him);

    private static Vector3 HisHead(Actor him) => him.Figure.HeadTop + Vector3.Down * 0.13f;

    private void Peeks(Actor him, float delta)
    {
        if (him.Out is { } eyes && !him.Down)
        {
            if (him.OutAt is null) eyes = PastThePost(him, eyes);
            if (_rest is null && him.Figure.Node is { } body) _rest = (body.GlobalPosition - him.Feet, HisHead(him) - him.Feet, him.Crouched);
            _restFor = Straightens;
            // From one side to the other he goes by his own place, and not through the corner.
            var other = _outs > 0 && _eyes.DistanceTo(eyes) > 0.35f;
            if (!other) _eyes = _outs <= 0 ? eyes : _eyes.Lerp(eyes, 1 - Mathf.Exp(-delta / 0.07f));
            _outs = !_placed ? 1f : Mathf.MoveToward(_outs, other ? 0f : 1f, delta / OutSeconds);
            if (!_placed) _eyes = eyes;
        }
        else
        {
            _outs = Mathf.MoveToward(_outs, 0f, delta / OutSeconds);
            _restFor -= delta;
            if (_rest is { } r && (_restFor <= 0 || him.Crouched != r.Low || Engine.GetProcessFrames() - him.MovedOn <= 1)) _rest = null;
        }
        _slit = Mathf.MoveToward(_slit, him.OutAt is not null ? 1f : 0f, delta / OutSeconds);
    }

    private Vector3 PastThePost(Actor him, Vector3 eyes)
    {
        var way = (eyes - him.Feet) with { Y = 0 };
        return way.Length() < 0.05f ? eyes : eyes + way.Normalized() * Room(eyes, way.Normalized(), Post);
    }

    private void Forgets() => (_outs, _slit, _rest) = (0, 0, null);

    /// <summary>Where it is on its way out. His head can go straight to where his eyes are going, that is what the rules asked; the lens draws in to that line as it goes.</summary>
    private Vector3 OnItsWay(Vector3 head, Vector3 at)
    {
        var k = Mathf.SmoothStep(0f, 1f, _outs);
        var line = head.Lerp(_eyes, k);
        var off = (at - head) * (1 - k) * (1 - k);
        var far = off.Length();
        return far < 0.01f ? line : line + off / far * Room(line, off / far, far);
    }
}
