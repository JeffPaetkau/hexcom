namespace Hexcom.Rules.Grounds;

/// <summary>What it costs to go over the ground, before the soldier's own multiplier, and what the ground refuses.</summary>
public sealed record MovePrices
{
    public static readonly MovePrices Default = new();

    /// <summary>A metre over open ground or a track, or on a deck.</summary>
    public double Metre { get; init; } = 5;

    /// <summary>A metre of paving, indoors included if the ground says so.</summary>
    public double PavedMetre { get; init; } = 4.5;

    /// <summary>Added per metre climbed.</summary>
    public double Up { get; init; } = 10;

    /// <summary>Added per metre descended.</summary>
    public double Down { get; init; } = 3;

    /// <summary>The steepest rise over run that can be walked.</summary>
    public double MaxGrade { get; init; } = 0.7;

    /// <summary>What a crouched stride costs against a walked one.</summary>
    public double Crouched { get; init; } = 1.6;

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
}
