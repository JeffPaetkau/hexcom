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
/// The files are made by <c>tools/sound/make.py</c>, all near one loudness; how loud a thing is in the game is settled in the table here.
/// Sounds in the world are heard from the camera, which hangs some thirty metres up, so they fall off slowly.
/// </remarks>
public partial class Sound : Node
{
    /// <summary>How one cue is played: its file, how many takes, how loud, how much the pitch wanders, and how many at once.</summary>
    private sealed record Play_(string File, int Takes, float Gain, float Wander = 0.04f, int Most = 4, bool Interface = false, float Duck = 0f);

    private static readonly Dictionary<Cue, Play_> Table = new()
    {
        [Cue.Smg] = new("smg", 6, -3f, 0.04f, 8), [Cue.Rifle] = new("rifle", 6, -1f, 0.035f, 8), [Cue.Marksman] = new("marksman", 4, 1f, 0.02f, 3),
        [Cue.EnergyCarbine] = new("energy_carbine", 6, -5f, 0.05f, 8), [Cue.EnergyRifle] = new("energy_rifle", 4, -2f, 0.03f, 4),
        [Cue.Reload] = new("reload", 3, -7f), [Cue.Cooling] = new("cooling", 3, -7f), [Cue.DryFire] = new("dry_fire", 2, -6f),
        [Cue.GrenadeThrow] = new("grenade_throw", 3, -6f), [Cue.Grenade] = new("grenade", 4, 3f, 0.04f, 3, Duck: 5f), [Cue.SmokePop] = new("smoke_pop", 3, -4f, 0.04f, 2),
        [Cue.Ricochet] = new("ricochet", 5, -9f, 0.10f, 2),
        [Cue.RoundPassing] = new("round_passing", 4, -4f, 0.06f, 3),

        [Cue.HitConcrete] = new("hit_concrete", 6, -6f, 0.08f), [Cue.HitMetal] = new("hit_metal", 6, -7f, 0.08f), [Cue.HitDirt] = new("hit_dirt", 6, -6f, 0.08f),
        [Cue.HitGlass] = new("hit_glass", 5, -7f, 0.08f), [Cue.HitBody] = new("hit_body", 5, -3f, 0.06f), [Cue.HitArmour] = new("hit_armour", 5, -4f, 0.06f),
        [Cue.HitField] = new("hit_field", 4, -5f, 0.05f), [Cue.HitWood] = new("hit_wood", 4, -7f, 0.08f), [Cue.GlassBreak] = new("glass_break", 4, -3f, 0.05f, 2),

        [Cue.StepDirt] = new("step_dirt", 8, -5f, 0.07f, 6), [Cue.StepConcrete] = new("step_concrete", 8, -6f, 0.07f, 6), [Cue.StepMetal] = new("step_metal", 8, -5f, 0.06f, 6),
        [Cue.CrouchStep] = new("crouch_step", 6, -8f, 0.07f, 4), [Cue.BodyFall] = new("body_fall", 3, -4f), [Cue.Vault] = new("vault", 3, -7f), [Cue.Cloth] = new("cloth", 4, -10f, 0.08f),

        [Cue.DoorOpen] = new("door_open", 2, -5f, 0.02f), [Cue.DoorShut] = new("door_shut", 2, -5f, 0.02f), [Cue.AlarmPanel] = new("alarm_panel", 2, -3f, 0f),
        [Cue.RadioOurs] = new("radio_ours", 5, -9f, 0.03f, 2), [Cue.RadioTheirs] = new("radio_theirs", 5, -7f, 0.03f, 2), [Cue.Shout] = new("shout", 4, -5f, 0.06f, 2),
        [Cue.DropShip] = new("drop_ship", 1, -1f, 0f, 1), [Cue.DataCore] = new("data_core", 1, -3f, 0f, 1),

        [Cue.Hover] = new("hover", 3, -12f, 0.02f, 2, true), [Cue.Select] = new("select", 2, -8f, 0.01f, 2, true), [Cue.Confirm] = new("confirm", 2, -7f, 0f, 2, true),
        [Cue.Refuse] = new("refuse", 2, -7f, 0f, 1, true), [Cue.EndTurn] = new("end_turn", 1, -6f, 0f, 1, true), [Cue.YourTurn] = new("your_turn", 1, -6f, 0f, 1, true),
        [Cue.TheirTurn] = new("their_turn", 1, -6f, 0f, 1, true), [Cue.Noticed] = new("noticed", 2, -3f, 0f, 1, true, 8f), [Cue.Reaction] = new("reaction", 2, -4f, 0f, 1, true, 8f),
        [Cue.Objective] = new("objective", 1, -4f, 0f, 1, true, 6f), [Cue.Victory] = new("victory", 1, -2f, 0f, 1, true, 40f), [Cue.Defeat] = new("defeat", 1, -2f, 0f, 1, true, 40f),
    };

    private static readonly Dictionary<Loop, (string File, float Gain)> Loops = new()
    {
        [Loop.Wind] = ("wind", -19f), [Loop.Generator] = ("generator", -15f), [Loop.AlarmSiren] = ("alarm_siren", -8f),
        [Loop.FieldHum] = ("field_hum", -14f), [Loop.DropShipIdle] = ("drop_ship_idle", -5f),
    };

    private const string Folder = "res://assets/sound/";
    private const string Settings = "user://sound.cfg";
    private const float Off = -60f;

    private readonly Dictionary<string, AudioStream?> _files = new();
    private readonly Dictionary<Cue, int> _lastTake = new();
    private readonly Dictionary<Cue, ulong> _lastTime = new();
    private readonly List<(AudioStreamPlayer3D Player, Cue Cue)> _placed = new();
    private readonly List<(AudioStreamPlayer Player, Cue Cue)> _flat = new();
    private readonly Dictionary<string, Running> _loops = new();
    private readonly float[] _volumes = { 0.9f, 1f, 0.7f, 0.8f };
    private readonly Queue<string> _toLoad = new();

    private AudioStreamPlayer? _music;
    private AudioStreamSynchronized? _layers;
    private float _calm = Off, _combat = Off, _calmWanted = Off, _combatWanted = Off, _moodRate = 20f, _duck, _duckHold;
    private Mood _mood = Mood.Silent;
    private bool _muted;

    private sealed class Running
    {
        public required Node Player;
        public required float Gain;
        public float Now = Off, Rate = 60f;
        public bool Ending;
    }

    public static Sound? Instance { get; private set; }

    /// <summary>Nothing is played or loaded while muted.</summary>
    public bool Muted
    {
        get => _muted;
        set
        {
            _muted = value;
            if (value) Silence();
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

    /// <summary>Slower or faster effects keep their pitch honest with this: 1 is normal.</summary>
    public float Pace { get; set; } = 1f;

    public override void _EnterTree()
    {
        Instance = this;
        _muted = OS.GetCmdlineUserArgs().Contains("--shot") || DisplayServer.GetName() == "headless";
        MakeBuses();
        Recall();
        foreach (var which in Enum.GetValues<Volume>()) Apply(which);
        if (_muted) return;
        foreach (var cue in Table.Values)
            for (var take = 1; take <= cue.Takes; take++) _toLoad.Enqueue(FileOf(cue, take));
    }

    public override void _ExitTree()
    {
        Silence();
        if (Instance == this) Instance = null;
    }

    /// <summary>Play a sound that has no place in the world: the interface, stings.</summary>
    public void Play(Cue cue, float gainDb = 0f)
    {
        if (Choose(cue, _flat.Count(p => p.Cue == cue && p.Player.Playing)) is not { } stream) return;
        var row = Table[cue];
        var i = _flat.FindIndex(p => !p.Player.Playing);
        if (i < 0)
        {
            if (_flat.Count >= 16) return;
            var made = new AudioStreamPlayer();
            AddChild(made);
            _flat.Add((made, cue));
            i = _flat.Count - 1;
        }
        var player = _flat[i].Player;
        _flat[i] = (player, cue);
        player.Bus = row.Interface ? "Interface" : "Effects";
        player.Stream = stream;
        player.VolumeDb = row.Gain + gainDb;
        player.PitchScale = Pitch(row);
        player.Play();
        Duck(row);
    }

    /// <summary>Play a sound somewhere in the world.</summary>
    public void PlayAt(Cue cue, Vector3 at, float gainDb = 0f)
    {
        if (Choose(cue, _placed.Count(p => p.Cue == cue && p.Player.Playing)) is not { } stream) return;
        var row = Table[cue];
        var i = _placed.FindIndex(p => !p.Player.Playing);
        if (i < 0)
        {
            if (_placed.Count >= 32) return;
            var made = Placed();
            _placed.Add((made, cue));
            i = _placed.Count - 1;
        }
        var player = _placed[i].Player;
        _placed[i] = (player, cue);
        player.GlobalPosition = at;
        player.Stream = stream;
        player.VolumeDb = row.Gain + gainDb;
        player.PitchScale = Pitch(row);
        player.Play();
        Duck(row);
    }

    /// <summary>A footfall by what is underfoot. Crouched steps are soft whatever that is.</summary>
    public void Step(Surface ground, Vector3 at, bool crouched = false)
        => PlayAt(crouched ? Cue.CrouchStep : ground switch { Surface.Metal => Cue.StepMetal, Surface.Concrete => Cue.StepConcrete, _ => Cue.StepDirt }, at);

    /// <summary>Start a loop, in a place or (with none) everywhere. The same id again moves it and changes its loudness.</summary>
    public void Start(string id, Loop loop, Vector3? at = null, float gainDb = 0f)
    {
        if (_muted) return;
        var (file, gain) = Loops[loop];
        if (!_loops.TryGetValue(id, out var running) || !IsInstanceValid(running.Player))
        {
            if (Load(file, true) is not { } stream) return;
            Node player;
            if (at is not null) player = Placed(stream);
            else { player = new AudioStreamPlayer { Stream = stream, Bus = "Effects", VolumeDb = Off }; AddChild(player); }
            _loops[id] = running = new Running { Player = player, Gain = gain + gainDb };
            Loudness(running);
            if (player is AudioStreamPlayer3D there) { there.GlobalPosition = at!.Value; there.Play(GD.Randf() * 2f); }
            else ((AudioStreamPlayer)player).Play();
        }
        running.Ending = false;
        running.Rate = 80f;
        running.Gain = gain + gainDb;
        if (at is { } place && running.Player is AudioStreamPlayer3D moved) moved.GlobalPosition = place;
    }

    public void Stop(string id, float fadeSeconds = 1f)
    {
        if (!_loops.TryGetValue(id, out var running)) return;
        running.Ending = true;
        running.Rate = (running.Now - Off) / Math.Max(fadeSeconds, 0.01f);
    }

    /// <summary>
    /// Cross-fade the music. Both layers are always playing in step, so a change never misses a beat: calm is the bed alone, combat the
    /// drums and bass with the bed under them.
    /// </summary>
    public void SetMood(Mood mood, float seconds = 3f)
    {
        if (_muted || mood == _mood) return;
        _mood = mood;
        if (_music is null)
        {
            if (mood == Mood.Silent || Load("music_calm", true) is not { } calm || Load("music_combat", true) is not { } combat) return;
            _layers = new AudioStreamSynchronized { StreamCount = 2 };
            _layers.SetSyncStream(0, calm);
            _layers.SetSyncStream(1, combat);
            _layers.SetSyncStreamVolume(0, Off);
            _layers.SetSyncStreamVolume(1, Off);
            _music = new AudioStreamPlayer { Stream = _layers, Bus = "Music" };
            AddChild(_music);
        }
        if (!_music.Playing) _music.Play();
        (_calmWanted, _combatWanted) = mood switch { Mood.Calm => (-9f, Off), Mood.Combat => (-13f, -10f), _ => (Off, Off) };
        _moodRate = 1f / Math.Max(seconds, 0.05f);
    }

    public override void _Process(double delta)
    {
        if (_muted) return;
        var step = (float)delta;

        // Files come in a few a frame, so nothing waits for the disk in the middle of a fight.
        for (var i = 0; i < 2 && _toLoad.TryDequeue(out var file); i++) Load(file, false);

        foreach (var (id, running) in _loops.ToArray())
        {
            running.Now = Mathf.MoveToward(running.Now, running.Ending ? Off : running.Gain, running.Rate * step);
            Loudness(running);
            if (!running.Ending || running.Now > Off + 0.5f) continue;
            running.Player.QueueFree();
            _loops.Remove(id);
        }

        if (_layers is null || _music is null) return;
        _duckHold = Math.Max(0f, _duckHold - step);
        if (_duckHold == 0f) _duck = Mathf.MoveToward(_duck, 0f, step * 6f);
        _calm = Towards(_calm, _calmWanted, step * _moodRate);
        _combat = Towards(_combat, _combatWanted, step * _moodRate);
        _layers.SetSyncStreamVolume(0, _calm - _duck);
        _layers.SetSyncStreamVolume(1, _combat - _duck);
        if (_mood == Mood.Silent && _calm <= Off + 1f && _combat <= Off + 1f) _music.Stop();
    }

    // Moves in loudness as an even fade would, not in decibels, which would drop out in the middle of a cross-fade.
    private static float Towards(float now, float wanted, float share)
    {
        float a = Mathf.DbToLinear(now), b = Mathf.DbToLinear(wanted);
        return Math.Max(Off, Mathf.LinearToDb(Math.Max(1e-4f, Mathf.MoveToward(a, b, share * 0.45f))));
    }

    private void Duck(Play_ row)
    {
        if (row.Duck <= 0f) return;
        _duck = Math.Max(_duck, row.Duck);
        _duckHold = 1.6f;
    }

    private static void Loudness(Running running)
    {
        if (running.Player is AudioStreamPlayer3D there) there.VolumeDb = running.Now;
        else ((AudioStreamPlayer)running.Player).VolumeDb = running.Now;
    }

    private AudioStreamPlayer3D Placed(AudioStream? stream = null)
    {
        var player = new AudioStreamPlayer3D
        {
            Bus = "Effects", Stream = stream, UnitSize = 28f, MaxDb = 3f, MaxDistance = 0f, PanningStrength = 0.8f,
            AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance,
            AttenuationFilterCutoffHz = 9000f, AttenuationFilterDb = -12f,
        };
        if (stream is not null) player.VolumeDb = Off;
        AddChild(player);
        return player;
    }

    /// <summary>The next take of a cue, never the last one again; nothing if there are enough of it already or it has only just begun.</summary>
    private AudioStream? Choose(Cue cue, int already)
    {
        if (_muted) return null;
        var row = Table[cue];
        var now = Time.GetTicksMsec();
        if (already >= row.Most || (_lastTime.TryGetValue(cue, out var last) && now - last < Again(cue))) return null;
        _lastTime[cue] = now;

        var take = 1;
        if (row.Takes > 1)
        {
            take = 1 + (int)(GD.Randi() % (uint)row.Takes);
            if (_lastTake.TryGetValue(cue, out var before) && take == before) take = take % row.Takes + 1;
            _lastTake[cue] = take;
        }
        return Load(FileOf(row, take), false);
    }

    /// <summary>Milliseconds before the same thing may be heard again. One pop of smoke may be told of twice, as a noise and as a cloud.</summary>
    private static ulong Again(Cue cue) => cue == Cue.SmokePop ? 1200ul : 18ul;

    private float Pitch(Play_ row) => Mathf.Clamp(Pace, 0.5f, 2f) * (1f + (float)GD.RandRange(-row.Wander, row.Wander));

    private static string FileOf(Play_ row, int take) => row.Takes > 1 ? $"{row.File}_{take}" : row.File;

    private AudioStream? Load(string file, bool loops)
    {
        if (_files.TryGetValue(file, out var had)) return had;
        var path = $"{Folder}{file}.ogg";
        // A file that has not been imported yet can still be read as it is.
        var stream = ResourceLoader.Exists(path) ? GD.Load<AudioStream>(path) : AudioStreamOggVorbis.LoadFromFile(ProjectSettings.GlobalizePath(path));
        if (stream is null) GD.PushWarning($"no sound {path}");
        if (stream is AudioStreamOggVorbis ogg) ogg.Loop = loops;
        return _files[file] = stream;
    }

    private void Silence()
    {
        foreach (var (player, _) in _placed) if (IsInstanceValid(player)) player.Stop();
        foreach (var (player, _) in _flat) if (IsInstanceValid(player)) player.Stop();
        foreach (var running in _loops.Values) if (IsInstanceValid(running.Player)) running.Player.QueueFree();
        _loops.Clear();
        if (_music is not null && IsInstanceValid(_music)) _music.Stop();
        _mood = Mood.Silent;
        _calm = _combat = _calmWanted = _combatWanted = Off;
    }

    private static void MakeBuses()
    {
        foreach (var name in new[] { "Effects", "Music", "Interface" })
        {
            if (AudioServer.GetBusIndex(name) >= 0) continue;
            var at = AudioServer.BusCount;
            AudioServer.AddBus(at);
            AudioServer.SetBusName(at, name);
            AudioServer.SetBusSend(at, "Master");
        }
        // A burst, a bang and the music together would clip without it.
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
        foreach (var which in Enum.GetValues<Volume>()) file.SetValue("volume", which.ToString(), _volumes[(int)which]);
        file.Save(Settings);
    }

    private void Recall()
    {
        var file = new ConfigFile();
        if (file.Load(Settings) != Error.Ok) return;
        foreach (var which in Enum.GetValues<Volume>()) _volumes[(int)which] = Mathf.Clamp((float)file.GetValue("volume", which.ToString(), _volumes[(int)which]).AsDouble(), 0f, 1f);
    }
}
