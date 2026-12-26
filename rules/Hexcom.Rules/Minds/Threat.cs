using System;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Minds;

/// <summary>
/// An opponent as one soldier believes in him: where, how surely, and how much to count him. Never where he really is.
/// </summary>
/// <param name="Credence">0 to 1: how much of what he could do, or have done to him, to count.</param>
/// <param name="Fresh">Seen, felt or heard of within the last round.</param>
/// <param name="Shootable">In this soldier's own view and plain enough to fire at.</param>
internal readonly record struct Threat(int Id, Hex At, double Blur, Stance Stance, double Credence, bool Fresh, bool Shootable, double Certainty, double? Heading)
{
    /// <summary>He is up and about as far as anybody knows, and would put his head round a corner to look or to shoot.</summary>
    public bool Awake { get; init; } = true;

    /// <summary>He looks toward a place, so that his head shows there if he is beside a corner.</summary>
    public bool LooksAt(Hex place) => Awake && Heading is { } heading && Bearing.Of(At, place) is { } toward && Bearing.Apart(heading, toward) <= RuleBook.Default.Noticing.FrontArc / 2 + 0.01;

    /// <summary>A stale marker is worth less every round, and a blurred one less than a sharp one.</summary>
    public static Threat From(Contact c)
    {
        var sure = Math.Clamp(c.Certainty / 80.0, 0.1, 1);
        var age = c.InView ? 1.0 : Math.Pow(0.72, c.RoundsOld);
        var sharp = 1.0 / (1.0 + c.Blur / 14.0);
        return new Threat(c.Subject, c.Place, c.Blur, c.Stance, c.InView ? 1 : sure * age * sharp, c.InView || c.RoundsOld <= 1,
            c.InView && c.Rung >= Rung.Alerted, c.Certainty, c.Heading) { Awake = Battle.WouldLean(c) };
    }
}
