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

/// <summary>
/// What comes with running besides points: no aimed shot that turn (<see cref="FireMode.Careful"/>), a worse mark for whoever shoots at him on the way
/// (<see cref="ShootingRules.Running"/>), and he is heard further (<see cref="NoiseRules"/>). What a metre costs is in <see cref="Grounds.MovePrices"/>.
/// </summary>
public sealed record PaceRules
{
    /// <summary>How much of what he would notice to his sides he notices while he runs.</summary>
    public double SidesWhileRunning { get; init; } = 0.35;
}

public sealed record TurnRules
{
    /// <summary>The share of unspent points kept for acting out of turn.</summary>
    public double BankShare { get; init; } = 0.7;

    /// <summary>A bank smaller than this is not kept at all.</summary>
    public int BankFloor { get; init; } = 10;

    /// <summary>What everybody has banked before the first round.</summary>
    public int OpeningBank { get; init; } = 35;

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

    /// <summary>To break a pane with the butt and clear the frame. The climb is for the legs, and comes on top.</summary>
    public double Pane { get; init; } = 12;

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

/// <summary>
/// Who sees whom, and what a guard makes of it. No dice and nothing that builds up: distance, the way he looks, the stance of whoever goes there, light and a line.
/// </summary>
public sealed record NoticeRules
{
    // The rungs of what somebody holds about an opponent.
    public double Suspicious { get; init; } = 25;
    public double Searching { get; init; } = 50;
    public double Alerted { get; init; } = 75;
    public double Engaged { get; init; } = 100;
    public double Ceiling { get; init; } = 130;

    /// <summary>How far ours see, and guards who are alerted: all round, at once, whatever they have a line to.</summary>
    public double FarthestMetres { get; init; } = 40;

    /// <summary>Less of somebody than this is no line to him.</summary>
    public double LeastExposure { get; init; } = 0.05;

    /// <summary>How wide somebody looks who is not alerted, degrees.</summary>
    public double FrontArc { get; init; } = 120;

    /// <summary>The same for the beam of an energy weapon that goes by him.</summary>
    public double SideArc { get; init; } = 120;

    /// <summary>What he notices of whatever is not before him, by looking.</summary>
    public double RearShare => 0;

    /// <summary>A guard is alerted by one of ours this near before him.</summary>
    public double AlertedMetres { get; init; } = 12;

    /// <summary>The same for one who crouches.</summary>
    public double AlertedLowMetres { get; init; } = 7;

    /// <summary>He is suspicious of one this near before him.</summary>
    public double SuspiciousMetres { get; init; } = 25;

    public double SuspiciousLowMetres { get; init; } = 15;

    /// <summary>He is alerted by one this near on any side of him, if that one is upright.</summary>
    public double AllRoundMetres { get; init; } = 3;

    /// <summary>The same for one who crouches: nothing, so that somebody can creep up behind him with a knife.</summary>
    public double AllRoundLowMetres { get; init; }

    /// <summary>Times these distances for a guard who has been suspicious once and found nothing.</summary>
    public double WarierBy { get; init; } = 1.5;

    /// <summary>With the power off they carry lamps: this near before him a guard sees one who crouches as he sees one who stands. 0: they have none.</summary>
    public double LampMetres { get; init; } = 15;

    /// <summary>Times these distances for somebody looking out of a lit room into the dark.</summary>
    public double LitRoom { get; init; } = 0.5;

    public double LitRoomMetres { get; init; } = 8;

    /// <summary>What a guard makes of one of ours he is only suspicious of: he goes to see, and does not know yet what it was.</summary>
    public double Glimpsed { get; init; } = 45;

    /// <summary>What an alerted guard forgets in a round without news of somebody.</summary>
    public double Fades { get; init; } = 12;

    /// <summary>Rounds for which what was last known of a guard's mind is taken to hold.</summary>
    public int CombatCools { get; init; } = 2;

    /// <summary>A suspicious guard who has found nothing for so many of his turns gives it up, and is the warier from then on.</summary>
    public int AlertCools { get; init; } = 2;

    /// <summary>After this many rounds the squad makes nothing of a sound any more.</summary>
    public int SoundsLast { get; init; } = 3;

    /// <summary>How much of somebody standing in a room must show for the room to have been looked into.</summary>
    public double RoomExposure { get; init; } = 0.4;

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

    /// <summary>
    /// What a guard who is not alerted makes of somebody he has a line to. This is the one place where it is settled: the battle goes by it, and so do the marks on
    /// the ground and every forecast.
    /// </summary>
    /// <param name="offFacing">How far he is from the way the guard looks, degrees.</param>
    /// <param name="low">He crouches or creeps.</param>
    /// <param name="share">Times the distances: for a warier guard, for one who looks out of the light.</param>
    public NoticeLevel At(double metres, double offFacing, bool low, double share)
    {
        if (metres <= (low ? AllRoundLowMetres : AllRoundMetres)) return NoticeLevel.Alerted;
        if (Attention(offFacing) <= 0) return NoticeLevel.Nothing;
        return metres <= (low ? AlertedLowMetres : AlertedMetres) * share ? NoticeLevel.Alerted
            : metres <= (low ? SuspiciousLowMetres : SuspiciousMetres) * share ? NoticeLevel.Suspicious : NoticeLevel.Nothing;
    }

    /// <summary>Whether something lies before him: 1, or 0.</summary>
    public double Attention(double offFacing) => offFacing <= FrontArc / 2 + 0.01 ? 1 : 0;
}

/// <summary>How far things are heard, metres, and what hearing them is worth.</summary>
public sealed record NoiseRules
{
    public double Run { get; init; } = 12;
    public double Walk { get; init; } = 6;
    public double CrouchedWalk { get; init; }

    public double Of(Gait gait) => gait switch { Gait.Run => Run, Gait.Crouched => CrouchedWalk, _ => Walk };
    public double Door { get; init; } = 8;

    /// <summary>A door opened a crack, or shut again from there.</summary>
    public double Crack { get; init; } = 3;

    /// <summary>A pane broken with the butt.</summary>
    public double Pane { get; init; } = 15;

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

    /// <summary>What a small sound makes of whoever hears it, be it a step, a door, a voice or a magazine: somebody is about over there.</summary>
    public double Heard { get; init; } = 45;

    /// <summary>A blast this near alerts whoever it does not hurt as well. Everything else anybody hears only makes him suspicious.</summary>
    public double BlastAlerts { get; init; } = 10;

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
        => metres <= ShotNear ? (ShotCertainty, BlurPerMetre * metres, Alertness.Alert) : (FarShotCertainty, FarBlurPerMetre * metres, Alertness.Alert);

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

    /// <summary>Points off for each quarter of somebody that is hidden towards the shooter: see <see cref="Grounds.Field.CoverAgainst"/>.</summary>
    public int PerQuarterCover { get; init; } = 10;

    /// <summary>Points more off if he crouches in it, from half cover on. In the open crouching is no use against a shot.</summary>
    public int CrouchedInCover { get; init; } = 10;

    /// <summary>Points for shooting down at somebody, from so many metres above him.</summary>
    public int HighGround { get; init; } = 10;

    public double HighGroundMetres { get; init; } = 2;

    /// <summary>Points off through smoke that all but hides him; less of it takes less. Two metres of thick smoke hide him altogether.</summary>
    public int Smoke { get; init; } = 40;

    /// <summary>The share of a blast's damage that somebody takes with half cover towards it, and with full; the quarters lie evenly between. At the very centre no cover is any use.</summary>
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

    /// <summary>The same if he runs.</summary>
    public int Running { get; init; } = 20;

    public int OnTheMove(Gait? gait) => gait is null ? 0 : gait == Gait.Run ? Running : Moving;

    /// <summary>However bad it is, if there is a line there is this much.</summary>
    public double Least { get; init; } = 0.05;
    public double Most { get; init; } = 0.95;

    /// <summary>Within this distance, in the open, nobody misses.</summary>
    public double Adjacent { get; init; } = 1.8;

    /// <summary>The share of its damage a round keeps through something light, when nothing of the man shows past it.</summary>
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

    /// <summary>What cover takes off the chance, crouching in it counted.</summary>
    public int CoverPoints(Grounds.Cover cover, bool crouching = false) => (int)cover * PerQuarterCover + (crouching && cover >= Grounds.Cover.Half ? CrouchedInCover : 0);

    /// <summary>The share of a blast that gets at somebody with such cover towards it.</summary>
    public double BlastBehind(Grounds.Cover cover) => (int)cover is var quarters && quarters <= 2
        ? 1 + (BlastBehindHalf - 1) * quarters / 2 : BlastBehindHalf + (BlastBehindFull - BlastBehindHalf) * (quarters - 2) / 2;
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
    public int ReliefAfterPower { get; init; } = 5;

    /// <summary>What the lights going makes of every guard: he is suspicious at once, though not of anybody.</summary>
    public Alertness InTheDark { get; init; } = Alertness.Alert;

    /// <summary>
    /// Once the alarm is up the core's stand locks itself: whoever frees it works to the end of his turn and has it at the start of his next. Before
    /// that it is taken at once. Off: it was meant against running in and out, but who gets there with a few points left gives up only those.
    /// </summary>
    public bool StandLocks { get; init; }

    /// <summary>
    /// How near one of them must be to his post, to a place with a panel or to the switch, in metres, to notice that the relay has fallen silent. Everybody in the building the core is in
    /// does too. The others have to be told.
    /// </summary>
    public double SilenceNoticed { get; init; } = 4;

    /// <summary>
    /// How far he can reach for a door, a window, a panel, the switch or the core, metres from the middle of him to the nearest edge of it: an arm's length. At 1.0 five doors could not be opened from
    /// beside the frame on one side, at 1.1 it is three.
    /// </summary>
    public double Reach { get; init; } = 1.1;
}
