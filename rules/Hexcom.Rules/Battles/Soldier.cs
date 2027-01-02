using System.Collections.Generic;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

public enum Stance
{
    Standing,
    Crouching,
}

/// <summary>What somebody is there to do: it picks his picture and how his mind works. What he carries and how good he is, the roster says.</summary>
public enum Role
{
    Leader,
    Scout,
    Gunner,
    Marksman,
    Sentry,
    Watchman,
    Patrolman,
    Trooper,
    Officer,
}

/// <summary>How switched on somebody is, whoever he does or does not know about. It decides how much a look is worth.</summary>
public enum Alertness
{
    /// <summary>Bored, off duty, chatting.</summary>
    Relaxed,

    /// <summary>Something was not right. He stays like this for the rest of the night.</summary>
    Wary,

    /// <summary>He knows there is an enemy about.</summary>
    Alert,

    /// <summary>He is in a fight.</summary>
    Combat,
}

/// <summary>What somebody is visibly up to. Minds declare it; an opponent who knows enough about him can read it.</summary>
public enum Activity
{
    Idle,
    Guarding,
    Patrolling,
    Resting,
    Looking,
    Searching,
    TakingCover,
    Fighting,
    Flanking,
    FallingBack,
    CallingIn,
}

/// <summary>What a soldier is made of. Ten is ordinary for each.</summary>
public sealed record SoldierStats
{
    public static readonly SoldierStats Default = new();

    /// <summary>How well he looks and listens.</summary>
    public int Perception { get; init; } = 10;

    /// <summary>How well he shoots.</summary>
    public int Aim { get; init; } = 10;

    public int HitPoints { get; init; } = 30;

    /// <summary>How far his footsteps carry, against an ordinary man's.</summary>
    public double Loudness { get; init; } = 1.0;

    /// <summary>What he pays for things.</summary>
    public CostProfile Costs { get; init; } = CostProfile.Default;
}

/// <summary>A declared arc, held with the points in the bank: overwatch alone, or an ambush waiting for its signal.</summary>
public sealed record HeldArc(double Bearing, double Degrees, bool Ambush = false)
{
    public bool Covers(double bearing) => Grounds.Bearing.Apart(Bearing, bearing) <= Degrees / 2 + 1e-6;
}

/// <summary>What somebody has to do when nothing is happening: a post, a beat, a bunk. Minds read it; the rules do not.</summary>
/// <param name="PlaceId">His place in the site, if he has one.</param>
/// <param name="Route">The patrol group he walks, if he walks one.</param>
/// <param name="Team">Who he moves with when trouble starts.</param>
public sealed record Assignment(string? PlaceId = null, string? Route = null, string? Team = null);

/// <summary>
/// Somebody in the battle, as the battle keeps him. Everything can be read and nothing can be set from outside: only orders change
/// a soldier. Your own side's are handed out by <see cref="SideView"/>; an opponent is only ever a <see cref="Contact"/>.
/// </summary>
public sealed class Soldier
{
    public const int FullTurn = 100;

    internal Soldier(int id, RosterEntry entry)
    {
        Id = id;
        Name = entry.Name;
        Side = entry.Side;
        Role = entry.Role;
        Title = entry.Title;
        Stats = entry.Stats;
        Main = entry.Weapon;
        Sidearm = entry.Sidearm;
        SidearmMagazines = entry.SidearmMagazines;
        _sidearmLoaded = entry.Sidearm?.Magazine ?? 0;
        Assignment = entry.Assignment;
        Facing = Bearing.Wrap(entry.Facing);
        Stance = entry.Stance;
        Alertness = entry.Alertness;
        Activity = entry.Activity;
        HitPoints = entry.Stats.HitPoints;
        _loaded = entry.Weapon.Magazine;
        Grenades = entry.Grenades;
        Smokes = entry.Smokes;
        Gases = entry.Gases;
        Listens = entry.Listens;
        EverAlerted = entry.Alertness >= Alertness.Alert;
    }

    /// <summary>His number for the whole battle, from 0.</summary>
    public int Id { get; }

    public string Name { get; }

    public Side Side { get; }

    public Role Role { get; }

    /// <summary>What he is called on paper, or null for his role's own word. See <see cref="RosterEntry.Title"/>.</summary>
    public string? Title { get; }

    public SoldierStats Stats { get; }

    /// <summary>What he has in his hands.</summary>
    public Firearm Weapon => Drawn && Sidearm is { } sidearm ? sidearm : Main;

    /// <summary>What he came with: an opponent who cannot see his hands takes him to have it in them.</summary>
    public Firearm Main { get; }

    /// <summary>The second weapon, if he has one.</summary>
    public Firearm? Sidearm { get; }

    /// <summary>He has the second weapon in his hands and the other on its sling.</summary>
    public bool Drawn { get; internal set; }

    /// <summary>Full magazines he has left for <see cref="Sidearm"/>, beside the one in it.</summary>
    public int SidearmMagazines { get; internal set; }

    private int _loaded, _sidearmLoaded;

    /// <summary>Rounds left in a weapon of his, whether or not it is in his hands.</summary>
    public int LoadedIn(Firearm weapon) => ReferenceEquals(weapon, Sidearm) ? _sidearmLoaded : _loaded;

    public Assignment Assignment { get; }

    /// <summary>The hex he is in, or counts as being in while he stands <see cref="Free"/>. Put into another he stands where one stands there.</summary>
    public Hex Hex
    {
        get => _where.Hex;
        internal set => _where = value;
    }

    /// <summary>Where his feet are if he was walked by hand to somewhere that is no hex's own place.</summary>
    public Spot? Free => _where.Free;

    /// <summary>The place of his eyes while he leans out by order, or null: not of his feet, which stay where they are. See <see cref="LeanOrder"/>.</summary>
    public Spot? Lean
    {
        get => _where.Head;
        internal set => _where = _where with { Head = value };
    }

    /// <summary>The door whose gap he holds his eyes to, while he does.</summary>
    public string? PeeksAt { get; internal set; }

    /// <summary>To which side he leans, and how much of the way. Nothing to go by while <see cref="Lean"/> is null.</summary>
    public (Hand Side, double Far) Leans { get; internal set; }

    public Where Where
    {
        get => _where;
        internal set => _where = value;
    }

    private Where _where;

    /// <summary>The compass bearing he looks along, degrees.</summary>
    public double Facing { get; internal set; }

    public Stance Stance { get; internal set; }

    public int HitPoints { get; internal set; }

    /// <summary>Points left this turn.</summary>
    public int Ap { get; internal set; }

    /// <summary>Points kept from his last turn, for acting out of turn.</summary>
    public int Bank { get; internal set; }

    /// <summary>Rounds left in the magazine of a kinetic weapon, the one in his hands.</summary>
    public int Loaded
    {
        get => LoadedIn(Weapon);
        internal set
        {
            if (Drawn && Sidearm is not null) _sidearmLoaded = value;
            else _loaded = value;
        }
    }

    /// <summary>Heat in an energy weapon's cell; at its limit it will not fire until it cools.</summary>
    public int Heat { get; internal set; }

    public int Grenades { get; internal set; }

    /// <summary>Smoke grenades left.</summary>
    public int Smokes { get; internal set; }

    /// <summary>Canisters of gas left.</summary>
    public int Gases { get; internal set; }

    /// <summary>He has a set on the other side's channel.</summary>
    public bool Listens { get; }

    public Alertness Alertness { get; internal set; }

    public Activity Activity { get; internal set; }

    /// <summary>In words, why he is doing what he is doing: his mind says so, and the summary or a debug view can show it.</summary>
    public string Reason { get; internal set; } = "";

    public HeldArc? Held { get; internal set; }

    /// <summary>The arc he last held, on overwatch or in ambush, if he has done nothing else of his own accord since and the trap was not sprung. Ending his turn takes it up again.</summary>
    public HeldArc? Watches { get; internal set; }

    public bool CarriesCore { get; internal set; }

    /// <summary>A guard: he has had his turn this round. One of the squad: he waits with what he has left, by a <see cref="PassOrder"/> or to watch, until the turn ends or he is told
    /// something else.</summary>
    public bool Acted { get; internal set; }

    /// <summary>He has run this turn, and keeps less of what he has left.</summary>
    public bool Ran { get; internal set; }

    /// <summary>What his walks by hand have cost him this turn, before it is rounded to points.</summary>
    internal double Walked { get; set; }

    /// <summary>Degrees he may still turn for nothing while he is walked by hand.</summary>
    internal double Swivel { get; set; }

    /// <summary>Metres he has run this turn: see <see cref="PaceRules.LongRun"/>.</summary>
    public double MetresRun { get; internal set; }

    /// <summary>Points fewer he began this turn with, or his last one if it is not his turn, because of a long run in the turn before.</summary>
    public int TiredBy { get; internal set; }

    /// <summary>Out of breath: his next shot this turn is worse.</summary>
    public bool Winded { get; internal set; }

    /// <summary>Hurt too badly to go on, or out cold.</summary>
    public bool Down => HitPoints <= 0 || OutCold;

    /// <summary>He breathed gas for too long. He is down for the rest of the raid, and alive.</summary>
    public bool OutCold { get; internal set; }

    /// <summary>He has gas in his lungs: until the end of a turn he began in clean air he cannot call, aim, throw or act out of turn, and has half a turn.</summary>
    public bool Coughs { get; internal set; }

    /// <summary>He coughed when his turn began, so that it is over with it if he is out in the air by then.</summary>
    internal bool CoughedAtFirst { get; set; }

    /// <summary>He got out by an exit.</summary>
    public bool Left { get; internal set; }

    /// <summary>He has not arrived yet: a relief team before it is called.</summary>
    public bool Waiting { get; internal set; }

    public bool InPlay => !Down && !Left && !Waiting;

    public SoldierRecord Record { get; } = new();

    /// <summary>The round something last kept him on his toes.</summary>
    internal int LastTrouble { get; set; } = 1;

    internal bool EverAlerted { get; set; }

    /// <summary>He was relaxed when this turn began, and nothing but his own eyes and small sounds has woken him since.</summary>
    internal bool Dozing { get; set; }

    /// <summary>He expected nobody when this turn began, and has had no better reason since to than a noise.</summary>
    internal bool Unready { get; set; }

    public override string ToString() => $"{Name} at {Hex}";
}

/// <summary>What one soldier did, for the summary when it is over: his hits and those he put down are counted whether or not anybody saw what came of them.</summary>
public sealed class SoldierRecord
{
    public int Shots { get; internal set; }
    public int Hits { get; internal set; }
    public int DamageDone { get; internal set; }
    public int DamageTaken { get; internal set; }
    public int Downed { get; internal set; }
    public double MetresMoved { get; internal set; }
    public int Reactions { get; internal set; }

    /// <summary>How many opponents came to be sure of him.</summary>
    public int TimesSpotted { get; internal set; }
}
