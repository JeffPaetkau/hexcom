using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace Hexcom.Game.Motion;

/// <summary>Which bones play which part. The defaults are MPFB's default rig, which Sgt. Morgan is built on; another rig brings its own names.</summary>
public sealed record Rig
{
    public string Root { get; init; } = "root";

    /// <summary>Pelvis to chest, lowest first. The last carries the shoulders and the weapon rides on it.</summary>
    public string[] Spine { get; init; } = ["spine05", "spine04", "spine03", "spine02", "spine01"];

    /// <summary>Chest to skull, and how much of a look has been covered once each is reached.</summary>
    public string[] Neck { get; init; } = ["neck01", "neck02", "neck03", "head"];
    public float[] NeckCovered { get; init; } = [0.12f, 0.29f, 0.50f, 1f];

    /// <summary>Per side, right then left: hip, knee, ankle; collar bone, shoulder, elbow, wrist; the eye; the fingers' first joints, index to little.</summary>
    public string[][] Legs { get; init; } = [["upperleg01.R", "lowerleg01.R", "foot.R"], ["upperleg01.L", "lowerleg01.L", "foot.L"]];
    public string[][] Arms { get; init; } = [["clavicle.R", "upperarm01.R", "lowerarm01.R", "wrist.R"], ["clavicle.L", "upperarm01.L", "lowerarm01.L", "wrist.L"]];
    public string[] Eyes { get; init; } = ["eye.R", "eye.L"];
    public string[][] Fingers { get; init; } =
        [["finger2-1.R", "finger3-1.R", "finger4-1.R", "finger5-1.R"], ["finger2-1.L", "finger3-1.L", "finger4-1.L", "finger5-1.L"]];

    /// <summary>The palm's frame in each hand, right then left (scripts/stages/sockets.json).</summary>
    public string[] Palms { get; init; } = ["socket.hand_R", "socket.hand_L"];

    /// <summary>Degrees each wrist, right then left, would rather be straighter sideways than the base pose has it: his right is near its limit there.</summary>
    public float[] WristEase { get; init; } = [2f, 0f];

    /// <summary>The sole under each ankle, metres: how far down it is, and how far ahead the ball, behind the heel and aside the outer edge are.</summary>
    public float SoleBelowAnkle { get; init; } = 0.107f;
    public float BallAhead { get; init; } = 0.13f;
    public float HeelBehind { get; init; } = 0.07f;
    public float EdgeAside { get; init; } = 0.045f;
}

/// <summary>A way of resting on the feet where they are: one leg nearly straight with the weight, the hips dropped on the other side.</summary>
public sealed record Lean
{
    public string Name { get; init; } = "";
    public float Chance { get; init; } = 1f;

    /// <summary>The leg with the weight: 1 right, 0 left, 0.5 both.</summary>
    public float Leg { get; init; } = 1f;

    /// <summary>Share of the way between the feet that the hips move from the base pose, + to his right; and how far they wander from there.</summary>
    public float Load { get; init; }
    public float Spread { get; init; } = 0.04f;
    public float Knee { get; init; } = 6f;

    /// <summary>Degrees the hips tilt, + left side up, and turn, + to his left.</summary>
    public float Drop { get; init; }
    public float Turn { get; init; }
}

/// <summary>Where the feet stand, away from the base pose: millimetres to his left, millimetres forward, degrees turned to his left.</summary>
public sealed record Footing
{
    public string Name { get; init; } = "";
    public float Chance { get; init; } = 1f;
    public float[] RightFoot { get; init; } = [0, 0, 0];
    public float[] LeftFoot { get; init; } = [0, 0, 0];
}

/// <summary>Somewhere he looks, in degrees from where the base pose looks.</summary>
public sealed record Sight
{
    public string Name { get; init; } = "";
    public float Chance { get; init; } = 1f;
    public float Left { get; init; }
    public float Up { get; init; }

    /// <summary>How far each look lands from there, either way.</summary>
    public float Scatter { get; init; } = 4f;
    public float[] Hold { get; init; } = [1.5f, 4f];

    /// <summary>Look at the camera rather than at an angle.</summary>
    public bool Camera { get; init; }
}

/// <summary>
/// Every number of a man standing still, in millimetres, degrees and seconds. The defaults come from measurements
/// (art/characters/sgt_morgan/scripts/anim/stand_stats.json, block "design"); a .json beside the model overrides any of them.
/// </summary>
public sealed record StandingTuning
{
    public Rig Rig { get; init; } = new();
    public SwayTuning Sway { get; init; } = new();
    public WeightTuning Weight { get; init; } = new();
    public BreathTuning Breath { get; init; } = new();
    public LookTuning Look { get; init; } = new();
    public HoldTuning Hold { get; init; } = new();
    public FaceTuning Face { get; init; } = new();

    /// <summary>What happens first, at set times, so the first minute shows the man; chance takes over after the last of them.</summary>
    public Cue[] Opening { get; init; } = [];

    public static StandingTuning Load(string path)
    {
        if (!FileAccess.FileExists(path)) return new StandingTuning();
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        return JsonSerializer.Deserialize<StandingTuning>(FileAccess.GetFileAsString(path), options) ?? new StandingTuning();
    }
}

/// <summary>Quiet standing: the whole body rocks on the ankles, with a little independent life at each level above.</summary>
public sealed record SwayTuning
{
    public float Amount { get; init; } = 1f;

    /// <summary>Hips, rms over a minute: to his left, up, forward.</summary>
    public float[] HipsMm { get; init; } = [2.9f, 0.23f, 5.5f];

    /// <summary>Degrees rms: pitch, yaw, roll.</summary>
    public float[] HipsDeg { get; init; } = [0.25f, 0.33f, 0.10f];
    public float[] ChestDeg { get; init; } = [0.47f, 0.27f, 0.21f];
    public float[] HeadDeg { get; init; } = [0.45f, 0.40f, 0.33f];
}

public sealed record WeightTuning
{
    public float Amount { get; init; } = 1f;

    /// <summary>Mean seconds between small shifts, swaps of leg, steps, resettlings of the trunk, and fidgets of the resting foot.</summary>
    public float ShiftEvery { get; init; } = 30f;
    public float LeanEvery { get; init; } = 48f;
    public float StepEvery { get; init; } = 130f;
    public float SettleEvery { get; init; } = 28f;
    public float FidgetEvery { get; init; } = 75f;

    /// <summary>Seconds a shift takes, start to finish (minimum jerk; the middle 80 % is about half of it). Long ones take a little longer.</summary>
    public float[] ShiftSeconds { get; init; } = [1.3f, 2.1f];
    public float LeastShift { get; init; } = 0.05f;

    /// <summary>Share of a shift by which he goes too far before he settles.</summary>
    public float Overshoot { get; init; } = 0.06f;

    /// <summary>Chance that a swap of leg ends in a deep breath.</summary>
    public float SighAfter { get; init; } = 0.35f;

    /// <summary>How much of the hips' tilt the shoulders answer the other way.</summary>
    public float ShoulderAnswer { get; init; } = 0.85f;

    /// <summary>How much of a shift the trunk leans back against while it runs, so the head stays nearly still over travelling hips.</summary>
    public float HeadStays { get; init; } = 0.8f;

    /// <summary>The most the trunk leans for that, degrees.</summary>
    public float MostLean { get; init; } = 6f;

    /// <summary>The bend of a leg with the weight on it, and the bend no leg goes below, degrees.</summary>
    public float Knee { get; init; } = 6f;
    public float StraightestKnee { get; init; } = 5f;

    /// <summary>The load at which the right foot, or the left, is light enough to move.</summary>
    public float RightFreeAt { get; init; } = 0.36f;
    public float LeftFreeAt { get; init; } = 0.72f;
    public float StepSeconds { get; init; } = 0.75f;
    public float StepLiftMm { get; init; } = 9f;
    public float StepPeel { get; init; } = 4.5f;

    /// <summary>These belong to one man and one pose, so they come from his file (scripts/anim/find_stances.py finds them).</summary>
    public Lean[] Leans { get; init; } = [];
    public Footing[] Footings { get; init; } = [];
}

public sealed record BreathTuning
{
    public float Amount { get; init; } = 1f;
    public float PerMinute { get; init; } = 14.5f;
    public float PeriodSpread { get; init; } = 0.12f;
    public float DepthSpread { get; init; } = 0.22f;
    public float InShare { get; init; } = 0.43f;
    public float SighsPerHour { get; init; } = 14f;

    /// <summary>
    /// What a full breath does: degrees the chest lifts, degrees the collar bones rise. At rest these are 0.2 and 0.25 (shoulders up 0.9 mm);
    /// a man in thirty kilos of kit breathes deeper, and at the reference's distance a millimetre is under a pixel.
    /// </summary>
    public float ChestLift { get; init; } = 0.75f;
    public float ShoulderLift { get; init; } = 0.95f;

    /// <summary>Degrees the shoulders sink below where they were after a deep breath, for some seconds.</summary>
    public float ShoulderSink { get; init; } = 1.3f;
}

public sealed record LookTuning
{
    public float Amount { get; init; } = 1f;

    /// <summary>Mean seconds on the default look before a glance elsewhere.</summary>
    public float GlanceEvery { get; init; } = 15f;

    /// <summary>Degrees the eyes wander within a look, and the median seconds they rest on each point.</summary>
    public float[] Scan { get; init; } = [4.5f, 1.4f];
    public float RestSeconds { get; init; } = 1.1f;

    /// <summary>Share of a look the head takes; shares the chest and hips take. The eyes do the rest, to their limit.</summary>
    public float HeadShare { get; init; } = 0.72f;
    public float ScanHeadShare { get; init; } = 0.22f;
    public float ChestShare { get; init; } = 0.14f;
    public float HipShare { get; init; } = 0.05f;
    public float EyeLimit { get; init; } = 28f;

    /// <summary>Mean seconds between easings of the neck, and degrees the head tips over.</summary>
    public float TipEvery { get; init; } = 160f;
    public float Tip { get; init; } = 9f;

    /// <summary>What there is to glance at, away from the base pose's own look; from the man's file, like the stances.</summary>
    public Sight[] Sights { get; init; } =
    [
        new() { Name = "left", Left = 20f },
        new() { Name = "right", Left = -20f },
    ];
}

public sealed record HoldTuning
{
    public float Amount { get; init; } = 1f;

    /// <summary>The weapon against the chest, rms over a minute: millimetres to his left, up, forward; degrees pitch, yaw, roll.</summary>
    public float[] DriftMm { get; init; } = [1.6f, 1.8f, 1.6f];
    public float[] DriftDeg { get; init; } = [0.50f, 0.40f, 0.38f];

    /// <summary>How much of the chest's turn the weapon takes; the rest is given in the arms.</summary>
    public float RidesChest { get; init; } = 0.92f;
    public float ElbowDrift { get; init; } = 1.1f;

    /// <summary>Seconds the weapon trails the chest by.</summary>
    public float Trails { get; init; } = 0.1f;

    public float ResettleEvery { get; init; } = 110f;
    public float ResettleLiftMm { get; init; } = 16f;
    public float ResettleRangeMm { get; init; } = 7f;
    public float FingersEvery { get; init; } = 17f;
    public float FingerLift { get; init; } = 13f;
}

public sealed record FaceTuning
{
    public float Amount { get; init; } = 1f;
    public float BlinksPerMinute { get; init; } = 13f;

    /// <summary>The resting face: key and weight. Each drifts by about half its weight.</summary>
    public Dictionary<string, float> Resting { get; init; } = new() { ["squint"] = 0.14f, ["brow_down"] = 0.05f, ["press"] = 0.05f, ["frown"] = 0.03f };
}
