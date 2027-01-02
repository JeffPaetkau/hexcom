using Hexcom.Rules.Battles;

namespace Hexcom.Rules.Minds;

/// <summary>
/// How good and how brave the hostile side is. Every number of their behaviour that is balance is here. Distances are metres, times are rounds
/// and worths are hit points: a score of 5 is "as good as doing five points of damage".
/// </summary>
public sealed record MindModel
{
    /// <summary>Beatable by a careful player, hard on one who runs in.</summary>
    public static readonly MindModel Normal = new();

    /// <summary>Quicker to lose the thread, fewer of them, worse shots, and each team fights its own fight.</summary>
    public static readonly MindModel Easy = new()
    {
        Mistake = 4.5, HesitateChance = 0.5, KitRounds = 3, FlankShare = 0, SearchRounds = 4, PoorShot = 0.24, Marksmanship = -3, CutOffAfter = 6, Leaderless = 6, TrapRounds = 1,
        ReliefAfter = 11, Men = 8, Kits = 0, TraineeAim = -7,
    };

    /// <summary>Fewer mistakes, more of them (better shots, if specialists), and a team that uses yours against you. No more cautious than the others: a careful enemy is a kind one.</summary>
    public static readonly MindModel Hard = new()
    {
        Mistake = 1.9, HesitateChance = 0.2, PoorShot = 0.16, Marksmanship = 15, CutOffAfter = 2, Leaderless = 3, Men = 13, Kits = 13, WalkByTheCoreEvery = 6,
    };

    /// <summary>Points of Aim these people have over what the roster gives them, among specialists. The roster applies it: see <see cref="OutpostRoster.Build"/>.</summary>
    public int Marksmanship { get; init; } = 3;

    /// <summary>The same among trainees, where it is 0 but for Easy: there they shoot worse than ours, points of the chance to hit.</summary>
    public int TraineeAim { get; init; }

    /// <summary>
    /// How many of them there are among trainees, the relief counted, out of thirteen. Trainees on the two sides are equals, so a raid against them is
    /// harder by numbers and by kit and never by the people, and <see cref="Marksmanship"/> is not for them. Only on Easy they shoot worse: <see cref="TraineeAim"/>.
    /// </summary>
    public int Men { get; init; } = 10;

    /// <summary>How many of those carry the grenade and the smoke that every one of the squad has.</summary>
    public int Kits { get; init; } = 1;

    /// <summary>Rounds from the siren to the relief, whatever the rules say: somebody new to this gets longer to be gone in. Null for what the rules say.</summary>
    public int? ReliefAfter { get; init; } = 9;

    /// <summary>Rounds more than that for a squad which comes by the gate. The relief comes up the same road, and would be at its back.</summary>
    public int GateGrace { get; init; } = 4;

    /// <summary>How long somebody who had no idea of anybody stares before he does anything, ticks: the player's chance at a door. In his own turn he pays it out of his points.</summary>
    public int Stares { get; init; } = 20;

    /// <summary>The rules for a raid against these people by one of the ways in. Whoever sets up a battle passes his own through here.</summary>
    public RuleBook Rules(RuleBook rules, string? way)
        => rules with { Mission = rules.Mission with { ReliefAfter = (ReliefAfter ?? rules.Mission.ReliefAfter) + (way == "gate" ? GateGrace : 0) }, Quiet = rules.Quiet with { Stares = Stares } };

    /// <summary>Rounds of a fight in which none of a team has seen anybody before they send one of them to look.</summary>
    public int StareRounds { get; init; } = 2;

    /// <summary>How much nearer, in metres, another lot of them must be before he leaves the one he is dealing with for it. A round's age counts ten.</summary>
    public double Steady { get; init; } = 9;

    // ---- before trouble ----

    /// <summary>What a patrol spends of its 100 points walking: the pace of somebody with all night.</summary>
    public int StrollAp { get; init; } = 65;

    /// <summary>What anybody else spends pottering about his post.</summary>
    public int PotterAp { get; init; } = 28;

    /// <summary>How often somebody on his own post does something in a round rather than just stand there.</summary>
    public double Restless { get; init; } = 0.6;

    /// <summary>For how many rounds a sentry looks about the same way before he has a look to one side.</summary>
    public int SameWayFor { get; init; } = 1;

    /// <summary>How far he turns his head from the way he should be looking, degrees either side.</summary>
    public double HeadSwing { get; init; } = 65;

    /// <summary>How far from the middle of his post he wanders.</summary>
    public double PostRoom { get; init; } = 2.5;

    /// <summary>Two people this close, with nothing going on, talk.</summary>
    public double ChatDistance { get; init; } = 5;

    // ---- suspicion and searching ----

    /// <summary>Points a suspicious guard spends in a turn on going to see. The rest he keeps.</summary>
    public int LooksAp { get; init; } = 70;

    /// <summary>Somebody this near is shot at if there is any shot at all.</summary>
    public double ArmsLength { get; init; } = 6;

    /// <summary>How many of them go to watch the way the others came in, once the siren has gone and it is known.</summary>
    public int BackDoor { get; init; } = 1;

    /// <summary>How near to it somebody runs who has been sent to see. The rest of the way he walks, and looks.</summary>
    public double RunsUpTo { get; init; } = 28;

    /// <summary>What a place is worth from which he can shoot only next time, as a share of what those shots would be.</summary>
    public double Eager { get; init; } = 0.6;

    /// <summary>How far he counts on somebody still being where he was a moment ago, when he thinks of going where he can shoot at him: one keeps out of sight for ever, the other comes on.</summary>
    public double Closes { get; init; } = 0.8;

    /// <summary>Knowing of one of them this near, and with no line to him, somebody whom no post holds goes at once to where he has one.</summary>
    public double ComesOnWithin { get; init; } = 30;

    /// <summary>With no mate nearer than this an alerted guard is on his own, and does not walk up to a place where one of them may be: he watches it from behind something.</summary>
    public double AloneBeyond { get; init; } = 25;

    /// <summary>With nobody to tell him anything he digs in where he is only if it is this near. From further off he comes, orders or none.</summary>
    public double DigsInWithin { get; init; } = 20;

    /// <summary>How many of those who are free are sent to see with one order.</summary>
    public int SentAtOnce { get; init; } = 2;

    /// <summary>Once one of theirs is down or has been shot at, whoever is in charge sends more when those he sent have said nothing for so many rounds.</summary>
    public int SendsMoreAfter { get; init; } = 2;

    /// <summary>So many rounds after he knows that one of theirs is down he has the alarm raised, whatever he has heard since.</summary>
    public int AlarmAfterLoss { get; init; } = 2;

    /// <summary>With which order whoever is in charge has the alarm raised as well.</summary>
    public int AlarmOnOrder { get; init; } = 3;

    /// <summary>Shooting nearer than this, wall or no wall, is happening to him.</summary>
    public double NextDoor { get; init; } = 11;

    /// <summary>
    /// How sure somebody who has gone looking has to be before he tells the others. Below the rung at which he starts, because by the time it
    /// is his turn the shape has faded a little, and nobody should be left searching by himself without a word to anyone.
    /// </summary>
    public double WorthTelling { get; init; } = 38;

    /// <summary>How far from his own post a guard goes to see what it was that he noticed: as far as he can notice anything, or he would stand and stare at it from the end of his leash.</summary>
    public double GoesToSee { get; init; } = 30;

    /// <summary>Somebody sent to where shots were fired goes from cover to cover once he is this near.</summary>
    public double CreepsUpFrom { get; init; } = 45;

    /// <summary>How far from his own post a guard will go to look into something.</summary>
    public double GuardLeash { get; init; } = 16;

    /// <summary>Rounds without anything before a search is given up.</summary>
    public int SearchRounds { get; init; } = 6;

    /// <summary>How fast a searcher thinks somebody who got away could be moving, metres a round.</summary>
    public double FugitiveSpeed { get; init; } = 7;

    /// <summary>The furthest from the last place anybody looks.</summary>
    public double SearchReach { get; init; } = 28;

    // ---- missing a man ----

    /// <summary>About every so many rounds the officer calls round by radio, as long as nothing is the matter. 0 for never.</summary>
    public int CallRoundEvery { get; init; } = 4;

    /// <summary>How often running somebody may leave a call unanswered before one of them is sent to look. An officer who is wary already sends at the first.</summary>
    public int Unanswered { get; init; } = 2;

    /// <summary>Rounds after which somebody sent to look gives it up.</summary>
    public int LooksFor { get; init; } = 15;

    /// <summary>Rounds somebody sent to look gives to a post where he finds nobody.</summary>
    public int LooksAtPost { get; init; } = 2;

    // ---- the alarm ----

    /// <summary>How far a man will run for an alarm panel, metres of walking.</summary>
    public double AlarmRun { get; init; } = 24;

    /// <summary>Rounds the off-duty people need to find their boots.</summary>
    public int KitRounds { get; init; } = 2;

    // ---- fighting ----

    /// <summary>Weight on the damage he expects to take. Higher hides more.</summary>
    public double Caution { get; init; } = 0.55;

    /// <summary>What putting somebody down is worth on top of the damage, as a share of his hit points.</summary>
    public double DownBonus { get; init; } = 0.6;

    /// <summary>A shot under this chance is a waste of a round and gives him away.</summary>
    public double PoorShot { get; init; } = 0.17;

    /// <summary>What a point held back to act out of turn is worth against one spent now.</summary>
    public double Later { get; init; } = 0.5;

    /// <summary>What each metre further from where he is meant to be costs him.</summary>
    public double TaskPull { get; init; } = 0.55;

    /// <summary>How far from his post a guard fights.</summary>
    public double FightingLeash { get; init; } = 9;

    /// <summary>Two men closer than this are one target.</summary>
    public double Elbow { get; init; } = 2.6;

    /// <summary>Below this share of his hit points he looks to get out of it.</summary>
    public double FallBackAt { get; init; } = 0.35;

    /// <summary>The distance a flanking team forms up at.</summary>
    public double FlankDistance { get; init; } = 17;

    /// <summary>The share of the mobile people sent round the side while the others hold.</summary>
    public double FlankShare { get; init; } = 0.6;

    /// <summary>Rounds the first of a team waits for the last before going in.</summary>
    public int FormUpRounds { get; init; } = 2;

    /// <summary>Metres of ground somebody could be shot on that a team will still cross to get round, one at a time. More than this and they do not go.</summary>
    public double OpenDash { get; init; } = 20;

    /// <summary>Rounds after one of them drops that the others will not go the same way.</summary>
    public int TrapRounds { get; init; } = 3;

    /// <summary>Rounds of trouble after which a post that has seen none of it sends its man to cut them off.</summary>
    public int CutOffAfter { get; init; } = 3;

    /// <summary>How many of them go after whoever has the core by the way he most likely took, once they know that it is gone. The others go to the ways out.</summary>
    public int OnTheTrail { get; init; } = 2;

    /// <summary>How far from where he took them to be somebody must have been seen before whoever leads sends his people anew, metres.</summary>
    public double ChaseTurnsAfter { get; init; } = 20;

    /// <summary>Metres of way under which nobody runs even in a fight, but for the alarm and the core: he gets there with breath and points for a shot.</summary>
    public double WalksUnder { get; init; } = 15;

    /// <summary>Whoever is there for the core goes to where he sees it when smoke comes up near it, and holds the door on that side: somebody is about to take it.</summary>
    public bool KeepsCoreInSmoke { get; init; } = true;

    /// <summary>
    /// Whoever keeps the core, as long as he sees nobody, does it by a habit that can be read: two rounds he watches the one door of the room, one round the
    /// other, and in every so many rounds, this number, he walks across the room and back with his rifle down. His steps are heard. At 0 he holds a door in every
    /// round, any of the house.
    /// </summary>
    public int WalkByTheCoreEvery { get; init; } = 4;

    /// <summary>
    /// Points somebody who cuts them off does without on the last of his way, once he knows that they have what they came for: what is left of them after
    /// the bank buys a shot at whoever runs past him.
    /// </summary>
    public int ShotKept { get; init; } = 45;

    /// <summary>Rounds the teams each fight for themselves after their officer goes down, before somebody takes over.</summary>
    public int Leaderless { get; init; } = 4;

    /// <summary>Rounds between one change of guard and the next.</summary>
    public int WatchRounds { get; init; } = 7;

    /// <summary>Beyond this many metres a shot is only "shooting, over that way".</summary>
    public double FarShot { get; init; } = 35;

    // ---- being human ----

    /// <summary>How far out his judgement of a place or an action can be, in hit points either way.</summary>
    public double Mistake { get; init; } = 2.8;

    /// <summary>The chance that somebody who had no idea of anybody does nothing but stare when one of them comes before him out of his turn.</summary>
    public double HesitateChance { get; init; } = 0.3;
}
