using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Fx;

/// <summary>Him whom one sees with, as far as his ears have to do with it.</summary>
/// <param name="Who">Any number that is his alone.</param>
/// <param name="Head">The middle of his head.</param>
/// <param name="Ahead">The way his face is turned.</param>
/// <param name="Building">Which one he is in, or null under the sky.</param>
/// <param name="Covered">How well his ears are covered, 0 to 1: nothing on them, or a helmet that is shut.</param>
/// <param name="Hurt">How much of his health is gone, 0 to 1.</param>
/// <param name="Pace">Metres a second as he would say it himself, however fast things are played.</param>
public readonly record struct Ears(int Who, Vector3 Head, Vector3 Ahead, string? Building, float Covered, float Hurt, float Pace, bool Aims, bool Crouched)
{
    /// <summary>He does nothing any more, and does not breathe so that one would hear it.</summary>
    public bool Silent { get; init; }
}

// What he hears whom one sees with. The ear is where his is and turns with it; walls are walls, and an open door is where the yard comes in; and what is close to it is
// himself: cloth, boots, hands on the rifle, breath. None of it goes on by itself like a loop: each has a cause, or a long and uneven while between.
public partial class Sound
{
    /// <summary>From one man to the next, seconds: a plain cut in the picture, but an ear hears a jump as a click.</summary>
    private const float Over = 0.15f;

    /// <summary>How far to the sides things stand: from above, and for him, where the far ear gets some ten decibels less.</summary>
    private const float Level3D = 0.7f, His3D = 1.37f;

    private Ears? _he;
    private Transform3D _from = Transform3D.Identity, _put = Transform3D.Identity;
    private float _since = 100f, _share, _deaf, _deafTo, _hush, _open;
    private double _harks = -10, _asked = -10;
    private (Vector3 At, float Metres, int Walls)? _hole;
    private readonly HashSet<string> _breeze = new() { "his-wind", "his-grass" };
    private AudioStreamPlayer? _tone;
    private float _toneNow = Off;
    private readonly Dictionary<int, (float Spent, double When)> _spent = new();

    private float Wide3D => _he is null ? Level3D : His3D;

    /// <summary>Whom one hears with, or null from above.</summary>
    public int? With => _he?.Who;

    private double _quietTill = -10;

    /// <summary>Everything that always goes on steps back for so long: somebody has seen something, and the silence is the point of it.</summary>
    public void Still(float seconds) => (_quietTill, _harks) = (_now + seconds, _now + seconds - 1.1);

    /// <summary>For checks: whose ears these are and how they are.</summary>
    public string State => _he is { } his ? $"heard with {his.Who} in {his.Building ?? "the open"}, ears covered {his.Covered:0.0}, dull {_deaf:0.00}, out of breath {_exertion:0.00}, hurt {his.Hurt:0.00}, open {_open:0.00}" : "heard from above";

    /// <summary>Say every frame, instead of <see cref="Listen"/>, while the player sees with one of ours.</summary>
    public void ListenWith(Ears his)
    {
        _placed = true;
        _near = false;
        if (_muted) return;
        if (_he?.Who != his.Who)
        {
            // Everything is reckoned for the new one, so he has to be there first.
            var before = _he;
            Cut(his);
            Begin(his, before is null);
        }
        _he = his;
        (_into, _looked, _ear) = (his.Building, his.Head, his.Head);
        var ahead = his.Ahead with { Y = 0f };
        Put(new Transform3D(ahead.LengthSquared() < 0.01f ? Basis.Identity : Basis.LookingAt(ahead.Normalized()), _ear));
    }

    private void Put(Transform3D where)
    {
        if (_listener is null)
        {
            AddChild(_listener = new AudioListener3D());
            _listener.MakeCurrent();
            _since = 100f;
        }
        _put = where;
        _listener.GlobalTransform = _since < Over ? _from.InterpolateWith(where, Mathf.SmoothStep(0f, 1f, _since / Over)) : where;
    }

    /// <summary>Another pair of ears: what is sounding now goes over to what it is for them, and what was close to the last ones goes.</summary>
    private void Cut(Ears? next)
    {
        _from = _listener is { } ear ? ear.GlobalTransform : _put;
        _since = 0f;
        _he = next;
        if (next is { } his) (_into, _looked, _ear) = (his.Building, his.Head, his.Head);
        foreach (var voice in _voices)
        {
            if (!voice.Busy) continue;
            voice.Was = (voice.Level, voice.Dull);
            voice.Will = voice.Of is "own" ? (Off, 0f) : voice.Was.Value;
            // From above a sound is what it was when it began, and stays that.
            if (next is not null && voice.Player is AudioStreamPlayer3D && voice.At is { } at && voice.Carry > 0f && WayFrom(at, voice.Carry) is var way) voice.Will = (voice.Bare + way.Gain, way.Dull);
        }
        if (next is not null) foreach (var running in _loops.Values) Reckon(running, false);
        _asked = -10;
    }

    // ---- the way to his ear ------------------------------------------------------------------------------------------------------

    /// <summary>
    /// As from above, but the walls count for what they are, and what comes by an open door comes from the door. What is behind him has a little less of the top: that,
    /// and which ear, is how he tells where it is.
    /// </summary>
    private Way HisWay(Vector3 at, float carry)
    {
        var straight = at.DistanceTo(_ear);
        var (gain, dull, from) = Open(straight);
        string? his = null;
        Vector3? seems = null;
        if (Room is { } room)
        {
            his = room.Inside(at);
            var apart = his != _into;
            var walls = room.Between(at + Vector3.Up * 0.3f, _ear);
            var glazed = apart && walls == 0 && room.Glazed(at, _ear);
            if (walls > 0 || glazed)
            {
                (gain, dull, from) = glazed ? (gain - 9f, dull + 14f, 1400f) : apart ? (gain - 13f - 3f * Math.Min(walls - 1, 2), dull + 26f, 520f) : (gain - 6f * Math.Min(walls, 2), dull + 11f * Math.Min(walls, 2), 1000f);
                if ((his ?? _into) is not null && room.Gap(at, _ear) is { } gap)
                {
                    var (by, duller, above) = Open(gap.Metres);
                    (by, duller, above) = (by - 3f - 6f * gap.Walls, duller + 5f + 10f * gap.Walls, gap.Walls > 0 ? 1000f : 2400f);
                    if (by - duller * 0.3f > gain - dull * 0.3f)
                    {
                        (gain, dull, from) = (by, duller, above);
                        // It is still as far off as it is; only the way it comes is another.
                        seems = _ear + (gap.At - _ear).Normalized() * Math.Max(straight, 2f);
                    }
                }
            }
            else if (apart) (gain, dull) = (gain - 2f, dull + 3f);
        }
        dull += Behind(seems ?? at);
        return new Way(straight, gain, dull, from, straight / SpeedOfSound, his is not null, carry, seems);

        (float, float, float) Open(float metres)
        {
            // A shot at his own cheek is not twenty decibels louder than one in the next room, or nothing else could be heard at all.
            var near = Math.Max(metres, 3f);
            var fall = -20f * carry * MathF.Log10(near / 10f);
            return (near < 10f ? fall * 0.6f : fall, Math.Min(metres * 0.11f, 22f), Mathf.Lerp(5000f, 2200f, Math.Clamp(metres / 120f, 0f, 1f)));
        }
    }

    private float Behind(Vector3 at)
    {
        var way = (at - _ear) with { Y = 0f };
        return way.LengthSquared() < 0.25f ? 0f : 3.5f * (1f - way.Normalized().Dot(-_put.Basis.Z));
    }

    /// <summary>
    /// Something he heard and did not see, by the rules: it is loud enough to be noticed, over the wind and through the wall, and for a moment he does nothing else but listen. It
    /// comes from where he takes it to be, and the less he is sure of that, the less it is to one side.
    /// </summary>
    /// <param name="blur">How far out the place may be, metres.</param>
    /// <param name="by">Whether he is among those who heard it. What only another heard is not in his ears.</param>
    /// <param name="shut">It came through a shut door: from above too it is then dull, and loud enough all the same, for it is what one waits for.</param>
    public void Heard(Cue cue, Vector3 at, float blur, float gainDb, Func<int, bool> by, bool shut = false)
    {
        if (_he is not { } his)
        {
            if (shut) { Through(cue, at, gainDb); return; }
            PlayAt(cue, at, gainDb);
            return;
        }
        if (_muted || !by(his.Who) || !Welcome(cue)) return;
        _harks = _now;
        var row = SoundTable.Cues[cue];
        var way = HisWay(at, row.Carry);
        // Never under what the bed leaves room for, and never so dull that it could be anything.
        var least = SoundTable.HeardLeast - row.Gain - gainDb;
        var sure = 1f - Math.Clamp(MathF.Atan2(blur, Math.Max(way.Metres, 1f)) / (Mathf.Pi / 2f), 0f, 0.9f);
        way = way with { Gain = Math.Max(way.Gain, least), Dull = Math.Min(way.Dull, 14f), From = Math.Max(way.From, 1500f), Seems = null };
        var bus = (row.Loud ? "Loud" : "Quiet") + (way.Roofed ? "Roofed" : "");
        // A stride is two boots.
        var times = cue is Cue.StepConcrete or Cue.StepDirt or Cue.StepMetal ? 2 : 1;
        for (var i = 0; i < times; i++)
            After(way.Seconds + i * GD.RandRange(0.36, 0.44), () =>
            {
                foreach (var layer in row.Layers)
                    if (GD.Randf() <= layer.Chance && There(layer, at, row.Gain + gainDb, way, bus, cue) is { } voice) ((AudioStreamPlayer3D)voice.Player).PanningStrength = His3D * sure;
            });
    }

    private void Through(Cue cue, Vector3 at, float gainDb)
    {
        if (!Welcome(cue)) return;
        var row = SoundTable.Cues[cue];
        var way = WayFrom(at, row.Carry) with { Dull = 20f, From = 900f };
        way = way with { Gain = Math.Max(way.Gain, SoundTable.HeardLeast - row.Gain - gainDb) };
        foreach (var layer in row.Layers) After(way.Seconds, () => There(layer, at, row.Gain + gainDb, way, "QuietRoofed", cue));
    }

    /// <summary>
    /// Something loud and near: for a second or two the rest is dull and further off, and no more than that. What is shot itself keeps its edge.
    /// </summary>
    /// <param name="strength">How loud ten metres off, dB.</param>
    private void Deafen(float strength, Vector3 at, Way way)
    {
        if (_he is not { } his) return;
        var level = strength - 18f * MathF.Log10(Math.Max(at.DistanceTo(_ear), 0.8f) / 10f) - Math.Min(way.Dull, 30f) * 0.4f + (way.Roofed && _into is not null ? 3f : 0f);
        var much = Math.Clamp((level - 6f) / 14f, 0f, 1f) * (1f - 0.35f * his.Covered);
        if (much > 0.02f) After(way.Seconds + 0.05f, () => _deafTo = Math.Max(_deafTo, much));
    }

    // ---- every frame ------------------------------------------------------------------------------------------------------------

    private void Within(float step)
    {
        var share = _share;
        _since += step;
        _share = Mathf.MoveToward(_share, _he is null ? 0f : 1f, step / Over);
        if (_since < Over * 2f)
        {
            var eased = Mathf.SmoothStep(0f, 1f, Math.Min(_since / Over, 1f));
            foreach (var voice in _voices)
            {
                if (voice.Was is not { } was) continue;
                var (level, dull) = (Mathf.Lerp(was.Level, voice.Will.Level, eased), Mathf.Lerp(was.Dull, voice.Will.Dull, eased));
                if (voice.Player is AudioStreamPlayer3D there) { Sounding(there, level, dull, voice.From); there.PanningStrength = Mathf.Lerp(Level3D, His3D, _share); }
                else ((AudioStreamPlayer)voice.Player).VolumeDb = level;
                if (eased < 1f) continue;
                (voice.Level, voice.Dull, voice.Was) = (level, dull, null);
                if (level <= Off + 1f && voice.Player is AudioStreamPlayer own) own.Stop();
            }
        }
        // For a second after something is heard, what always goes on steps back; and for as long as somebody holds his breath.
        _hush = Mathf.MoveToward(_hush, _now < _quietTill ? 7f : _he is not null && _now - _harks < 1.1 ? 5f : 0f, 25f * step);
        if (_share <= 0f && share <= 0f) return;

        _deaf = _deafTo > _deaf ? Mathf.MoveToward(_deaf, _deafTo, step / 0.08f) : _deaf;
        if (_deaf >= _deafTo) _deafTo = _deaf *= MathF.Exp(-step / 0.75f);

        var covered = (_he?.Covered ?? 0f) * _share;
        Dull("Quiet", 3.5f * covered + 15f * _deaf * _share, 6f - (1.5f * covered + 5f * _deaf) * _share);
        // The round itself has to be sharp, the second of a burst like the first.
        Dull("Loud", 3.5f * covered + 4f * _deaf * _share, 5f);

        Air(step);
        if (_he is { Silent: false } his) Live(his, step);
        if (_share > 0f) return;
        (_deaf, _deafTo) = (0f, 0f);
        Hush();
    }

    /// <summary>Less of the top on everything that goes this way, as a shelf, dB.</summary>
    private void Dull(string name, float much, float gain)
    {
        var bus = AudioServer.GetBusIndex(name);
        var last = AudioServer.GetBusEffectCount(bus) - 1;
        if (AudioServer.GetBusEffect(bus, last) is not AudioEffectHighShelfFilter shelf) return;
        AudioServer.SetBusEffectEnabled(bus, last, _share > 0f);
        shelf.Gain = Mathf.DbToLinear(-much);
        AudioServer.SetBusVolumeDb(bus, gain);
    }

    private static AudioEffectHighShelfFilter Shelf() => new() { CutoffHz = 1800f, Resonance = 0.5f, Gain = 1f };

    /// <summary>A loop goes over to what it should be, soft enough that a door in the way or a turn round a corner is no step.</summary>
    private void Slide(Running running, AudioStreamPlayer3D player, float step)
    {
        if (running.Wanted is { } way && _he is not null)
        {
            var quick = 1f - MathF.Exp(-step / (_since < Over * 2f ? 0.05f : 0.18f));
            running.Reach = Mathf.Lerp(running.Reach, way.Gain, quick);
            running.Dull = Mathf.Lerp(running.Dull, way.Dull, quick);
            running.From = Mathf.Exp(Mathf.Lerp(Mathf.Log(running.From), Mathf.Log(way.From), quick));
        }
        if (running.At is not { } at) return;
        var seems = _he is null ? at : running.Wanted?.Seems ?? at;
        if (running.Seems is null && seems == at && _share is 0f or 1f && player.PanningStrength == Wide3D) return;
        var now = running.Seems ?? at;
        now = now.Lerp(seems, 1f - MathF.Exp(-step / (_since < Over * 2f ? 0.05f : 0.2f)));
        running.Seems = seems == at && now.DistanceTo(at) < 0.05f ? null : now;
        player.GlobalPosition = running.Seems ?? at;
        player.PanningStrength = Mathf.Lerp(Level3D, His3D, _share);
    }

    /// <summary>Which way it blows: with the smoke.</summary>
    public Vector3 Blows { get; set; } = new(0.35f, 0f, 0.15f);

    /// <summary>
    /// The wind for him: from where it blows, so that he hears himself turn, and what it does to the grass about him. Under a roof there is little of it but by a door that
    /// stands open or a broken window, and then from there; and instead of it there is the room.
    /// </summary>
    private void Air(float step)
    {
        if (!_loops.TryGetValue("wind", out var wind) || wind.Ending) { Hush(); return; }
        var roof = _into is not null;
        var way = -(Blows with { Y = 0f }).Normalized();
        if (_now - _asked > 0.1) (_asked, _hole) = (_now, roof && _he is not null ? Room?.Hole(_ear) : null);
        Vector3? hole = null;
        var open = roof ? 0f : 1f;
        if (roof && _hole is { } near)
        {
            hole = near.At;
            open = (near.Walls > 0 ? 0.35f : 1f) / (1f + MathF.Pow(near.Metres / 4.5f, 2f));
        }
        _open = Mathf.Lerp(_open, open, 1f - MathF.Exp(-step / (_since < Over * 2f ? 0.05f : 0.2f)));

        foreach (var id in _breeze)
        {
            if (!_loops.TryGetValue(id, out var mine))
            {
                if (_he is null) continue;
                Start(id, id == "his-grass" ? Loop.Grass : Loop.Wind, _ear + way * 20f);
                if (!_loops.TryGetValue(id, out mine)) continue;
                mine.Now = Off;
            }
            var grass = id == "his-grass";
            var from = _ear + (hole is { } door ? (door - _ear).Normalized() * 20f : way * 20f);
            var gust = Place is { } place ? Mathf.Lerp(-7f, 3f, place.Gust) : 0f;
            mine.At = null;                                          // it goes with him and is not reckoned like a thing in its place
            mine.Rate = 400f;
            // A gust is in the grass more than in the air.
            mine.Gain = SoundTable.Loops[grass ? Loop.Grass : Loop.Wind].Gain + (grass ? 1.4f * gust : gust) + Mathf.LinearToDb(Math.Max(_share, 1e-3f)) + (roof ? Mathf.Lerp(-18f, 0f, MathF.Pow(_open, 0.4f)) : 0f);
            mine.Ending = _he is null && _share <= 0f;
            mine.Reach = 0f;
            mine.Dull = roof ? Mathf.Lerp(30f, 4f, MathF.Pow(_open, 0.4f)) : 0f;
            mine.From = roof ? Mathf.Lerp(450f, 2000f, MathF.Sqrt(_open)) : 1800f;
            var there = (AudioStreamPlayer3D)mine.Player;
            there.GlobalPosition = mine.Seems is { } was && _since > Over * 2f ? was.Lerp(from, 1f - MathF.Exp(-step / 0.25f)) : from;
            // Kept about him, wherever he has gone meanwhile.
            mine.Seems = there.GlobalPosition = _ear + (there.GlobalPosition - _ear).Normalized() * 20f;
            there.PanningStrength = His3D * (grass ? 0.5f : 0.9f);
        }

        if (_tone is null && roof && Load(SoundTable.RoomTone) is { Count: > 0 } takes)
        {
            if (takes[0] is AudioStreamOggVorbis ogg) ogg.Loop = true;
            AddChild(_tone = new AudioStreamPlayer { Stream = takes[0], Bus = "Quiet", VolumeDb = Off });
            _tone.Play(GD.Randf() * 10f);
        }
        if (_tone is null) return;
        _toneNow = Mathf.Lerp(_toneNow, roof && _he is not null ? SoundTable.RoomToneGain - 3f * _open : Off, 1f - MathF.Exp(-step / (_since < Over * 2f ? 0.05f : 0.2f)));
        _tone.VolumeDb = _toneNow - _hush;
    }

    /// <summary>What only he hears is over.</summary>
    private void Hush()
    {
        foreach (var id in _breeze) if (_loops.TryGetValue(id, out var mine)) (mine.Ending, mine.Rate) = (true, 400f);
        if (_tone is not null && IsInstanceValid(_tone)) _tone.QueueFree();
        (_tone, _toneNow) = (null, Off);
    }

    // ---- himself ------------------------------------------------------------------------------------------------------------------

    private Vector3 _was, _facing;
    private float _exertion, _breath, _period = 4f, _turned, _still, _idle = 5f;
    private bool _in, _aimed, _low;
    private double _held = -10;
    private Layer? _lately;

    private void Begin(Ears his, bool first)
    {
        // He goes on breathing while one sees with another.
        _exertion = _spent.TryGetValue(his.Who, out var left) ? left.Spent * MathF.Exp(-(float)(_now - left.When) / Rests) : 0f;
        (_was, _facing, _aimed, _low, _turned, _still) = (his.Head, his.Ahead, his.Aims, his.Crouched, 0f, 0f);
        (_in, _breath, _period, _idle) = (false, (float)GD.RandRange(0.6, 1.6), 4f, (float)GD.RandRange(3.0, 7.0));
        if (first) (_deaf, _deafTo) = (0f, 0f);
    }

    /// <summary>Seconds until a run is two thirds forgotten.</summary>
    private const float Rests = 13f;

    private void Live(Ears his, float step)
    {
        var moved = ((his.Head - _was) with { Y = 0f }).Length();
        _was = his.Head;
        if (moved < 3f && his.Pace > 0.4f) _exertion += moved * (his.Pace > 2.6f ? 0.05f : his.Crouched ? 0.014f : 0.007f);
        _exertion = Math.Min(_exertion, 1f) * MathF.Exp(-step / Rests);
        _spent[his.Who] = (_exertion, _now);

        // Hands and shoulders: each time he does something, and now and then when he does nothing.
        if (his.Aims != _aimed) { Own(his.Aims ? SoundTable.Stock : SoundTable.Handling); if (his.Aims) _held = _now; }
        if (his.Crouched != _low) { Own(SoundTable.Cloth); Own(SoundTable.Stiff, 0f, 0.12f); }
        (_aimed, _low) = (his.Aims, his.Crouched);
        var turn = _facing.LengthSquared() > 0.1f ? Math.Abs(_facing.SignedAngleTo(his.Ahead, Vector3.Up)) : 0f;
        _facing = his.Ahead;
        _turned = turn > step * 0.3f ? _turned + turn : 0f;
        if (_turned > 0.45f && _now - _lastTime.GetValueOrDefault(Cue.Webbing, -10) > 0.9)
        {
            _lastTime[Cue.Webbing] = _now;
            _turned = -1.2f;
            Own(SoundTable.Cloth, -4f);
        }
        _still = moved > 0.002f || turn > 0.002f ? 0f : _still + step;
        var harks = _now - _harks < 2.0;
        if ((_idle -= step) < 0f)
        {
            _idle = (float)GD.RandRange(5.0, 17.0);
            if (_still > 1.5f && !harks && !his.Aims)
            {
                var what = GD.Randf() switch { < 0.45f => SoundTable.Cloth, < 0.85f => SoundTable.Handling, _ => SoundTable.Stiff };
                if (what == _lately) what = what == SoundTable.Cloth ? SoundTable.Handling : SoundTable.Cloth;
                Own(_lately = what, -5f);
            }
        }
        Breathe(his, step, harks);
    }

    /// <summary>
    /// In and out, never twice alike. Quiet it is only heard in some of the breaths; the more he has run the shorter and the louder it is, and hurt he lets it go in pieces. He holds
    /// it to listen and as he takes aim.
    /// </summary>
    private void Breathe(Ears his, float step, bool harks)
    {
        if ((_breath -= step) > 0f) return;
        var spent = Math.Clamp(_exertion, 0f, 1f);
        var bad = Mathf.SmoothStep(0.25f, 0.8f, his.Hurt);
        if (harks && spent < 0.6f || his.Aims && _now - _held < 5.0 && spent < 0.6f) { _breath = 0.4f; return; }
        _in = !_in;
        if (_in)
        {
            var uneven = 0.12f + 0.16f * bad;
            _period = Mathf.Lerp(4.4f, 1.15f, MathF.Pow(spent, 0.7f)) * (1f - 0.25f * bad) * (float)GD.RandRange(1.0 - uneven, 1.0 + uneven);
        }
        _breath = _period * (_in ? 0.42f : 0.58f);
        var pants = spent > 0.2f || bad > 0.3f;
        var loud = pants ? Mathf.Lerp(-10f, 0f, Math.Max(MathF.Sqrt(spent), bad * 0.75f)) : 0f;
        if (!pants && GD.Randf() < 0.35f) return;
        if (!_in && GD.Randf() < bad * 0.8f) Own(SoundTable.BreathHurt, Mathf.Lerp(-7f, 0f, bad));
        else Own(pants ? _in ? SoundTable.PantIn : SoundTable.PantOut : _in ? SoundTable.BreathIn : SoundTable.BreathOut, loud);
    }

    /// <summary>His own boot comes down: heard through his bones as much as by his ears, and with it what he carries.</summary>
    public void Tread(Surface ground, bool crouched, float pace)
    {
        if (_muted || _he is null) return;
        var hard = Math.Clamp((pace - 1.2f) / 3f, -0.6f, 1f);
        Own(crouched ? SoundTable.TreadLow : ground switch { Surface.Metal => SoundTable.TreadMetal, Surface.Concrete => SoundTable.TreadConcrete, _ => SoundTable.TreadDirt }, hard * 6f);
        if (pace < 0.3f) return;
        if (GD.Randf() < 0.8f) Own(SoundTable.Cloth, -3f + hard * 5f, (float)GD.RandRange(0.02, 0.14));
        if (GD.Randf() < 0.3f + hard * 0.4f) Own(SoundTable.Stiff, hard * 5f, (float)GD.RandRange(0.01, 0.12));
        if (GD.Randf() < 0.12f + hard * 0.2f) Own(SoundTable.Handling, -4f + hard * 4f, (float)GD.RandRange(0.02, 0.2));
    }

    private void Own(Layer layer, float gain = 0f, float late = 0f)
    {
        var who = _he?.Who;
        // Whoever one sees with by then: only what is his.
        After(late, () => { if (_he?.Who == who) Flat(layer, gain, _into is null ? "Own" : "OwnRoofed", "own"); });
    }
}
