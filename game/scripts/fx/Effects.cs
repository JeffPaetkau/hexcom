using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Hexcom.Game.Fx;

/// <summary>
/// Shots, impacts, explosions and weather of a fight. Knows no rules. Everything is pooled and puts itself away; the methods that return a
/// task finish when the thing has landed, not when the last smoke has gone.
/// </summary>
/// <remarks>
/// The camera should add <see cref="Shake"/> to itself every frame, and the battle may multiply its own clock by <see cref="TimeScale"/>
/// so a heavy hit holds for an instant. Both are zero cost to ignore. Awaited tasks also finish if the node leaves the tree.
/// </remarks>
public partial class Effects : Node3D
{
    private readonly RandomNumberGenerator _dice = new() { Seed = 7 };
    private readonly List<(float At, Action What)> _due = new();
    private readonly List<TaskCompletionSource> _waiting = new();
    private readonly Dictionary<string, Alarm> _alarms = new();

    private readonly Dictionary<string, SmokeCloud> _smokes = new();
    private readonly List<SmokeCloud> _smokesGoing = new();

    private Pool<Burst> _bursts = null!;
    private Pool<Flash> _flashes = null!;
    private Pool<Glow> _glows = null!;
    private Pool<Streak> _streaks = null!;
    private Pool<Flare> _flares = null!;
    private Pool<Case> _cases = null!;
    private Pool<DustCloud> _clouds = null!;
    private Stains _stains = null!;
    private Litter _litter = null!;
    private Texture2D _noise = null!;

    private float _now, _trauma, _pause;

    /// <summary>How fast effects run: 1 is real time, 2 twice as fast.</summary>
    public float Speed { get; set; } = 1f;

    /// <summary>If set, effects play their own sounds in step with the picture.</summary>
    public Sound? Sound { get; set; }

    /// <summary>The height of the ground at a place, for where cases, chips and dust come to rest. Level with the impact if not set.</summary>
    public Func<float, float, float>? GroundAt { get; set; }

    /// <summary>Whether a place is under a roof, where smoke stays about. Nowhere is, if not set.</summary>
    public Func<Vector3, bool>? Indoors { get; set; }

    /// <summary>Which way and how hard the air moves, metres a second.</summary>
    public Vector3 Wind { get; set; } = new(0.35f, 0f, 0.15f);

    /// <summary>How much the camera is allowed to shake: 0 for none.</summary>
    public float ShakeStrength { get; set; } = 1f;

    /// <summary>How deep a place is in a wall or a shut door, metres, and below nothing how far from it. Dust and smoke go round those; without it there are none.</summary>
    public Func<Vector3, float>? Solid { get; set; }

    /// <summary>The lamps of a house about a place in it, for the dust to be lit by.</summary>
    public Func<Vector3, IEnumerable<OmniLight3D>>? Lamps { get; set; }

    /// <summary>What the camera may add to itself this frame.</summary>
    public Shake Shake { get; private set; }

    /// <summary>How much of normal speed the battle should run at right now: 1, or less for the instant after a heavy hit.</summary>
    public float TimeScale => _pause > 0f ? 0.04f : 1f;

    /// <summary>Whether anything is still on screen or still to come.</summary>
    public bool Busy => _due.Count > 0 || _bursts.Busy + _flashes.Busy + _streaks.Busy + _flares.Busy > 0;

    // Burnt air is all but white. The sides differ only as far as it takes to tell two beams that cross.
    private static readonly Color Ours = new(0.70f, 0.84f, 0.95f);
    private static readonly Color Theirs = new(1.0f, 0.78f, 0.66f);
    private static readonly Color Flame = new(1.0f, 0.66f, 0.30f);
    private static readonly Color Lit = new(1.0f, 0.80f, 0.58f);        // what the flame throws on things is paler than the flame

    private static readonly Lazy<Texture2D> Grain = new(() => Baked.Picture(nameof(Grain)));

    /// <summary>What has to be there before the first of anything can be drawn: read on whatever thread has the time.</summary>
    public static void Read() => Baked.Read();

    /// <summary>The same as pictures: on the main thread.</summary>
    private static void Draw()
    {
        SmokeCloud.Billows();
        Stains.Prepare();
    }

    public override void _Ready()
    {
        _noise = Grain.Value;
        _bursts = new Pool<Burst>(this, 90, () => new Burst(_noise));
        _flashes = new Pool<Flash>(this, 24, () => new Flash());
        _glows = new Pool<Glow>(this, 8, () => new Glow());
        _streaks = new Pool<Streak>(this, 40, () => new Streak());
        _flares = new Pool<Flare>(this, 10, () => new Flare(_noise));
        _cases = new Pool<Case>(this, 40, () => new Case());
        _clouds = new Pool<DustCloud>(this, 4, () => new DustCloud());
        AddChild(_stains = new Stains());
        AddChild(_litter = new Litter());

        // One of everything far below the ground, one a frame, so the first shot of a battle does not wait for a shader or a picture.
        var away = new Vector3(0f, -400f, 0f);
        foreach (var stuff in Enum.GetValues<Stuff>()) _first.Enqueue(() => _bursts.Take().Begin(new Spray(stuff, 8), away, Vector3.Up, -1000f, 1f, null, Vector3.Zero));
        _first.Enqueue(() => _flashes.Take().Begin(1, away, Vector3.Up, 1f, 1f, 0.1f, Flame, 1f));
        _first.Enqueue(() => _streaks.Take().Begin(1, away, away + Vector3.Right, 0.1f, 1f, 0.02f, 1f, Flame));
        _first.Enqueue(() => _flares.Take().Begin(away, Vector3.Back, 1f, Flame));
        _first.Enqueue(Draw);
        _first.Enqueue(() => { var small = new Spread(away, 1f, null, null); small.Work(int.MaxValue); _clouds.Take().Begin(small, 1f, true, Flame, Vector3.Zero, 1f, []); });
        _first.Enqueue(() => { var small = new Spread(away, 1f, null, null); small.Work(int.MaxValue); _clouds.Take().Begin(small, 1f, false, Flame, Vector3.Zero, 1f, []); });
        _first.Enqueue(() => _shell.GetRid());      // which makes its shader
    }

    private readonly Queue<Action> _first = new();


    public override void _Process(double delta)
    {
        using var part = Stalls.Of("fx");
        if (_first.TryDequeue(out var first)) first();
        var real = (float)delta;
        _pause = Math.Max(0f, _pause - real);
        var step = real * Speed * (_pause > 0f ? 0.15f : 1f);
        _now += step;
        _hot *= Mathf.Exp(-step / 2.5f);

        // What is due may make more that is due.
        for (var i = 0; i < _due.Count; i++)
        {
            if (_due[i].At > _now) continue;
            var what = _due[i].What;
            _due.RemoveAt(i--);
            what();
        }

        if (_coming is { } on) on.Work(6);
        _clouds.Tick(step);
        _bursts.Tick(step); _flashes.Tick(step); _glows.Tick(step); _streaks.Tick(Math.Max(step, real)); _flares.Tick(step); _cases.Tick(step);
        _stains.Tick(real);
        foreach (var alarm in _alarms.Values) alarm.Tick(step);

        foreach (var smoke in _smokes.Values) smoke.Tick(step);
        for (var i = _smokesGoing.Count - 1; i >= 0; i--)
        {
            if (_smokesGoing[i].Tick(step)) continue;
            _smokesGoing[i].QueueFree();
            _smokesGoing.RemoveAt(i);
        }

        _trauma = Math.Max(0f, _trauma - real * 2.2f);
        var size = _trauma * _trauma * ShakeStrength;
        var t = Time.GetTicksMsec() / 1000f;
        Shake = size < 1e-4f ? Shake.None : new Shake(new Vector3(Wobble(t, 0f), Wobble(t, 5.3f), Wobble(t, 9.1f) * 0.5f) * size * 0.45f, Wobble(t, 2.7f) * size * 0.02f);
    }

    private bool _gone;

    public override void _ExitTree()
    {
        _gone = true;
        foreach (var wait in _waiting.ToArray()) wait.TrySetResult();
        _waiting.Clear();
        _due.Clear();
    }

    /// <summary>Stop everything at once and let every waiting task finish. Alarms and standing smoke stay.</summary>
    public void Clear()
    {
        _due.Clear();
        _coming = null;
        _clouds.Clear(); _bursts.Clear(); _flashes.Clear(); _glows.Clear(); _streaks.Clear(); _flares.Clear(); _cases.Clear();
        _stains.Clear();
        _litter.Clear();
        foreach (var wait in _waiting.ToArray()) wait.TrySetResult();
        _waiting.Clear();
    }

    /// <summary>Jolt the camera: 0.2 is a shot close by, 1 an explosion on top of it.</summary>
    public void Jolt(float amount) => _trauma = Math.Min(1f, _trauma + amount);

    /// <summary>Hold everything for an instant, as a heavy hit deserves. Seconds of real time.</summary>
    public void Punch(float seconds = 0.07f) => _pause = Math.Max(_pause, seconds);

    /// <summary>A round or a knife has met somebody: for a moment next to nothing moves, longer if it is the end of him. Once for a burst, which would stutter otherwise.</summary>
    public void HitStop(bool down)
    {
        if (!down && _now - _stopped < 0.5f) return;
        _stopped = _now;
        Punch(down ? 0.13f : 0.06f);
    }

    private float _stopped = -1f;

    /// <summary>A boot has come down in soft ground and leaves its print. Compass degrees.</summary>
    public void Tread(Vector3 at, float bearing) => _litter.Tread(at with { Y = Ground(at, 0f) }, bearing, _dice);

    // ---- shots ---------------------------------------------------------------------------------------------------------------

    /// <param name="Streaks">The share of its rounds that are seen in the air at all.</param>
    private sealed record Kick(float Every, float Speed, float Streaks, float Half, float Power, float Flash, float Light, float Smoke, float Jolt);

    private static Kick Of(Gun gun) => gun switch
    {
        Gun.Smg => new(0.072f, 450f, 0.15f, 0.010f, 2.6f, 0.26f, 2.4f, 0.6f, 0.05f),
        Gun.Rifle or Gun.GuardRifle => new(0.098f, 850f, 0.2f, 0.012f, 3.0f, 0.46f, 4f, 1f, 0.09f),
        // The can keeps the flash in, and most of the light; and nobody loads tracers to be quiet.
        Gun.QuietPistol => new(0.2f, 300f, 0f, 0.008f, 1.6f, 0.05f, 0.2f, 0.7f, 0.02f),
        Gun.Marksman => new(0.5f, 900f, 0.2f, 0.014f, 3.4f, 0.52f, 5f, 1.4f, 0.2f),
        Gun.EnergyCarbine => new(0.115f, 900f, 1f, 0.012f, 2.6f, 0.26f, 2.4f, 0.3f, 0.05f),
        _ => new(0.35f, 1500f, 1f, 0.014f, 3.2f, 0.36f, 3.5f, 0.4f, 0.12f),
    };

    /// <summary>However far it goes, nobody watches a round for longer than this.</summary>
    private const float Longest = 0.05f;

    private static float Takes(Kick kick, float metres) => Math.Min(metres / kick.Speed, Longest);

    private static bool Kinetic(Gun gun) => gun is not (Gun.EnergyCarbine or Gun.EnergyRifle);

    /// <summary>Seconds between the rounds of a burst, for whoever moves the shooter's arms.</summary>
    public static float Interval(Gun gun) => Of(gun).Every;

    /// <summary>
    /// One trigger pull: a round for each landing, spaced as the weapon fires. Done when the last has landed. The side only colours energy.
    /// </summary>
    /// <summary>Something goes off, now.</summary>
    public event Action<Vector3>? Burst;

    /// <summary>Seconds from the trigger until this round of a burst is so far from the muzzle.</summary>
    public static float Flight(Gun gun, int round, float metres) => round * Of(gun).Every + Takes(Of(gun), metres);

    public Task Fire(Gun gun, Vector3 muzzle, IReadOnlyList<Landing> rounds, MarkSide side = MarkSide.Ours)
    {
        if (rounds.Count == 0) return Task.CompletedTask;
        var kick = Of(gun);
        var tint = Kinetic(gun) ? Flame : side == MarkSide.Theirs ? Theirs : Ours;
        var done = Wait();
        var last = 0f;

        for (var i = 0; i < rounds.Count; i++)
        {
            var round = rounds[i];
            var leaves = i * kick.Every;
            var lands = leaves + Takes(kick, muzzle.DistanceTo(round.At));
            last = Math.Max(last, lands);

            After(leaves, () => Muzzle(gun, kick, muzzle, round.At, tint));
            if (round.Through is not null)
                foreach (var passed in round.Through)
                    After(leaves + Takes(kick, muzzle.DistanceTo(round.At)) * muzzle.DistanceTo(passed.At) / Math.Max(muzzle.DistanceTo(round.At), 0.01f), () => Pass(passed, round.At - muzzle, tint));
            if (!round.Lost)
                After(lands, () => Impact(round.Surface, round.At, round.Normal == Vector3.Zero ? (muzzle - round.At).Normalized() : round.Normal, gun, side, round.Paint));
        }

        After((rounds.Count - 1) * kick.Every + 0.05f, () => Hang(muzzle, (rounds[^1].At - muzzle).Normalized(), kick));
        After(last, () => Done(done));
        return done.Task;
    }

    /// <summary>
    /// One round from somebody nobody sees: the end of its way and what it does there, and nothing of him. Done when it has landed.
    /// </summary>
    /// <param name="from">Where the streak begins, a few metres before the end; the same place as the end for none.</param>
    /// <param name="heard">Where the ear puts the shot.</param>
    /// <param name="flash">Somebody saw it flash there.</param>
    public Task Arrive(Gun gun, Vector3 from, Landing landing, Vector3 heard, bool flash = false, MarkSide side = MarkSide.Theirs)
    {
        var kick = Of(gun);
        var tint = Kinetic(gun) ? Flame : side == MarkSide.Theirs ? Theirs : Ours;
        var far = from.DistanceTo(landing.At);
        var takes = Takes(kick, far);
        var done = Wait();
        Sound?.Shot(gun, heard, landing.At);
        if (flash)
        {
            _flashes.Take().Begin(1, heard, (landing.At - heard).Normalized(), kick.Flash * 0.6f * Mathf.Sqrt(Legible(heard)), 4f, 0.012f, tint, _dice.Randf());
            _glows.Take().Begin(heard, Kinetic(gun) ? Lit : tint, kick.Light, 4.5f + kick.Light * 0.4f, 0.012f);
        }
        if (far > 0.5f && !landing.Lost && _dice.Randf() < kick.Streaks) _streaks.Take().Begin(Kinetic(gun) ? 0 : 1, from, landing.At, takes, Mathf.Clamp(far * 0.5f, 0.8f, 3f), kick.Half, kick.Power, tint);
        if (!landing.Lost) After(takes, () => Impact(landing.Surface, landing.At, landing.Normal == Vector3.Zero ? (from - landing.At).Normalized() : landing.Normal, gun, side, landing.Paint));
        After(takes, () => Done(done));
        return done.Task;
    }

    // Where the last shots were fired from, and how many of them there have been of late.
    private Vector3 _hotAt;
    private float _hot;

    /// <summary>What hangs about a muzzle after it: next to nothing after one round, a thread off a hot barrel after several, and a haze where there is a roof to keep it.</summary>
    private void Hang(Vector3 muzzle, Vector3 ahead, Kick kick)
    {
        if (_hot * kick.Smoke > 2.5f) Spray(Presets.Wisp, muzzle, Vector3.Up);
        if (_hot * kick.Smoke > 1.5f && Indoors?.Invoke(muzzle) == true) Spray(Presets.Haze with { Thick = Presets.Haze.Thick * Math.Min(1f, _hot / 6f) }, muzzle + ahead * 0.35f, ahead);
    }

    private void Muzzle(Gun gun, Kick kick, Vector3 at, Vector3 to, Color tint)
    {
        using var part = Stalls.Of("fx.muzzle");
        var ahead = (to - at).Normalized();
        Sound?.Shot(gun, at, to);
        // One round in a few burns, so that the shooter sees where he shoots. The rest nobody sees.
        var far = at.DistanceTo(to);
        if (_dice.Randf() < kick.Streaks) _streaks.Take().Begin(Kinetic(gun) ? 0 : 1, at, to, Takes(kick, far), Mathf.Clamp(far * 0.3f, 0.8f, 5f), kick.Half, kick.Power, tint);
        // By day it only just shows on whoever stands by; under a roof it is his face, his hands and the nearest wall.
        var roofed = Indoors?.Invoke(at) == true;
        _glows.Take().Begin(at + ahead * 0.22f + Vector3.Up * 0.05f, Kinetic(gun) ? Lit : tint, kick.Light * (roofed ? 0.75f : 0.4f), 4.5f + kick.Light * 0.4f, 0.012f);
        if (at.DistanceSquaredTo(_hotAt) > 2f) _hot = 0f;
        (_hotAt, _hot) = (at, _hot + 1f);
        Jolt(kick.Jolt);

        var size = kick.Flash * _dice.RandfRange(0.85f, 1.2f) * Mathf.Sqrt(Legible(at));
        if (Kinetic(gun))
        {
            // Not every round shows one: most of the powder is burnt before it leaves.
            var burns = _dice.RandfRange(0.35f, 1f);
            _flashes.Take().Begin(0, at, ahead, size * (0.6f + 0.6f * burns), 5f * burns, 0.012f, tint, _dice.Randf());
            // What burns round the bore one sees from ahead and behind; from the side it would be a star.
            var along = GetViewport().GetCamera3D() is { } lens ? Mathf.Abs(ahead.Dot((lens.GlobalPosition - at).Normalized())) : 1f;
            if (along > 0.5f) _flashes.Take().Begin(1, at + ahead * 0.06f, ahead, size * 0.55f * along * along * burns, 4f * burns, 0.012f, tint, _dice.Randf());
            if (_dice.Randf() < 0.3f) Spray(Presets.MuzzleSparks, at, ahead);
            // Ahead out of the bore and to both sides out of the brake, thrown flat and stopped by the air within half a metre.
            var much = kick.Smoke * (1f + 0.08f * Math.Min(_hot - 1f, 6f)) * (roofed ? 1.25f : 1f);
            foreach (var gas in Presets.MuzzleGas) Spray(gas with { Size = gas.Size * Mathf.Sqrt(much), Thick = Math.Min(gas.Thick * much, 0.5f) }, at + ahead * 0.05f, ahead);

            var right = ahead.Cross(Vector3.Up).Normalized();
            var breech = at - ahead * 0.45f;
            var toss = right * _dice.RandfRange(1.6f, 2.6f) + Vector3.Up * _dice.RandfRange(1.3f, 2.2f) - ahead * _dice.RandfRange(0f, 0.6f);
            _cases.Take().Begin(breech, toss, Ground(breech, 1.4f), _dice, (gun == Gun.Marksman ? 1.5f : gun is Gun.Smg or Gun.QuietPistol ? 0.75f : 1f) * Legible(breech));
            After(_dice.RandfRange(0.5f, 0.7f), () => Sound?.PlayAt(Cue.CaseDrop, (breech + toss * 0.55f) with { Y = Ground(breech, 1.4f) + 0.1f }));
        }
        else
        {
            _flashes.Take().Begin(1, at + ahead * 0.05f, ahead, size * 0.5f, 4f, 0.012f, tint, _dice.Randf());
        }
    }

    private void Pass(Passed passed, Vector3 way, Color tint)
    {
        if (passed.Surface == Surface.Field) FlareField(passed.At, passed.Normal);
        else if (passed.Surface == Surface.Glass && passed.Breaks) BreakGlass(passed.At, passed.Normal, 1f, 1f, way.Normalized());
        else Impact(passed.Surface, passed.At, passed.Normal);
    }

    /// <summary>Something hits something. The gun decides how hard, and whether it burns.</summary>
    public void Impact(Surface surface, Vector3 at, Vector3 normal, Gun gun = Gun.Rifle, MarkSide side = MarkSide.Ours, Color? paint = null)
    {
        using var part = Stalls.Of("fx.impact");
        if (normal == Vector3.Zero) normal = Vector3.Up;
        normal = normal.Normalized();
        var force = gun switch { Gun.QuietPistol => 0.6f, Gun.Smg => 0.75f, Gun.Rifle or Gun.GuardRifle => 1f, Gun.Marksman => 1.5f, Gun.EnergyCarbine => 0.8f, _ => 1.3f };
        var off = at + normal * 0.03f;
        var legible = Legible(at);

        foreach (var (spray, straight) in Presets.Of(surface))
            Spray(spray with { Tint = paint is { } p ? spray.Tint.Lerp(p, spray.Painted) : spray.Tint, Speed = spray.Speed * (0.7f + 0.3f * force) * Mathf.Sqrt(legible), Size = spray.Size * (0.75f + 0.25f * force) * legible }, off, straight ? normal : (normal + Vector3.Up * 0.35f).Normalized());

        switch (surface)
        {
            case Surface.Metal or Surface.Armour:
                _flashes.Take().Begin(1, off, normal, 0.10f * force * legible, 3f, 0.012f, Flame, _dice.Randf());
                break;
            case Surface.Field:
                FlareField(at, normal);
                return;
            case Surface.Body when _bleeds:
                // Out at the back, for a fifth of a second and no more: dark, and it does not fly about.
                foreach (var (spray, back) in Presets.Wound) Spray(spray with { Size = spray.Size * legible }, back ? at - normal * 0.30f : off, back ? -normal : normal);
                break;
        }

        if (!Kinetic(gun) && surface != Surface.Field)
        {
            var tint = side == MarkSide.Theirs ? Theirs : Ours;
            _flashes.Take().Begin(1, off, normal, 0.17f * force * legible, 5f, 0.012f, tint, _dice.Randf());
            _glows.Take().Begin(off + normal * 0.2f, tint, 1.4f * force, 3.5f, 0.012f);
            Spray(Presets.Molten, off, normal);
            Spray(Presets.Scorched, off, Vector3.Up);
        }

        if (surface is not (Surface.Body or Surface.Armour or Surface.Field))
            _stains.Add(surface switch { Surface.Glass => Stains.Kind.Crack, Surface.Dirt => Stains.Kind.Scuff, _ when !Kinetic(gun) => Stains.Kind.Burn, Surface.Metal => Stains.Kind.Dent, _ => Stains.Kind.Pock }, at, normal,
                (surface == Surface.Metal || !Kinetic(gun) && surface != Surface.Glass ? 0.10f : 0.16f) * force, _dice);

        // What comes off a wall lies under it from then on.
        if (surface == Surface.Concrete) Strew(at, normal, force, Mathf.RoundToInt(3 + 3 * force), paint);

        Sound?.PlayAt(surface switch
        {
            Surface.Concrete => Cue.HitConcrete, Surface.Metal => Cue.HitMetal, Surface.Dirt => Cue.HitDirt, Surface.Glass => Cue.HitGlass,
            Surface.Body => Cue.HitBody, Surface.Armour => Cue.HitArmour, _ => Cue.HitWood,
        }, at + normal * 0.4f);
        if (Kinetic(gun) && surface is Surface.Metal or Surface.Concrete && _dice.Randf() < 0.12f) Sound?.PlayAt(Cue.Ricochet, at + normal * 0.4f);
    }

    private void Strew(Vector3 at, Vector3 normal, float force, int count, Color? paint)
    {
        var side = new Vector3(-normal.Z, 0f, normal.X);
        for (var i = 0; i < count; i++)
        {
            // Most of it close under the hole, the little further out.
            var far = 0.10f + 0.9f * force * _dice.Randf() * _dice.Randf();
            var lies = at + normal with { Y = 0f } * far + side * _dice.RandfRange(-0.6f, 0.6f) * (0.3f + far);
            lies.Y = Ground(lies, at.Y);
            if (lies.Y > at.Y) continue;
            var size = _dice.RandfRange(0.02f, 0.06f) * (1f - 0.4f * far);
            var tint = new Color(0.52f, 0.50f, 0.47f).Lerp(paint ?? new Color(0.45f, 0.43f, 0.40f), _dice.Randf() * 0.5f);
            After(0.25f + _dice.Randf() * 0.5f, () => _litter.Chip(lies, size, tint, _dice));
        }
    }

    /// <summary>Whether the fallen bleed.</summary>
    public bool Blood { set => _stains.Blood = _bleeds = value; }

    private bool _bleeds = true;

    /// <summary>The ground under a dead man darkens, slowly; <paramref name="old"/>: it has by now.</summary>
    public void Seep(Vector3 at, bool old)
    {
        var y = at.Y = Ground(at, 0f);
        var slope = new Vector3(y - Ground(at + new Vector3(0.2f, 0, 0), 0f), 0.2f, y - Ground(at + new Vector3(0, 0, 0.2f), 0f));
        _stains.Seep(at, slope.Y < 2.5f * Math.Max(Math.Abs(slope.X), Math.Abs(slope.Z)) ? Vector3.Up : slope.Normalized(), old, _dice);
    }

    /// <summary>A pane goes. Centre and size are of the glass; push is the way it was hit.</summary>
    public void BreakGlass(Vector3 centre, Vector3 normal, float width, float height, Vector3 push)
    {
        var way = (push.Normalized() + Vector3.Up * 0.15f).Normalized();
        Spray(Presets.GlassShards with { Scatter = Math.Min(width, height) * 0.4f, Count = width * height > 1.5f ? 90 : 60 }, centre, way);
        Spray(Presets.GlassShards with { Scatter = Math.Min(width, height) * 0.4f, Count = 30, Speed = new Vector2(0.3f, 1.6f) }, centre, -way);
        Spray(Presets.GlassGlitter with { Scatter = Math.Min(width, height) * 0.4f }, centre, way);
        Sound?.PlayAt(Cue.GlassBreak, centre);
        Jolt(0.05f);
    }

    /// <summary>What is left of a pane is swept out of its frame, there.</summary>
    public void SweepGlass(Vector3 at, Vector3 way)
    {
        Spray(Presets.GlassShards with { Scatter = 0.12f, Count = 14, Speed = new Vector2(0.4f, 1.5f) }, at, way);
        Spray(Presets.GlassGlitter with { Scatter = 0.12f, Count = 10 }, at, way);
    }

    /// <summary>An energy fence takes a hit, or somebody touches it.</summary>
    public void FlareField(Vector3 at, Vector3 normal)
    {
        _flares.Take().Begin(at, normal == Vector3.Zero ? Vector3.Back : normal, 1.8f, new Color(0.30f, 0.40f, 0.46f));
        _glows.Take().Begin(at + normal * 0.3f, new Color(0.70f, 0.84f, 0.95f), 0.8f, 4f, 0.12f);
        Sound?.PlayAt(Cue.HitField, at);
    }

    // ---- grenades ------------------------------------------------------------------------------------------------------------

    /// <summary>What the two look like, in the hand and in the air.</summary>
    public static readonly Color FragShell = new(0.12f, 0.14f, 0.13f), SmokeShell = new(0.42f, 0.44f, 0.44f);

    /// <summary>A thrown grenade from the hand to the ground and its explosion. Done at the bang.</summary>
    public async Task Grenade(Vector3 from, Vector3 to, float blast, float peak = Lob.Usual)
    {
        // Where its dust will go takes a few milliseconds to work out: done while it is in the air.
        if (_coming?.Centre.DistanceTo(to) is not < 0.3f) _coming = SpreadOf(to, blast);
        await Toss(from, to, peak, FragShell, new Color(1f, 0.25f, 0.1f));
        await Explode(to, blast);
    }

    /// <summary>A thrown smoke grenade from the hand to the ground. Done when it lies there; <see cref="SetSmoke"/> lets it off.</summary>
    public Task SmokeGrenade(Vector3 from, Vector3 to, float peak = Lob.Usual) => Toss(from, to, peak, SmokeShell, new Color(0.75f, 0.85f, 0.9f));

    /// <summary>One is kept: the engine drops a shader with the last thing that wears it, and making this one again takes a fifth of a second.</summary>
    private readonly StandardMaterial3D _shell = Shell(Colors.Black, Colors.Black);

    private static StandardMaterial3D Shell(Color shell, Color light) => new()
    {
        AlbedoColor = shell, Metallic = 0.6f, Roughness = 0.4f, EmissionEnabled = true, Emission = light, EmissionEnergyMultiplier = 0.05f,
    };

    private async Task Toss(Vector3 from, Vector3 to, float peak, Color shell, Color light)
    {
        var ball = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.045f, Height = 0.11f, RadialSegments = 12, Rings = 6 },
            MaterialOverride = Shell(shell, light),
        };
        AddChild(ball);
        Sound?.PlayAt(Cue.GrenadeThrow, from);
        var air = Lob.Seconds(from, to, peak);
        const int steps = 60;
        for (var i = 0; i <= steps; i++)
        {
            var t = i / (float)steps;
            After(air * t, () =>
            {
                if (!IsInstanceValid(ball)) return;
                ball.GlobalPosition = Lob.At(from, to, t, peak) + Vector3.Up * (0.05f * t);
                // As big as it was in his hand, and then so that one sees it.
                ball.Scale = Vector3.One * Mathf.Lerp(0.7f, 1, Mathf.Min(1, 4 * t));
                ball.Rotation = new Vector3(t * 14f, t * 9f, 0f);
            });
        }
        await Until(air + 0.12f);
        if (IsInstanceValid(ball)) ball.QueueFree();
    }

    /// <summary>A bang on the ground. The blast is the radius that hurts. Done at the flash.</summary>
    /// <param name="rehearsed">Only so that it has been drawn once: nobody flinches.</param>
    public Task Explode(Vector3 at, float blast, bool rehearsed = false)
    {
        if (_gone) return Task.CompletedTask;                              // the game was closed with it in the air
        if (!rehearsed) Burst?.Invoke(at);
        using var part = Stalls.Of("fx.explode");
        var size = Mathf.Clamp(blast / 3.5f, 0.4f, 2f);
        var up = Vector3.Up;
        var low = at + up * 0.25f;
        var ground = Ground(at, 0f);
        Sound?.PlayAt(Cue.Grenade, at);

        // The flash is over before one has turned one's head; what one sees of a grenade is earth.
        _flashes.Take().Begin(3, low + up * 0.25f, up, 1.2f * size, 6f, 0.02f, new Color(1f, 0.74f, 0.45f), _dice.Randf());
        _glows.Take().Begin(at + up * 1.2f, new Color(1f, 0.70f, 0.42f), 12f * size, 11f * size, 0.06f, 1.5f, shadows: true);

        var spread = _coming is { } ready && ready.Centre.DistanceTo(at) < 0.3f ? ready : SpreadOf(at, blast);
        _coming = null;
        spread.Work(int.MaxValue);
        var roofed = Indoors?.Invoke(at) == true;
        _clouds.Take().Begin(spread, size, roofed, roofed ? Presets.Plaster : Presets.Sand, Wind, _dice.Randf() * 20f, Lamps?.Invoke(at) ?? []);
        Presets.Blast(size, roofed, (spray, way) => Spray(spray, low, way, ground: ground));
        _stains.Add(Stains.Kind.Scorch, at, up, blast * 1.15f, _dice);
        Jolt(0.55f * size);
        Punch(0.045f);
        return Until(0.05f);
    }

    private Spread? _coming;

    private Spread SpreadOf(Vector3 at, float blast) => new(at, 3.6f * Mathf.Clamp(blast / 3.5f, 0.4f, 2f), Solid, GroundAt);

    // ---- smoke ---------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// A cloud of smoke stands here until <see cref="ClearSmoke"/>. It swells up from the middle in about a second, with its pop and hiss; one
    /// that was <paramref name="grown"/> already is simply there, without a sound.
    /// </summary>
    /// <param name="centre">Its middle, on the ground.</param>
    /// <param name="over">Whether there is smoke over a point (x, z). It fills exactly that, so walls bound it.</param>
    /// <param name="gas">It is not smoke. It looks like it until it has a look of its own, but it sounds different.</param>
    public void SetSmoke(string id, Vector3 centre, float radius, float height, Func<float, float, bool> over, bool thin = false, bool grown = false, bool gas = false)
    {
        using var part = Stalls.Of("fx.smoke");
        if (!_smokes.TryGetValue(id, out var smoke)) { _smokes[id] = smoke = new SmokeCloud(gas); AddChild(smoke); }
        smoke.Place(centre, radius, height, over, GroundAt, thin, grown, Solid is { } solid ? (x, z) => solid(new Vector3(x, centre.Y + 1.2f, z)) : null, Solid is { } high ? (x, z) => high(new Vector3(x, centre.Y + 1.7f, z)) : null);
        if (grown) return;
        Sound?.PlayAt(gas ? Cue.GasPop : Cue.SmokePop, centre);
        // Gas is let out of a small can lying on its side, with a hiss and no more.
        if (gas) Spray(Presets.GasJet, centre + Vector3.Up * 0.06f, Vector3.Up);
        else Spray(Presets.SmokeJet, centre + Vector3.Up * 0.12f, Vector3.Up);
    }

    /// <summary>The smoke wears thin over a couple of seconds, and stays thin.</summary>
    public void ThinSmoke(string id) { if (_smokes.TryGetValue(id, out var smoke)) smoke.Thin(); }

    /// <summary>The smoke comes apart and is gone in a few seconds, or at once.</summary>
    public void ClearSmoke(string id, bool atOnce = false)
    {
        if (!_smokes.Remove(id, out var smoke)) return;
        if (atOnce) { smoke.QueueFree(); return; }
        smoke.Leave();
        _smokesGoing.Add(smoke);
    }

    /// <summary>Take all smoke away at once, as when another moment of the battle is loaded.</summary>
    public void ClearAllSmoke()
    {
        foreach (var smoke in _smokes.Values) smoke.QueueFree();
        foreach (var smoke in _smokesGoing) smoke.QueueFree();
        _smokes.Clear();
        _smokesGoing.Clear();
    }

    // ---- small and lasting things --------------------------------------------------------------------------------------------

    /// <summary>A wisp from a hot barrel that stays with it. Heat from 0 to 1.</summary>
    public void BarrelSmoke(Node3D barrel, float heat = 1f)
    {
        var burst = _bursts.Take();
        burst.Begin(Presets.Wisp with { Thick = Presets.Wisp.Thick * Mathf.Clamp(heat, 0.2f, 1f), Births = 1.6f }, barrel.GlobalPosition, Vector3.Up, -1000f, _dice.Randf() * 100f, null, Wind);
        burst.Follow = barrel;
    }

    /// <summary>A little dust from the ground: a boot, a fall, somebody landing.</summary>
    public void Dust(Vector3 at, float amount = 1f)
        => Spray(Presets.StepDust with { Size = Presets.StepDust.Size * (0.6f + 0.5f * amount), Thick = Presets.StepDust.Thick * Math.Min(1.4f, amount) }, at + Vector3.Up * 0.05f, Vector3.Up);

    /// <summary>The ring of dust under an arriving drop ship. Done when it dies down.</summary>
    public Task DropShipDust(Vector3 at, float seconds = 6f)
    {
        var ground = Ground(at, 0f);
        for (var i = 0; i < 3; i++)
        {
            var wave = i;
            After(seconds * wave / 3f, () =>
            {
                Spray(Presets.Downwash with { Births = seconds * 0.4f }, at + Vector3.Up * 0.3f, Vector3.Up, ground: ground);
                Spray(Presets.DownwashGrit with { Births = seconds * 0.4f }, at + Vector3.Up * 0.1f, Vector3.Up, ground: ground);
                Jolt(0.18f);
            });
        }
        return Until(seconds);
    }

    /// <summary>A red lamp turning over an alarm panel, for as long as it is on.</summary>
    public void SetAlarm(string id, Vector3 at, bool on)
    {
        if (!on)
        {
            if (_alarms.Remove(id, out var old)) old.QueueFree();
            return;
        }
        if (!_alarms.TryGetValue(id, out var alarm)) { _alarms[id] = alarm = new Alarm(); AddChild(alarm); }
        alarm.GlobalPosition = at;
    }

    // ---- workings ------------------------------------------------------------------------------------------------------------

    private void Spray(Spray spray, Vector3 at, Vector3 ahead, Color? tint = null, float? ground = null)
        => _bursts.Take().Begin(spray, at, ahead, ground ?? Ground(at, 2.5f), _dice.Randf() * 100f, tint, spray.Stuff == Stuff.Puff ? Wind : Vector3.Zero);

    /// <summary>Small things are drawn larger the further off the viewer is, so a hit still reads from the height the game is played at.</summary>
    private float Legible(Vector3 at)
        => GetViewport().GetCamera3D() is { } camera ? Mathf.Lerp(1f, 1.9f, Mathf.SmoothStep(8f, 40f, camera.GlobalPosition.DistanceTo(at))) : 1f;

    /// <summary>The ground under a place, or some way below it when nobody has said.</summary>
    private float Ground(Vector3 at, float below) => GroundAt?.Invoke(at.X, at.Z) ?? at.Y - below;

    private void After(float seconds, Action what)
    {
        if (seconds <= 0f) what();
        else _due.Add((_now + seconds, what));
    }

    private TaskCompletionSource Wait()
    {
        var wait = new TaskCompletionSource();
        _waiting.Add(wait);
        return wait;
    }

    private void Done(TaskCompletionSource wait)
    {
        _waiting.Remove(wait);
        wait.TrySetResult();
    }

    private Task Until(float seconds)
    {
        var wait = Wait();
        After(seconds, () => Done(wait));
        return wait.Task;
    }

    private static float Wobble(float t, float phase) => Mathf.Sin(t * 37f + phase) * 0.6f + Mathf.Sin(t * 61f + phase * 2.1f) * 0.4f;
}
