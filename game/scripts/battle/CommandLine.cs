using System;
using System.Globalization;
using System.Linq;
using Godot;

namespace Hexcom.Game.Play;

/// <summary>What this run was asked for after <c>--</c>. README.md lists the flags for people.</summary>
public sealed class CommandLine
{
    private readonly string[] _args = OS.GetCmdlineUserArgs();

    public CommandLine()
    {
        Seed = Int("--seed");
        Auto = Has("--auto");
        Shot = Text("--shot");
        AtRound = Int("--at-round");
        When = Text("--shot-when");
        ShotEvery = Number("--shot-every");
        Read = Number("--read");
        Smoke = Pair("--smoke");
        AsGas = Has("--as-gas");
        Shots = Text("--shots") ?? "shots";
        Scenario = Text("--scenario");
        Settle = Number("--settle") ?? 1.5f;
        Speed = Number("--speed");
        RoundLimit = Int("--rounds") ?? 60;
        Focus = Pair("--focus");
        Yaw = Number("--yaw");
        Pitch = Number("--pitch");
        Zoom = Number("--zoom");
        Hover = Pair("--hover");
        Place = Pair("--place");
        Pin = Pair("--throw");
        ThrowsSmoke = Has("--smokes");
        Range = Has("--range");
        Size = Text("--size") == "1080" ? new Vector2I(1920, 1080) : Text("--size") == "4k" ? new Vector2I(3840, 2160) : new Vector2I(1600, 900);
        Measure = Has("--measure");
        Timed = Has("--timed") || Has("--cut-test") && Has("--auto");
        Frames = Has("--frames");
        Stalls = Has("--stalls");
        Compiled = Text("--compiled");
        Tell = Has("--tell");
        Force = Text("--force") switch { "trainees" => 0, "specialists" => 1, _ => null };
        Difficulty = Text("--difficulty") switch { "easy" => 0, "hard" => 2, "normal" => 1, _ => null };
        Way = Text("--way");
        Tip = Text("--tip");
        SoundTest = Text("--sound-test");
        WithHim = Has("--with-him");
        SoundCheck = Has("--sound-check") || Has("--unseen-test") || SoundTest is not null;
        Careful = Has("--careful") || Has("--switch");
        Switch = Has("--switch");
        SmokeFirst = Has("--smoke-first");
        Again = Int("--again") ?? 0;
        SkipBriefing = Has("--skip-briefing") || Has("--sound-test") || Has("--film-shots") || Has("--unseen-test") || Has("--knife-places") || Has("--acts");
        Trials = Has("--trials");
        Lead = Text("--lead");
        RaidLog = Text("--raid-log");
        HandTest = Lead is not null || Has("--hand-test") || Has("--camera-test") || Has("--point-test") || Has("--stance-test") || Has("--exit-test") || Has("--cut-test") && !Auto;
        CutWatch = Has("--cut-test") && Auto;
        WallWatch = Has("--wall-watch");
        FilmVaults = Has("--film-vaults");
        FilmDucks = Has("--film-ducks");
        FilmKills = Has("--film-kills");
        FilmPassing = Has("--film-passing");
        FilmNear = Has("--film-near");
        FilmKnife = Has("--film-knife");
        KnifePlaces = Int("--knife-places") ?? 0;
        Acts = Text("--acts")?.Split(',');
        KnifeOnly = Text("--only-places")?.Split(',').Select(int.Parse).ToArray();
        FourFall = Has("--four-fall");
        Stage = Has("--stage");
        FilmShots = Has("--film-shots");
        UnseenTest = Has("--unseen-test");
        NoHud = Has("--no-hud");
        Action = Has("--action") || Has("--cut-test");
        Msaa = Has("--msaa");
        QuitTest = Text("--quit-test");
        Headless = DisplayServer.GetName() == "headless";
    }

    public int? Seed { get; }

    /// <summary>Every shot is seen from near by, and not two in five; also where nobody watches.</summary>
    public bool Action { get; }

    /// <summary>Leave at a bad moment: see <see cref="Play.QuitTest"/>.</summary>
    public string? QuitTest { get; }

    /// <summary>The squad is played by a bot, through the same path as the mouse.</summary>
    public bool Auto { get; }

    /// <summary>Take one picture here and quit.</summary>
    public string? Shot { get; }

    public int? AtRound { get; }

    /// <summary>Take the picture when the soldier's panel or a sign over somebody first says this.</summary>
    public string? When { get; }

    /// <summary>A tip to have in the picture, by its name in <see cref="Tips"/>; a scene entered in the middle has none otherwise.</summary>
    public string? Tip { get; }

    /// <summary>Seconds between the pictures of a whole match.</summary>
    public float? ShotEvery { get; }

    /// <summary>With <c>--auto</c>: open the briefing and begin this many seconds after the outpost is ready, as a player would.</summary>
    public float? Read { get; }

    /// <summary>For a picture: smoke let off here, in the shape the rules give it, though nobody in the battle knows of it.</summary>
    public Vector2? Smoke { get; }

    /// <summary>With it: gas and not smoke, before the feet of whoever is up; the place given is not used.</summary>
    public bool AsGas { get; }

    public string Shots { get; }

    /// <summary>A moment to jump to: see <see cref="Scenarios"/>.</summary>
    public string? Scenario { get; }

    /// <summary>Seconds to let the picture settle before it is taken.</summary>
    public float Settle { get; }

    public float? Speed { get; }

    public int RoundLimit { get; }

    public Vector2? Focus { get; }
    public float? Yaw { get; }
    public float? Pitch { get; }
    public float? Zoom { get; }

    /// <summary>A place on the plan to treat as the cursor.</summary>
    public Vector2? Hover { get; }

    /// <summary>Where a grenade in his hand is to land while <see cref="Hover"/> is the place he would go to for it.</summary>
    public Vector2? Pin { get; }
    public bool ThrowsSmoke { get; }

    /// <summary>For a picture: with the range on the ground, as if Z had been pressed.</summary>
    public bool Range { get; }

    public Vector2I Size { get; }

    /// <summary>Print frame times once a second.</summary>
    public bool Measure { get; }

    /// <summary>Without a screen nothing takes time, unless with this: everything lasts as long as it does for a player, and after each of their turns it says how long that was.</summary>
    public bool Timed { get; }

    /// <summary>--film-cuts, with --action: a picture every 0.15 s of every cut, and not two a second.</summary>
    public bool FilmCuts { get; } = OS.GetCmdlineUserArgs().Contains("--film-cuts");

    /// <summary>--cut-test --auto: in how many frames of every cut the one it is of can be seen.</summary>
    public bool CutWatch { get; }

    /// <summary>With <see cref="Measure"/>: the card's time of every single frame.</summary>
    public bool Frames { get; }

    /// <summary>Print every frame that took over 25 ms, with what was in it: see <see cref="Game.Stalls"/>.</summary>
    public bool Stalls { get; }

    /// <summary>A file for the names of everything that is compiled on the main thread while the game runs.</summary>
    public string? Compiled { get; }

    /// <summary>Write to the log what is shown, as when somebody plays.</summary>
    public bool Tell { get; }

    public bool SkipBriefing { get; }

    /// <summary>The bot creeps along the way the briefing draws before it fights; with <c>--switch</c> it puts the lights out first.</summary>
    public bool Careful { get; }

    public bool Switch { get; }

    /// <summary>The bot puts smoke between itself and the first it sees.</summary>
    public bool SmokeFirst { get; }

    /// <summary>Keep the sound on in an unattended run and print what plays. <c>run.sh</c> gives the game a dummy driver, so nothing is heard.</summary>
    public bool SoundCheck { get; }

    /// <summary>Write the sounds of a raid to this file, in about a minute, and quit.</summary>
    public string? SoundTest { get; }

    /// <summary>With it: what one of ours hears, and not what is heard from above.</summary>
    public bool WithHim { get; }

    /// <summary>Shots and what they hit, staged and drawn picture by picture.</summary>
    public bool FilmShots { get; }

    /// <summary>Whether anything drawn or heard of a shot from somebody unseen leads back to him.</summary>
    public bool UnseenTest { get; }

    /// <summary>The way in: gate, gap, rear or pad.</summary>
    public string? Way { get; }

    /// <summary>How many times to press "try again" at the debrief before stopping.</summary>
    public int Again { get; }

    /// <summary>0 easy, 1 normal, 2 hard; null leaves it to the player's choice.</summary>
    public int? Difficulty { get; }

    /// <summary>Who fights: see <see cref="Settings.Force"/>.</summary>
    public int? Force { get; }

    /// <summary>Find where the frame time goes, one thing at a time.</summary>
    public bool Trials { get; }

    /// <summary>The first of ours begins there, standing, so that what is to be tried is at hand: before a door, a window, the core.</summary>
    public Vector2? Place { get; }

    /// <summary>A raid is played from outside, by words in this folder; the orders are kept there and played again at the next start.</summary>
    public string? Lead { get; }

    /// <summary>The folder a raid is told in that nobody plays; one somebody plays has user://raids.</summary>
    public string? RaidLog { get; }

    /// <summary>Play part of a turn with made-up mouse and key events and say what came of each.</summary>
    public bool HandTest { get; }

    /// <summary>Says at the end, and now and then before it, who was drawn inside a wall.</summary>
    public bool WallWatch { get; }

    /// <summary>A picture of every third frame of our own getting over things, as the player has them, into <c>--shots</c>.</summary>
    public bool FilmVaults { get; }

    /// <summary>Pictures of whoever ducks from something, for a second and a half.</summary>
    public bool FilmDucks { get; }

    /// <summary>Every frame of everybody who is shot down in the picture, from before the shot until he lies still; with Godot's own <c>--fixed-fps 30</c> a film.</summary>
    public bool FilmKills { get; }

    /// <summary>Whoever is taken from behind with the knife, every other frame, and in words how the two stand: with <c>--scenario knife --hand-test</c>.</summary>
    public bool FilmKnife { get; }

    /// <summary>The same staged so many times at each kind of place on the ground, counted and measured; see <c>RaidScene.KnifePlaces.cs</c>.</summary>
    public int KnifePlaces { get; }

    /// <summary>Of those only these, by their numbers: for pictures.</summary>
    public int[]? KnifeOnly { get; }

    /// <summary>What is staged to be looked at from near by: see <c>RaidScene.Acts.cs</c>.</summary>
    public string[]? Acts { get; }

    /// <summary>Films two men who pass close by each other, from near by; with <c>--wall-watch</c>.</summary>
    public bool FilmPassing { get; }

    /// <summary>Films whoever goes past a rock, through an open door or over a slope, from near by, into <c>--shots</c>.</summary>
    public bool FilmNear { get; }

    /// <summary>The four of the squad fall at once, in the picture only, and what that costs is told; then it ends.</summary>
    public bool FourFall { get; }

    /// <summary>With <c>--scenario</c>: one of the squad goes out of sight and comes back, then they fall one after another, the last is watched for a while and the stains are put off.</summary>
    public bool Stage { get; }
    /// <summary>The place and the people alone, without the interface and without a mark: for judging the picture.</summary>
    public bool NoHud { get; }

    /// <summary>Edges smoothed within each frame, as it was before, to compare.</summary>
    public bool Msaa { get; }

    /// <summary>Says at the end how fast the camera moved, and how often he was hidden from it or it was in something.</summary>
    public bool CameraWatch { get; }

    public bool Headless { get; }

    /// <summary>A run nobody is sitting at: windowed, out of the way, silent, and it quits by itself.</summary>
    public bool Unattended => Auto || FilmShots || UnseenTest || SoundTest is not null || Shot is not null || ShotEvery is not null || Scenario is not null || Measure || Headless || KnifePlaces > 0 || Acts is not null || HandTest || Trials || QuitTest is not null;

    private bool Has(string flag) => Array.IndexOf(_args, flag) >= 0;

    private string? Text(string flag)
    {
        var at = Array.IndexOf(_args, flag);
        return at >= 0 && at + 1 < _args.Length ? _args[at + 1] : null;
    }

    private int? Int(string flag) => int.TryParse(Text(flag), out var value) ? value : null;

    private float? Number(string flag) => float.TryParse(Text(flag), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;

    private Vector2? Pair(string flag)
    {
        var parts = Text(flag)?.Split(',');
        return parts is { Length: 2 }
            && float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
            && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var z)
            ? new Vector2(x, z)
            : null;
    }
}
