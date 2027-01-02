using System;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

/// <summary>How sure somebody is of an opponent: the rungs the certainty climbs.</summary>
public enum Rung
{
    /// <summary>Nothing worth a marker.</summary>
    Unaware,

    /// <summary>25: something moved, or made a noise.</summary>
    Suspicious,

    /// <summary>50: somebody is there; go and look.</summary>
    Searching,

    /// <summary>75: an enemy, plainly. From here he is drawn, and can be shot at while in view.</summary>
    Alerted,

    /// <summary>100: knows him inside out.</summary>
    Engaged,
}

public enum LearnedBy
{
    Sight,
    Sound,

    /// <summary>A muzzle flash or a beam.</summary>
    Flash,
    BeingShot,

    /// <summary>Somebody passed it on.</summary>
    Told,

    /// <summary>He found one of his own lying there.</summary>
    Body,

    /// <summary>Something was not as he left it: a door standing open, a broken window, the lights out.</summary>
    Sign,
}

/// <summary>What one soldier holds about one opponent. Immutable: ask again after anything happens.</summary>
/// <param name="Observer">Whose contact this is. For a whole side's contact, whoever knows most.</param>
/// <param name="Subject">The opponent's id. A view may use it as a key; show his name only when <see cref="Identified"/>.</param>
/// <param name="Certainty">0 up; the rungs are at 25, 50, 75 and 100.</param>
/// <param name="Place">Where he was last known to be.</param>
/// <param name="Blur">How far out that may be, metres. 0 when he was seen and made out.</param>
/// <param name="Stance">How he held himself when last made out. Standing if <see cref="StanceKnown"/> is false: he is only taken to be.</param>
/// <param name="Heading">Which way he was facing when last made out. Null when nobody could tell, as with something that only moved.</param>
/// <param name="RoundsOld">Rounds since anything confirmed it.</param>
/// <param name="InView">Seen at this moment. A side's contact is in view if any of its soldiers has him in view.</param>
/// <param name="Mind">What can be told about his state of mind.</param>
public sealed record Contact(
    int Observer,
    int Subject,
    double Certainty,
    Rung Rung,
    Hex Place,
    double Blur,
    Stance Stance,
    double? Heading,
    LearnedBy How,
    int RoundsOld,
    bool InView,
    MindReading Mind)
{
    public bool Identified => Mind.Role is not null;

    /// <summary>When anything last confirmed it, by the battle's clock: of two soldiers' contacts, this tells whose place is the later.</summary>
    public int At { get; init; }

    /// <summary>
    /// What came between, if one of ours had him in view and lost him, and nothing has been learned of him since: "behind the freight pod", "in the
    /// smoke", "too far off", "he looked away". Null when he is in view, was never lost, or it cannot be said.
    /// </summary>
    public string? Lost { get; init; }

    /// <summary>Whether <see cref="Stance"/> is what somebody saw, when he was last known of.</summary>
    public bool StanceKnown { get; init; }

    /// <summary>
    /// Nobody can say which way he is looking: he was never made out, or has been out of sight for a round and may have turned since. Then he may be
    /// watching any place he has a line to.
    /// </summary>
    public bool MayHaveTurned => Heading is null || RoundsOld >= 1;

    /// <summary>He was alerted when last seen, so he puts his head out past a corner he is right beside.</summary>
    internal bool Leans { get; init; }
}

/// <summary>
/// What is known of an opponent's mind. Each part is null until the contact is good enough: suspicious gives only a shape, searching who
/// he is, alerted what he is doing, engaged and in view whether he has noticed anyone and where he thinks they are.
/// </summary>
/// <param name="Noticed">How sure he is of the one he is surest of. Null: cannot tell. <see cref="Rung.Unaware"/>: he has no idea.</param>
/// <param name="ThinksOf">Whom he is after, of the reading side.</param>
/// <param name="ThinksAt">Where he thinks that one is.</param>
public sealed record MindReading(
    Role? Role = null,
    string? Name = null,
    Activity? Activity = null,
    Alertness? Alertness = null,
    Rung? Noticed = null,
    int? ThinksOf = null,
    Hex? ThinksAt = null)
{
    /// <summary>Unaware, suspicious or alerted. Null: cannot tell.</summary>
    public Awareness? Awareness => Alertness is { } awake ? Of(awake) : null;

    /// <summary>He has been suspicious once and found nothing, and notices from further off than the others.</summary>
    public bool? Warier { get; init; }

    internal static Awareness Of(Alertness awake) => awake switch
    {
        Battles.Alertness.Combat => Battles.Awareness.Alerted, Battles.Alertness.Alert => Battles.Awareness.Suspicious, _ => Battles.Awareness.Unaware,
    };

    public static readonly MindReading Nothing = new();
}
