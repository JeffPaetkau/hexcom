using System;
using System.Collections.Generic;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

/// <summary>Every number that is balance and not geometry, in one place.</summary>
public sealed record RuleBook
{
    public static readonly RuleBook Default = new();

    public MovePrices Moving { get; init; } = MovePrices.Default;

    public TurnRules Turns { get; init; } = new();

    public PriceList Prices { get; init; } = new();

    public NoticeRules Noticing { get; init; } = new();

    public NoiseRules Noise { get; init; } = new();

    public TalkRules Talk { get; init; } = new();

    public ShootingRules Shooting { get; init; } = new();

    public ReactionRules Reactions { get; init; } = new();

    public GrenadeRules Grenades { get; init; } = new();

    public SmokeRules Smoke { get; init; } = new();

    public QuietRules Quiet { get; init; } = new();

    public MissionRules Mission { get; init; } = new();
    public PaceRules Paces { get; init; } = new();
}

/// <summary>What running costs besides points. What a metre costs is in <see cref="Grounds.MovePrices"/>, how far he is heard in <see cref="NoiseRules"/>.</summary>
public sealed record PaceRules
{
    /// <summary>Taken off the chance of his next shot in the turn he has run in: as much as for a second shot.</summary>
    public double OutOfBreath { get; init; } = 0.2;

    /// <summary>How much of what he would notice to his sides he notices while he runs.</summary>
    public double SidesWhileRunning { get; init; } = 0.35;

    /// <summary>Metres he can run in a turn, over a gap or a street, without paying for it in the next.</summary>
    public double LongRun { get; init; } = 12;

    /// <summary>Points fewer that he has in his next turn after a longer run than that.</summary>
    public int LongRunCosts { get; init; } = 20;

    /// <summary>The share of his bank he keeps at the end of a turn he has run in.</summary>
    public double BankAfterRun { get; init; } = 0.5;
}

public sealed record TurnRules
{
    /// <summary>The luck in a round's order: up to this much on top of a soldier's initiative.</summary>
    public int Luck { get; init; } = 6;

    /// <summary>The share of unspent points kept for acting out of turn.</summary>
    public double BankShare { get; init; } = 0.7;

    /// <summary>A bank smaller than this is not kept at all.</summary>
    public int BankFloor { get; init; } = 10;

    /// <summary>What everybody has banked before the first round.</summary>
    public int OpeningBank { get; init; } = 35;

    /// <summary>
    /// The squad's turn order has everybody in it who is up, those it has not found as strangers, and whoever falls leaves it at once, seen or not.
    /// The one place where the squad is told more than it knows.
    /// </summary>
    public bool EveryEnemyInOrder { get; init; } = true;

    public int Banked(int left)
    {
        var kept = (int)(left * BankShare);
        return kept >= BankFloor ? kept : 0;
    }
}

/// <summary>What things cost, before a soldier's own multipliers.</summary>
public sealed record PriceList
{
    public double TurnPerSixth { get; init; } = 4;
    public double Stance { get; init; } = 8;

    /// <summary>Leaning out, each time.</summary>
    public double Lean { get; init; } = 3;
    public double Door { get; init; } = 8;
    public double KickDoor { get; init; } = 35;

    /// <summary>To open a door a crack and look through. To open it the rest of the way costs what is left of <see cref="Door"/>, and to shut it again as much.</summary>
    public double Crack { get; init; } = 6;

    /// <summary>To pull a door shut after something thrown in, all in one movement: half of what it is by itself.</summary>
    public double PullShut { get; init; } = 4;

    public double Overwatch { get; init; } = 5;
    public double ArmAmbush { get; init; } = 10;
    public double Signal { get; init; } = 2;
    /// <summary>
    /// The work of freeing the core from its stand, all told: over as many turns and by as many hands as it takes, and what is done stays done. 95 was tried
    /// so that running in and out would not pay, and cost the careful as much as the runner (docs/design.md, Running), so it is what it was.
    /// </summary>
    public double TakeCore { get; init; } = 20;

    /// <summary>
    /// The most of that work that can be done in one round, by all of them together: its locks let go one after the other. Without it four who run in
    /// have it out in the round they arrive, with the points each has left. 0 for no such limit.
    /// </summary>
    public double CoreARound { get; init; }

    public double PickUpCore { get; init; } = 8;
    public double RaiseAlarm { get; init; } = 20;
    public double CutAlarm { get; init; } = 25;
    public double CutPower { get; init; } = 25;
    public double Shout { get; init; } = 5;
    public double Radio { get; init; } = 8;
    public double Leave { get; init; } = 5;
}

/// <summary>What a look is worth, and what is made of it.</summary>
public sealed record NoticeRules
{
    public double Suspicious { get; init; } = 25;
    public double Searching { get; init; } = 50;
    public double Alerted { get; init; } = 75;
    public double Engaged { get; init; } = 100;
    public double Ceiling { get; init; } = 130;

    /// <summary>
    /// Certainty a relaxed man gains each tick about somebody walking upright in the open, straight ahead at <see cref="ReferenceMetres"/>.
    /// Everything else is a multiplier on it. At 0.4 he is suspicious after twelve or thirteen metres' walk.
    /// </summary>
    public double Rate { get; init; } = 0.4;

    public double ReferenceMetres { get; init; } = 30;

    /// <summary>How steeply a look loses its worth with distance.</summary>
    public double DistancePower { get; init; } = 1.7;

    /// <summary>Beyond this nobody is made out at all.</summary>
    public double FarthestMetres { get; init; } = 120;

    /// <summary>Less of a man than this showing is nothing to see.</summary>
    public double LeastExposure { get; init; } = 0.05;

    public double FrontArc { get; init; } = 120;
    public double SideArc { get; init; } = 200;

    /// <summary>
    /// Whether somebody awake looks about him, or sees only the way his feet point, as it was until 27 December 2026. Everything down to
    /// <see cref="BehindRate"/> hangs on it.
    /// </summary>
    public bool TurnsHead { get; init; } = true;

    /// <summary>
    /// What somebody alert or fighting takes in without moving his feet: he turns his head. A man he has once made out he keeps in view beyond that
    /// too, for as long as there is a line to him.
    /// </summary>
    public double AwakeArc { get; init; } = 240;

    /// <summary>
    /// Nearer than this, and with this much of him showing, a man is in the open, and whoever is awake makes him out quickly: at least so much
    /// certainty a tick within <see cref="AwakeArc"/>. Behind his back he gets no more than that something moves.
    /// </summary>
    public double OpenMetres { get; init; } = 40;

    public double OpenExposure { get; init; } = 0.5;
    public double OpenRate { get; init; } = 3;
    public double BehindRate { get; init; } = 1;
    public double SideShare { get; init; } = 0.45;
    public double RearShare { get; init; } = 0.02;

    /// <summary>How near a place must be, metres, for a look at it to say by itself that nobody is there.</summary>
    public double PlainlyEmpty { get; init; } = 14;

    /// <summary>
    /// Behind him, further off than this he notices nothing at all. Nearer, somebody alert knows of a man all round him as well as from the corner of
    /// his eye: he hears him move and looks over his shoulder. Somebody at his ease does not, so that he can still be crept up on.
    /// </summary>
    public double RearMetres { get; init; } = 4;

    public double Relaxed { get; init; } = 1;
    public double Wary { get; init; } = 2.5;
    public double Alert { get; init; } = 8;
    public double Combat { get; init; } = 40;

    /// <summary>
    /// Straight in front and nearer than this, even a man half asleep takes in at once what he is looking at. Otherwise somebody relaxed who had
    /// no idea of an opponent gets no further than searching for him before the turn is over: it takes a moment to believe one's eyes.
    /// </summary>
    public double UnmissableMetres { get; init; } = 6;

    /// <summary>What a look out of a lit room into the night is worth, beyond <see cref="LitRoomMetres"/>.</summary>
    public double LitRoom { get; init; } = 0.5;

    public double LitRoomMetres { get; init; } = 8;

    /// <summary>
    /// How near somebody must be, and how much of him must show, to be made out at once by a man who is looking straight at him while a mate who has
    /// him in view says where. An ordinary fighting distance and a fair part of the man: far off, or behind a sill, he has to be found.
    /// </summary>
    public double PointedOutMetres { get; init; } = 40;

    /// <summary>
    /// How far out the place may be of something that moved and was not made out: so much for each metre off, from about one hex to about two. Nothing
    /// is said then of how he stands or which way he faces.
    /// </summary>
    public double GlimpseBlur(double metres) => Math.Clamp(metres * GlimpsePerMetre, GlimpseLeast, GlimpseMost);

    public double GlimpsePerMetre { get; init; } = 0.05;
    public double GlimpseLeast { get; init; } = 1.2;
    public double GlimpseMost { get; init; } = 2.2;

    public double PointedOutExposure { get; init; } = 0.4;

    public double RunningUpright { get; init; } = 1;

    /// <summary>Slower than a run, so that he may go as far before he is noticed as somebody who runs.</summary>
    public double WalkingUpright { get; init; } = 0.75;
    public double WalkingCrouched { get; init; } = 0.35;
    public double StillUpright { get; init; } = 0.5;
    public double StillCrouched { get; init; } = 0.2;

    /// <summary>Extra worth of a look down an arc somebody is holding.</summary>
    public double HeldArc { get; init; } = 1.5;

    /// <summary>The least time a look round at the end of a turn is worth; unspent points are worth more.</summary>
    public int LeastLook { get; init; } = 25;

    /// <summary>Certainty lost each of his turns in which nothing confirmed it.</summary>
    public double Fades { get; init; } = 12;

    /// <summary>Rounds of quiet before combat cools to alert.</summary>
    public int CombatCools { get; init; } = 2;

    /// <summary>Rounds of quiet before alert cools to wary, and wary to relaxed for those who were never sure.</summary>
    public int AlertCools { get; init; } = 5;

    /// <summary>How far off it can be told whether a door is open or a window whole.</summary>
    public double OpeningMetres { get; init; } = 60;

    /// <summary>The same for a door between two rooms: from further off, through a window, it is nobody's business.</summary>
    public double InnerOpeningMetres { get; init; } = 15;

    /// <summary>How near somebody must be, and looking that way, to see that a door stands a crack open.</summary>
    public double CrackMetres { get; init; } = 6;

    /// <summary>Certainty that somebody has been by, from a door that should be shut or a pane that should be whole.</summary>
    public double SignWorth { get; init; } = 35;

    /// <summary>How far behind a door somebody must have seen for its room to have been looked into.</summary>
    public double BeyondDoor { get; init; } = 2;

    /// <summary>How far a dead friend is recognised.</summary>
    public double BodyMetres { get; init; } = 35;

    /// <summary>How near a friend must be to know that a man went down whom he could not see.</summary>
    public double FallMetres { get; init; } = 13;

    public Rung RungOf(double certainty)
        => certainty >= Engaged ? Rung.Engaged
            : certainty >= Alerted ? Rung.Alerted
            : certainty >= Searching ? Rung.Searching
            : certainty >= Suspicious ? Rung.Suspicious
            : Rung.Unaware;

    public double Threshold(Rung rung) => rung switch
    {
        Rung.Suspicious => Suspicious,
        Rung.Searching => Searching,
        Rung.Alerted => Alerted,
        Rung.Engaged => Engaged,
        _ => 0,
    };

    public double Of(Alertness alertness) => alertness switch
    {
        Alertness.Relaxed => Relaxed,
        Alertness.Wary => Wary,
        Alertness.Alert => Alert,
        _ => Combat,
    };

    public double Of(Gait gait) => gait switch { Gait.Run => RunningUpright, Gait.Crouched => WalkingCrouched, _ => WalkingUpright };

    public double Of(Stance stance, bool moving) => (stance, moving) switch
    {
        (Stance.Standing, true) => WalkingUpright,
        (Stance.Crouching, true) => WalkingCrouched,
        (Stance.Standing, false) => StillUpright,
        _ => StillCrouched,
    };

    /// <summary>How well he attends to a place so far off, that far round from where he faces.</summary>
    public double Attention(double offFacing, double metres, Alertness awake)
    {
        var share = Attention(offFacing);
        if (share > RearShare) return share;
        if (!Beyond(offFacing, awake)) return SideShare;
        if (metres > RearMetres) return 0;
        return awake >= Alertness.Alert ? SideShare : share;
    }

    public double Attention(double offFacing)
        => offFacing <= FrontArc / 2 + 0.01 ? 1 : offFacing <= SideArc / 2 + 0.01 ? SideShare : RearShare;

    /// <summary>Whether that is further round than he can look without turning his body, as he must to shoot.</summary>
    public bool Beyond(double offFacing, Alertness awake) => offFacing > (TurnsHead && awake >= Alertness.Alert ? AwakeArc : SideArc) / 2 + 0.01;

    /// <summary>Whether somebody awake would get only a stir behind his back out of a look with so much attention.</summary>
    public bool OnlyStirs(double attention, Alertness awake) => TurnsHead && attention <= RearShare && awake >= Alertness.Alert;

    /// <summary>What a look makes of the certainty before it: behind his back nobody is made out.</summary>
    public double Sum(double before, double gain, double attention, Alertness awake)
        => OnlyStirs(attention, awake) ? Math.Max(before, Math.Min(before + gain, Searching - 1)) : before + gain;

    /// <summary>The certainty a look brings.</summary>
    public double Worth(double ticks, double exposure, double metres, double attention, double conspicuous, Alertness alertness, int perception)
    {
        if (exposure < LeastExposure || metres > FarthestMetres) return 0;
        var gain = Rate * ticks * exposure * Math.Pow(ReferenceMetres / Math.Max(metres, 1.5), DistancePower)
             * attention * conspicuous * Of(alertness) * perception / 10.0;
        if (!TurnsHead || alertness < Alertness.Alert || metres > OpenMetres || exposure < OpenExposure) return gain;
        return Math.Max(gain, ticks * (attention > RearShare ? OpenRate : BehindRate) * perception / 10.0);
    }
}

/// <summary>How far things are heard, metres, and what hearing them is worth.</summary>
public sealed record NoiseRules
{
    public double Run { get; init; } = 12;
    public double Walk { get; init; } = 6;
    public double CrouchedWalk { get; init; } = 2.5;

    public double Of(Gait gait) => gait switch { Gait.Run => Run, Gait.Crouched => CrouchedWalk, _ => Walk };
    public double Door { get; init; } = 8;

    /// <summary>A door opened a crack, or shut again from there.</summary>
    public double Crack { get; init; } = 3;

    /// <summary>Working the core loose, each time somebody goes at it.</summary>
    public double Work { get; init; } = 8;

    public double Kick { get; init; } = 45;

    /// <summary>How near a sound must be for the ear to know which door or window it was.</summary>
    public double TellsWhich { get; init; } = 10;

    public double Reload { get; init; } = 6;

    /// <summary>Somebody who is hit cries out. As far if it kills him, or whoever hears it from far off would know that it had.</summary>
    public double Cry { get; init; } = 20;

    public double Glass { get; init; } = 30;
    public double Blast { get; init; } = 400;

    /// <summary>What each metre walked beside him is worth; it falls to nothing at the edge of hearing.</summary>
    public double FootfallGain { get; init; } = 20;

    /// <summary>What a door, a voice or a magazine is worth beside him.</summary>
    public double SmallGain { get; init; } = 40;

    /// <summary>The surest small sounds alone can make anybody.</summary>
    public double SmallCeiling { get; init; } = 60;

    /// <summary>A shot or a blast this near is somebody over there. From further off it is only shooting, that way, far.</summary>
    public double ShotNear { get; init; } = 35;

    /// <summary>How sure a near one makes everybody who hears it, at the least.</summary>
    public double ShotCertainty { get; init; } = 60;

    /// <summary>How sure a far one does.</summary>
    public double FarShotCertainty { get; init; } = 35;

    /// <summary>How far out a far one is placed, per metre away.</summary>
    public double FarBlurPerMetre { get; init; } = 0.3;

    /// <summary>How far out a sound is placed, per metre away.</summary>
    public double BlurPerMetre { get; init; } = 0.12;

    /// <summary>Sound going into or out of a building counts as coming from this much further.</summary>
    public double ThroughWalls { get; init; } = 1.5;

    /// <summary>What a shot or a blast at a distance tells whoever hears it.</summary>
    public (double Certainty, double Blur, Alertness Rouses) OfShot(double metres)
        => metres <= ShotNear ? (ShotCertainty, BlurPerMetre * metres, Alertness.Alert) : (FarShotCertainty, FarBlurPerMetre * metres, Alertness.Wary);

    public double RelaxedEars { get; init; } = 0.8;
    public double WaryEars { get; init; } = 1.1;
}

public sealed record TalkRules
{
    public double ShoutMetres { get; init; } = 25;

    /// <summary>How near somebody must be to overhear a man on his radio.</summary>
    public double RadioOverheard { get; init; } = 4;

    /// <summary>How near a known enemy must be for a soldier to keep off his radio unless told.</summary>
    public double RadioSilence { get; init; } = 7;

    /// <summary>The share of the caller's certainty that arrives.</summary>
    public double Share { get; init; } = 0.7;

    /// <summary>Nobody is surer than this of what he was only told.</summary>
    public double Ceiling { get; init; } = 70;

    /// <summary>For how many rounds shooting he has heard is worth telling.</summary>
    public int ShootingIsNews { get; init; } = 2;

    /// <summary>How rough a told place is.</summary>
    public double Blur { get; init; } = 2;
}

public sealed record ShootingRules
{
    /// <summary>Each point of aim over ten.</summary>
    public double PerAim { get; init; } = 0.03;

    /// <summary>Points off against somebody with half cover towards the shooter: see <see cref="Grounds.Field.CoverOf"/>.</summary>
    public int HalfCover { get; init; } = 20;

    public int FullCover { get; init; } = 40;

    /// <summary>Points more off if he crouches in it. In the open crouching is no use against a shot.</summary>
    public int CrouchedInCover { get; init; } = 10;

    /// <summary>Points for shooting down at somebody, from so many metres above him.</summary>
    public int HighGround { get; init; } = 10;

    public double HighGroundMetres { get; init; } = 2;

    /// <summary>Points off through smoke that all but hides him; less of it takes less. Two metres of thick smoke hide him altogether.</summary>
    public int Smoke { get; init; } = 40;

    /// <summary>The share of a blast's damage that somebody takes with half cover towards it, and with full. At the very centre no cover is any use.</summary>
    public double BlastBehindHalf { get; init; } = 0.5;

    public double BlastBehindFull { get; init; } = 0.25;

    /// <summary>Added up close, falling to nothing at the weapon's best distance.</summary>
    public double CloseBonus { get; init; } = 0.2;

    /// <summary>How many shots from its end a move's forecast names.</summary>
    public int ShotsForecast { get; init; } = 3;

    /// <summary>Off the chance of each round of a burst after the first, and again for each after that: the muzzle climbs.</summary>
    public double PerFurtherRound { get; init; } = 0.12;

    /// <summary>Off the chance of a man's every shot after his first in the same turn, whoever's turn it is. A grenade that hurts counts as a shot.</summary>
    public double PerFurtherShot { get; init; } = 0.20;

    /// <summary>Points off against somebody on the move.</summary>
    public int Moving { get; init; } = 10;

    /// <summary>However bad it is, if there is a line there is this much.</summary>
    public double Least { get; init; } = 0.05;
    public double Most { get; init; } = 0.95;

    /// <summary>Within this distance, in the open, nobody misses.</summary>
    public double Adjacent { get; init; } = 1.8;

    /// <summary>The share of its damage a round keeps through something light.</summary>
    public double ThroughLight { get; init; } = 0.5;

    /// <summary>The chance that a stray round hits somebody it passes within a hand's breadth of.</summary>
    public double Stray { get; init; } = 0.4;

    /// <summary>Points a near miss takes out of a man's bank.</summary>
    public int Suppression { get; init; } = 5;

    /// <summary>What a weapon does at a distance in the open, fired that way by somebody so good with it, in points of a hundred.</summary>
    public int WeaponPoints(Firearm weapon, FireMode mode, double metres, int skill)
    {
        if (metres > weapon.Range) return 0;
        var reach = metres <= weapon.Optimal
            ? 1 + CloseBonus * (1 - metres / weapon.Optimal)
            : 1 - (1 - weapon.FarShare) * (metres - weapon.Optimal) / (weapon.Range - weapon.Optimal);
        if (metres < weapon.Clumsy) reach *= 0.5 + 0.5 * metres / weapon.Clumsy;
        return (int)Math.Round(100 * Math.Clamp(weapon.Accuracy * reach * mode.Aim * (1 + PerAim * (skill - 10)), 0, Most));
    }

    public int CoverPoints(Grounds.Cover cover) => cover switch { Grounds.Cover.Half => HalfCover, Grounds.Cover.Full => FullCover, _ => 0 };
}

public sealed record ReactionRules
{
    /// <summary>The share of his bank a surprised man can lay hands on.</summary>
    public double SurpriseShare { get; init; } = 0.5;

    /// <summary>Somebody already fighting has his whole bank and loses no beat against a man this near, or about to be.</summary>
    public double AtHandMetres { get; init; } = 4;

    /// <summary>
    /// How often one man may fire out of turn between one turn of his own and the next, on either side, so that one guard does not shoot at everybody
    /// who passes him. 0 is for as often as his bank pays for, as it was until 27 December 2026.
    /// </summary>
    public int ShotsBetweenTurns { get; init; } = 1;

    /// <summary>The beat he loses first.</summary>
    public int SurpriseDelay { get; init; } = 5;

    /// <summary>A held shot worse than this is not worth asking about; he waits for a better.</summary>
    public double LeastChance { get; init; } = 0.1;

    /// <summary>The player is stopped for a shot at least this good; for less his soldiers use their heads. A trap closes on no less either.</summary>
    public double AskChance { get; init; } = 0.15;

    /// <summary>Nobody fires of his own accord, on either side, when it is likelier than this that he hits one of his own. The player may still tell his people to.</summary>
    public double FriendRisk { get; init; } = 0.1;

    /// <summary>Having let one go, he is asked about the same man again in the same turn only for a shot this much better.</summary>
    public double AskAgain { get; init; } = 0.15;

    /// <summary>
    /// A guard who let a shot go is asked once more about the same walk when his chance has grown to so many times that: nobody strolls past him at arm's length because
    /// he was a poor mark at forty metres. 0 is for never.
    /// </summary>
    public double SecondThought { get; init; } = 2;

    /// <summary>Getting down must take this share of the other's chance to be worth asking about.</summary>
    public double WorthDucking { get; init; } = 0.1;

    /// <summary>The aim bonus of a held arc: 60 degrees, 120, 180.</summary>
    public double Narrow { get; init; } = 1.25;

    public double Middling { get; init; } = 1.12;
    public double Wide { get; init; } = 1.0;

    /// <summary>What springing from ambush is worth to the aim.</summary>
    public double Ambush { get; init; } = 1.2;

    public double Aim(HeldArc arc) => arc.Ambush ? Ambush : arc.Degrees <= 60 ? Narrow : arc.Degrees <= 120 ? Middling : Wide;
}

public sealed record GrenadeRules
{
    /// <summary>What it costs to throw one that hurts. On trial: it was 30, and did more for that than any shot.</summary>
    public double Ap { get; init; } = 45;

    public double Reach { get; init; } = 25;
    public double Radius { get; init; } = 4.5;

    /// <summary>Damage at the middle, falling evenly to <see cref="EdgeDamage"/> at the edge.</summary>
    public int Damage { get; init; } = 22;

    public int EdgeDamage { get; init; } = 6;

    /// <summary>How far off it may land, per metre thrown.</summary>
    public double Scatter { get; init; } = 0.06;

    /// <summary>
    /// How far the ways to throw rise above the straight line from hand to ground, in the order they are tried: the usual one, flatter ones for
    /// under a roof, and higher ones for over something close by.
    /// </summary>
    public IReadOnlyList<double> Peaks { get; init; } = new[] { 3.0, 2, 1, 0.4, 5, 7 };

    /// <summary>
    /// What a forecast makes of somebody nobody has in view: the likelihood that he is still about there, and its share left after each round. A
    /// man at his post, not known to be roused, is likelier to be there than one who walks about or is in a fight.
    /// </summary>
    public double Unseen { get; init; } = 0.8;

    public double EachRound { get; init; } = 0.6;
    public double PostUnseen { get; init; } = 0.95;
    public double PostEachRound { get; init; } = 0.9;
}

/// <summary>A smoke grenade is thrown like the other kind.</summary>
public sealed record SmokeRules
{
    public double Ap { get; init; } = 30;

    public double Radius { get; init; } = 3;

    /// <summary>High enough to hide a man standing; somebody on a tower looks over the edge of it.</summary>
    public double Height { get; init; } = 2.6;

    /// <summary>Metres of thick smoke that hide a man altogether; less hides so much less of him.</summary>
    public double Hides { get; init; } = 2;

    /// <summary>Rounds it stands thick, the one it was thrown in included.</summary>
    public int ThickRounds { get; init; } = 3;

    /// <summary>And rounds it hangs about thinly after that.</summary>
    public int ThinRounds { get; init; } = 1;

    public double Thin { get; init; } = 0.4;

    /// <summary>How far the pop is heard.</summary>
    public double PopMetres { get; init; } = 15;
}

public sealed record MissionRules
{
    /// <summary>Rounds from the alarm to the relief team: long enough that they do not land in the middle of the first firefight.</summary>
    public int ReliefAfter { get; init; } = 5;

    /// <summary>Rounds from the lights going out to the relief team, if no alarm has brought it sooner: the station has stopped answering.</summary>
    public int ReliefAfterPower { get; init; } = 10;

    /// <summary>
    /// Once the alarm is up the core's stand locks itself: whoever frees it works to the end of his turn and has it at the start of his next. Before
    /// that it is taken at once. Off: it was meant against running in and out, but who gets there with a few points left gives up only those.
    /// </summary>
    public bool StandLocks { get; init; }

    /// <summary>How near he must be to a thing to use it.</summary>
    public double Reach { get; init; } = 1.7;
}
