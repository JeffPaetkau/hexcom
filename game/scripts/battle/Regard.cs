using Godot;

namespace Hexcom.Game.Play;

/// <summary>
/// Where the player looks with the soldier's eyes: a heading of its own, which only the hand and the turning keys change, and never the hexes he walks over.
/// To the side it goes as far as his head does. Pushed on beyond that, his body has to come along, and that is for the rules to allow, a slice at a time.
/// </summary>
public sealed class Regard
{
    /// <summary>
    /// How far his head turns on his body, degrees. With half of the lens on top it is just what the rules let a man see who suspects nothing, 100 to either
    /// side. A wider screen shows more at once, and so he may turn it less.
    /// </summary>
    public static float FreeFor(float across) => Mathf.Clamp(Sees - across / 2f, 15f, 60f);

    private const float Sees = 100f;

    public float Free { get; set; } = 60f;

    /// <summary>So far the hand has to go on against the stop before his body moves, degrees, and how soon that is forgotten when it rests, seconds.</summary>
    private const float Slip = 10f, Forgets = 0.4f;

    /// <summary>No more than this is kept in hand while his body comes along: else he would go on turning long after the hand has stopped.</summary>
    private const float Most = 40f;

    private const float Up = 35f, DownTo = 35f;

    private float _bearing, _still, _body, _loose;
    private bool _carried, _comes, _placed;

    /// <summary>Where the lens looks, degrees; downwards is positive for the tilt.</summary>
    public float Bearing { get; private set; }
    public float Tilt { get; private set; }

    /// <summary>His body is to go on turning this way: 1 right, -1 left, 0 not at all.</summary>
    public int Way { get; private set; }

    public void Take(float bearing, float tilt)
    {
        (_bearing, Bearing, Tilt) = (bearing, bearing, Mathf.Clamp(tilt, -Up, DownTo));
        // Taking aim he may have looked further round than his neck goes: from there the lens comes back with the hand, and not by a leap.
        _loose = 180f;
        (_comes, _placed, _carried, Way) = (false, false, false, 0);
    }

    /// <summary>The hand moved by so many degrees.</summary>
    public void Hand(float right, float down)
    {
        _bearing += right;
        Tilt = Mathf.Clamp(Tilt + down, -Up, DownTo);
        if (Mathf.Abs(right) > 0.01f) _still = 0;
    }

    /// <summary>A key turns him: his body goes round, and his head stays on it as it was.</summary>
    public void Carried(bool so) => _carried = so;

    /// <param name="body">Where his body is drawn facing, degrees.</param>
    /// <param name="ordered">Where it will face when all that was ordered is done.</param>
    /// <param name="can">He could pay for one more slice, and may be told.</param>
    public void Step(float delta, float body, float ordered, bool can)
    {
        if (_placed && _carried) _bearing += Mathf.RadToDeg(Mathf.AngleDifference(Mathf.DegToRad(_body), Mathf.DegToRad(body)));
        (_body, _placed) = (body, true);
        _still += delta;

        var off = Off(body, _bearing);
        _loose = Mathf.Max(Free, Mathf.Min(_loose, Mathf.Abs(off)));
        var over = Mathf.Abs(off) - _loose;
        if (over > 0)
        {
            // Not to be had, or only a slip of the hand: it is as if the hand had not moved.
            var kept = !can && !_comes ? 0f : _still > Forgets && !_comes ? Mathf.MoveToward(over, 0f, 60f * delta) : Mathf.Min(over, Most);
            _bearing = body + Mathf.Sign(off) * (_loose + kept);
            off = Off(body, _bearing);
        }
        Bearing = Mathf.PosMod(body + Mathf.Clamp(off, -_loose, _loose), 360f);

        var left = Mathf.Abs(Off(ordered, _bearing)) - _loose;
        _comes = !_carried && can && left > (_comes ? 1f : Slip);
        Way = _comes ? Mathf.Sign(Off(ordered, _bearing)) : 0;
    }

    private static float Off(float from, float to) => Mathf.RadToDeg(Mathf.AngleDifference(Mathf.DegToRad(from), Mathf.DegToRad(to)));
}
