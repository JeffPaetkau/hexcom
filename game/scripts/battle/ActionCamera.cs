using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Play;

/// <summary>
/// Cuts to where it happens: over the shoulder of whoever shoots, close to whoever is hit, to the place a grenade comes down, to somebody seen for the first
/// time. It stands still but for a slow drift, and cuts back. Where no place is found from which it can be seen without a wall, a hill or a back before the
/// lens, there is no cut.
/// </summary>
public sealed class ActionCamera : ILensHolder
{
    /// <summary>So near to anything solid the lens never comes, and so near to anybody, metres.</summary>
    private const float OffWalls = 0.22f, OffPeople = 0.55f;

    /// <summary>However long what it waits for takes, seconds.</summary>
    private const float AtMost = 7f;

    private readonly Solids _solids;
    private readonly Func<float, float, float> _ground;
    private readonly Func<IEnumerable<Actor>> _people;

    private (LensPose From, LensPose To)? _shot;
    private float _since, _left;
    private bool _waits;
    private Func<bool>? _until;
    private float? _over;

    /// <summary>How long the last picture stayed when what it waited for had happened (<see cref="Done"/>): for the tests.</summary>
    public float? After { get; private set; }
    private float _patience;

    public ActionCamera(Solids solids, Func<float, float, float> ground, Func<IEnumerable<Actor>> people) => (_solids, _ground, _people) = (solids, ground, people);

    public bool Holding => _shot is not null;

    /// <summary>It was cut to another place in this frame: what fades elsewhere is to be there at once.</summary>
    public ulong CutOn { get; private set; }

    /// <summary>What is sharp in this picture, and how deep; null for all of it.</summary>
    public ShotFocus? Focus { get; private set; }

    /// <summary>For tests: how many cuts there were, and how many found no place.</summary>
    public int Cuts { get; private set; }
    public float Since => _since;
    public int Blocked { get; private set; }

    /// <summary>What was in the way where no place was found last, and how often.</summary>
    public string Told { get; set; } = "";
    private readonly Dictionary<string, int> _hindered = new();
    private bool No(string why) { _hindered[why] = _hindered.GetValueOrDefault(why) + 1; return false; }

    /// <summary>How long the picture stays once what it is for has happened.</summary>
    /// <param name="when">If it takes a while to happen: it is over when this holds, or after two seconds.</param>
    public void Done(float seconds, Func<bool>? when = null)
    {
        if (!Holding) return;
        _until = when;
        if (when is not null) { (_waits, _left, _patience) = (true, seconds, 2f); return; }
        (_waits, _left) = (false, Mathf.Max(seconds, _waits ? 0 : _left));
    }

    public void CutBack()
    {
        if (Holding) (CutOn, After) = (Engine.GetProcessFrames(), _over is { } at ? _since - at : null);
        (_shot, Focus) = (null, null);
    }

    public LensPose? Carry(float delta, LensPose free)
    {
        if (_shot is not { } shot) return null;
        _since += delta;
        if (_until is { } over && ((_patience -= delta) <= 0 || over())) (_until, _waits, _over) = (null, false, _since);
        if (!_waits) _left -= delta;
        if (_since > AtMost || !_waits && _left <= 0) { CutBack(); return null; }
        // Two seconds take it half the way, and it never stops: a picture that stands quite still looks as if the game did.
        var t = 1f - Mathf.Exp(-_since * 0.35f);
        return shot.From with { At = shot.From.At.Lerp(shot.To.At, t), Yaw = Mathf.LerpAngle(shot.From.Yaw, shot.To.Yaw, t), Pitch = Mathf.Lerp(shot.From.Pitch, shot.To.Pitch, t) };
    }

    /// <summary>From behind him, past the shoulder that gives the better view, with his target in the picture.</summary>
    /// <param name="his">Where his head is when he shoots, if it is not there yet.</param>
    /// <param name="at">Whom he shoots at: his head is enough, for he may well stand behind something.</param>
    public bool OverShoulder(Actor shooter, Vector3 target, Vector3? his = null, Actor? at = null)
    {
        var head = his ?? HeadOf(shooter);
        var seen = at is null ? target : HeadOf(at);
        var ahead = Level(target - head);
        var right = ahead.Cross(Vector3.Up);
        var far = head.DistanceTo(target);
        // The further the target, the longer the lens, so that he is a fifth of the picture's height; and the further back it stands, so that the shoulder does not fill it.
        var wide = Mathf.Clamp(Mathf.RadToDeg(1.8f / Mathf.Max(far, 1f)) * 5f, 13f, 40f);
        var longer = 40f / wide;
        // Past either shoulder, and if something low is in the way from a little higher, before it is given up.
        return Best(from up in new[] { 0.16f, 0.5f, 0.9f, 1.3f } from side in new[] { 1f, -1f } from back in new[] { 1.5f * longer, 1.15f * longer, 1.9f * longer, 1.3f } from aside in new[] { 0.62f, 0.45f, 0.95f, 0.22f }
                    let stand = head - ahead * back + right * side * aside + Vector3.Up * up
                    // What he shoots at a little beside the middle, and he himself on the other side of it.
                    let look = target + right * side * Mathf.Min(0.10f * far, 0.9f * longer) / longer + Vector3.Up * 0.1f
                    select (stand, look, wide, stand + ahead * 0.35f + right * side * 0.06f), new[] { (seen, 1.1f) }, shooter, far > 3f, seen);
    }

    /// <summary>Close to somebody, from the side things come from, so that who did it may be seen behind him or what hit him before him.</summary>
    /// <param name="falls">He goes down: from further off and lower, so that he is still in the picture when he lies there.</param>
    public bool CloseOn(Actor who, Vector3 from, bool falls = false)
    {
        var chest = who.Chest;
        var toward = Level(from - chest);
        return Best(from turn in new[] { 38f, -38f, 62f, -62f, 95f, -95f, 140f, -140f } from away in falls ? new[] { 4.6f, 3.8f, 5.6f, 3f } : new[] { 3.7f, 2.8f, 4.6f }
                    let way = toward.Rotated(Vector3.Up, Mathf.DegToRad(turn))
                    let at = chest + way * away + Vector3.Up * 0.35f
                    select (at, chest.Lerp(who.Feet, falls ? 0.4f : 0.25f), 38f, at - way * 0.5f), new[] { (chest, 0.4f), (who.Feet + Vector3.Up * 0.5f, 0.4f) }, null, true, chest);
    }

    /// <summary>A place where something comes down, from some way off and above.</summary>
    public bool On(Vector3 place, Vector3 from)
    {
        var toward = Level(from - place);
        return Best(from turn in new[] { 40f, -40f, 75f, -75f, 120f, -120f, 180f } from away in new[] { 8f, 6.5f, 10f } from up in new[] { 2.6f, 4f }
                    let way = toward.Rotated(Vector3.Up, Mathf.DegToRad(turn))
                    let at = place + way * away + Vector3.Up * up
                    select (at, place + Vector3.Up * 0.7f, 44f, at - way * 0.6f), new[] { (place + Vector3.Up * 0.6f, 0.5f) }, null, true);
    }

    /// <param name="ways">Where the lens could stand, at what it looks, how wide, and where it drifts to; the best first.</param>
    /// <param name="sees">What has to be in clear view, and how far before it something may stand.</param>
    private bool Best(IEnumerable<(Vector3 At, Vector3 Look, float Wide, Vector3 To)> ways, (Vector3 At, float Slack)[] sees, Actor? his, bool wanted, Vector3? sharp = null)
    {
        _hindered.Clear();
        var began = Time.GetTicksUsec();
        // First with nothing near at the edges of the picture either; a wall at one side is better than no picture, but only just.
        if (wanted)
            foreach (var open in new[] { true, false })
            foreach (var (at, look, wide, to) in ways)
            {
                if (open && !Open(at, look, wide) || !Stands(at, his) || !Stands(to, his) || sees.Any(s => !Clear(at, s.At, s.Slack, his) || !Clear(to, s.At, s.Slack, his))) continue;
                _shot = (Pose(at, look, wide), Pose(to, look, wide));
                Focus = sharp is { } man ? ShotFocus.On(at, man, Mathf.Max(1.6f, at.DistanceTo(man) * 0.2f)) : null;
                (_until, _over) = (null, null);
                (_since, _left, _waits, CutOn) = (0, 0, true, Engine.GetProcessFrames());
                Cuts++;
                return true;
            }
        Blocked++;
        Told = $"{(Time.GetTicksUsec() - began) / 1000.0:0.0} ms, hindered by " + string.Join(", ", _hindered.Select(h => $"{h.Value} {h.Key}"));
        return false;
    }

    /// <summary>Nothing solid close before the lens at either side of the picture, at the height it looks.</summary>
    private bool Open(Vector3 at, Vector3 look, float wide)
    {
        var way = at.DirectionTo(look);
        foreach (var share in new[] { -1.5f, -0.8f, 0.8f, 1.5f })
            if (_solids.First(at, way.Rotated(Vector3.Up, Mathf.DegToRad(wide * 0.5f * share)), 2.2f) is not null) return false;
        return true;
    }

    private static LensPose Pose(Vector3 at, Vector3 look, float wide)
    {
        var way = look - at;
        return new LensPose(at, Mathf.Atan2(way.X, -way.Z), Mathf.Atan2(-way.Y, new Vector2(way.X, way.Z).Length()), wide, 0.08f);
    }

    private static Vector3 Level(Vector3 way) => (way with { Y = 0 }) is var flat && flat.LengthSquared() > 1e-4f ? flat.Normalized() : Vector3.Forward;

    private static Vector3 HeadOf(Actor who) => who.Figure.HeadTop + Vector3.Down * 0.12f;

    /// <summary>In nothing and right beside nothing, over the ground, and in nobody's face.</summary>
    private bool Stands(Vector3 at, Actor? his)
    {
        if (at.Y < _ground(at.X, at.Z) + 0.35f || _solids.Depth(at) > 0) return No("in something");
        for (var i = 0; i < 8; i++)
            if (_solids.First(at, Vector3.Forward.Rotated(Vector3.Up, i * Mathf.Tau / 8), OffWalls) is not null) return No("beside something");
        if (_solids.First(at, Vector3.Up, OffWalls) is not null) return false;
        return !_people().Any(p => p != his && p.Feet.Y < at.Y + 0.3f && p.Feet.Y > at.Y - 2.3f && new Vector2(p.Feet.X - at.X, p.Feet.Z - at.Z).Length() < OffPeople) || No("in somebody's face");
    }

    private bool Clear(Vector3 from, Vector3 to, float slack, Actor? his)
    {
        var (way, far) = (from.DirectionTo(to), from.DistanceTo(to));
        if (_solids.First(from, way, far) is { } wall && wall < far - slack) return No($"something {wall:0} of {far:0} m before the lens");
        for (var t = 0.5f; t < far - slack; t += 0.5f) if (from + way * t is var p && p.Y < _ground(p.X, p.Z) + 0.05f) return No("the ground");
        // Nobody else's back in between.
        foreach (var other in _people())
        {
            if (other == his || other.Chest.DistanceTo(to) < 0.9f) continue;
            var along = (other.Chest - from).Dot(way);
            if (along > 0 && along < far && (from + way * along).DistanceTo(other.Chest) < 0.45f) return No("somebody's back");
        }
        return true;
    }
}
