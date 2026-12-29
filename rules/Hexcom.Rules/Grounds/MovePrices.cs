namespace Hexcom.Rules.Grounds;

/// <summary>What it costs to go over the ground, before the soldier's own multiplier, and what the ground refuses.</summary>
public sealed record MovePrices
{
    public static readonly MovePrices Default = new();

    /// <summary>A metre over open ground or a track, or on a deck, before the pace: <see cref="Run"/>, <see cref="Walk"/> or <see cref="Crouched"/> times this.</summary>
    public double Metre { get; init; } = 5;

    /// <summary>A metre of paving, indoors included if the ground says so.</summary>
    public double PavedMetre { get; init; } = 4.5;

    /// <summary>Added per metre climbed.</summary>
    public double Up { get; init; } = 10;

    /// <summary>Added per metre descended.</summary>
    public double Down { get; init; } = 3;

    /// <summary>The steepest rise over run that can be walked.</summary>
    public double MaxGrade { get; init; } = 0.7;

    /// <summary>Times the price of the ground at a run: 6 points a metre.</summary>
    public double Run { get; init; } = 1.2;

    /// <summary>At a walk: 6.5 points a metre.</summary>
    public double Walk { get; init; } = 1.3;

    /// <summary>Crouched: 9 points a metre.</summary>
    public double Crouched { get; init; } = 1.8;

    public double At(Battles.Gait gait) => gait switch { Battles.Gait.Run => Run, Battles.Gait.Crouched => Crouched, _ => Walk };

    /// <summary>What everybody pays for every metre against the prices here, before his own rates. 1.15 was tried against running through, together with the longer work at the core: the careful bot then won 59 of 160 instead of 90. Not tried alone.</summary>
    public double Stride { get; init; } = 1;

    /// <summary>What a stride costs whoever carries the core against anybody else. On trial: 1 is no heavier than nothing.</summary>
    public double Carrying { get; init; } = 1;

    /// <summary>Things no higher than this are stepped over without a thought.</summary>
    public double StepOver { get; init; } = 0.35;

    /// <summary>The tallest thing that can be vaulted, metres.</summary>
    public double VaultHeight { get; init; } = 1.25;

    /// <summary>Added for a vault, and again for each metre of its height.</summary>
    public double Vault { get; init; } = 6;

    public double VaultPerMetre { get; init; } = 8;

    /// <summary>A metre of ladder.</summary>
    public double LadderMetre { get; init; } = 8;

    /// <summary>How near a soldier's middle may be to something tall.</summary>
    public double Clearance { get; init; } = 0.3;

    /// <summary>How near he may be to something low.</summary>
    public double LowClearance { get; init; } = 0.2;

    /// <summary>What he keeps between his middle and a tall thing while going between two hexes.</summary>
    public double Squeeze { get; init; } = 0.2;

    /// <summary>Nearer than this to the middle of a man who stands there, somebody walking by has to squeeze past him.</summary>
    public double Shoulders { get; init; } = 0.55;

    /// <summary>How near the middles of two may come while one gets by the other side-on.</summary>
    public double Near { get; init; } = 0.37;

    /// <summary>The same for somebody standing who leans over a friend on one knee.</summary>
    public double NearLow { get; init; } = 0.3;

    /// <summary>How far a friend goes out of his place, at most, to let somebody by. More than to the wall is for a doorway.</summary>
    public double MakesRoom { get; init; } = 0.75;

    /// <summary>Degrees somebody walked by hand may turn for nothing with every metre he goes, as a step to the next hex lets him; as many may be saved up. More has the price of turning.</summary>
    public double TurnsPerMetre { get; init; } = 180;

    /// <summary>Added for squeezing past a friend.</summary>
    public double PastFriend { get; init; } = 4;

    /// <summary>How much longer a way round a friend may be before he is squeezed past instead: about two hexes.</summary>
    public double RoundFriend { get; init; } = 10;

    /// <summary>Nearer than this to the middle of somebody fallen, a step goes over him.</summary>
    public double OverFallen { get; init; } = 0.4;

    /// <summary>How much longer a way round somebody fallen may be before he is stepped over.</summary>
    public double RoundFallen { get; init; } = 5;
}
