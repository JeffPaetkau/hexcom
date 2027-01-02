using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Game.Fx;
using Hexcom.Game.Interface;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Minds;
using Hexcom.Rules.Sites;
using Awareness = Hexcom.Rules.Battles.Awareness;
using Side = Hexcom.Rules.Side;

namespace Hexcom.Game.Play;

/// <summary>The raid: puts the site, the battle, the soldiers, the marks, the sounds and the interface together and keeps them in step.</summary>
public partial class RaidScene : Node3D
{
    /// <summary>A bot's match that gets no further for this long has hung, seconds.</summary>
    private const double Stalled = 90;

    /// <summary>The seed of the next raid when the last one asked for another go.</summary>
    private static int? _again;

    private CommandLine _asked = null!;
    private Settings _settings = null!;
    private Site _plan = null!;
    private IReadOnlyList<RosterEntry> _roster = null!;
    private Wardrobe _wardrobe = null!;
    private Battle _battle = null!;
    private Referee _referee = null!;
    private Stage _stage = null!;
    private Survey _survey = null!;
    private Footing _footing = null!;
    private Cast _cast = null!;
    private SiteView _site = null!;
    private Marks _marks = null!;
    private Effects _effects = null!;
    private Sound _sound = null!;
    private Tips _tips = null!;
    private BattleHud _hud = null!;
    private TacticalCamera _camera = null!;
    private CameraWork _eye = null!;
    private Playback _playback = null!;
    private Intent _intent = null!;
    private HudFeed _feed = null!;
    private AutoPlayer? _bot;
    private Pictures _pictures = null!;
    private Mood _mood = Mood.Silent;

    private int _seed;
    private bool _started, _over, _menu;
    private double _still, _measured;
    private int _frames, _lastEvents;
    private double _worst;
    private ulong _askedAt;
    private int _reframe;

    public override async void _Ready()
    {
        _asked = new CommandLine();
        _settings = _asked.Unattended ? new Settings { Kept = false } : Settings.Load();
        _pictures = new Pictures(_asked);
        if (_asked.Stalls) Stalls.Begin(this);
        if (_asked.Compiled is { } list) Stalls.TellCompiled(list);
        Stalls.Note("the scene begins");
        Soldiers.Fitting.Keeps = !_asked.Unattended || _asked.Stalls;
        if (_asked.Speed is { } speed) _settings.Speed = speed;
        OpenWindow();
        GetTree().AutoAcceptQuit = false;

        _seed = _again ?? _asked.Seed ?? (int)(Time.GetUnixTimeFromSystem() % 100000);
        _again = null;
        _plan = Outpost.Build();
        // Nothing is locked in this outpost, and what is said at a lock wants looking at all the same.
        if (_asked.Scenario == "door-locked") _plan = _plan with { Doors = _plan.Doors.Select(d => d.Open ? d : d with { Locked = true }).ToList() };
        if (_asked.Way is { } way) _settings.Way = way;
        if (_asked.Difficulty is { } level) _settings.Difficulty = level;
        if (_asked.Force is { } force) _settings.Force = force;
        Stalls.Note("the plan is drawn");
        MakeBattle();
        Stalls.Note("the battle is made");
        GD.Print($"seed {_seed}");

        _hud = new BattleHud();
        AddChild(_hud);
        _hud.BriefingAccepted += Start;
        _hud.Ranging = _asked.Range;
        _hud.QuitPressed += Quit;
        _hud.WayChosen += Move;
        _hud.Paused += open => _menu = open;
        _hud.Glanced += Glance;
        _hud.Options = _settings.Pages();
        _hud.OptionChanged += (id, value) =>
        {
            if (!_settings.Change(id, value)) return;
            if (id == "windowed") Resize();
            if (id is "difficulty" or SquadChoice.Id)
            {
                Rebrief();
                MakeAgain();
            }
            if (_built) ApplySettings();
            _settings.Save();
        };
        Stalls.Note("the interface is made");
        var briefed = _asked.Scenario is null && !_asked.SkipBriefing && (!_asked.Auto || _asked.Read is not null);
        if (briefed) _hud.OpenBriefing(Brief());
        Stalls.Note("the briefing is up");
        if (_asked.QuitTest is { } leave) AddChild(new QuitTest(leave, _hud, () => _intent is { Open: true }, () => _marks is { Working: true }));

        // The outpost takes seconds to put together, so that is done out of the tree on another thread while the briefing is read, and the clothes on
        // others. What only this thread can do is done a little at a time: the page has to answer all the while.
        var began = Time.GetTicksMsec();
        if (!_asked.Headless) for (var i = 0; i < 2; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var plan = _plan;
        _making++;
        var drawing = Task.Run(Effects.Read);
        _ = Task.Run(Soldiers.Soldier.Prepare);
        Soldiers.Soldier.Fetch();
        var strewing = Task.Run(() => SiteParts.SiteGround.Strew(plan));
        Task<SiteView>? building = null;
        var dressing = Task.CompletedTask;
        void Dress() => dressing = Dressed();
        void Build() => building = Task.Run(() => new SiteView(plan, strewing));
        if (_asked.Headless) { Dress(); Build(); }
        else await Acquaint(Dress, Build);
        if (building is null) { _making--; return; }
        await Meanwhile(building);

        var site = building.Result;
        if (_leaving || !IsInstanceValid(this) || !IsInsideTree())
        {
            site.Free();
            _making--;
            return;
        }
        _making--;
        _site = site;
        GD.Print($"outpost built in {Time.GetTicksMsec() - began} ms");
        while (_referee.Busy) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        do
        {
            while (_madeFor != Wanted)
            {
                MakeBattle();
                while (_referee.Busy) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            if (_site.GetParent() is null)
            {
                await Enter(_site);
                await drawing;
                if (Gone) return;
                await Furnish();
                Stalls.Note("furnished");
            }
            await Meanwhile(dressing);
            // Others may have been chosen meanwhile.
            await (dressing = Dressed());
            if (Gone) return;
        }
        while (_madeFor != Wanted);
        Stalls.Note("dressed");
        Assemble();
        Stalls.Note("assembled");
        if (!_asked.Headless) await Breath();
        Practise();
        Compile();
        if (!_asked.Headless)
        {
            // The first thing looked at: nothing begins without the faces.
            var faces = Time.GetTicksMsec();
            await Portraits();
            if (!IsInstanceValid(this) || !IsInsideTree()) return;
            GD.Print($"faces drawn in {Time.GetTicksMsec() - faces} ms, {faces - began} ms after the start");
            Stalls.Note("faces drawn");
            Warm();
        }
        else if (_asked.SoundTest is { } file)
        {
            Hum();
            TestSound(file);
        }
        else if (_asked.SoundCheck) Hum();

        Stalls.Note("may begin");
        _built = true;
        // Until everything has been drawn once the page keeps its picture: the marks of the rehearsal, and somebody in red, would be seen through it.
        if (!_warming) _hud.SceneIsUp();
        if (!briefed || _wanted) Start();
        if (_asked.Read is { } reading) GetTree().CreateTimer(reading).Timeout += () => _hud.RaiseBriefingAccepted();
        if (_asked is { Shot: not null, Scenario: null, Auto: false }) _pictures.Ready();
        if (_asked.NoHud) (_hud.Visible, _marks.Visible) = (false, false);
        if (_asked.Trials) AddChild(new Trials(_site, _marks, _cast, _hud, GetViewport()));
        if (_asked.UnseenTest) TestUnseen();
        if (_asked.HandTest) AddChild(new HandTest(() => (_referee, _stage, _intent, _cast), _camera, _hud, _pictures, _asked.Shots, () => _situation, Leave) { Playing = () => _playback, Place = () => _site, Way = () => Way, LedFrom = _asked.Lead, PaintWays = () => _feed.WaysOut(), InWayOut = (id, h) => _marks.InWayOut(id, (float)h.Centre.X, (float)h.Centre.Z) });
    }

    private static readonly MindModel[] Models = { MindModel.Easy, MindModel.Normal, MindModel.Hard };

    private MindModel Model => Models[_settings.Difficulty];

    private Force Force => _settings.Force == 0 ? Force.Trainees : Force.Specialists;

    /// <summary>How long the relief takes hangs on the garrison and on the way in, so it is asked for the pair chosen now.</summary>
    private RuleBook Book => Model.Rules(RuleBook.Default, Way);

    private string _situation = "";
    private int _aimed;

    private BriefingView Brief()
    {
        var page = Papers.Briefing(_plan, Models.Select(m => OutpostRoster.Build(_plan, _seed, Way, m, Force)).ToList(), Portrait, _settings.Difficulty, Way, Book.Mission.ReliefAfter);
        _situation = page.Situation;
        return page;
    }

    /// <summary>Another choice may change what the page says.</summary>
    private void Rebrief()
    {
        if (!_started && _hud.PageOpen) _hud.OpenBriefing(Brief());
    }

    /// <summary>Whether a way ends so that the card has a certain warning on it: for pictures, and for counting how often it is said.</summary>
    private Func<Hex, OrderPlan, bool>? WarnsOf(string words)
    {
        bool Ahead(Hex hex, Func<Noticed, bool> which) => _survey.NoticedBy(hex).Any(n => n is { Notice: Rules.Battles.NoticeLevel.Nothing } && which(n));
        bool Seen(Hex hex, Rules.Battles.NoticeLevel how) => _survey.NoticedBy(hex).Any(n => n is { ByEar: false, InView: true } && n.Notice == how);
        return words switch
        {
            "fire on the way" => (_, p) => p.Back.Any(t => !t.IfHeNotices && t.Chance > 0.05),
            "may still fire" => (_, p) => p.Back.Any(t => !t.IfHeNotices && t.May == FiresBack.Perhaps && (t.Near is not null || t.Chance >= 0.05) && _survey.EndsBefore(t, p.Move!) && !p.Threats.Any(h => h.Enemy == t.Enemy && h.Chance >= 0.05)),
            "turns this way next" => (hex, _) => Ahead(hex, n => n.Next),
            "may turn round" => (hex, _) => Ahead(hex, n => n.Turned) && !Ahead(hex, n => n.Next),
            "Nobody has looked" => (_, p) => p.Door is null && _survey.EndsBlind(p),
            "An open door" => (_, p) => p.Door?.Lines.Any(t => t.Chance > 0.05) == true,
            "Heard on the way" => (hex, p) => p.Witnesses.Any(w => w is { Hears: true, Sees: false }) && _survey.NoticedBy(hex).All(n => n.Notice == Rules.Battles.NoticeLevel.Nothing),
            "Heard by" => (hex, _) => _survey.NoticedBy(hex).Where(n => n.Notice != Rules.Battles.NoticeLevel.Nothing).ToList() is { Count: > 0 } ears && ears.All(n => n.ByEar),
            "grow suspicious" => (hex, _) => Seen(hex, Rules.Battles.NoticeLevel.Suspicious),
            "would see him" => (hex, _) => Seen(hex, Rules.Battles.NoticeLevel.Alerted),
            _ => null,
        };
    }

    /// <summary>Kept orders were played first: it begins in the middle.</summary>
    private bool _resumed;

    private HostileMind Opponent() => new(_seed, Model);

    /// <summary>A raid somebody plays is told in a file under user://raids; one that plays by itself only if it is asked to.</summary>
    private RaidFile? ToldIn()
        => (_asked.RaidLog ?? (_asked.Unattended ? null : ProjectSettings.GlobalizePath("user://raids"))) is { } folder
            ? new RaidFile(folder, $"seed {_seed}, way {Way}, difficulty {_settings.Difficulty} (0 easy, 1 normal, 2 hard), {Force}") : null;

    /// <summary>The battle itself, wound on to a scenario's moment if one was asked for: a seed that never gets there is passed over for the next.</summary>
    private void MakeBattle()
    {
        var reached = _asked.Scenario is { } name ? Scenarios.Reached(name) : null;
        if (_asked.Scenario is not null && reached is null) GD.Print($"no scenario {_asked.Scenario}; there are: {Scenarios.Names}");

        _madeFor = Wanted;
        _roster = OutpostRoster.Build(_plan, _seed, Way, Model, Force);
        if (_asked.Place is { } put && _roster.FirstOrDefault(r => r.Side == Side.Player) is { } first)
            _roster = _roster.Select(r => r == first ? r with { At = new(put.X, put.Y), Stance = Stance.Standing } : r).ToList();
        var again = false;
        for (var attempt = 0; ; attempt++)
        {
            _battle = new Battle(_plan, _roster, _seed, Book, start: _asked.Place is null ? Way : null);
            _referee = new Referee(_battle, Opponent()) { Keeps = _asked.Lead is { } led ? System.IO.Path.Combine(led, "orders.txt") : null, Told = ToldIn() };
            if (reached is null)
            {
                _referee.Ready(Opponent());
                _resumed = _referee.Resume();
                return;
            }
            _referee.Wind(_asked.Scenario switch
            {
                "ambush" => new Lurker(Bot()),
                // Only a man who goes out of his way for it ever stands beside the switch.
                "power" => new Careful(Bot(), Brief().WaysIn.First(w => w.Id == Way).Route!, _plan, true),
                _ => Bot(),
            }, reached, _asked.RoundLimit);
            if (reached(_battle) && !(_asked.Scenario == "gap" && !again)) return;
            // Found: once more with the same seed, and only up to there.
            if (!again && Scenarios.Gap is not null)
            {
                again = true;
                continue;
            }
            if (attempt > 25)
            {
                GD.Print($"scenario {_asked.Scenario} was not reached");
                _missed = true;
                return;
            }
            _seed++;
        }
    }

    // ---- putting it together ----

    private sealed class Heights : IGround
    {
        private readonly SiteView _site;
        private readonly Field _field;
        private readonly double _x0, _z0, _x1, _z1;

        public Heights(SiteView site, Field field)
        {
            (_site, _field) = (site, field);
            Rules.Sites.Point a = site.Site.SouthWest, b = site.Site.NorthEast;
            (_x0, _x1, _z0, _z1) = (Math.Min(a.X, b.X), Math.Max(a.X, b.X), Math.Min(a.Z, b.Z), Math.Max(a.Z, b.Z));
        }

        // The rules' grid of heights is much the quicker of the two, and only covers the field.
        public double Height(double x, double z) => x > _x0 && x < _x1 && z > _z0 && z < _z1 ? _field.GroundAt(x, z) : _site.GroundAt((float)x, (float)z);

        public Rules.Surface SurfaceAt(double x, double z) => _site.Site.Ground.SurfaceAt(x, z);
    }

    /// <summary>The place and everything that does not care who is where in it.</summary>
    private async Task Furnish()
    {
        Stalls.Note("furnishing");
        // The marks go through the same lens as the place: by this afternoon's exposure a line has to be as bright as this to be paler than concrete in the sun.
        _marks = new Marks { Immediate = _asked.Shot is not null, Brightness = 1.7f };
        AddChild(_marks);
        _sound = new Sound();
        AddChild(_sound);

        // It settles this for itself on the way in, and knows only some of the ways to run unattended.
        if (_asked.Unattended) _sound.Muted = !_asked.SoundCheck;
        Stalls.Note("sound");
        _effects = new Effects { Sound = _sound, GroundAt = _site.HeightAt, Solid = at => _solids?.Shelter(at) ?? -0.6f, Lamps = _site.LampsBy, Indoors = at => _plan.Buildings.Any(b => Plan.Inside(b.Outline, new Rules.Sites.Point(at.X, at.Z))) };
        if (!_asked.Headless) await Breath();
        AddChild(_effects);
        Stalls.Note("effects");
        if (!_asked.Headless) await Breath();
        if (Gone) return;

        _camera = new TacticalCamera
        {
            Terrain = new Heights(_site, _referee.View.Field),
            HomePoint = Home,
            Bounds = new Rect2(-58, -49, 120, 98),
            ControlsEnabled = !_asked.Unattended || _asked.HandTest,
            HoldsPointer = !_asked.Unattended,
        };
        AddChild(_camera);
        _camera.Storeyed += by => { if (_started && !_over) Storey(by); };
        _eye = new CameraWork(_camera);
        _tips = new Tips(_hud, _settings) { Silent = _asked.Scenario is not null };
        _hud.RetryPressed += Again;
    }

    /// <summary>The battle's own part of the picture: done again when the player picks another way in.</summary>
    private void Assemble()
    {
        foreach (var old in new Node?[] { _cast, _playback, _intent })
        {
            if (old is null) continue;
            RemoveChild(old);
            old.QueueFree();
        }
        var portraits = _feed?.Portraits;
        var field = _referee.View.Field;
        _footing = new Footing(field, _site);
        _stage = new Stage();
        _survey = new Survey(_referee.View) { Taken = () => _referee.Busy };
        _referee.Prepare = _survey.Prepare;
        var wardrobe = _wardrobe = new Wardrobe(_roster);
        var solids = _solids = new Solids(_site);
        _sound.Room = solids;
        _sound.Place = Around();
        var barriers = new Solids(_site, fences: true);
        Soldiers.Soldier.CoreLooks = _site.CoreThing;
        _cast = new Cast(_stage, _footing, (id, side, role) => _asked.Headless && !_asked.WallWatch && !_asked.CutWatch ? new PegFigure(side, role ?? Role.Sentry) : new SoldierFigure(wardrobe.Of(id, side, role), solids, barriers) { Treads = (at, way) => { if (_playback.Under(at) == Fx.Surface.Dirt) _effects.Tread(at, way); } }, barriers);
        AddChild(_cast);

        _playback = new Playback(_referee, _stage, _cast, _eye, _site, _effects, _marks, _hud, _footing) { Instant = _asked.Headless && !_asked.Timed && !_asked.WallWatch && !_asked.CameraWatch, Barriers = barriers, Accounts = _asked.Auto || _asked.HandTest };
        AddChild(_playback);
        _action = new ActionCamera(new Solids(_site, fences: true), (x, z) => _site.GroundAt(x, z), () => _cast.All.Where(a => !a.Down && a.Showing != Showing.Hidden), (from, to) => _effects.Haze(from, to, soon: true), _site.Hinders);
        _site.Shapes();
        _camera.Holder = _action;
        // Last of all, and so the first to be asked.
        AddChild(new ActionHands(_action));
        _playback.EveryShot = _asked.Action;
        // Before the figures: after them everybody was drawn where he had been a frame ago, and with frames of uneven length went by the length of the wrong one.
        MoveChild(_playback, _cast.GetIndex());
        if (_asked.FilmKills) _playback.Doomed += man => { GD.Print($"doomed {man.Id} {man.Feet}"); if (_dies is null) (_dies, _deathly, _kills) = (man, 0, _kills + 1); };
        _playback.Played += e =>
        {
            _still = 0;
            _tips.Heed(e, _stage);
            // What was shown, in the log: when somebody says that a thing looked wrong it can be found again.
            if ((!_asked.Unattended || _asked.Tell) && e is not (NoiseHeard or ContactChanged or HealthSeen))
                Diary.Write($"  {e}");
        };

        _intent = new Intent(_referee, _stage, _survey, _cast, _camera, _site, _hud, _footing) { Hands = !_asked.Unattended || _asked.HandTest };
        AddChild(_intent);
        _intent.Aimed += target =>
        {
            // Once the panel is up: what it covers can neither be seen nor clicked.
            _aimed = 3;
        };
        _intent.Takes = Takes;
        _intent.Given += order =>
        {
            _ordered = true;
            _eye.Forget();
            if (_asked.Pitch is null) _camera.LookDown();
            if (order is MoveOrder or GoToOrder) _tips.Done("move");
            if (order is EndTurnOrder) _tips.Done("end");
        };
        _intent.Answered += () => _tips.Done("reaction");
        _feed = new HudFeed(_stage, _intent, _survey, _cast, field, _marks, _hud, _footing) { Lap = Lap, Wardrobe = wardrobe, Lies = _playback.Lies };

        _playback.Face = id => _stage.OwnOf(id) is { } own ? _feed.Portrait(id, Side.Player, own.Role) : _feed.Portrait(id, Side.Hostile, _stage.Best(id)?.Mind.Role);

        if (_asked.Auto) _bot = new AutoPlayer(_asked.SmokeFirst ? new Smoker(Bot()) : _asked.Careful ? new Careful(Bot(), Brief().WaysIn.First(w => w.Id == Way).Route!, _plan, _asked.Switch) : Bot(), _referee, _intent, _footing) { Patience = _asked.Headless ? 0 : 0.6 / _settings.Speed * 2 };

        foreach (var (who, picture) in portraits ?? new()) _feed.Portraits[who] = picture;

        foreach (var door in _plan.Doors)
            if (field.IsOpen(door.Id) != door.Open) _site.SetDoor(door.Id, field.IsOpen(door.Id), false);
        if (_battle.Mission.AlarmRaised) _site.SetAlarm(true);
        if (_battle.Mission.Core != CoreState.InPlace) _site.SetCoreTaken(true);
        if (_battle.Mission.PowerCut) _site.SetPower(false);

        _stage.Set(_referee.Look());
        if (_asked.Scenario is not null || _resumed)
        {
            foreach (var e in _referee.SoFar()) _stage.Apply(e);
            _stage.Set(_referee.Look());
        }
        _cast.Settle(true);
        _playback.KnowThem();
        if (_asked is { AsGas: true, Smoke: not null } && _battle.Active is { } up)
            _playback.SetSmoke(new[] { Puff(field, new Vector2((float)up.Hex.Centre.X, (float)up.Hex.Centre.Z) + new Vector2(Bearings.Ahead((float)up.Facing).X, Bearings.Ahead((float)up.Facing).Z) * 2.6f) }, true);
        else _playback.SetSmoke(_asked.Smoke is { } puff ? new[] { Puff(field, puff) } : _referee.View.Field.Clouds);
        Frame();
        ApplySettings();
    }

    /// <summary>A cloud for <c>--smoke</c>, by the rules' own reckoning, which they keep to themselves.</summary>
    private Cloud Puff(Field field, Vector2 at)
    {
        foreach (var door in _plan.Doors) GD.Print($"door {door.Id} at {(door.A.ToVector() + door.B.ToVector()) / 2f} open {field.IsOpen(door.Id)}");
        var fill = typeof(Field).GetMethod("Fill", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var cloud = (Cloud)fill.Invoke(field, _asked.AsGas ? new object[] { Hex.At(at.X, at.Y), 12.0, 2.6, 60.0 } : new object[] { Hex.At(at.X, at.Y), 3.0, 2.6, double.MaxValue })!;
        if (!_asked.AsGas) _marks.ShowSmoke("puff", cloud.Centre.ToVector(), (float)cloud.Radius, (x, z) => cloud.Over(new Rules.Sites.Point(x, z)));
        return cloud;
    }

    private SquadBot Bot() => new(_seed, Approach.Outpost.FirstOrDefault(a => a.Name == Way));

    /// <summary>The way in chosen, or null while the site has only the one place to start from.</summary>
    private string? Way => Papers.Starts(_plan).Contains(_settings.Way) ? _settings.Way : Papers.Starts(_plan).FirstOrDefault();

    private bool _moving;
    private (string?, int, int) _madeFor;

    /// <summary>What was chosen on the briefing: another way in or another garrison is another battle.</summary>
    private (string?, int, int) Wanted => (Way, _settings.Difficulty, _settings.Force);

    private void Move(string way)
    {
        _settings.Way = way;
        _settings.Save();
        Rebrief();
        MakeAgain();
    }

    /// <summary>Set the battle up afresh for what is chosen now, if that has changed.</summary>
    private async void MakeAgain()
    {
        if (!_built || _started || _moving) return;

        _moving = true;
        while (_madeFor != Wanted)
        {
            while (_referee.Busy) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (!IsInstanceValid(this)) return;
            MakeBattle();
            while (_referee.Busy) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (!IsInstanceValid(this)) return;
            Assemble();
        }
        _moving = false;
        if (_wanted) Start();
    }

    private Vector2 Home()
    {
        if (_stage?.OwnOf(_intent?.Chosen ?? _stage.Active ?? _stage.Viewer) is not { } own) return Vector2.Zero;
        return _footing.At(own) is var at ? new Vector2(at.X, at.Z) : Vector2.Zero;
    }

    /// <summary>Where the camera opens: over the squad with the station ahead of them, or where a capture wants it.</summary>
    private void Frame()
    {
        var opening = _asked.Scenario is null;
        var home = Home();
        var core = _plan.Places.First(p => p.Kind == PlaceKind.Objective).At.ToVector();
        var toward = Bearings.From(new Vector3(home.X, 0, home.Y), new Vector3(core.X, 0, core.Y), 38f);
        var ahead = opening ? (core - home).LimitLength(4f) : Vector2.Zero;
        // The raid opens on the squad with the station beyond them, and looks down as usual from the first order on.
        _camera.Set(_asked.Focus ?? home + ahead, _asked.Yaw ?? (opening ? toward : 45f), _asked.Pitch ?? (opening ? 16f : null), _asked.Zoom ?? TacticalCamera.DefaultDistance);
        _camera.Settle();
    }

    private async Task Portraits()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        // The plainest of theirs, whoever it is: the veil says somebody is there and not who.
        var veiled = Soldiers.Veil.Of(this, Wardrobe.Plain(Side.Hostile, Role.Sentry));
        // Two sit down a frame, and nobody waits for those before him to be done.
        var sitting = new List<(Soldiers.SoldierLook Look, Task<Texture2D> Picture)>();
        foreach (var look in _wardrobe.All.ToList())
        {
            sitting.Add((look, Soldiers.Soldier.Portrait(this, look)));
            if (sitting.Count % 2 > 0) continue;
            await Breath();
            if (!IsInstanceValid(this)) return;
        }
        var (standing, crouching) = await veiled;
        if (!IsInstanceValid(this)) return;
        Stalls.Note("the veil is drawn");
        (_marks.Man, _marks.ManCrouching, _marks.ManShows) = (standing, crouching, new Vector3(Soldiers.Veil.Wide, Soldiers.Veil.Tall, Soldiers.Veil.Foot));
        foreach (var (look, task) in sitting)
        {
            var picture = await task;
            if (!IsInstanceValid(this)) return;
            if (picture is null) continue;
            _feed.Portraits[look] = picture;
        }
        while (_referee.Busy) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!IsInstanceValid(this)) return;
        _feed.Refresh(PhaseNow(), true);
        Rebrief();
    }

    /// <summary>
    /// Set everything off once, just under the ground in front of the camera while the briefing covers the screen: the card makes its shaders
    /// ready the first time each is drawn, and that must not happen in the middle of the first shot.
    /// </summary>
    private readonly Dictionary<string, int> _heard = new();
    private double _heardFor;

    /// <summary>Counts what starts to play, and prints it every few seconds with what is playing on.</summary>
    private void Overhear(double delta)
    {
        if (!_asked.SoundCheck) return;
        var on = new List<string>();
        foreach (var child in _sound.GetChildren())
        {
            var (playing, stream, at) = child switch
            {
                AudioStreamPlayer p => (p.Playing, p.Stream, p.GetPlaybackPosition()), AudioStreamPlayer3D p => (p.Playing, p.Stream, p.GetPlaybackPosition()), _ => (false, null, 0f),
            };
            if (!playing || stream is null) continue;
            var name = System.IO.Path.GetFileNameWithoutExtension(stream.ResourcePath);
            on.Add(name);
            if (at < delta * 1.5) _heard[name] = _heard.GetValueOrDefault(name) + 1;
        }
        if ((_heardFor += delta) < 5) return;
        _heardFor = 0;
        GD.Print($"sound: on {string.Join(" ", on.Distinct().OrderBy(n => n))}; started {string.Join(" ", _heard.OrderBy(h => h.Key).Select(h => $"{h.Key}x{h.Value}"))}; {_sound.State}");
        _heard.Clear();
    }

    private bool _warming;

    private async void Warm()
    {
        var muted = _sound.Muted;
        _warming = true;
        _sound.Muted = true;
        // Before the lens, or it would not be drawn, and under the ground, or whoever begins at once would see it.
        var at = _camera.Focus + Vector3.Down * 6f;
        // Each thing in a frame of its own while the briefing is up; what is asked for in the middle of a battle has all to go before it is seen.
        async Task Turn() { if (!_started) await Breath(); }
        while (_toAsk.Count > 0)
        {
            Ask(_toAsk[0]);
            _toAsk.RemoveAt(0);
            await Turn();
            if (Gone) return;
        }
        Stalls.Note("the other shaders asked for");
        // Smoke, dust and cases ask where the ground is, and would come up to it.
        var ground = _effects.GroundAt;
        _effects.GroundAt = (_, _) => at.Y;
        foreach (var gun in Enum.GetValues<Gun>())
        {
            await Turn();
            if (Gone) return;
            _ = _effects.Fire(gun, at + Vector3.Left * 3f, Enum.GetValues<Fx.Surface>().Select(s => new Landing(at + Vector3.Right * (int)s * 0.4f, s, Vector3.Up)).ToList());
        }
        await Turn();
        if (Gone) return;
        // One in the air, and one that goes off at once: one that flew first went off when all this had been cleared away, and its dust came up among the soldiers.
        _ = _effects.SmokeGrenade(at + Vector3.Left, at);
        _ = _effects.Explode(at, 3f, rehearsed: true);
        await Turn();
        if (Gone) return;
        _effects.SetSmoke("warm", at, 3f, 2f, (_, _) => true);
        _effects.SetSmoke("warm gas", at, 3f, 2f, (_, _) => true, gas: true);
        _effects.BreakGlass(at, Vector3.Forward, 1f, 1f, Vector3.Forward);
        await Turn();
        if (Gone) return;
        var page = new CanvasLayer();
        AddChild(page);
        foreach (var letters in Letters.Parts())
        {
            page.AddChild(letters);
            await Turn();
            if (Gone) return;
        }
        foreach (var paint in _feed.WaysOut())
        {
            paint();
            await Turn();
            if (Gone) return;
        }
        // A scenario is already at an order, and has its own things on the ground.
        var rehearsing = !_started && !_wanted && _asked.Scenario is null && !_referee.Busy;
        if (rehearsing && _referee.View.Own.FirstOrDefault() is { } first) _feed.Rehearse(first, _referee.View.Reach(first, first.Stance == Stance.Crouching ? Gait.Crouched : Gait.Walk));
        // One of each of them as well: making the first is dear, and he would come into view in the middle of somebody's turn.
        var strangers = new List<SoldierFigure>();
        var theirs = rehearsing ? _wardrobe.Theirs.ToList() : new List<Soldiers.SoldierLook>();
        foreach (var look in theirs)
        {
            var figure = new SoldierFigure(look);
            strangers.Add(figure);
            AddChild(figure.Node);
            figure.Drive(at, 0f, 0f, false, 0);
            figure.Show(strangers.Count == theirs.Count ? Showing.Outline : Showing.Solid, 0f);
            if (strangers.Count == 1) figure.Highlight(true);
            await Turn();
            if (Gone) return;
        }
        var thing = _site.RehearseThrough(at);
        // Twelve frames, and longer for what other threads have still to hand over: it has to be drawn once here, or it is made ready in the middle of the fight.
        for (int i = 0, more = 180; i < 12 || (more > 0 && _marks is { Working: true }); i++, more--)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (!IsInstanceValid(this)) return;
            if (i == 11 && ground is not null) Unrehearse();
            if (i >= 11 && more > 0 && _marks.Working) i = 9;
        }
        foreach (var figure in strangers) figure.Node.QueueFree();
        thing?.QueueFree();
        page.QueueFree();
        if (ground is not null) Unrehearse();
        if (rehearsing && !_started) _feed.Rehearsed();
        _hud.Rehearsing = false;
        _hud.SceneIsUp();

        // By now they have been drawn, and a fight may have begun above.
        void Unrehearse()
        {
            _effects.GroundAt = ground;
            ground = null;
            _effects.Clear();
            _effects.ClearSmoke("warm", true);
            _effects.ClearSmoke("warm gas", true);
        }

        // Muting put out every loop and the music, so they start from here and not before.
        _sound.Muted = muted;
        _mood = Mood.Silent;
        _warming = false;
        Hum();
        if (_asked.SoundTest is { } file) TestSound(file);
        if (_asked.FilmShots) FilmShots();

        // What building the outpost and practising left behind is cleared away now, and not in the middle of the first turn.
        while (_practice is { IsCompleted: false } && !_started)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (!IsInstanceValid(this)) return;
        }
        if (_practice is { Exception: { } trouble }) GD.Print($"the practice failed: {trouble.InnerException}");
        _practice = null;
        System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency;
        if (!_started) GC.Collect();
        Stalls.Note("all warm");
    }

    /// <summary>The game is on its way out, or this scene is.</summary>
    private bool Gone => _leaving || !IsInstanceValid(this) || !IsInsideTree();

    /// <summary>Let a frame go by.</summary>
    private async Task Breath() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    /// <summary>
    /// The engine makes ready what it draws a world with when it is first asked to: sky, shadows, smoothing, every shader. All at once that is several
    /// seconds in one frame, so it is asked for a little at a time in a picture the size of a stamp. What the outpost and the soldiers are drawn with is
    /// asked for by the time they are begun: other threads that ask first only leave it to this one, in a heap.
    /// </summary>
    private async Task Acquaint(Action dress, Action build)
    {
        var stamp = new SubViewport { Size = new Vector2I(256, 144), OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        AddChild(stamp);
        var lens = new Camera3D { Far = 4000 };
        stamp.AddChild(lens);
        lens.Current = true;
        var air = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Colors.Gray };
        stamp.AddChild(new WorldEnvironment { Environment = air });

        // Smoothing first, before there is much to smooth: it asks for another making of every shader there is.
        stamp.UseTaa = true;
        for (var i = 0; i < 2; i++) await Breath();
        if (Gone) return;
        Stalls.Note("  smoothing");

        var first = Shades.Count == 0;
        // Before the outpost is begun, which hangs up the same sky.
        air.Sky = new Sky { SkyMaterial = new PanoramaSkyMaterial { Panorama = GD.Load<Texture2D>(SiteParts.SkyLight.File) } };
        if (first) await Ask(ShadersIn("res://shaders/").Where(s => s.Contains("site_")));
        if (Gone) return;
        Stalls.Note("  the outpost's shaders asked for");
        build();
        if (first) await Ask(ShadersIn("res://assets/soldiers/"));
        if (Gone) return;
        Stalls.Note("  the soldiers' shaders asked for");
        dress();
        foreach (var step in new Action[]
        {
            () => (stamp.Scaling3DMode, stamp.Scaling3DScale) = (Viewport.Scaling3DModeEnum.Fsr, 0.55f),
            () => (air.TonemapMode, air.FogEnabled, air.AdjustmentEnabled) = (Godot.Environment.ToneMapper.Agx, true, true),

            () => (air.BackgroundMode, air.AmbientLightSource) = (Godot.Environment.BGMode.Sky, Godot.Environment.AmbientSource.Sky),
            () => stamp.AddChild(new MeshInstance3D { Mesh = new BoxMesh(), Position = new Vector3(0, 0, -5), MaterialOverride = new StandardMaterial3D() }),
            () => stamp.AddChild(new DirectionalLight3D { ShadowEnabled = true, RotationDegrees = new Vector3(-40, 20, 0) }),
        })
        {
            step();
            await Breath();
            if (Gone) return;
        }
        stamp.QueueFree();
        if (first) _toAsk = ShadersIn("res://shaders/").Where(s => !s.Contains("site_") && !s.Contains("terrain") && !s.Contains("fog")).OrderByDescending(s => s.Contains("mark_")).ToList();
        Stalls.Note("the engine knows its work");
    }

    /// <summary>The marks' and the shots' shaders: nobody needs them before the first order, so they fill the time spent waiting for something else.</summary>
    private List<string> _toAsk = new();

    /// <summary>Wait for other threads, and get on with what there is to do meanwhile.</summary>
    private async Task Meanwhile(Task work)
    {
        while (!work.IsCompleted && !Gone)
        {
            if (_toAsk.Count > 0)
            {
                Ask(_toAsk[0]);
                _toAsk.RemoveAt(0);
            }
            await Breath();
        }
        await work;
    }

    private static IEnumerable<string> ShadersIn(string folder) => ResourceLoader.ListDirectory(folder).Where(f => f.EndsWith(".gdshader")).Select(f => folder + f);

    /// <summary>Asked for, the engine's own threads begin to make them. The picture waits for them only when something is drawn with one.</summary>
    private async Task Ask(IEnumerable<string> shaders)
    {
        var began = Time.GetTicksMsec();
        foreach (var file in shaders.ToList())
        {
            Ask(file);
            if (Time.GetTicksMsec() - began < 60) continue;
            await Breath();
            if (Gone) return;
            began = Time.GetTicksMsec();
        }
    }

    private static void Ask(string shader)
    {
        var look = new ShaderMaterial { Shader = GD.Load<Shader>(shader) };
        look.GetRid();
        Shades.Add(look);
    }

    /// <summary>One thing wearing every shader the raid is drawn with. Kept, because the engine drops a shader with the last thing that wears it.</summary>
    private static readonly List<ShaderMaterial> Shades = new();

    private static readonly HashSet<(Soldiers.Faction, string, Soldiers.WeaponKind?)> Measured = new();

    /// <summary>
    /// What everybody has on, measured on other threads: it is done the first time somebody wears it, takes up to a second for each, and the
    /// briefing would stand still for it.
    /// </summary>
    private async Task Dressed()
    {
        if (_asked.Headless && !_asked.WallWatch) return;
        var looks = new Wardrobe(_roster).All.ToList();
        _making++;
        var began = Time.GetTicksMsec();
        try
        {
            // One after another: two of them asking the engine for the same cloth at the same instant is more than it bears.
            await Task.Run(() =>
            {
                foreach (var look in looks)
                    if (!_leaving && Measured.Add((look.Faction, look.Outfit, look.Weapon)))
                    {
                        Soldiers.Soldier.Measure(look);
                        Stalls.Note($"  {look.Outfit} measured");
                    }
                Soldiers.Fitting.Keep();
            });
        }
        catch (Exception e) { GD.PushError($"The clothes were not measured beforehand: {e}"); }
        _making--;
        if (Time.GetTicksMsec() - began is > 100 and var took) GD.Print($"clothes measured in {took} ms");
    }

    /// <summary>
    /// The outpost into the scene, a few things a frame: the card needs a pipeline for each kind of thing it has not drawn before, and all of them at once
    /// stopped the picture for four seconds.
    /// </summary>
    private async Task Enter(SiteView site)
    {
        if (_asked.Headless) { AddChild(site); return; }
        var parts = site.GetChildren().OfType<Node3D>().Where(n => n.Visible).ToList();
        foreach (var part in parts) part.Visible = false;
        AddChild(site);
        // A lens of its own meanwhile: without one nothing is drawn, and what is not drawn is not made ready.
        var lens = new Camera3D { Fov = 50, Far = 4000 };
        AddChild(lens);
        lens.LookAtFromPosition(new Vector3(-30, 45, 60), Vector3.Zero);
        lens.Current = true;
        Stalls.Note("the outpost is in, unseen");
        var much = 1;
        ulong began;
        for (var i = 0; i < parts.Count;)
        {
            began = Time.GetTicksMsec();
            var names = "";
            for (var k = 0; k < much && i < parts.Count; k++, i++) { parts[i].Visible = true; names += $" {parts[i].Name}"; }
            await Breath();
            if (!IsInstanceValid(this)) return;
            var took = Time.GetTicksMsec() - began;
            if (took > 60) Stalls.Note($"shown{names}");
            much = took < 60 ? Math.Min(much * 2, 64) : took < 120 ? much : 1;
        }
        lens.QueueFree();
        Stalls.Note("the outpost is seen");
    }

    private static bool _compiled;

    /// <summary>
    /// Everything of ours is compiled while the briefing is read. It would be otherwise when it is first used, some fifty milliseconds at a time: the
    /// first turn, the first shot, the first page.
    /// </summary>
    private void Compile()
    {
        if (_compiled || _asked.Headless) return;
        _compiled = true;
        _making++;
        _ = Task.Run(() =>
        {
            const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.DeclaredOnly | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static
                | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            var began = Time.GetTicksMsec();
            var count = 0;
            foreach (var type in typeof(Battle).Assembly.GetTypes().Concat(typeof(RaidScene).Assembly.GetTypes()).Where(t => !t.ContainsGenericParameters && !t.Name.EndsWith("Demo")))
                foreach (var method in type.GetMethods(all).Cast<System.Reflection.MethodBase>().Concat(type.GetConstructors(all)))
                {
                    if (_leaving) break;
                    if (method.IsAbstract || method.ContainsGenericParameters) continue;
                    try { System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(method.MethodHandle); count++; }
                    catch (Exception) { /* It will be when it is used, then. */ }
                }
            return $"{count} methods compiled in {Time.GetTicksMsec() - began} ms";
        }).ContinueWith(done => { _making--; if (done.IsCompletedSuccessfully) GD.Print(done.Result); }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    private static bool _practised;

    /// <summary>
    /// Two rounds of another battle with the same men, on a thread of its own while the briefing is read: the first time a piece of the
    /// rules is used costs many times the second, and that is not to fall on the player's first order.
    /// </summary>
    private void Practise()
    {
        if (_practised || _started || _wanted || _asked.Headless) return;
        _practised = true;
        var (plan, roster, seed, way, mind, squad, book) = (_plan, _roster, _seed + 1, Way, Opponent(), Bot(), Book);
        _practice = Task.Run(() =>
        {
            var battle = new Battle(plan, roster, seed, book, start: way);
            var referee = new Referee(battle, mind);
            var survey = new Survey(referee.View);
            referee.Wind(squad, b =>
            {
                if (b.Phase == Phase.Order && b.Active!.Side == Side.Player)
                {
                    survey.Prepare();
                    if (survey.Reach is { } reach)
                        foreach (var spot in reach.All.Where((_, i) => i % 40 == 0))
                        {
                            survey.Plan(new MoveOrder(spot.Hex, survey.Gait));
                            survey.Report(spot.Hex, b.Active.Stance);
                        }
                    survey.Barriers();
                    referee.Look();
                }
                return _started || _leaving || b.Round > 2;
            }, 3);
        });
    }

    private Task? _practice;

    private Texture2D? Portrait(Side side, Role role)
        => _feed?.Portraits.Where(p => p.Key.Faction == Wardrobe.Plain(side, role).Faction && p.Key.Role == Wardrobe.Plain(side, role).Role).Select(p => p.Value).FirstOrDefault();

    private ActionCamera? _action;
    private CutWatch? _cutWatch;
    private int _actionShown;
    private float _givenBack = 9f;

    private void ApplySettings()
    {
        // A test with hands, or a run for pictures, wants the camera where it put it.
        _playback.Action = _asked.Action || _settings.ActionShots && !_asked.Unattended ? _action : null;
        _playback.Speed = _settings.Speed;
        Soldiers.Soldier.Blood = _effects.Blood = _settings.Blood;
        _marks.GridLines = Settings.GridLines[_settings.Grid];
        _eye.Follow = _settings.Follow && _asked.Focus is null;
        // Without a screen the mouse is always in the corner, and would pan the camera away.
        _camera.EdgePanning = _settings.EdgePan && !_asked.Headless;
        _sound[Volume.Master] = _settings.Master;
        _sound[Volume.Effects] = _settings.Effects;
        _sound[Volume.Music] = _settings.Music;
        _sound[Volume.Interface] = _settings.Interface;
    }

    // ---- the window ----

    private void OpenWindow()
    {
        var window = GetWindow();
        if (_asked.Headless)
        {
            // Without a screen the window comes out square, and nothing lies where it does on a real one.
            window.Size = _asked.Size;
            // And nothing holds the frames back, which a test with hands counts by.
            if (_asked.HandTest) Engine.MaxFps = 60;
            return;
        }
        if (_asked.Unattended)
        {
            window.Unfocusable = true;
            window.Mode = Window.ModeEnum.Windowed;
            window.Size = _asked.Size;
        }
        else if (_settings.Windowed) window.Size = new Vector2I(1600, 900);
        else Fullscreen();
        Sharpen();
        window.SizeChanged += Sharpen;
    }

    private void Resize()
    {
        if (!_settings.Windowed)
        {
            Fullscreen();
            return;
        }
        GetWindow().Mode = Window.ModeEnum.Windowed;
        GetWindow().Size = new Vector2I(1600, 900);
        GetWindow().MoveToCenter();
    }

    private static void Fullscreen()
    {
        DisplayServer.WindowSetCurrentScreen(DisplayServer.GetPrimaryScreen());
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
    }

    /// <summary>At more pixels than the card can fill in time the world is drawn smaller and scaled up; the interface stays sharp.</summary>
    private void Sharpen()
    {
        var tall = GetWindow().Size.Y;
        _finest = tall > 1700 ? 0.67f : tall > 1300 ? 0.85f : 1f;
        SetSharpness(tall > 1700 ? 0.55f : _finest);
        // Smoothed over several frames: the soft shadows lose their grain and wires hold, for about a millisecond.
        (GetViewport().UseTaa, GetViewport().Msaa3D) = _asked.Msaa ? (false, Viewport.Msaa.Msaa2X) : (true, Viewport.Msaa.Disabled);
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
    }

    private ShotFocus? _focus;

    private const float Coarsest = 0.5f;
    private float _finest = 1f, _sharpness = 1f;
    private double _slow, _quick, _smoothed, _paced;

    private void SetSharpness(float share)
    {
        _sharpness = share;
        var viewport = GetViewport();
        viewport.Scaling3DMode = share < 0.99f ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear;
        viewport.Scaling3DScale = share;
    }

    private bool _closeBy;

    /// <summary>Hold sixty frames a second by drawing the world a little coarser when the card falls behind, and finer again when it has time to spare.</summary>
    private void KeepPace(double delta)
    {
        if (_asked.Unattended && !_asked.Measure && !_asked.Stalls) return;
        // In the first seconds much is drawn for the first time, and that says nothing about the rest of the raid.
        if (!_started || (_paced += delta) < 5) return;
        var gpu = RenderingServer.ViewportGetMeasuredRenderTimeGpu(GetViewport().GetViewportRid());
        _smoothed = Mathf.Lerp(_smoothed, gpu, Math.Min(1, delta * 2));
        _slow = _smoothed > 15.5 ? _slow + delta : 0;
        // A step finer costs a millisecond and a half at 4K, and after it there is to be something left for a fight.
        _quick = _smoothed < 10.5 ? _quick + delta : 0;
        if (_slow > 2 && _sharpness > Coarsest + 0.01f) (_, _slow) = (Step(-0.05f), 0);
        else if (_quick > 15 && _sharpness < _finest - 0.01f) (_, _quick) = (Step(0.05f), 0);

        bool Step(float by)
        {
            SetSharpness(Mathf.Clamp(_sharpness + by, Coarsest, _finest));
            return true;
        }
    }

    // ---- running ----

    private bool _built, _wanted;

    private void Start()
    {
        if (_started) return;
        _wanted = true;
        if (!_built || _moving) return;
        _started = true;
        if (_battle.Phase == Phase.Order && _battle.Active!.Side == Side.Player && _asked.Scenario is not null) return;
        if (_battle.Phase == Phase.Reaction && _battle.Window!.Asked == Side.Player) return;
        _referee.Begin();
    }

    private bool _retry, _told;

    private void Again()
    {
        // The battle may be in the middle of an enemy's turn: as soon as it is done, then.
        _retry = _referee.Busy;
        if (_retry) return;
        _again = null;
        GetTree().ReloadCurrentScene();
    }

    // Counted for the whole game: after "start again" the outpost of the battle before may still be in the making.
    private static int _making;
    private bool _leaving;

    /// <summary>
    /// Leave, once nothing on another thread is making anything of Godot's any more: the outpost behind the briefing, or a reach. The engine
    /// takes itself apart under them otherwise, and the game ends in a crash.
    /// </summary>
    private void Quit() => Leave(0);

    /// <summary>The scene asked for never came about: a test of it has tested nothing.</summary>
    private bool _missed;

    private async void Leave(int code)
    {
        if (_leaving) return;
        _leaving = true;
        var asked = Time.GetTicksMsec();
        while ((_making > 0 || _marks is { Working: true }) && Time.GetTicksMsec() - asked < 5000) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        GetTree().Quit(code);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest) Quit();
    }

    private double _spent, _bots;
    private string _laps = "", _lapsBefore = "";
    private ulong _lap;

    /// <summary>Notes a part of the frame that took long, for <c>--measure</c>.</summary>
    internal void Lap(string part)
    {
        if (!_asked.Measure) return;
        var now = Time.GetTicksUsec();
        if (now - _lap > 4000) _laps += $" {part} {(now - _lap) / 1000}";
        _lap = now;
    }

    public override void _Process(double delta)
    {
        using var part = Stalls.Of("raid");
        if (!_built) return;
        var began = Time.GetTicksUsec();
        _laps = "";
        _lap = began;
        _playback.Hurrying = !_asked.Unattended && (Input.IsKeyPressed(Key.Space) && !_intent.Open && _intent.Offer is null && Time.GetTicksMsec() - _askedAt > 500);
        _playback.Paused = _menu || !_started;
        _playback.TurnedTo = _intent.Chosen;
        if (_playback.Strolling && _intent.Mode == Mode.Aim) _playback.AimedAt(_intent.Target);
        // A picture of its own: nothing is written over it, and nothing drawn on the ground.
        var elsewhere = _camera.Holder is { Holding: true };
        if (elsewhere && _hud.PageOpen) { _action!.CutBack(); elsewhere = false; }
        _camera.Listening = !_hud.PageOpen && !elsewhere;
        _hud.Turning = _camera.Dragging;
        foreach (var one in _cast.All) if (one.Figure is SoldierFigure man) man.Filmed = elsewhere;
        // Strong sharpening makes brush strokes of cloth and skin as large as this; from above it keeps the small things apart.
        if (elsewhere != _closeBy) GetViewport().FsrSharpness = (_closeBy = elsewhere) ? 0.9f : 0.2f;
        if (_focus != _action?.Focus)
        {
            _focus = _action?.Focus;
            if (_focus is { } sharp) sharp.Set(_camera.Lens); else ShotFocus.Clear(_camera.Lens);
        }
        _hud.InCut = elsewhere && !_asked.NoHud;
        if (!_asked.NoHud && _hud.Visible == elsewhere) (_hud.Visible, _marks.Visible) = (!elsewhere, !elsewhere);
        if (elsewhere && _asked.Action && !_asked.Measure && _action!.Since >= (_action.Meeting ? 0.1f * _actionShown : _asked.FilmCuts ? 0.03f + 0.15f * _actionShown : 0.25f + 0.55f * _actionShown) && !_asked.Headless) _pictures.Save(this, System.IO.Path.Combine(_asked.Shots, $"action-{_action.Cuts:00}-{_actionShown++}.png"), _playback.LastPlayed);
        else if (!elsewhere) _actionShown = 0;
        if (_asked.FilmCuts && !_asked.Headless && _action is { Cuts: > 0 } shown)
        {
            // And what the player is given back, at once and when it has come to rest.
            var was = _givenBack;
            _givenBack = elsewhere ? 0f : _givenBack + (float)delta;
            foreach (var after in new[] { 0.1f, 1.5f }) if (was < after && _givenBack >= after) _pictures.Save(this, System.IO.Path.Combine(_asked.Shots, $"after-{shown.Cuts:00}-{after:0.0}.png"), _playback.LastPlayed);
        }
        if (_asked.CutWatch) (_cutWatch ??= new CutWatch(_site, _action!, _effects, _cast)).Look(_camera.Lens);
        if (_retry) Again();
        _eye.Jolt(_effects.Shake);

        if (_started && !_menu && !_over) Carry(delta);
        Lap("carry");
        if (_started && !_handing) _feed.Refresh(PhaseNow());
        Lap("feed");
        PoseForTheShot();
        if (_asked.FilmVaults) FilmVaults();
        if (_asked.FilmDucks) FilmDucks();
        if (_asked.FilmKills) FilmKills();
        if (_asked.FilmNear) FilmNear(delta);
        if (_asked.FilmKnife) FilmKnife(delta);
        if (_asked.KnifePlaces > 0) KnifePlaces();
        if (_asked.Acts is { } acts) FilmActs(acts);
        if (_asked.FourFall) FourFall(delta);
        if (_asked.Stage) StageFalls();
        if (_asked.WallWatch) (_wallWatch ??= new WallWatch(new Solids(_site, fences: true), at => _site.GroundAt(at.X, at.Z))).Look(_cast, Engine.GetProcessFrames());
        if (_asked.WallWatch)
        {
            (_pairWatch ??= new PairWatch()).Look(_cast, Engine.GetProcessFrames());
            if (Engine.GetProcessFrames() % 2000 == 0) _pairWatch.Tell();
            if (_asked.FilmPassing) FilmPassing();
        }

        if (_aimed > 0 && --_aimed == 0 && _intent is { Mode: Mode.Aim, Target: { } aim } && _cast.Of(aim) is { } enemy && _survey.Active is { } shooter)
            _eye.Aim(_hud.FreeArea, _footing.At(shooter), enemy.Feet);
        else if (_intent is { Open: true, Mode: not Mode.Aim }) _eye.Back();

        // The prompt has to be up before it is known how much of the screen it leaves.
        if (_reframe > 0 && --_reframe == 0 && _intent.Offer is { } offer && _cast.Of(offer.Reactor) is { } reactor && _cast.Of(offer.Subject) is { } subject)
            _eye.LookWithin(_hud.FreeArea, subject.Chest, reactor.Chest);

        Lap("frame");
        Uncover(delta);
        Lap("uncover");
        Listen();
        Overhear(delta);
        if (_asked.When is { } when && !_pictures.Waiting && (_playback.Sign == when || _feed.State.Hover?.Risks.Any(r => r.Words.Contains(when)) == true || _feed.State.Markers.Any(m => m.Label == when) || _feed.State.Hover?.Shot?.Note?.Contains(when) == true || when == "perhaps" && _feed.State.Hover?.Perhaps.Count > 0 || when == "ago" && (_feed.State.Blast?.Caught.Any(c => c.SeenAgo > 0) == true || _feed.State.Smoke?.Cuts.Any(c => c.SeenAgo > 0) == true))) _pictures.Ready();
        Lap("listen");
        if (_asked.Unattended && !_asked.HandTest && !_asked.Headless && _intent.CursorAt is { } at) _hud.PointAt(_camera.Lens.UnprojectPosition(at));
        Lap("point");
        KeepPace(delta);
        Lap("pace");
        Measure(delta);
        Lap("measure");
        _spent = (Time.GetTicksUsec() - began) / 1000.0;
        _bots = _bot?.Thought ?? 0;
        _lapsBefore = _laps;
        Lap("rest");
        _pictures.Tick(this, delta, Note(), Quit);
    }

    /// <summary>When everything that happened has been seen: open the next order, ask the next question, or end it.</summary>
    private void Carry(double delta)
    {
        using var part = Stalls.Of("raid.carry");
        _bot?.Drive(delta);
        Lap("bot");
        if (!_playback.Idle)
        {
            _still = 0;
            // While one of ours walks and nothing else is going on, the next may be chosen and sent off: he goes when the first is there.
            if (_bot is null && !_intent.Open && _playback.OnlyWalking() && _battle is { Phase: Phase.Order, Active: { Side: Side.Player } next } && !GoesOnAlone(next))
            {
                _stage.GoAhead(_referee.View.Own.Select(OwnState.Of), next.Id);
                Open();
            }
            return;
        }

        // What a test does with an order that is asked of it is no business of this: it has its own patience.
        if (_asked.HandTest && _intent.Open || _asked.UnseenTest || _asked.Trials) _still = 0;
        if (_asked.Unattended && (_still += delta) > Stalled) Fail($"STALL: {Note()}");

        switch (_battle.Phase)
        {
            case Phase.Over:
                Finish();
                break;
            case Phase.Reaction when _battle.Window!.Asked == Side.Player:
                if (_intent.Offer is null && _battle.Window.Open.FirstOrDefault() is { } offer) Ask(offer);
                break;
            case Phase.Order when _battle.Active!.Side == Side.Player:
                if (_intent.Open) break;
                if (GoesOnAlone(_battle.Active) && (_there += delta) < Arrived) break;
                _there = 0;
                Open();
                break;
            default:
                if (_referee.Faults > 50)
                {
                    if (_asked.Unattended) Fail("too many faults");
                    else if (!_told)
                    {
                        using var file = FileAccess.Open("user://fault.txt", FileAccess.ModeFlags.Write);
                        file?.StoreString($"seed {_seed}, way {Way}, difficulty {_settings.Difficulty}, {Force}\n\n{_referee.Report()}");
                        _hud.Announce(new Banner("SOMETHING WENT WRONG", "The battle cannot go on: Escape, then Restart. A report was saved", BannerKind.Grave));
                    }
                    _told = true;
                    break;
                }
                _referee.Begin();
                break;
        }
    }

    private bool _greeting;

    private void Open()
    {
        using var part = Stalls.Of("raid.open");
        Lap("before opening");
        _handing = false;
        if (Hand()) return;
        _intent.Reopen();
        if (_battle.Active is { } up && _greeted != (_battle.Round, up.Id))
        {
            _greeted = (_battle.Round, up.Id);
            // The very first is before the camera already, and what it opens on is not to be swept away.
            if (_greeting || _asked.Scenario is not null) _eye.Greet(_footing.At(up), settled: true);
            _greeting = true;
        }
        Lap("reopen");
        // Somebody who knows of him has him in view: that is what the smoke is for.
        var pressed = _battle.Active!.Smokes > 0 && _battle.Active.Ap >= 40 && _stage.Contacts.Any(c => c.InView && c.Mind.Awareness is Awareness.Alerted);
        _tips.Opens(_battle.Round, pressed, _feed.State.CanAct == 0 || _battle.Active.Ap < 30);
        if (_asked.Tip is { } wanted) _tips.Show(wanted);
        if (_battle.Round > _asked.RoundLimit && _asked.Unattended) Fail($"no end by round {_battle.Round}");
        if (_asked is { When: "Heard by" or "turns this way next", Scenario: not null }) _survey.Pretends = Gait.Walk; // sneaking, nobody hears him
        if (_asked is { When: "Heard on the way", Scenario: not null }) _survey.Pretends = Gait.Run;
        // For a picture of a text that hangs on where one points: the first place it holds.
        if (_asked is { When: "perhaps", Scenario: not null } && _survey.Reach is { } around
            && around.All.FirstOrDefault(r => _survey.Plan(new MoveOrder(r.Hex, _survey.Gait)) is { Allowed: true } p && p.Witnesses.Any(w => w.Sees && (w.IfLooking || w.FromMemory))) is { Cost: > 0 } there)
            _intent.CursorAt = _footing.At(there.Hex);
        if (_asked is { When: { } sought, Scenario: not null } && WarnsOf(sought) is { } holds && _survey.Reach is { } about)
        {
            var all = about.All.Where(r => r.Cost > 0 && _survey.Plan(new MoveOrder(r.Hex, _survey.Gait)) is { Allowed: true } p && holds(r.Hex, p)).ToList();
            GD.Print($"when: \"{sought}\" holds at {all.Count} of {about.All.Count()} places");
            if (all.Count > 0) _intent.CursorAt = _footing.At(all[0].Hex);
        }
        if (_asked is { When: "picked", Scenario: not null } && _survey.Reach is { } near
            && near.All.FirstOrDefault(r => _survey.Plan(new MoveOrder(r.Hex, _survey.Gait)) is { Allowed: true, Move.Shots: { Count: > 0 } shots } && shots[0].Refusal?.Contains("picked") == true) is { Cost: > 0 } blind)
            _intent.CursorAt = _footing.At(blind.Hex);
        if (_asked.Scenario == "ago"
            && _stage.Contacts.FirstOrDefault(c => c is { InView: false, RoundsOld: > 0 } && _survey.Plan(new ThrowOrder(c.Place)) is { Allowed: true, Blast.Victims.Count: > 0 }) is { } old)
        {
            _intent.Choose("grenade");
            _intent.CursorAt = _footing.At(old.Place);
        }
        if (_asked is { Scenario: "vault" or "barrier" or "window", FilmVaults: true } && Scenarios.Over(_battle, _asked.Scenario) is { } over)
        {
            _intent.Give(over);
            return;
        }
        if (_asked.Hover is { } at) _intent.CursorAt = new Vector3(at.X, _site.HeightAt(at.X, at.Y), at.Y);
        if (_asked.Pin is { } pin)
        {
            _intent.Choose(_asked.ThrowsSmoke ? "smoke" : "grenade");
            _intent.PinAt = new Vector3(pin.X, _site.HeightAt(pin.X, pin.Y), pin.Y);
        }
        if (_asked.Shot is null || _asked.When is not null || _pictures.Waiting) return;
        if (_asked.Scenario is { } scenario)
        {
            if (_asked is { Pin: null, When: not ("Heard by" or "grow suspicious" or "would see him") } && Scenarios.Then(scenario) is { } action) _intent.Choose(action);
            if (_asked.Hover is null && _intent.Targets().FirstOrDefault(-1) is var t and >= 0 && _cast.Of(t) is { } target)
                _intent.CursorAt = scenario == "smoke" ? _footing.At(Smoker.Before(_battle.Active!.Hex, _stage.Best(t)!.Place)) : target.Feet;
            if (_asked.Hover is null && scenario == "gassed" && Scenarios.Gassed(_battle) is { } filled)
            {
                var leaf = (filled.A.ToVector() + filled.B.ToVector()) / 2;
                _intent.CursorAt = new Vector3(leaf.X, _footing.At(_battle.Active!.Hex).Y, leaf.Y);
                _intent.DoorAt = filled.Id;
            }
            // In at the door behind which he points.
            if (_asked.Hover is null && scenario.StartsWith("door-") && Scenarios.AtDoor(_battle, scenario switch { "door-gas" => GrenadeKind.Gas, "door-frag" => GrenadeKind.Frag, "door-smoke" => GrenadeKind.Smoke, _ => null }) is { } shut)
            {
                var (middle, feet) = ((shut.A.ToVector() + shut.B.ToVector()) / 2, _footing.At(_battle.Active!.Hex));
                var within = middle + (middle - new Vector2(feet.X, feet.Z)).Normalized() * 1.5f;
                _intent.CursorAt = new Vector3(within.X, feet.Y, within.Y);
            }
            if (_asked.Hover is null && scenario == "gas" && Scenarios.Roomful(_battle) is { } room) _intent.CursorAt = _footing.At(room.Place);
            if (_asked.Hover is null && scenario == "round" && Scenarios.Round(_battle) is { } hidden) _intent.CursorAt = _footing.At(hidden.Place);
            _pictures.Ready();
        }
        else if (_asked.AtRound is { } round && _battle.Round >= round) _pictures.Ready();
        else if (_asked.SkipBriefing && !_asked.Auto) _pictures.Ready();
    }

    private void Ask(ReactionOffer offer)
    {
        using var part = Stalls.Of("raid.ask");
        _intent.Ask(offer, _battle.Window!.Tick);
        _askedAt = Time.GetTicksMsec();
        _tips.Say("reaction");
        _reframe = 2;
        if (_asked is { Shot: not null, Scenario: "reaction" }) _pictures.Ready();
    }

    private void Finish()
    {
        using var part = Stalls.Of("raid.finish");
        _over = true;
        Snapshot end;
        using (Stalls.Of("finish.look")) end = _stage.Last ?? _referee.Look();
        using (Stalls.Of("finish.marks")) _marks.HideAll();
        using (Stalls.Of("finish.siren")) _sound.Stop("siren", 3f);
        DebriefView debrief;
        using (Stalls.Of("finish.papers")) debrief = Papers.Debrief(end, Portrait);
        using (Stalls.Of("finish.account")) debrief = debrief with { Account = Account.Of(_battle, _referee.Thoughts) };
        if (_asked.Scenario == "account") _hud.OpenAccount(debrief);
        else using (Stalls.Of("finish.open")) _hud.OpenDebrief(debrief);
        // Only when it is counted: it takes a third of a second.
        if (_asked.Unattended && !_asked.Stalls)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }
        if (_asked.Unattended && !_asked.Stalls) GD.Print($"memory: ours {GC.GetTotalMemory(false) / 1048576} MB, Godot {OS.GetStaticMemoryUsage() / 1048576} MB, video {Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / 1048576:0} MB, nodes {Performance.GetMonitor(Performance.Monitor.ObjectNodeCount)}, orphans {Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount)}, resources {Performance.GetMonitor(Performance.Monitor.ObjectResourceCount)}, objects {Performance.GetMonitor(Performance.Monitor.ObjectCount)}");
        var told = $"over: seed {_seed} {end.Mission.Verdict} in round {end.Round}, {end.Mission.Statistics}; faults {_referee.Faults}; orders {_bot?.Orders}";
        Diary.Write(told);
        if (_asked.Headless && _asked.Auto)
            foreach (var r in Account.Of(_battle, _referee.Thoughts)) GD.Print($"  {r.Round}. {r.Headline}: {string.Join("; ", r.Lines.Select(l => $"{l.Who}, {l.Words} ({l.Mood})"))}");
        if (_missed && _asked.HandTest)
        {
            Leave(4);
            return;
        }
        if (_restarts < _asked.Again)
        {
            _restarts++;
            GetTree().CreateTimer(0.5).Timeout += Again;
        }
        // A hand test has its own end, and what it found still to tell.
        else if (_asked.Unattended && !_asked.HandTest) using (Stalls.Of("finish.picture")) _pictures.Ready();
    }

    private static int _restarts;

    private void Fail(string why)
    {
        GD.Print($"FAIL seed {_seed}: {why}");
        Leave(3);
    }

    private string Note()
        => $"round {_stage.Round} active {_stage.OwnOf(_stage.Active)?.Name ?? "-"} phase {PhaseNow()} mode {_intent.Mode} drawn {_cast.All.Count(a => a.Side == Side.Hostile && a.Showing != Showing.Hidden)} hostile"
            + string.Concat(_feed.State.Markers.Where(m => m.Kind is MarkerKind.LastSeen or MarkerKind.Sound or MarkerKind.Movement).Select(m => $"; {m.Label} {(m.Kind == MarkerKind.LastSeen ? m.News : m.Kind)} {m.Age} at {m.At.X:0},{m.At.Z:0}"))
            + string.Concat(_cast.All.Where(a => a.Side == Side.Hostile && a.Showing != Showing.Hidden).Select(a => $"; {_stage.NameOf(a.Id)} {a.Showing} at {a.Feet.X:0},{a.Feet.Z:0}"));

    /// <summary>What the place sounds like when nothing happens.</summary>
    private void Hum()
    {
        _sound.Start("wind", Loop.Wind);
        if (_battle.Mission.PowerCut) return;
        foreach (var prop in _plan.Props.Where(p => p.Look == "generator"))
            _sound.Start(prop.Id, Loop.Generator, new Vector3((float)prop.Centre.X, _site.GroundAt((float)prop.Centre.X, (float)prop.Centre.Z) + 1f, (float)prop.Centre.Z));
        if (_plan.Walls.FirstOrDefault(w => w.Matter == Matter.Field) is { } fence)
            _sound.Start("fence", Loop.FieldHum, new Vector3((float)(fence.A.X + fence.B.X) / 2f, 1f, (float)(fence.A.Z + fence.B.Z) / 2f));
    }

    /// <summary>What the wind and nobody at all does here: loose roofing on the shed and the barracks, the mesh fence, a set left on in the gatehouse and by the shed.</summary>
    private Ambience Around()
    {
        Vector3 On(double x, double z, double up) => new((float)x, _site.GroundAt((float)x, (float)z) + (float)up, (float)z);
        IEnumerable<Vector3> Roofs(params string[] ids) => _plan.Buildings.Where(b => ids.Contains(b.Id)).Select(b => On(b.Outline[0].X, b.Outline[0].Z, b.RoofHeight));
        IEnumerable<Vector3> Rooms(params string[] ids) => _plan.Props.Where(p => ids.Contains(p.Id)).Select(p => On(p.Centre.X, p.Centre.Z, p.Height));
        return new Ambience
        {
            Sheets = Roofs("shed", "barracks").ToList(),
            Fences = _plan.Walls.Where(w => w.Matter == Matter.Mesh).Select(w => On((w.A.X + w.B.X) / 2, (w.A.Z + w.B.Z) / 2, 1.5)).ToList(),
            Radios = Rooms("gatehouse-desk", "comms-rack").ToList(),
        };
    }

    /// <summary>For the sound test: who hears, written out beforehand.</summary>
    private Func<Ears>? _script;

    private Actor? _treads;

    /// <summary>
    /// With whose ears the player hears, or null from above. The one place where that is settled: another view is another number here, and the rest follows, with the fade.
    /// </summary>
    private int? Hears => null;

    private Ears EarsOf(Actor him)
    {
        // His boots are heard as they come down, and only his: everybody else's go by the hex.
        if (!ReferenceEquals(_treads, him))
        {
            if (_treads?.Figure is SoldierFigure last) last.Trod = null;
            _treads = him;
            if (him.Figure is SoldierFigure now) now.Trod = at => _sound.Tread(_playback.Under(at), him.Crouched, Own(him));
        }
        // The way his face is turned: as the lens at his head has it, which turns with him, or for whoever has none by how he stands.
        var lens = _camera.Lens.GlobalTransform;
        var ahead = Bearings.Ahead(him.Bearing);
        var state = _stage.OwnOf(him.Id);
        // Whoever goes down is heard with from where he stood, as he is seen.
        var head = him.Down ? lens.Origin : him.Figure.HeadTop + Vector3.Down * 0.13f;
        return new Ears(him.Id, head, ahead, ((IRoom)_solids).Inside(him.Feet + Vector3.Up), him.Figure is SoldierFigure { Covered: var covered } ? covered : 0f,
            state is null || him.Down ? 0f : 1f - state.Hp / (float)Math.Max(state.HpMax, 1), Own(him), him.Aiming, him.Crouched) { Silent = him.Down };

        float Own(Actor one) => one.MovedOn + 2 < Engine.GetProcessFrames() ? 0f : one.Pace / Math.Max(_playback.Rate, 0.1f);
    }

    private void Listen()
    {
        using var part = Stalls.Of("raid.listen");
        if (_warming) return;
        // Who sees with a soldier hears with him, wherever the free camera was left.
        if (_script is not null) _sound.ListenWith(_script());
        else if (Hears is { } id && _cast.Of(id) is { } him) _sound.ListenWith(EarsOf(him));
        else if (_camera.Holder is { Holding: true } && !_hud.PageOpen) _sound.ListenAt(_camera.Lens.GlobalTransform, ((IRoom)_solids).Inside(_camera.Lens.GlobalPosition));
        else
        {
            var at = _camera.Focus;
            _sound.Listen(at, _camera.Lens.GlobalPosition, _listenIn ?? (((IRoom)_solids).Inside(at) is { } under && _openBuildings.Contains(under) ? under : null));
        }
        var mood = !_started ? Mood.Calm : _over ? Mood.Silent : _stage.Fighting || _stage.Mission is { AlarmRaised: true } ? Mood.Combat : Mood.Calm;
        if (mood == _mood) return;
        _mood = mood;
        _sound.SetMood(mood);
    }

    private double _paused, _length;

    /// <summary>Kept until the end: writing a line out takes longer than a frame, and would be measured itself.</summary>
    private readonly List<string> _measures = new();

    public override void _ExitTree()
    {
        Diary.Finish();
        // The window outlives the battle, and would keep the whole of it in memory after "try again".
        if (!_asked.Headless) GetWindow().SizeChanged -= Sharpen;
        _pairWatch?.Tell();
        if (_opening.Count > 0) GD.Print("the first frames: " + string.Join(' ', _opening));
        foreach (var line in _measures) GD.Print(line);
    }

    private readonly System.Collections.Generic.List<string> _opening = new();

    /// <summary>Notes when it is its turn in a frame: one before every other script and one after say what all of them took together.</summary>
    private sealed partial class Mark : Node
    {
        public ulong At { get; private set; }
        public ulong Before { get; private set; }
        public override void _Process(double delta) => (Before, At) = (At, Time.GetTicksUsec());
    }

    private Mark? _first, _last;
    private readonly List<double> _card = new();
    private readonly List<double> _cardClose = new();

    private void Measure(double delta)
    {
        if (!_asked.Measure) return;
        if (_first is null)
        {
            AddChild(_first = new Mark { ProcessPriority = int.MinValue + 1 });
            AddChild(_last = new Mark { ProcessPriority = int.MaxValue });
        }
        if (_started && _opening.Count < 300) _opening.Add($"{delta * 1000:0}{(delta > 0.022 && _bots < 5 ? $" ({_lapsBefore.Trim()})" : "")}");
        _frames++;
        if (_bots < 20) _worst = Math.Max(_worst, delta);
        var paused = GC.GetTotalPauseDuration().TotalMilliseconds;
        if (delta > 0.045)
            _measures.Add($"hitch {delta * 1000:0} ms {(_started ? $"after {_playback.LastPlayed}" : "behind the briefing")}; {Note()}; the frame before: all scripts {(_last is { } last ? (last.At - (double)_first!.Before) / 1000 : 0):0} ms, raid {_spent - _bots:0} ms ({_lapsBefore.Trim()}), bot {_bots:0} ms; collector {paused - _paused:0} ms, collections {GC.CollectionCount(0)}/{GC.CollectionCount(1)}/{GC.CollectionCount(2)}, heap {GC.GetTotalMemory(false) / 1048576} MB, pipelines {Performance.GetMonitor(Performance.Monitor.PipelineCompilationsDraw)}");
        _paused = paused;
        var viewport = GetViewport().GetViewportRid();
        _card.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport));
        if (_closeBy) _cardClose.Add(_card[^1]);
        if ((_measured += delta) < 2) return;
        var card = _card.Order().ToList();
        _measures.Add($"fps {_frames / _measured:0.0} at {_sharpness:0.00} worst but for the bot {_worst * 1000:0.0} ms; gpu {_card.Average():0.0} ms on average, half under {card[card.Count / 2]:0.0}, 95% under {card[card.Count * 95 / 100]:0.0}; cpu {RenderingServer.ViewportGetMeasuredRenderTimeCpu(viewport):0.0} ms; "
            + $"draws {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)}; slowest answer {_survey.SlowestWas} {_survey.Slowest:0.0} ms; {Note()}"
            + (_cardClose.Count > 0 ? $"; action shots {_cardClose.Average():0.0} ms, at most {_cardClose.Max():0.0} over {_cardClose.Count} frames" : ""));
        if (_asked.Frames) _measures.Add("frames " + string.Join(' ', _card.Select(c => $"{c:0.0}")));
        _card.Clear();
        _cardClose.Clear();
        _measured = _worst = 0;
        _frames = 0;
        if ((_length += 2) >= 40) Quit();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Echo: false } key || (_asked.Unattended && !_asked.HandTest)) return;
        if (key.Pressed) switch (key.Keycode)
        {
            case Key.F11:
                _settings.Windowed = !_settings.Windowed;
                Resize();
                _hud.Options = _settings.Pages();
                _settings.Save();
                break;
        }
    }
}
