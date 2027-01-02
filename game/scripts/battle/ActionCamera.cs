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
public sealed partial class ActionCamera : ILensHolder
{
    /// <summary>So near to anything solid the lens never comes, and so near to anybody, metres.</summary>
    private const float OffWalls = 0.22f, OffPeople = 0.55f;

    /// <summary>More than this share of him lost in smoke or dust, and he is not to be seen.</summary>
    public const float Thickest = 0.42f;

    /// <summary>However long what it waits for takes, seconds.</summary>
    private const float AtMost = 7f;

    private readonly Solids _solids;
    private readonly Func<float, float, float> _ground;
    private readonly Func<IEnumerable<Actor>> _people;
    private readonly Func<Vector3, Vector3, float> _haze;
    private readonly Func<Vector3, Vector3, string?, string?> _drawn;

    private (LensPose From, LensPose To)? _shot;
    private float _since, _left;

    /// <summary>Past whose shoulder it looks, and how far the lens has gone aside for his head.</summary>
    private Actor? _by;
    private Vector3 _gone;
    private bool _fresh;

    /// <summary>It is of a burst; how long it has stayed on for its dust, and how long he has been out of that.</summary>
    private bool _bursts;
    private float _stays, _clear;
    private bool _waits;
    private Func<bool>? _until;
    private float? _over;

    /// <summary>How long the last picture stayed when what it waited for had happened (<see cref="Done"/>): for the tests.</summary>
    public float? After { get; private set; }
    private float _patience;

    public ActionCamera(Solids solids, Func<float, float, float> ground, Func<IEnumerable<Actor>> people, Func<Vector3, Vector3, float> haze, Func<Vector3, Vector3, string?, string?> drawn)
        => (_solids, _ground, _people, _haze, _drawn) = (solids, ground, people, haze, drawn);

    public bool Holding => _shot is not null || _flight is not null;

    /// <summary>It was cut to another place in this frame: what fades elsewhere is to be there at once.</summary>
    public ulong CutOn { get; private set; }

    /// <summary>What is sharp in this picture, and how deep; null for all of it.</summary>
    public ShotFocus? Focus => Softly(_focus);
    private ShotFocus? _focus;

    /// <summary>The house whose roof is off in this picture; every other is shut.</summary>
    public string? Opens { get; private set; }

    /// <summary>Whom the picture is of.</summary>
    public Actor? Of { get; private set; }

    /// <summary>For tests: how many cuts there were, and how many found no place.</summary>
    public int Cuts { get; private set; }
    public float Since => _flight is null ? _since : _flown;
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
        Ends();
    }

    public LensPose? Carry(float delta, LensPose free)
    {
        _free = free;
        if (_flight is not null) return Fly(delta, free);
        if (_shot is not { } shot) return null;
        _since += delta;
        if (_until is { } over && ((_patience -= delta) <= 0 || over())) (_until, _waits, _over) = (null, false, _since);
        if (!_waits) _left -= delta;
        var ends = !_waits && _left <= 0;
        // Nobody has him in sight any more: then it is a picture of nobody.
        if (_bursts && Of is { Showing: Showing.Hidden }) { CutBack(); return null; }
        if (InDust(shot.To.At, delta, ends)) ends = false;
        ends |= Gone(shot.From.At, delta);
        if (_since > AtMost || ends) { CutBack(); return null; }
        return Drift(shot, delta);
    }

    private LensPose Drift((LensPose From, LensPose To) shot, float delta)
    {
        // Two seconds take it half the way, and it never stops: a picture that stands quite still looks as if the game did.
        var t = 1f - Mathf.Exp(-_since * 0.35f);
        var at = shot.From.At.Lerp(shot.To.At, t);
        MakeWay(at, delta);
        return Aside(shot.From with { At = at + _gone, Yaw = Mathf.LerpAngle(shot.From.Yaw, shot.To.Yaw, t), Pitch = Mathf.Lerp(shot.From.Pitch, shot.To.Pitch, t) }, delta);
    }

    private float _away;

    /// <summary>It is over, and he has drawn back behind something: of nobody the picture need not stay.</summary>
    private bool Gone(Vector3 at, float delta)
    {
        if (_since <= delta) _away = 0;
        if (_bursts || _waits || Of is not { } of) return false;
        _away = _drawn(at, of.Chest, Opens) is not null && _drawn(at, HeadOf(of), Opens) is not null ? _away + delta : 0;
        return _away > 0.25f;
    }

    /// <summary>Whoever a burst hit is seen before the picture goes, and for a moment; but it stays no more than a second longer for that.</summary>
    private bool InDust(Vector3 at, float delta, bool over)
    {
        if (!_bursts || Of is not { } man) return false;
        var head = HeadOf(man);
        // By any of him, for where he lies or stands in it is not the same all the way up.
        _clear = new[] { head, man.Feet.Lerp(head, 0.5f) }.Any(one => _haze(at, one) < 0.75f) ? _clear + delta : 0;
        return over && _clear < 0.4f && (_stays += delta) <= 1f;
    }

    /// <summary>From behind him, past the shoulder that gives the better view, with his target in the picture.</summary>
    /// <param name="his">Where his head is when he shoots, if it is not there yet.</param>
    /// <param name="at">Whom he shoots at: his head is enough, for he may well stand behind something.</param>
    /// <param name="hit">He will be hit, and then his head is not enough: see <see cref="Struck"/>.</param>
    public bool OverShoulder(Actor shooter, Vector3 target, Vector3? his = null, Actor? at = null, bool hit = false)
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
        var any = Best(from up in new[] { 0.16f, 0.5f, 0.9f, 1.3f } from side in new[] { 1f, -1f } from back in new[] { 1.5f * longer, 1.15f * longer, 1.9f * longer, 1.3f } from aside in new[] { 0.62f, 0.45f, 0.95f, 0.22f }
                    let stand = head - ahead * back + right * side * aside + Vector3.Up * up
                    // What he shoots at a little beside the middle, and he himself on the other side of it.
                    let look = target + right * side * Mathf.Min(0.10f * far, 0.9f * longer) / longer + Vector3.Up * 0.1f
                    let to = stand + ahead * 0.35f + right * side * 0.06f
                    where Past(stand, head, seen) && Past(to, head, seen)
                    select (stand, look, wide, to), hit && at is not null ? Struck(at, head) : new[] { (seen, 0.35f) }, shooter, at ?? shooter, far > 3f, seen);
        if (any && at is not null) _by = shooter;
        return any;
    }

    /// <summary>
    /// The place is chosen before he raises his weapon, and then he takes up to half a metre from whatever he stands beside: his helmet was before his target in most of
    /// such a shot. So the lens goes aside for his head, to whichever side is nearer and free, or over it.
    /// </summary>
    private void MakeWay(Vector3 at, float delta)
    {
        const float least = 0.28f, room = 0.33f;
        if (_by is not { Down: false } by || Of is not { Down: false } man) return;
        Vector3 head = HeadOf(by), to = HeadOf(man), way = Level(to - at), right = way.Cross(Vector3.Up);
        float deep = (head - at).Dot(way), far = (to - at).Dot(way);
        if (deep < 0.2f || deep > far - 0.5f) return;
        var share = deep / far;
        bool Hides(Vector3 off, out float aside, out float over)
        {
            var line = (at + off).Lerp(to, share);
            (aside, over) = ((head - line).Dot(right), line.Y - head.Y);
            return Mathf.Abs(aside) < least && over < least;
        }
        if (Hides(_gone, out _, out _))
        {
            _ = Hides(Vector3.Zero, out var aside, out var over);
            // To the side it is on already, if it is not much further.
            var ways = new[] { right * ((aside - room) / (1 - share)), right * ((aside + room) / (1 - share)), Vector3.Up * ((room - over) / (1 - share)) };
            var wants = ways.Where(w => w.Length() < 1f && _solids.First(at, w.Normalized(), w.Length() + OffWalls) is null && Clear(at + w, to, 0.35f, by, Opens))
                .OrderBy(w => w.DistanceTo(_gone)).Cast<Vector3?>().FirstOrDefault();
            if (wants is { } there) _gone = _fresh ? there : _gone + ((there - _gone) * (1 - Mathf.Exp(-delta / 0.1f))).LimitLength(1.8f * delta);
        }
        _fresh = false;
    }

    /// <summary>The shooter's own helmet and back do not stand before the one he shoots at.</summary>
    private bool Past(Vector3 from, Vector3 head, Vector3 to)
    {
        float Off(Vector3 high, Vector3 low) => Geometry3D.GetClosestPointsBetweenSegments(from, to, high, low) is { Length: 2 } two ? two[0].DistanceTo(two[1]) : 0;
        return Off(head + Vector3.Up * 0.05f, head + Vector3.Down * 0.15f) > 0.27f && Off(head + Vector3.Down * 0.35f, head + Vector3.Down * 0.9f) > 0.34f || No("his own back");
    }

    /// <summary>
    /// What is to be seen of somebody who is about to be hit: his head and his shoulders, and room about them. It knocks him a foot down and aside, and whoever showed
    /// no more than his helmet over something, or past a door's frame, is then behind it, with the number of his wound standing over a crate.
    /// </summary>
    private static (Vector3, float)[] Struck(Actor who, Vector3 from)
    {
        var (head, aside) = (HeadOf(who), Level(who.Chest - from).Cross(Vector3.Up) * 0.24f);
        return new[] { (head, 0.2f), (head + Vector3.Down * 0.36f, 0.2f), (head + Vector3.Down * 0.3f + aside, 0.2f), (head + Vector3.Down * 0.3f - aside, 0.2f) };
    }

    /// <summary>Somebody is hit who can not be seen so past whoever shoots: from any side and if need be from above, over what he stands behind. On a tower that is over its parapet.</summary>
    public bool CloseOnHit(Actor who, Vector3 from)
    {
        var toward = Level(from - who.Chest);
        return Best(from up in new[] { 0.35f, 1.3f, 2.3f, 3.3f } from turn in new[] { 38f, -38f, 62f, -62f, 95f, -95f, 140f, -140f } from away in new[] { 3.7f, 2.8f, 4.6f }
                    let way = toward.Rotated(Vector3.Up, Mathf.DegToRad(turn))
                    let at = who.Chest + way * away + Vector3.Up * up
                    select (at, who.Chest.Lerp(who.Feet, 0.15f), 38f, at - way * 0.5f), Struck(who, from), null, who, true, who.Chest);
    }

    /// <summary>It has reached the one the picture is of.</summary>
    public void Lands(Actor on) => Hit |= Holding && on == Of;

    /// <summary>Whoever the picture is of has been hit in it.</summary>
    public bool Hit { get; private set; }

    /// <summary>Close to somebody, from the side things come from, so that who did it may be seen behind him or what hit him before him.</summary>
    /// <param name="falls">He goes down: from further off and lower, so that he is still in the picture when he lies there.</param>
    public bool CloseOn(Actor who, Vector3 from, bool falls = false)
    {
        var chest = who.Chest;
        var toward = Level(from - chest);
        // Whoever falls is hit first: of him all of it is wanted, and where he lies as well.
        var body = new[] { (chest, 0.35f), (who.Feet + Vector3.Up * 0.5f, 0.35f) };
        return Best(from turn in new[] { 38f, -38f, 62f, -62f, 95f, -95f, 140f, -140f } from away in falls ? new[] { 4.6f, 3.8f, 5.6f, 3f } : new[] { 3.7f, 2.8f, 4.6f }
                    let way = toward.Rotated(Vector3.Up, Mathf.DegToRad(turn))
                    let at = chest + way * away + Vector3.Up * 0.35f
                    select (at, chest.Lerp(who.Feet, falls ? 0.4f : 0.25f), 38f, at - way * 0.5f), falls ? Struck(who, from).Concat(body).ToArray() : body, null, who, true, chest);
    }

    /// <summary>
    /// Where something bursts, and of it somebody it hurts: from beyond him, as high as he is, with the burst behind him and its dust not before him. In a room that
    /// is in the room. If nobody can be seen so, from above, and a house has its roof off for it.
    /// </summary>
    /// <param name="hurt">Whom it may be of, those it matters most for first.</param>
    /// <param name="harmed">How many of them it does something to. Of the others there is a picture only with the burst itself in it: without, it would be of a man who stands there.</param>
    /// <param name="dust">How much of what is at the other end will be lost in the dust of it. It is half a second in the air and a good second hangs there: whoever is not seen through that is not seen for the better part.</param>
    public bool Burst(Vector3 place, Vector3 thrown, IReadOnlyList<Actor> hurt, int harmed, Func<Vector3, Vector3, float> dust)
    {
        var before = Blocked;
        foreach (var man in hurt)
        {
            var away = Level(man.Chest - place is var off && new Vector2(off.X, off.Z).Length() > 0.4f ? off : place - thrown);
            var aside = (place + Vector3.Up * 0.5f - man.Chest).LimitLength(0.8f);
            if (Best(from turn in new[] { 28f, -28f, 55f, -55f, 85f, -85f, 120f, -120f, 0f, 155f, -155f } from back in new[] { 3.4f, 4.4f, 2.6f, 5.6f }
                     let way = away.Rotated(Vector3.Up, Mathf.DegToRad(turn))
                     let at = man.Chest + way * back + Vector3.Up * 0.3f
                     where Seen(man, at)
                     select (at, man.Chest + aside, 46f, at - way * 0.4f), Wanted(man), null, man, true)) { (Blocked, _bursts) = (before, true); return true; }
        }
        foreach (var man in hurt)
        {
            var home = ((Hexcom.Game.Fx.IRoom)_solids).Inside(man.Chest);
            if (Best(from high in new[] { 6.5f, 8f, 5f } from off in new[] { 4f, 2.5f } from turn in new[] { 40f, -40f, 90f, -90f, 140f, -140f, 0f, 180f }
                     let way = Level(thrown - place).Rotated(Vector3.Up, Mathf.DegToRad(turn))
                     let at = man.Feet + way * off + Vector3.Up * high
                     where Seen(man, at)
                     select (at, man.Chest.Lerp(place, Hurts(man) ? 0.3f : 0.5f), 42f, at - way * 0.3f), Wanted(man), null, man, true, null, home)) { (Blocked, _bursts) = (before, true); return true; }
        }
        Blocked = before + 1;
        return false;

        bool Seen(Actor man, Vector3 at) => dust(at, man.Chest) < 0.45f || dust(at, HeadOf(man)) < 0.45f || No("its own dust");

        bool Hurts(Actor man) => hurt.Take(harmed).Contains(man);

        (Vector3, float)[] Wanted(Actor man)
        {
            var his = new[] { (man.Chest, 0.35f), (HeadOf(man), 0.3f) };
            return Hurts(man) ? his : his.Append((place + Vector3.Up * 0.5f, 0.8f)).ToArray();
        }
    }

    /// <summary>Whether what bursts there reaches him past walls and whatever else stands between, his head at least.</summary>
    public bool Reaches(Vector3 place, Actor man)
    {
        var from = place + Vector3.Up * 0.6f;
        return new[] { man.Chest, HeadOf(man) }.Any(at => at.DistanceTo(from) is var far && (far < 0.3f || _solids.First(from, from.DirectionTo(at), far) is null));
    }

    /// <summary>Two close together, one of whom does something to the other: low, and from the side, so that it is seen what. He is laid down, and is still in the picture there.</summary>
    public bool Beside(Actor one, Actor other)
    {
        var across = Level(other.Chest - one.Chest);
        var gap = new Vector2(other.Chest.X - one.Chest.X, other.Chest.Z - one.Chest.Z).Length();
        var middle = one.Chest.Lerp(other.Chest, 0.55f) with { Y = Mathf.Min(one.Feet.Y, other.Feet.Y) + 0.8f };
        var near = Mathf.Max(2.9f, (gap / 2 + 0.7f) / 0.62f);
        // In a narrow place from nearer by, with a wider lens.
        return Best(from place in new (float Far, float Wide)[] { (1f, 44f), (1.25f, 40f), (0.85f, 50f), (0.62f, 64f), (1.6f, 36f) } from turn in new[] { 82f, -82f, 62f, -62f, 105f, -105f, 42f, -42f, 128f, -128f, 20f, -20f, 155f, -155f } from up in new[] { 0.05f, 0.45f, 0.9f }
                    let way = across.Rotated(Vector3.Up, Mathf.DegToRad(turn))
                    let at = middle + way * near * place.Far + Vector3.Up * up
                    select (at, middle, place.Wide, at - way * 0.2f), new[] { (other.Chest, 0.35f), (one.Chest, 0.35f), (HeadOf(other), 0.3f), (middle with { Y = other.Feet.Y + 0.35f }, 0.3f) }, one, other, true, middle);
    }

    /// <summary>Somebody at work on a thing before him: from the side, past neither, as high as his hands. It is in a room, and a stand has little room behind it.</summary>
    public bool At(Actor who, Vector3 thing)
    {
        var toward = Level(thing - who.Chest);
        var middle = (thing + Vector3.Up * 0.35f).Lerp(HeadOf(who), 0.45f);
        return Best(from place in new[] { (2.6f, 46f), (2.1f, 54f), (3.3f, 40f), (1.6f, 66f) } from turn in new[] { 70f, -70f, 50f, -50f, 88f, -88f, 104f, -104f, 32f, -32f } from up in new[] { 0.1f, 0.5f, 0.9f }
                    let way = toward.Rotated(Vector3.Up, Mathf.DegToRad(turn))
                    let at = middle + way * place.Item1 + Vector3.Up * up
                    select (at, middle, place.Item2, at - way * 0.2f), new[] { (HeadOf(who), 0.3f), (thing + Vector3.Up * 0.4f, 0.8f) }, null, who, true, HeadOf(who));
    }

    /// <param name="ways">Where the lens could stand, at what it looks, how wide, and where it drifts to; the best first.</param>
    /// <param name="sees">What has to be in clear view, and how far before it something may stand.</param>
    /// <param name="his">Past whose shoulder: he may be near, and in the way.</param>
    /// <param name="of">Whom it is of.</param>
    /// <param name="opens">The house whose roof is taken off for it.</param>
    private bool Best(IEnumerable<(Vector3 At, Vector3 Look, float Wide, Vector3 To)> ways, (Vector3 At, float Slack)[] sees, Actor? his, Actor of, bool wanted, Vector3? sharp = null, string? opens = null)
    {
        _hindered.Clear();
        var began = Time.GetTicksUsec();
        // With nothing near at the edges of the picture either; a wall at one side is better than no picture, but only just.
        (Vector3 At, Vector3 Look, float Wide, Vector3 To)? found = null;
        var rank = -1;
        if (wanted)
            foreach (var (at, look, wide, to) in ways)
            {
                if (sees.Any(s => !Framed(at, look, wide, s.At) || !Framed(to, look, wide, s.At))) continue;
                // How near the nearest thing is at its edges: far enough, a good step off, or right before the lens.
                var open = Open(at, look, wide, 2.2f) ? 2 : Open(at, look, wide, 1.1f) ? 1 : 0;
                if (open <= rank || !Stands(at, his, opens) || !Stands(to, his, opens) || sees.Any(s => !Clear(at, s.At, s.Slack, his, opens) || !Clear(to, s.At, s.Slack, his, opens))) continue;
                (found, rank) = ((at, look, wide, to), open);
                if (open == 2) break;
            }
        if (found is { } best)
        {
            _shot = (Pose(best.At, best.Look, best.Wide), Pose(best.To, best.Look, best.Wide));
            _focus = sharp is { } man ? ShotFocus.On(best.At, man, Mathf.Max(1.6f, best.At.DistanceTo(man) * 0.2f)) : null;
            (_until, _over, Opens, Of) = (null, null, opens, of);
            (_since, _left, _waits, CutOn) = (0, 0, true, Engine.GetProcessFrames());
            (_by, _gone, _fresh, _bursts, _stays, _clear) = (null, Vector3.Zero, true, false, 0, 0);
            Hit = false;
            Cuts++;
            return true;
        }
        Blocked++;
        Told = $"{(Time.GetTicksUsec() - began) / 1000.0:0.0} ms, hindered by " + string.Join(", ", _hindered.Select(h => $"{h.Value} {h.Key}"));
        return false;
    }

    /// <summary>Nothing solid close before the lens at either side of the picture, at the height it looks.</summary>
    private bool Open(Vector3 at, Vector3 look, float wide, float near)
    {
        var way = at.DirectionTo(look);
        foreach (var share in new[] { -1.5f, -0.8f, 0.8f, 1.5f })
            if (_solids.First(at, way.Rotated(Vector3.Up, Mathf.DegToRad(wide * 0.5f * share)), near) is not null) return false;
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
    private bool Stands(Vector3 at, Actor? his, string? opens)
    {
        if (_solids.Roof(at, at + Vector3.Up * 0.3f, opens) is not null) return No("in a roof or close over one");
        if (at.Y < _ground(at.X, at.Z) + 0.35f || _solids.Depth(at) > 0) return No("in something");
        for (var i = 0; i < 8; i++)
            if (_solids.First(at, Vector3.Forward.Rotated(Vector3.Up, i * Mathf.Tau / 8), OffWalls) is not null) return No("beside something");
        if (_solids.First(at, Vector3.Up, OffWalls) is not null) return false;
        return !_people().Any(p => p != his && p.Feet.Y < at.Y + 0.3f && p.Feet.Y > at.Y - 2.3f && new Vector2(p.Feet.X - at.X, p.Feet.Z - at.Z).Length() < OffPeople) || No("in somebody's face");
    }

    /// <summary>It is in the picture at all, and not at its very edge.</summary>
    private bool Framed(Vector3 from, Vector3 look, float wide, Vector3 at)
    {
        var ahead = from.DirectionTo(look);
        var right = Level(ahead).Cross(Vector3.Up);
        var (off, half) = (at - from, Mathf.Tan(Mathf.DegToRad(wide / 2)));
        var deep = off.Dot(ahead);
        return deep > 0.3f && Mathf.Abs(off.Dot(right)) < deep * half * 1.6f && Mathf.Abs(off.Dot(right.Cross(ahead))) < deep * half * 0.92f || No("out of the picture");
    }

    private bool Clear(Vector3 from, Vector3 to, float slack, Actor? his, string? opens)
    {
        if (_solids.Roof(from, to, opens) is { } roof) return No($"the roof of {roof}");
        var (way, far) = (from.DirectionTo(to), from.DistanceTo(to));
        if (_solids.First(from, way, far) is { } wall && wall < far - slack) return No($"something {wall:0} of {far:0} m before the lens");
        // And not just past an edge: what is drawn has rims and caps its box has not, and close to the lens a hand's breadth is half the picture.
        var beside = Level(way).Cross(Vector3.Up);
        foreach (var off in new[] { Vector3.Down, Vector3.Up, beside, -beside })
        {
            Vector3 a = from + off * 0.14f, b = to + off * 0.06f;
            if (_solids.First(a, a.DirectionTo(b), far) is { } edge && edge < far - slack) return No("something at the edge");
        }
        for (var t = 0.5f; t < far - slack; t += 0.5f) if (from + way * t is var p && p.Y < _ground(p.X, p.Z) + 0.05f) return No("the ground");
        if (_haze(from, to) > Thickest) return No("smoke or dust");
        // Nobody else's back in between.
        foreach (var other in _people())
        {
            if (other == his || other.Chest.DistanceTo(to) < 0.9f) continue;
            var along = (other.Chest - from).Dot(way);
            if (along > 0 && along < far && (from + way * along).DistanceTo(other.Chest) < 0.45f) return No("somebody's back");
        }
        // Last, for it takes the longest: what is really drawn there.
        return _drawn(from, to - way * slack, opens) is null || No("something drawn past its box");
    }
}
