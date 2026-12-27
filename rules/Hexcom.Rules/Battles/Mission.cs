using System.Collections.Generic;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Battles;

public enum Verdict
{
    /// <summary>Still going.</summary>
    Undecided,

    /// <summary>Out with the core.</summary>
    Won,

    /// <summary>Nobody got out.</summary>
    Lost,

    /// <summary>Out without it.</summary>
    Abandoned,
}

public enum CoreState
{
    InPlace,
    Carried,
    Dropped,
    Out,
}

/// <summary>How the raid stands. What the hostile side knows of it is up to its minds; the squad may see all of this.</summary>
/// <param name="CoreAt">Where the core is, wherever that is. Null once out.</param>
/// <param name="PowerCut">The generator has been switched off: no energy fence, no alarm, dim lamps. It stays off.</param>
/// <param name="ReliefRound">The round the relief team arrives, once the alarm has gone or the power is off.</param>
/// <param name="ReliefBy">Where it will come in. The squad knows from the start. Null if there is no relief.</param>
public sealed record MissionState(
    CoreState Core,
    Hex? CoreAt,
    int? Carrier,
    IReadOnlyList<Place> Exits,
    bool AlarmRaised,
    int? ReliefRound,
    bool ReliefHere,
    Verdict Verdict,
    MissionStatistics Statistics,
    bool PowerCut,
    Place? ReliefBy = null)
{
    public bool Over => Verdict != Verdict.Undecided;

    /// <summary>Points of work it still takes to free the core from its stand, and what it took to begin with.</summary>
    public int WorkLeft { get; init; }

    public int WorkInAll { get; init; }

    /// <summary>How much of what is left can still be done this round, by whoever.</summary>
    public int WorkNow { get; init; }

    /// <summary>The alarm has locked the stand: the core comes free only at the next turn of whoever works on it.</summary>
    public bool StandLocked { get; init; }

    /// <summary>Who is at the locked stand and will have the core as his next turn begins.</summary>
    public int? Unlocking { get; init; }
}

public sealed record MissionStatistics(
    int Rounds,
    int SquadOut,
    int SquadDown,
    int HostilesDown,
    int Shots,
    int Hits,
    int? FirstShotRound,
    int? FirstSpottedRound,
    int? AlarmRound)
{
    /// <summary>How many of those who are down are out cold and will wake up.</summary>
    public int SquadCold { get; init; }

    public int HostilesCold { get; init; }
}
