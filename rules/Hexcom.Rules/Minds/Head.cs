using System;
using System.Collections.Generic;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Minds;

internal enum Mood
{
    /// <summary>Another dull night.</summary>
    Routine,

    /// <summary>Something was not right; looking at it.</summary>
    Suspicious,

    /// <summary>Somebody is out there; going to look.</summary>
    Searching,

    /// <summary>There is an enemy, and he has him.</summary>
    Fighting,

    /// <summary>It is over, or has gone quiet. His rounds again, but with his eyes open.</summary>
    Guarding,
}

/// <summary>What one soldier has in his head from one turn to the next.</summary>
internal sealed class Head
{
    public Head(int soldier, int seed)
    {
        Soldier = soldier;
        Luck = new Random(unchecked(seed * 7919 + soldier * 104729 + 17));
    }

    public int Soldier { get; }
    public Random Luck { get; }

    public Mood Mood = Mood.Routine;
    public int MoodSince;

    // ---- his post or beat ----
    public Hex Home;
    public double HomeFacing;

    /// <summary>The round of his last walk by the core, and how far he is with it.</summary>
    public int Strolled = -1, Leg;

    /// <summary>What he is doing tonight: a sentry who has been relieved is off duty, and the one who relieved him is not.</summary>
    public Role Duty;
    public IReadOnlyList<Place> Route = Array.Empty<Place>();
    public int Stop;
    public int Pause;

    /// <summary>Rounds he has stood waiting for the other one of the patrol.</summary>
    public int Waited;

    // ---- this turn ----
    public int Round = -1;
    public int Orders;
    public int Moves;
    public int StartAp;
    public bool Called;
    public int ShoutedAt = -1;
    public bool Pottered;
    public bool Closed;

    /// <summary>How far off straight he looks this turn, when he is only keeping watch.</summary>
    public double Glance;
    public (Order Order, Activity Activity, string Reason, string Detail)? Pending;
    public readonly HashSet<int> Futile = new();

    /// <summary>Where he stood when he found those shots futile. From anywhere else they are worth another look.</summary>
    public Hex FutileAt;

    /// <summary>In <see cref="Futile"/>: he has got up or down for a shot from here already.</summary>
    public const int HasBobbed = -1;

    // ---- what he remembers ----
    public (Activity, string)? Said;
    /// <summary>Where he was told to go last, to know whether he has got there.</summary>
    public Hex? Bound;

    /// <summary>In which round he last got out of their sight because he had nothing better to do.</summary>
    public int Hid = -1;

    /// <summary>He has only just been set down here and has not got behind anything yet.</summary>
    public bool Dismounts;

    /// <summary>What news he last passed on, when, and of what place.</summary>
    public readonly Dictionary<Topic, (int Round, Hex Place)> Spoke = new();

    /// <summary>He is running over ground somebody may be watching.</summary>
    public bool Dash;

    /// <summary>What he has just told somebody to do.</summary>
    public string? Orderly;

    /// <summary>Turns he still needs to get dressed and find his rifle.</summary>
    public int KitLeft;

    /// <summary>What he looked into and thought nothing of: only something more will make him look again.</summary>
    public readonly Dictionary<int, (double Certainty, Hex Place, int Round)> Dismissed = new();

    /// <summary>Which way he has been looking on his post, since when, and to which side he looked away last.</summary>
    public double LooksTo;
    public int LooksSince;
    public bool OtherSide;

    /// <summary>Which way he means to look at his post in his next turn, and in which round that is.</summary>
    public (double Way, int Round)? Looks;

    /// <summary>The round in which he last shifted his feet.</summary>
    public int Shifted = -1;

    /// <summary>What he has stood and looked at from where he could get no nearer.</summary>
    public (Hex At, int Round)? Stared;

    /// <summary>A fight he heard with nobody telling him anything: where from, and when.</summary>
    public (Hex Place, double Blur, int Round)? Heard;

    public int HeardSince;

    /// <summary>Shooting so near that it can only be them, on the other side of a wall or round the corner.</summary>
    public (Hex Place, int Round)? CloseBy;

    /// <summary>The last round in which he saw one of them or went anywhere: after that he has been sitting there with nothing to look at.</summary>
    public int Busy = -1;

    /// <summary>Where his last turn began.</summary>
    public Hex WasAt;

    /// <summary>Where he is going so as to see them, and where they were thought to be when he picked it.</summary>
    public (Hex Spot, Hex Trouble)? Line;

    /// <summary>What he did about it last round, so that he does something else this time.</summary>
    public Trick Did = Trick.None;
    public int DidRound = -1;
    public bool Asked;
    public bool Told;

    // ---- the men who are to answer him, if he is the officer ----

    /// <summary>The round in which he next calls round.</summary>
    public int CallAt = -1;

    /// <summary>How often running each has not answered.</summary>
    public readonly Dictionary<int, int> Missed = new();

    /// <summary>Whom he sent to look for whom.</summary>
    public readonly Dictionary<int, int> SentFor = new();

    /// <summary>Those who answered last time.</summary>
    public readonly HashSet<int> Answered = new();

    /// <summary>Whom he has been sent to look for, and where he has still to look.</summary>
    public (int Man, List<Hex> Places, int Since)? Seek;

    /// <summary>Since when he has been at the place he is to look at.</summary>
    public int SeekThere = -1;

    public (int Subject, Hex Place, double Blur, int Round)? Trail;
    public Hex? SearchSpot;
    public int SearchSpotSince;
    public int Partner = -1;
}

/// <summary>What a man does at a post when the trouble is somewhere else.</summary>
internal enum Trick
{
    None,
    Cover,
    Ask,
    NearSide,
    OwnFront,
    Listen,
    AllRound,
}

internal enum Job
{
    /// <summary>Stay on his post and fight from it.</summary>
    Hold,

    /// <summary>Run the fight from behind it.</summary>
    Direct,

    /// <summary>Stay with the core whatever happens.</summary>
    GuardCore,

    /// <summary>Get to an alarm panel.</summary>
    Alarm,

    /// <summary>Keep them looking this way.</summary>
    Fix,

    /// <summary>Get round the side with the others, and form up.</summary>
    Flank,

    /// <summary>Go in.</summary>
    Assault,

    /// <summary>Look for them.</summary>
    Search,

    /// <summary>Watch over the one who is looking.</summary>
    Cover,

    /// <summary>Nobody is giving orders: get into the best hole within reach, fight from it, and keep calling.</summary>
    DigIn,

    /// <summary>Get between them and the way out.</summary>
    CutOff,

    /// <summary>Stand somewhere useful and watch.</summary>
    Guard,
}

/// <summary>What the planner wants of one soldier.</summary>
/// <param name="Where">Where to do it.</param>
/// <param name="Trouble">Where the trouble is thought to be, if that is known.</param>
/// <param name="With">The one he is doing it with, or for.</param>
internal sealed record Errand(Job Job, Hex Where, Hex? Trouble, int? With, string Why, bool Heavy = false);
