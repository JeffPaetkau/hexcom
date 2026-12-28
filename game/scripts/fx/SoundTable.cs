using System;
using System.Collections.Generic;
using System.Linq;

namespace Hexcom.Game.Fx;

/// <summary>One of the recordings a sound is put together from.</summary>
/// <param name="File">Its takes are <c>File_1</c>, <c>File_2</c> and so on, as many as there are. If there is one in <c>local/</c>, which git does not know, only those there are used.</param>
/// <param name="Gain">Against the rest of the sound, dB.</param>
/// <param name="Wander">How far the pitch strays, as a share.</param>
/// <param name="Vary">How far the level strays, dB either way.</param>
/// <param name="Chance">How often it is there at all.</param>
/// <param name="Late">Seconds after the rest, at least and at most.</param>
internal sealed record Layer(string File, float Gain = 0f, float Wander = 0.05f, float Vary = 1.5f, float Chance = 1f, float Late = 0f, float LateMost = 0f);

/// <summary>How a sound carries.</summary>
/// <param name="Gain">How loud it is ten metres off, dB.</param>
/// <param name="Carry">How quickly it falls with distance: 1 is what air does, less keeps far things audible, more keeps small things small.</param>
/// <param name="Most">How many of it at once.</param>
/// <param name="Loud">It is what hides other sounds, rather than what is hidden.</param>
internal sealed record Row(float Gain, float Carry, int Most, bool Loud, params Layer[] Layers);

/// <summary>What a gun is made of: see <see cref="Sound.Shot"/>.</summary>
/// <param name="Crack">The round itself, or null for what goes no faster than sound.</param>
/// <param name="Answer">How loud the place answers it, against the rest, dB; null if it is too quiet for that.</param>
/// <param name="Carry">How quickly it falls with distance, as in <see cref="Row"/>.</param>
internal sealed record GunRow(float Gain, Layer? Crack, Layer Body, Layer? Works, float? Answer = 0f, float Carry = 0.75f);

/// <summary>All the levels, in one place. Files are made or cut to one loudness each, so what is loud and what is quiet is decided here and nowhere else.</summary>
internal static class SoundTable
{
    public const string Folder = "res://assets/sound/";

    public static readonly Dictionary<Cue, Row> Cues = new()
    {
        [Cue.Reload] = new(-12f, 1.1f, 3, false, new Layer("reload"), new Layer("webbing", -5f, 0.08f, 2f, 1f, 0.25f, 0.5f)),
        [Cue.Cooling] = new(-12f, 1.1f, 3, false, new Layer("reload"), new Layer("webbing", -5f, 0.08f, 2f, 1f, 0.25f, 0.5f)),
        [Cue.DryFire] = new(-14f, 1.2f, 2, false, new Layer("dry_fire")),
        [Cue.CaseDrop] = new(-22f, 1.4f, 5, false, new Layer("case_drop", 0f, 0.10f, 4f)),
        [Cue.GrenadeThrow] = new(-14f, 1.2f, 3, false, new Layer("grenade_throw"), new Layer("webbing", 0f)),
        [Cue.Grenade] = new(3f, 0.6f, 3, true, new Layer("grenade_body", 0f, 0.05f), new Layer("grenade_earth", -9f, 0.08f, 2f, 1f, 0.15f, 0.3f)),
        [Cue.SmokePop] = new(-10f, 1f, 2, false, new Layer("smoke_pop")),
        [Cue.Ricochet] = new(-14f, 0.9f, 2, false, new Layer("ricochet", 0f, 0.12f)),
        [Cue.RoundPassing] = new(-8f, 1f, 3, true, new Layer("round_passing", 0f, 0.06f)),

        [Cue.HitConcrete] = new(-9f, 0.9f, 6, true, new Layer("hit_concrete", 0f, 0.09f, 2.5f)), [Cue.HitMetal] = new(-9f, 0.9f, 6, true, new Layer("hit_metal", 0f, 0.09f, 2.5f)),
        [Cue.HitDirt] = new(-10f, 1f, 6, true, new Layer("hit_dirt", 0f, 0.09f, 2.5f)), [Cue.HitGlass] = new(-11f, 1f, 4, true, new Layer("hit_glass", 0f, 0.08f)),
        [Cue.HitBody] = new(-9f, 1f, 4, true, new Layer("hit_body", 0f, 0.07f), new Layer("webbing", -8f)), [Cue.HitArmour] = new(-9f, 1f, 4, true, new Layer("hit_armour", 0f, 0.07f), new Layer("webbing", -8f)),
        [Cue.HitField] = new(-12f, 1f, 3, true, new Layer("hit_field")), [Cue.HitWood] = new(-10f, 1f, 5, true, new Layer("hit_wood", 0f, 0.09f, 2.5f)),
        [Cue.GlassBreak] = new(0f, 0.9f, 2, true, new Layer("glass_break")),

        [Cue.StepDirt] = new(-19f, 1.2f, 8, false, Step("step_dirt")), [Cue.StepConcrete] = new(-18f, 1.15f, 8, false, Step("step_concrete")), [Cue.StepMetal] = new(-18f, 1.1f, 8, false, Step("step_metal")),
        [Cue.CrouchStep] = new(-23f, 1.3f, 6, false, Step("crouch_step")),
        [Cue.BodyFall] = new(-7f, 1f, 3, false, new Layer("body_fall"), new Layer("webbing", -4f, 0.1f, 2f, 1f, 0f, 0.3f)),
        [Cue.Vault] = new(-15f, 1.1f, 3, false, new Layer("vault"), new Layer("webbing", -3f)), [Cue.Webbing] = new(-24f, 1.3f, 4, false, new Layer("webbing", 0f, 0.1f, 3f)),
        // A hit man does not always cry out, and never before he knows.
        [Cue.Hurt] = new(-12f, 1f, 2, false, new Layer("hurt", 0f, 0.06f, 2.5f, 0.75f, 0.04f, 0.18f)), [Cue.HurtLast] = new(-13f, 1f, 2, false, new Layer("hurt_last", 0f, 0.05f, 2f, 0.7f, 0f, 0.12f)),

        [Cue.Knife] = new(-17f, 1.2f, 2, false, new Layer("knife", 0f, 0.05f)), [Cue.Struggle] = new(-13f, 1.1f, 2, false, new Layer("struggle", 0f, 0.05f)),
        [Cue.Holster] = new(-20f, 1.2f, 2, false, new Layer("holster", 0f, 0.05f)), [Cue.Gasp] = new(-9f, 1f, 1, false, new Layer("gasp", 0f, 0.05f, 1f)),
        [Cue.CallBegun] = new(-10f, 1f, 1, false, new Layer("call_begun", 0f, 0.03f)), [Cue.CallCut] = new(-9f, 1f, 1, false, new Layer("call_cut", 0f, 0.03f)), [Cue.Lever] = new(-9f, 1f, 1, false, new Layer("lever", 0f, 0.05f)),
        [Cue.RollCall] = new(-15f, 1f, 1, false, new Layer("roll_call", 0f, 0.02f)), [Cue.RollCallMissed] = new(-14f, 1f, 1, false, new Layer("roll_call_missed", 0f, 0.02f)), [Cue.GoAndSee] = new(-13f, 1f, 1, false, new Layer("go_and_see", 0f, 0.02f)),
        [Cue.LaidDown] = new(-19f, 1.2f, 2, false, new Layer("laid_down", 0f, 0.06f)),
        [Cue.GasPop] = new(-11f, 1f, 2, false, new Layer("gas_pop", 0f, 0.04f)), [Cue.Cough] = new(-13f, 1f, 4, false, new Layer("cough", 0f, 0.05f, 2f)),

        [Cue.DoorOpen] = new(-9f, 1f, 3, false, new Layer("door_open", 0f, 0.04f)), [Cue.DoorShut] = new(-7f, 1f, 3, false, new Layer("door_shut", 0f, 0.04f)),
        [Cue.AlarmPanel] = new(-11f, 1f, 2, false, new Layer("alarm_panel", 0f, 0f, 0f)),
        [Cue.RadioOurs] = new(-22f, 1f, 1, false, new Layer("radio_key"), new Layer("radio_ours", -9f, 0.05f, 1.5f, 1f, 0.05f, 0.1f)), [Cue.RadioTheirs] = new(-24f, 1f, 2, false, new Layer("radio_key"), new Layer("radio_theirs", -2f, 0.05f, 1.5f, 1f, 0.05f, 0.1f)), [Cue.RadioKey] = new(-20f, 1f, 2, false, new Layer("radio_key")),
        [Cue.Shout] = new(-17f, 0.9f, 2, false, new Layer("shout")), [Cue.DropShip] = new(-1f, 0.6f, 1, true, new Layer("drop_ship", 0f, 0f)), [Cue.DataCore] = new(-11f, 1f, 1, false, new Layer("data_core")),
        [Cue.Sheet] = new(-14f, 0.8f, 1, false, new Layer("sheet", 0f, 0.1f, 4f)), [Cue.ChainLink] = new(-26f, 1f, 2, false, new Layer("chain_link", 0f, 0.1f, 3f)),

        [Cue.Tick] = new(-10f, 0f, 2, false, new Layer("tick", 0f, 0.04f, 1f)),
    };

    /// <summary>A boot, and the man over it: cloth, and what he wears that is stiff, a little late, and not at every step.</summary>
    private static Layer[] Step(string boot) => new[] { new Layer(boot, 0f, 0.09f, 3f), new Layer("webbing", -7f, 0.12f, 4f, 0.75f, 0.02f, 0.16f), new Layer("plates", -11f, 0.12f, 4f, 0.5f, 0.01f, 0.12f) };

    public static readonly Dictionary<Gun, GunRow> Guns = new()
    {
        [Gun.Smg] = new(-4f, null, new Layer("smg_body", 0f, 0.03f, 1f), new Layer("smg_works", -12f)),
        [Gun.Rifle] = new(1.5f, new Layer("rifle_crack", -5f, 0.04f), new Layer("rifle_body", 0f, 0.03f, 1f), new Layer("rifle_works", -13f), -3f),
        [Gun.GuardRifle] = new(0f, new Layer("rifle_crack", -6f, 0.04f), new Layer("guard_body", 0f, 0.03f, 1f), new Layer("guard_works", -12f)),
        [Gun.QuietPistol] = new(-12f, null, new Layer("quiet_pistol", 0f, 0.04f, 1f), null, null, 1.2f),
        [Gun.Marksman] = new(2f, new Layer("marksman_crack", -3f, 0.04f), new Layer("marksman_body", 0f, 0.02f, 1f), new Layer("marksman_works", -14f)),
        [Gun.EnergyCarbine] = new(-1f, new Layer("rifle_crack", -6f, 0.04f), new Layer("rifle_body", 0f, 0.03f, 1f), new Layer("rifle_works", -13f), -3f),
        [Gun.EnergyRifle] = new(1f, new Layer("marksman_crack", -5f, 0.04f), new Layer("guard_body", 0f, 0.03f, 1f), new Layer("guard_works", -12f)),
    };

    /// <summary>
    /// What it is that lands, how loud at three metres a second, and how much of that is the ground's; and what each ground says to it. Two files at once, so that a
    /// body falling by itself is heard as it falls, however it does.
    /// </summary>
    public static readonly Dictionary<Part, (float Gain, float Ground, Layer Layer)> Lands = new()
    {
        [Part.Knees] = (-18f, -3f, new("land_knees", 0f, 0.07f, 2f)), [Part.Trunk] = (-13f, 0f, new("land_trunk", 0f, 0.06f, 1.5f)),
        [Part.Limb] = (-21f, -5f, new("land_limb", 0f, 0.1f, 2.5f)), [Part.Gun] = (-18f, -4f, new("land_gun", 0f, 0.06f, 2f)),
    };
    public static readonly Layer UnderEarth = new("under_earth", -4f, 0.08f, 2f), UnderConcrete = new("under_concrete", -5f, 0.08f, 2f), UnderSteel = new("under_steel", -2f, 0.07f, 2f);

    // What is close to an ear: for whoever sees with him. The bed outside lies at about -38; what he does himself stays about it or under it, but for a hard run.
    public static readonly Layer BreathIn = new("breath_in", -20f, 0.05f, 2.5f), BreathOut = new("breath_out", -18f, 0.05f, 2.5f),
        PantIn = new("pant_in", -15f, 0.05f, 2f), PantOut = new("pant_out", -13f, 0.05f, 2f), BreathHurt = new("breath_hurt", -12f, 0.05f, 2f);
    public static readonly Layer Cloth = new("webbing", -15f, 0.12f, 3f), Stiff = new("plates", -23f, 0.12f, 4f), Handling = new("handling", -17f, 0.07f, 3f), Stock = new("stock", -14f, 0.06f, 2f);
    public static readonly Layer TreadDirt = new("step_dirt", -22f, 0.09f, 2.5f), TreadConcrete = new("step_concrete", -23f, 0.09f, 2.5f), TreadMetal = new("step_metal", -22f, 0.09f, 2.5f),
        TreadLow = new("crouch_step", -20f, 0.09f, 2.5f);

    /// <summary>How loud at the least it is what he heard by the rules, dB: some eight above the wind, which steps back for it besides.</summary>
    public const float HeardLeast = -9f;
    public const string RoomTone = "room_tone";
    public const float RoomToneGain = -31f;

    // What the place answers a shot with.
    public static readonly Layer Yard = new("tail_yard", -5f, 0.06f), Open = new("tail_open", -4f, 0.06f), Room = new("tail_room", -3f, 0.05f), Slap = new("slap", -7f, 0.08f, 2f), Far = new("shot_far", 1f, 0.05f), FarBlast = new("grenade_far", 4f, 0.06f);

    public static readonly Dictionary<Loop, (string File, float Gain, float Carry)> Loops = new()
    {
        [Loop.Wind] = ("wind", -28f, 0f), [Loop.Grass] = ("grass", -22f, 0f), [Loop.Generator] = ("generator", -24f, 0.95f), [Loop.AlarmSiren] = ("alarm_siren", -10f, 0.5f),
        [Loop.FieldHum] = ("field_hum", -26f, 1.4f), [Loop.DropShipIdle] = ("drop_ship_idle", -8f, 0.7f),
    };

    public const string Bed = "fight_bed";
    public const float BedGain = -8f;

    public static IEnumerable<string> Files => Cues.Values.SelectMany(r => r.Layers)
        .Concat(Guns.Values.SelectMany(g => new[] { g.Crack, g.Body, g.Works }.OfType<Layer>())).Concat(Lands.Values.Select(l => l.Layer)).Concat(new[] { UnderEarth, UnderConcrete, UnderSteel, Yard, Open, Room, Slap, Far, FarBlast, BreathIn, BreathOut, PantIn, PantOut, BreathHurt, Handling, Stock }).Select(l => l.File).Concat(new[] { RoomTone, "grass" }).Distinct();
}
