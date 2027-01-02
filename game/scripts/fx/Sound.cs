using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Fx;

/// <summary>
/// Everything heard. Add one to the tree; <see cref="Instance"/> finds it. Silent in a capture (<c>--shot</c>) and without a display, where
/// every call is still safe to make.
/// </summary>
/// <remarks>
/// <para>What is heard, and how loud, is in <see cref="SoundTable"/>. Here it is put in its place: by how far off it is (weaker, duller, later), by what stands between, by
/// whether it is under a roof, and by what the walls round about throw back.</para>
/// <para>
/// The ear is not at the camera, forty metres up, where a real one would hear only wind. It hangs over the middle of the picture, a third of the way up to the
/// camera and never above <see cref="Highest"/>, so what one looks at is close and what is off the picture is far. What stands between is asked
/// at head height, from the place looked at: with the roof off a room one is in that room. Only for who sees with one of ours is it where his ears are: Sound.Within.cs.
/// </para>
/// </remarks>
public partial class Sound : Node
{
    private const string Settings = "user://sound.cfg";
    private const float Off = -60f, Highest = 11f, SpeedOfSound = 343f;
    private const int Voices = 56, WideVoices = 14;

    private readonly Dictionary<string, List<AudioStream>> _takes = new();
    private readonly Dictionary<string, int> _last = new(), _before = new();
    private readonly Dictionary<Cue, double> _lastTime = new();
    private readonly List<Voice> _voices = new();
    private readonly Dictionary<string, Running> _loops = new();
    private readonly List<(double At, Action What)> _due = new();
    private readonly float[] _volumes = { 0.9f, 1f, 0f, 0.8f };
    private readonly Queue<string> _toLoad = new();

    private AudioListener3D? _listener;
    private Vector3 _ear, _looked;
    private double _now, _reckoned;
    private float _bed = Off, _bedWanted = Off, _bedRate = 20f;
    private AudioStreamPlayer? _music;
    private bool _muted, _placed;
    private string? _into;

    private sealed class Voice
    {
        public required Node Player;
        public string File = "";
        public object? Of;
        public float Level;

        // For whoever sees with one of ours: where it is and what it is before the way there, to be reckoned again when he is another.
        public Vector3? At;
        public float Bare, Carry, Dull, From;
        public (float Level, float Dull)? Was;
        public (float Level, float Dull) Will;
        public bool Busy => Player is AudioStreamPlayer3D there ? there.Playing : ((AudioStreamPlayer)Player).Playing;
    }

    private sealed class Running
    {
        public required Node Player;
        public required float Gain, Carry;
        public Vector3? At;
        public float Now = Off, Rate = 60f, Reach, Dull, From = 1800f;

        // What it is on its way to, for him who hears it: and where it seems to come from, if not from where it is.
        public Way? Wanted;
        public Vector3? Seems;
        public bool Ending;
    }

    /// <summary>What becomes of a sound on its way to the ear.</summary>
    private readonly record struct Way(float Metres, float Gain, float Dull, float From, float Seconds, bool Roofed, float Carry = 0f, Vector3? Seems = null);

    public static Sound? Instance { get; private set; }

    /// <summary>Where the walls and roofs are. Without one it is all open ground.</summary>
    public IRoom? Room { get; set; }

    /// <summary>What there is about the place to be heard now and then: see <see cref="Ambience"/>.</summary>
    public Ambience? Place { get; set; }

    /// <summary>Nothing is played or loaded while muted.</summary>
    public bool Muted
    {
        get => _muted;
        set
        {
            _muted = value;
            if (value) Silence();
            else if (_takes.Count == 0 && _toLoad.Count == 0) foreach (var file in SoundTable.Files) _toLoad.Enqueue(file);
        }
    }

    /// <summary>Volumes from 0 to 1, as a slider would have them. Remembered between runs.</summary>
    public float this[Volume which]
    {
        get => _volumes[(int)which];
        set
        {
            _volumes[(int)which] = Mathf.Clamp(value, 0f, 1f);
            Apply(which);
            if (!_muted) Remember();
        }
    }

    public override void _EnterTree()
    {
        Instance = this;
        var asked = OS.GetCmdlineUserArgs();
        _muted = asked.Contains("--shot") || DisplayServer.GetName() == "headless" && !asked.Contains("--sound-test");
        MakeBuses();
        Recall();
        foreach (var which in Enum.GetValues<Volume>()) Apply(which);
        if (!_muted) Muted = false;
    }

    public override void _ExitTree()
    {
        Silence();
        if (Instance == this) Instance = null;
    }

    /// <summary>
    /// Say every frame what is looked at, on the ground, and from where; and which building one looks into, if its roof is off. Never called, it is worked out from
    /// the camera, and one is outside.
    /// </summary>
    public void Listen(Vector3 looked, Vector3 camera, string? into = null)
    {
        _placed = true;
        if (_near) Leap(false);
        if (_he is not null) Cut(null);
        _into = into;
        Hear(looked, camera);
    }

    /// <summary>The same for a lens that stands among them, as in an action shot: then the ear is at it, and a rifle two metres off is another thing than one at twenty.</summary>
    /// <param name="building">Which one it stands in, or null under the sky.</param>
    public void ListenAt(Transform3D lens, string? building)
    {
        _placed = true;
        if (_muted) return;
        if (_he is not null) Cut(null);
        if (!_near) Leap(true);
        (_into, _looked, _ear) = (building, lens.Origin, lens.Origin);
        var ahead = (-lens.Basis.Z) with { Y = 0f };
        Put(new Transform3D(ahead.LengthSquared() < 0.01f ? Basis.Identity : Basis.LookingAt(ahead.Normalized()), _ear));
    }

    private bool _near;

    /// <summary>From above to a place among them or back: cut in the picture, but slid over in the ear, or it clicks.</summary>
    private void Leap(bool near)
    {
        _near = near;
        if (_listener is null) return;
        (_from, _since) = (_listener.GlobalTransform, 0f);
    }

    /// <summary>
    /// From near by what is loud is turned down by so much, dB: from above a rifle is as loud as a file can be, and something has to be left for one that is close.
    /// </summary>
    private float Spare => _near ? 7f : 0f;

    private void Hear(Vector3 looked, Vector3 camera)
    {
        if (_muted) return;
        // Over a roof that is on, one is over it.
        _looked = looked + Vector3.Up * (_into is null && Room?.Inside(looked) is not null ? 7f : 1.6f);
        var up = camera - looked;
        _ear = looked + up.Normalized() * Math.Min(up.Length() * 0.33f, Highest) + Vector3.Up * 1.7f;
        // Level, whichever way the camera tips: what is at the top of the picture is ahead.
        var ahead = (-up) with { Y = 0f };
        Put(new Transform3D(ahead.LengthSquared() < 0.01f ? Basis.Identity : Basis.LookingAt(ahead.Normalized()), _ear));
    }

    // ---- what the world does to a sound -----------------------------------------------------------------------------------------

    private Way WayFrom(Vector3 at, float carry)
    {
        if (_he is not null) return HisWay(at, carry);
        var metres = Math.Max(at.DistanceTo(_ear), 2.5f);
        // From near by the last ten metres count for less, as for a man in it: see HisWay.
        var gain = -20f * carry * MathF.Log10(metres / 10f) * (_near && metres < 10f ? 0.6f : 1f);

        // Air takes the top off long before it takes the rest.
        var dull = Math.Min(metres * 0.11f, 22f);
        var from = Mathf.Lerp(5000f, 2200f, Math.Clamp(metres / 120f, 0f, 1f));

        var roofed = false;
        if (Room is { } room)
        {
            var (his, mine) = (room.Inside(at), _into);
            roofed = his is not null;
            var between = room.Between(at + Vector3.Up * 0.3f, _looked);
            if (his != mine)
            {
                // Out of a building, or into one: through the wall, or by the door if that stands open on the way.
                (gain, dull, from) = between > 0 ? (gain - 9f - 3f * Math.Min(between - 1, 2), dull + 22f, 700f) : (gain - 3f, dull + 7f, 2200f);
            }
            else if (between > 0) (gain, dull, from) = (gain - 2.5f * Math.Min(between, 2), dull + 6f * Math.Min(between, 2), Math.Min(from, 1500f));
        }
        return new Way(metres, gain, dull, from, metres / SpeedOfSound, roofed, carry);
    }

    /// <summary>Play a sound that has no place in the world: the interface.</summary>
    public void Play(Cue cue, float gainDb = 0f)
    {
        if (!Welcome(cue)) return;
        var row = SoundTable.Cues[cue];
        foreach (var layer in row.Layers) Flat(layer, row.Gain + gainDb, "Interface", cue);
    }

    /// <summary>Play a sound somewhere in the world.</summary>
    public void PlayAt(Cue cue, Vector3 at, float gainDb = 0f)
    {
        using var part = Stalls.Of("sound.play");
        if (!Welcome(cue)) return;
        var row = SoundTable.Cues[cue];
        var way = WayFrom(at, row.Carry);
        if (row.Gain + gainDb + way.Gain < -52f) return;
        if (row.Loud) gainDb -= Spare;
        var bus = (row.Loud ? "Loud" : "Quiet") + (way.Roofed ? "Roofed" : "");
        if (row.Loud) Deafen(cue == Cue.Grenade ? row.Gain + 14f : cue == Cue.RoundPassing ? -7f : row.Gain - 6f, at, way);
        // Of a blast far off there is no edge left and no earth coming down, only the boom and the land under it.
        var far = cue == Cue.Grenade ? Mathf.SmoothStep(50f, 110f, way.Metres) : 0f;
        if (far > 0.02f) After(way.Seconds, () => There(SoundTable.FarBlast, at, row.Gain + gainDb + Mathf.LinearToDb(MathF.Sqrt(far)), way, bus, cue));
        var near = far < 0.98f ? Mathf.LinearToDb(MathF.Sqrt(1f - far)) : Off;
        foreach (var layer in row.Layers)
        {
            if (near <= Off || GD.Randf() > layer.Chance) continue;
            After(way.Seconds + (float)GD.RandRange(layer.Late, Math.Max(layer.Late, layer.LateMost)), () => There(layer, at, row.Gain + gainDb + near, way, bus, cue));
        }
        if (cue == Cue.Grenade) Answer(at, way, 2f - Spare * 0.5f, slaps: 3);
    }

    /// <summary>
    /// One round leaving. The crack is the round's own and is heard from where it passes the ear, ahead of the blast at the muzzle when both are far
    /// off; past sixty metres or so only a dull thump is left of the blast. The place answers last.
    /// </summary>
    public void Shot(Gun gun, Vector3 muzzle, Vector3 to)
    {
        using var part = Stalls.Of("sound.shot");
        if (_muted) return;
        var row = SoundTable.Guns[gun];
        var way = WayFrom(muzzle, row.Carry);
        var bus = way.Roofed ? "LoudRoofed" : "Loud";
        var far = Mathf.SmoothStep(45f, 105f, way.Metres);
        Deafen(row.Gain, muzzle, way);
        var gain = row.Gain - Spare;

        if (row.Crack is { } crack)
        {
            var flight = to - muzzle;
            var share = Math.Clamp((_ear - muzzle).Dot(flight) / Math.Max(flight.LengthSquared(), 0.01f), 0f, 1f);
            var passes = muzzle + flight * share;
            var there = WayFrom(passes, 0.9f);
            After(muzzle.DistanceTo(passes) / 850f + there.Seconds, () => There(crack, passes, gain, there, there.Roofed ? "LoudRoofed" : "Loud", gun));
        }
        After(way.Seconds, () =>
        {
            if (far < 0.98f) There(row.Body, muzzle, gain + Mathf.LinearToDb(MathF.Sqrt(1f - far)), way, bus, gun);
            if (far > 0.02f && row.Answer is not null) There(SoundTable.Far, muzzle, gain + Mathf.LinearToDb(MathF.Sqrt(far)), way, bus, gun);
            if (row.Works is { } works && way.Metres < 30f) There(works, muzzle, gain, way, bus, gun);
        });
        if (row.Answer is { } answer) Answer(muzzle, way, row.Gain - Spare * 0.5f + answer, slaps: 2);
    }

    /// <summary>
    /// One part of a falling man arriving on the ground: call it for each as it does, with how fast it came, metres a second. For who cannot say, there is <see cref="Fall"/>.
    /// </summary>
    public void Land(Part part, Surface ground, Vector3 at, float speed = 3f)
    {
        if (_muted || speed < 0.4f) return;
        var (gain, share, layer) = SoundTable.Lands[part];
        gain += 20f * MathF.Log10(Math.Min(speed, 7f) / 3f);
        var way = WayFrom(at, 1f);
        if (gain + way.Gain < -52f) return;
        var bus = way.Roofed ? "QuietRoofed" : "Quiet";
        After(way.Seconds, () =>
        {
            There(layer, at, gain, way, bus, part);
            There(ground switch { Surface.Metal => SoundTable.UnderSteel, Surface.Dirt => SoundTable.UnderEarth, _ => SoundTable.UnderConcrete }, at, gain + share, way, bus, part);
        });
    }

    /// <summary>A whole fall in its usual order, by what of him comes down first: his knees and then the rest, or all of him at once, or an arm put out that does not hold.</summary>
    public void Fall(Part first, Surface ground, Vector3 at)
    {
        void Then(float seconds, Part part, float speed) => After(seconds * (float)GD.RandRange(0.88, 1.14), () => Land(part, ground, at, speed));
        switch (first)
        {
            case Part.Knees:
                Then(0f, Part.Knees, 3f); Then(0.36f, Part.Trunk, 3.2f); Then(0.47f, Part.Limb, 3f); Then(0.52f, Part.Gun, 2.6f);
                break;
            case Part.Limb:
                Then(0f, Part.Limb, 3.5f); Then(0.09f, Part.Knees, 2.2f); Then(0.17f, Part.Trunk, 2.6f); Then(0.24f, Part.Gun, 3f);
                break;
            case Part.Gun:
                Then(0f, Part.Gun, 3.4f); Then(0.22f, Part.Knees, 3f); Then(0.55f, Part.Trunk, 3f); Then(0.68f, Part.Limb, 2.6f);
                break;
            default:
                Then(0f, Part.Trunk, 4.2f); Then(0.07f, Part.Limb, 3.6f); Then(0.13f, Part.Gun, 3.2f); Then(0.24f, Part.Limb, 2.4f);
                break;
        }
    }

    /// <summary>A case on the ground, a boot, and what else is small goes through here so that it never sounds from nowhere.</summary>
    public void Step(Surface ground, Vector3 at, bool crouched = false, float gainDb = 0f)
        => PlayAt(crouched ? Cue.CrouchStep : ground switch { Surface.Metal => Cue.StepMetal, Surface.Concrete => Cue.StepConcrete, _ => Cue.StepDirt }, at, gainDb);

    /// <summary>What comes back: the room, or the yard and the open ground behind it, and the nearest walls each on its own.</summary>
    private void Answer(Vector3 at, Way way, float gain, int slaps)
    {
        if (way.Roofed)
        {
            After(way.Seconds, () => There(SoundTable.Room, at, gain, way, "Loud", "room"));
            // Little of it gets out to wake the hills.
            After(way.Seconds + 0.02f, () => Wide(SoundTable.Open, gain - 12f - way.Metres * 0.05f, true));
            return;
        }
        var shut = _into is not null && (_he is null || _open < 0.4f);
        // The answer comes from all round, so it falls off much less than the shot.
        var spread = -way.Metres * 0.05f;
        After(way.Seconds, () =>
        {
            Wide(SoundTable.Yard, gain + spread, shut);
            Wide(SoundTable.Open, gain + spread * 0.4f, shut);
        });
        if (Room is not { } room) return;

        var found = new List<(float Metres, Vector3 At)>();
        var turn = GD.Randf() * 0.5f;
        for (var i = 0; i < 10; i++)
        {
            var ahead = Vector3.Forward.Rotated(Vector3.Up, (i + turn) * Mathf.Tau / 10f);
            var metres = room.Wall(at, ahead, 60f);
            if (metres is > 5f and < 60f) found.Add((metres, at + ahead * metres));
        }
        foreach (var wall in found.OrderBy(f => f.Metres).Where((_, i) => i % 3 == 0).Take(slaps))
        {
            var back = wall.Metres + wall.At.DistanceTo(_ear);
            var heard = new Way(back, -14f * MathF.Log10(back / 10f), Math.Min(8f + back * 0.12f, 24f), 1800f, back / SpeedOfSound, false);
            After(heard.Seconds, () => There(SoundTable.Slap, wall.At, gain, heard, "Loud", "slap"));
        }
    }

    // ---- voices ----------------------------------------------------------------------------------------------------------------

    private Voice? There(Layer layer, Vector3 at, float gain, Way way, string bus, object of)
    {
        var level = gain + layer.Gain + way.Gain + (float)GD.RandRange(-layer.Vary, layer.Vary);
        if (level < -56f || Take(layer.File) is not { } stream || Free(false, level) is not { } voice) return null;
        var player = (AudioStreamPlayer3D)voice.Player;
        (voice.File, voice.Of, voice.Level) = (layer.File, of, level);
        (voice.At, voice.Bare, voice.Carry, voice.Dull, voice.From, voice.Was) = (at, level - way.Gain, way.Carry, way.Dull, way.From, null);
        player.GlobalPosition = way.Seems ?? at;
        player.PanningStrength = Wide3D;
        player.Stream = stream;
        player.Bus = bus;
        player.PitchScale = 1f + (float)GD.RandRange(-layer.Wander, layer.Wander);
        Sounding(player, level, way.Dull, way.From);
        player.Play();
        return voice;
    }

    private void Wide(Layer layer, float gain, bool shut) => Flat(layer, gain, shut ? "LoudShut" : "Loud", "wide");

    private void Flat(Layer layer, float gain, string bus, object of)
    {
        var level = gain + layer.Gain + (float)GD.RandRange(-layer.Vary, layer.Vary);
        if (level < -56f || Take(layer.File) is not { } stream || Free(true, level) is not { } voice) return;
        var player = (AudioStreamPlayer)voice.Player;
        (voice.File, voice.Of, voice.Level, voice.Was) = (layer.File, of, level, null);
        player.Stream = stream;
        player.Bus = bus;
        player.VolumeDb = level;
        player.PitchScale = 1f + (float)GD.RandRange(-layer.Wander, layer.Wander);
        player.Play();
    }

    /// <summary>A player at rest, a new one, or the weakest taken from what it is doing if it is weaker than this.</summary>
    private Voice? Free(bool flat, float level)
    {
        Voice? weakest = null;
        var count = 0;
        foreach (var voice in _voices)
        {
            if (voice.Player is AudioStreamPlayer != flat) continue;
            if (!voice.Busy) return voice;
            count++;
            if (weakest is null || voice.Level < weakest.Level) weakest = voice;
        }
        if (count >= (flat ? WideVoices : Voices)) return weakest!.Level < level - 3f ? weakest : null;
        Node player = flat ? new AudioStreamPlayer() : Placed();
        AddChild(player);
        var made = new Voice { Player = player };
        _voices.Add(made);
        return made;
    }

    /// <summary>
    /// Level and dullness. The engine's own fall with distance is off, and its filter, which it ties to the level (one less the gain, times the filter's depth), is
    /// turned round to give the depth wanted.
    /// </summary>
    private static void Sounding(AudioStreamPlayer3D player, float level, float dull, float from)
    {
        level = Math.Min(level, -0.3f);
        player.VolumeDb = level;
        player.AttenuationFilterCutoffHz = from;
        player.AttenuationFilterDb = Math.Max(-dull / (1f - Mathf.DbToLinear(level)), -400f);
    }

    private static AudioStreamPlayer3D Placed() => new()
    {
        MaxDb = 0f, MaxDistance = 0f, PanningStrength = Level3D, AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.Disabled,
    };

    private bool Welcome(Cue cue)
    {
        if (_muted) return false;
        if (_lastTime.TryGetValue(cue, out var last) && _now - last < Again(cue)) return false;
        if (_voices.Count(v => v.Busy && Equals(v.Of, cue)) >= SoundTable.Cues[cue].Most * SoundTable.Cues[cue].Layers.Length) return false;
        _lastTime[cue] = _now;
        return true;
    }

    /// <summary>Seconds before the same thing may be heard again. One pop of smoke may be told of twice, as a noise and as a cloud; and a man hit three times by a burst cries out once.</summary>
    private static double Again(Cue cue) => cue switch { Cue.SmokePop or Cue.GasPop => 1.2, Cue.Hurt => 0.9, Cue.Cough => 0.35, _ => 0.018 };

    /// <summary>One of the takes, and neither of the last two if there are enough.</summary>
    private AudioStream? Take(string file)
    {
        var takes = Load(file);
        if (takes.Count == 0) return null;
        var pick = (int)(GD.Randi() % (uint)takes.Count);
        for (var i = 0; i < takes.Count && takes.Count > 1; i++, pick = (pick + 1) % takes.Count)
            if (pick != _last.GetValueOrDefault(file, -1) && (takes.Count < 4 || pick != _before.GetValueOrDefault(file, -1))) break;
        _before[file] = _last.GetValueOrDefault(file, -1);
        _last[file] = pick;
        return takes[pick];
    }

    private List<AudioStream> Load(string file)
    {
        using var part = Stalls.Of("sound.load");
        if (_takes.TryGetValue(file, out var had)) return had;
        var takes = _takes[file] = new List<AudioStream>();
        foreach (var folder in new[] { "local/", "" })
        {
            if (Read($"{folder}{file}") is { } only) takes.Add(only);
            for (var i = 1; Read($"{folder}{file}_{i}") is { } take; i++) takes.Add(take);
            if (takes.Count > 0) break;
        }
        if (takes.Count == 0) GD.PushWarning($"no sound {file}");
        return takes;
    }

    private static AudioStream? Read(string name)
    {
        var path = $"{SoundTable.Folder}{name}.ogg";
        if (ResourceLoader.Exists(path)) return GD.Load<AudioStream>(path);
        // A file that has not been imported yet can still be read as it is.
        return FileAccess.FileExists(path) ? AudioStreamOggVorbis.LoadFromFile(ProjectSettings.GlobalizePath(path)) : null;
    }

    private void After(double seconds, Action what)
    {
        if (seconds < 0.008) what();
        else _due.Add((_now + seconds, what));
    }

    // ---- what goes on ----------------------------------------------------------------------------------------------------------

    /// <summary>Start a loop, in a place or (with none) everywhere. The same id again moves it and changes its loudness.</summary>
    public void Start(string id, Loop loop, Vector3? at = null, float gainDb = 0f)
    {
        if (_muted) return;
        var (file, gain, carry) = SoundTable.Loops[loop];
        if (!_loops.TryGetValue(id, out var running) || !IsInstanceValid(running.Player))
        {
            if (Load(file) is not { Count: > 0 } takes) return;
            var stream = takes[0];
            if (stream is AudioStreamOggVorbis ogg) ogg.Loop = true;
            Node player;
            if (at is not null) { var there = Placed(); (there.Stream, there.Bus, there.VolumeDb) = (stream, "Quiet", Off); player = there; }
            else player = new AudioStreamPlayer { Stream = stream, Bus = "Quiet", VolumeDb = Off };
            AddChild(player);
            _loops[id] = running = new Running { Player = player, Gain = gain + gainDb, Carry = carry, At = at };
            Reckon(running, true);
            var from = GD.Randf() * (float)stream.GetLength();
            if (player is AudioStreamPlayer3D placed) { placed.GlobalPosition = at!.Value; placed.Play(from); }
            else ((AudioStreamPlayer)player).Play(from);
        }
        running.Ending = false;
        running.Rate = 40f;
        running.Gain = gain + gainDb;
        running.At = at;
        if (at is { } place && running.Player is AudioStreamPlayer3D moved) moved.GlobalPosition = place;
    }

    public void Stop(string id, float fadeSeconds = 1f)
    {
        if (!_loops.TryGetValue(id, out var running)) return;
        running.Ending = true;
        running.Rate = (running.Now - Off) / Math.Max(fadeSeconds, 0.01f);
    }

    /// <summary>The bed under a fight, for those who turn the music up. Quiet times have none.</summary>
    public void SetMood(Mood mood, float seconds = 6f)
    {
        if (_muted) return;
        _bedWanted = mood == Mood.Combat ? SoundTable.BedGain : Off;
        _bedRate = 50f / Math.Max(seconds, 0.05f);
    }

    /// <summary>Walls come and go between the ear and what goes on as the view moves; that is asked now and then and slid towards.</summary>
    private void Reckon(Running running, bool atOnce)
    {
        if (running.At is not { } at) return;
        var way = WayFrom(at, running.Carry);
        if (_he is not null)
        {
            if (atOnce) (running.Reach, running.Dull, running.From) = (way.Gain, way.Dull, way.From);
            running.Wanted = way;
            return;
        }
        running.Wanted = null;
        running.Reach = atOnce ? way.Gain : Mathf.Lerp(running.Reach, way.Gain, 0.35f);
        running.Dull = atOnce ? way.Dull : Mathf.Lerp(running.Dull, way.Dull, 0.35f);
    }

    public override void _Process(double delta)
    {
        using var part = Stalls.Of("sound");
        if (_muted) return;
        var step = (float)delta;
        _now += delta;

        if (!_placed && GetViewport().GetCamera3D() is { } camera) Hear(camera.GlobalPosition - camera.GlobalBasis.Z * 25f, camera.GlobalPosition);

        // Files come in a few a frame, so nothing waits for the disk in the middle of a fight.
        if (_toLoad.TryDequeue(out var file)) Load(file);

        for (var i = 0; i < _due.Count; i++)
        {
            if (_due[i].At > _now + step * 0.5) continue;
            var what = _due[i].What;
            _due.RemoveAt(i--);
            what();
        }

        Within(step);
        Place?.Tick(this, step);
        var again = (_reckoned += delta) > 0.1;
        if (again) _reckoned = 0;
        foreach (var (id, running) in _loops.ToArray())
        {
            if (again) Reckon(running, false);
            var gust = running.Player is AudioStreamPlayer && Place is { } place ? Mathf.Lerp(-7f, 3f, place.Gust) : 0f;
            running.Now = Mathf.MoveToward(running.Now, running.Ending ? Off : running.Gain, running.Rate * step);
            if (running.Player is AudioStreamPlayer3D there)
            {
                Slide(running, there, step);
                Sounding(there, running.Now + running.Reach - _hush, running.Dull, _he is null ? 1800f : running.From);
            }
            // What blows from everywhere is for the view from above; who sees with a man has a wind of his own: see Within.
            else ((AudioStreamPlayer)running.Player).VolumeDb = running.Now + gust - _hush + (_share > 0f ? Mathf.LinearToDb(Math.Max(1f - _share, 1e-4f)) : 0f);
            if (!running.Ending || running.Now > Off + 0.5f) continue;
            running.Player.QueueFree();
            _loops.Remove(id);
        }
        PlayBed(step);
    }

    private void PlayBed(float step)
    {
        _bed = Mathf.MoveToward(_bed, _bedWanted, _bedRate * step);
        var wanted = _bed > Off + 1f && _volumes[(int)Volume.Music] > 0.01f;
        if (wanted && _music is null && Load(SoundTable.Bed) is { Count: > 0 } takes)
        {
            if (takes[0] is AudioStreamOggVorbis ogg) ogg.Loop = true;
            AddChild(_music = new AudioStreamPlayer { Stream = takes[0], Bus = "Music" });
        }
        if (_music is null) return;
        _music.VolumeDb = _bed;
        if (wanted != _music.Playing) { if (wanted) _music.Play(); else _music.Stop(); }
    }

    private void Silence()
    {
        foreach (var voice in _voices)
            if (!IsInstanceValid(voice.Player)) continue;
            else if (voice.Player is AudioStreamPlayer3D there) there.Stop();
            else ((AudioStreamPlayer)voice.Player).Stop();
        foreach (var running in _loops.Values) if (IsInstanceValid(running.Player)) running.Player.QueueFree();
        _loops.Clear();
        Hush();
        _due.Clear();
        if (_music is not null && IsInstanceValid(_music)) _music.Stop();
        _bed = _bedWanted = Off;
    }

    // ---- buses -------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Master holds the peaks. Effects is the player's slider, and under it are the loud and the quiet: what is quiet goes under for as long as something loud
    /// really covers it, by the level of the loud bus and not by a list. Each has a twin under a roof, and the answer of the hills one heard from indoors.
    /// The loud is louder than the quiet by some thirty-five decibels: less than in the world, or one would have to choose between hearing steps and keeping one's ears.
    /// A bus is worked out before those above it on the list, so the loud ones come last.
    /// </summary>
    private static void MakeBuses()
    {
        if (AudioServer.GetBusIndex("Loud") >= 0) return;
        void Bus(string name, string to, float gain = 0f, params AudioEffect[] effects)
        {
            var at = AudioServer.BusCount;
            AudioServer.AddBus(at);
            AudioServer.SetBusName(at, name);
            AudioServer.SetBusSend(at, to);
            AudioServer.SetBusVolumeDb(at, gain);
            foreach (var effect in effects) AudioServer.AddBusEffect(at, effect);
        }
        static AudioEffectReverb Roof(float wet) => new() { RoomSize = 0.28f, Damping = 0.55f, Spread = 0.8f, Hipass = 0.12f, PredelayMsec = 8f, PredelayFeedback = 0f, Dry = 1f, Wet = wet };

        Bus("Effects", "Master");
        Bus("Music", "Master");
        Bus("Interface", "Master");
        Bus("Quiet", "Effects", 6f, new AudioEffectCompressor { Sidechain = "Loud", Threshold = -18f, Ratio = 3f, AttackUs = 1500f, ReleaseMs = 450f }, Shelf());
        Bus("QuietRoofed", "Quiet", 0f, Roof(0.16f));
        // What he has on and in him, for whoever sees with him: nothing dulls it but what is louder.
        Bus("Own", "Effects", 6f, new AudioEffectCompressor { Sidechain = "Loud", Threshold = -18f, Ratio = 3f, AttackUs = 1500f, ReleaseMs = 450f });
        Bus("OwnRoofed", "Own", 0f, Roof(0.24f));
        Bus("Loud", "Effects", 5f, Shelf());
        Bus("LoudRoofed", "Loud", 0f, Roof(0.14f));
        Bus("LoudShut", "Loud", -6f, new AudioEffectLowPassFilter { CutoffHz = 650f });
        // Only for him: from above everything is as it was.
        foreach (var name in new[] { "Quiet", "Loud" }) AudioServer.SetBusEffectEnabled(AudioServer.GetBusIndex(name), AudioServer.GetBusEffectCount(AudioServer.GetBusIndex(name)) - 1, false);
        if (AudioServer.GetBusEffectCount(0) == 0) AudioServer.AddBusEffect(0, new AudioEffectHardLimiter { CeilingDb = -1f, Release = 0.12f });
    }

    private void Apply(Volume which)
    {
        var bus = AudioServer.GetBusIndex(which.ToString());
        if (bus < 0) return;
        // Squared, so that half way along a slider sounds like half.
        var level = _volumes[(int)which] * _volumes[(int)which];
        AudioServer.SetBusVolumeDb(bus, level < 1e-4f ? -80f : Mathf.LinearToDb(level));
        AudioServer.SetBusMute(bus, level < 1e-4f);
    }

    private void Remember()
    {
        var file = new ConfigFile();
        foreach (var which in Enum.GetValues<Volume>()) file.SetValue("volume", NameOf(which), _volumes[(int)which]);
        file.Save(Settings);
    }

    private void Recall()
    {
        var file = new ConfigFile();
        if (file.Load(Settings) != Error.Ok) return;
        foreach (var which in Enum.GetValues<Volume>()) _volumes[(int)which] = Mathf.Clamp((float)file.GetValue("volume", NameOf(which), _volumes[(int)which]).AsDouble(), 0f, 1f);
    }

    // The old music went, and a slider set for it says nothing about the bed.
    private static string NameOf(Volume which) => which == Volume.Music ? "Bed" : which.ToString();
}
