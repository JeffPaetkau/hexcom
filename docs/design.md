# Hexcom: the design

Marks: **[Jeff]** they said it, settled. **[trial]** agreed as a start, may change. **[ours]** our choice, for Jeff to review.

**Since 1 January 2027 this is a game close to classic XCOM 2** [Jeff: "I think there is a good game here ... but not the game I want to make. I want it to
feel closer to classic XCOM2"]. The game before it (his own eyes, initiative, walking by hand) is on tag `tonight-joined-14h`; its rules are in that
tag's design.md. Where a section further down still speaks of it, this part wins.

## The idea

Squad tactics on a grid, seen from above, our turn and then theirs. What sets it apart is **how enemies behave** [Jeff]: "Keep the realistic enemy unit
behavior ... still no random mob pulls". So never:

- a group that wakes as one and gets a free move because you came near;
- enemies oblivious to the war next door, until you step in the wrong place and fight a legion.

It is not a stealth game [Jeff], but you begin unseen and choose the first blow. Theme: science fiction, about 2060, worn and photographic [Jeff].

## Turns [Jeff: "Classic our turn / enemy turn"]

- **Our turn**: all of ours have 100 AP. Any of them, in any order, switching freely, each spending a part now and a part later. While one still walks the next can already be chosen and sent [ours]. It ends for all at once, by
  the button or when nobody can do anything more and the player confirms.
- **Their turn**: the guards act one after another, those who are fighting first, then whoever is nearest to one he knows of, then the rest. What the squad does not see or hear takes
  no time on the screen beyond a short "enemy turn" [ours]; what it sees is shown from the camera above. A guard they know who suspects nothing and only walks his beat holds nobody up: he walks on while our turn begins [ours].
- The AP stay, and the 1 m hex [Jeff: "for now ... can adjust later"]. 1 AP is still a tenth of a second, so what is late or in time inside a turn is as before.
- No initiative. Skill shows in the price of actions.
- **Out of turn as it was** [Jeff: "keep current for now"]: 70 % of what is left when the turn ends is banked and spent in the other side's turn: overwatch,
  ambush, surprise, and the question to the player when one of theirs has a real choice. See "Acting out of turn".

## The grid [Jeff: "Make the grid more apparent"]

Hexes of 1 m, one soldier each, and nobody stands anywhere else: no walking by hand. The screen shows them [trial]:
- thin hex lines over all the ground the chosen soldier can reach, fading out beyond it, and the hex under the pointer plainly. They are quiet [Jeff, 2 January 2027:
  "too in your face ... half"]; an option has them off, faint, normal or strong, and touches nothing else;
- two borders: as far as he can go and still fire a standard shot, and as far as he can go at all;
- the path, its price and what is left;
- on the hex pointed at and those round it, a shield for each side that has cover, filled from below by quarters: how much of him that side hides.

Walls and things still stand at any angle; a hex is free or it is not, and what is drawn must make plain which.

## Cover [Jeff: half and full cover with shields; 2 January 2027: "we should have other fractions as well"]

Cover is **how much of him is hidden that way, in quarters**: none, 1/4, 1/2, 3/4, full, for 0, 10, 20, 30, 40 points [Master: thirds beside them could not be told apart on a shield].
Nine lines side by side over 0.7 m, he and the room he moves in, are looked along; something that stands within 1.25 m of him and stops a line hides it, and what is no higher
than 1.35 m hides half of it. So a low wall over the whole side is 1/2, the corner of a high box over half of it 1/2, a high wall over all of it full. Less than an eighth is nothing.
- A door is no cover, shut or open: it protects until somebody opens it, and right before it is the worst place in the room. Frame and wall beside it count by their share [Jeff].
- Of whom nothing shows, and the round has to go through what hides him, a sheet iron door it may be, has full cover against that shot.
- The shield on each side says what it is worth against somebody straight out over the middle of it, and is filled from below by quarters. Height is no longer told by it.
- Against a known shooter the same is worked out the very way he lies. So the card and the shield differ only when he stands between two sides, and as he goes round it changes by a
  quarter at a time. Nothing at all towards him: **flanked**, and it is said so in yellow.
- Somebody who puts his head out at a corner keeps what the best side of his hex gives, as what he leans past: full in 98 of 100 places of the outpost where he can, else 3/4.
- Within arm's reach (1.8 m, and less and less up to 3) the thing has to be squarely between them.
- Chance to hit = what the weapon and mode do at that range, less the cover, less 10 more if the target crouches in cover of 1/2 or better
  [trial], between 5 and 95 %. High ground helps by 10. A friend in the line takes his share as decided ("May hit Reyes 35%") [Jeff].
- There is a shot only if there is a line: geometry decides that as before, leaning out at corners included, whoever stands at a corner in full cover can be shot and can shoot.
- Cover takes points and nothing else. Only a round that goes through a light thing with the man wholly behind it does half, and the card says through what [ours, 2 January 2027].
- The same numbers for both sides, and the panel lists them: "Standard 75, three quarters cover -30, height +10".

## Sight [Jeff: "squad based visible enemies (but unit based shooting solution)"]

- **Whoever one of ours sees, all see**: he is drawn solid, with his health and his state, whoever is chosen.
- Ours see all round, at once, whatever they have a line to within 40 m [trial]. No building up of certainty, no facing for ours.
- **A shot needs the shooter's own line.** An enemy in the squad's sight whom the chosen man cannot hit is shown greyed in the row of targets, with the reason.
- Nobody sees him any more: his faded figure stays where he was last seen, with how long ago, until somebody has seen the place empty. Heard only: a sound marker.
- The ground is always clear: no fog of war [Jeff].

## What they know [Jeff: "Simplify the awareness system"]

Each guard is in one of three states, shown over his head, and it is his own: **unaware, suspicious, alerted**.

- Every guard looks 120 degrees to his front. **Alerted at once** by one of ours within 12 m before him, or 3 m all round; **suspicious** by one within 25 m before him. Crouched
  or creeping: 7 and 15 m. Looking out of a lit room into the dark: half. It counts at every step and at the end of our turn. No dice, no build-up over single points [all trial].
- As long as nobody is alerted the squad is **hidden**, and the hexes where a known guard would notice the chosen man are marked on the ground, red and yellow, for the
  pace he is set to. What is marked is what happens; a guard nobody has found yet marks nothing, and the screen says no more than that.
- **Suspicious**: he stops, looks that way, then goes to see, tells the next man only if he finds something. Finds nothing for two turns: back to his post, and wary from then on (he notices at 1.5 times the distance).
- **Who has lost a man does not calm down** [play-test, 2 January 2027]: after a man down, or shots at one of theirs, nobody goes back under suspicious for the rest of the raid. The officer sends two, then two more, and
  has the alarm raised within about three rounds. Each post keeps its man.
- **Alerted**: he has seen one of ours, was shot at, found a body, or was told. He acts on what he knows: where he saw, heard or was told somebody is, never on where they are.
- Nobody is alerted because another is, but only by what reaches him: a shout (25 m), the radio, shots and blasts, the siren. That takes the caller his points and can be stopped.
  So a fight draws them in by ones and twos, as they hear of it and have walked there; some hold their posts.
- Alerted guards see ours as ours see them: all round, 40 m, with a line.
- Shots at somebody unaware: no cover counts for him, and the quiet ways work as before (knife, silenced pistol, gas).

## Passing it on

Everybody has a radio, but telling takes effort and can give you away [Jeff]:

| Channel | Reaches | Cost | Who else notices |
|---|---|---|---|
| Hand signal | squadmates who can see you | free, automatic | nobody |
| Shout | anyone within about 25 m | small | everyone it reaches |
| Radio | the whole side | small, automatic when a new contact is made and points allow | anyone very near hears him talking |
| Alarm panel | the whole map, siren | an action at the panel | everyone, and it calls reinforcements |

**The moment of being seen** [trial, 27 December 2026; Jeff: "Alarm went when I opened a door in the core room and enemy saw me"]. A guard who expected nobody
stares for two seconds before he does anything out of turn. A call then takes him two and a half seconds more and the alarm three, for the same points as
before, whenever one of ours has him in sight; ours wear their radios on their heads and are quicker. All that time the battle goes on: the one who was seen may
use the points he has left, and whoever of ours has him in sight and points saved is asked. A hit, gas or a knife breaks a call off, and nobody has heard it. Ending the turn lets the
time of the unused points go by. So haste, with nothing left, still wakes the station; somebody who opened the door with half a turn in hand has one good chance.
That is for a guard who sees one of ours out of his turn. If he comes upon one of ours in his own turn, by opening a door or round a corner, he stares for the same two seconds of his own points, and then acts at once
with what he has left: he shoots, gets behind something or out of the line, or calls. Nobody ends his turn standing before one of ours with points for any of these.

What arrives is second hand: a rough place at a share of the caller's certainty. You cannot shoot what your own soldier does not see.

## Acting out of turn

**Unspent points are banked at the end of a turn (70%) and spent in the other side's turn: AP are time.** A move is committed; a reaction that starts at
tick *t* and costs *k* lands at *t + k*, against wherever the mover is by then.

- **Surprise**: a contact crossing into being noticed. Everyone has it. Half the bank, a beat late: fire, turn, crouch, call it in.
- Who was not alerted yet fires no more than a snap shot out of turn, and if he was shot at he stares first. Every order says beforehand who could fire back, with the chance and what it would do
  [play-test, 2 January 2027: four of five losses were shots back that nothing had warned of].
- **Overwatch**: declared arc (60/120/180°), the whole bank, on time, with an aim bonus for a narrow arc.
- **Ambush**: several soldiers hold for one signal and all fire before anyone answers.
- Both carry on into the next turn at the same price if the soldier is given nothing else to do [ours].
- **At hand**: a man already fighting who is surprised within 4 m has his whole bank at once. Both sides [ours].
- **Each man fires out of turn once** until his own turn comes, on both sides [Jeff, 27 December 2026, who had noticed "The same enemy fired at both my
  units"]. He may still turn, get down or call it in. One guard can still fire at two of ours in a round, once in his own turn and once out of it: 61 of 1704
  guard-rounds with a shot, 75 of 1797 before.
- Once per crossing, only units who can act are asked, and holding fire is always allowed for the deliberate ones.

The game pauses for the player only when one of theirs has points and a real choice (a shot worth taking, getting out of sight
in time, a first call), with a suggested answer taken by one key. The rest happens by itself. While the raid is still a secret the
suggestion is never to shoot somebody who has noticed nothing, on overwatch either; an ambush still suggests it [ours].

## Told before, not after

What kills careful play is not being told enough before an order, so every forecast says it, danger first, about five lines [ours]:
who would see him there, who could hit him there or on the way, his cover, the best shot he would have from there and what stops it,
what is known behind a door. **A forecast says only what the squad knows**: "might" for a man who may have turned or gone, never that
somebody is on overwatch, never a hint about a room nobody has seen. A shot it promises can be fired. Every number on the screen comes
from one sum. **A guard in sight shows his true health** [Jeff]; one out of sight shows what he had when last seen, in grey, and nothing on the
screen or in the sound says what became of him since.

**When something cannot be done it says why** [ours]: too far by so many points and which way round, what a grenade would hit from the place he means to
throw it from, and how much worse a second shot in the same turn is.

## Weapons [ours, "not stuck on a solution"]

The two families fit the awareness system rather than a table of counters:

| | Kinetic | Energy |
|---|---|---|
| Hurts | more a hit | less a hit, but steadier with distance |
| Gives you away | by noise: everyone hears a fight, roughly where | by light: the beam points at the shooter for anyone looking; barely heard |
| Runs on | magazines, reload | a cell that heats; too many shots and it must cool |

The first raid is fought with neither choice nor difference: everybody has the same **service rifle** [Jeff: basic trainees on both sides]. It is
kinetic: snap, standard and aimed, no burst, 14 a hit, twelve rounds. It is as good as it gets out to 10 m; past 25 m a shot is a poor bet
and at 40 m worse than one in three [ours]. Energy weapons, bursts and the long rifle come back with the specialists.

Shields and armour come later. **About two hits put a man down** [ours, tuned by play]. Shooting is a hit chance, as under
"Cover": snap 25 AP, standard 40, aimed 60, in the open at 12 m 53, 76 and 95 with the service rifle; adjacent in the open cannot miss [Jeff: "happy for now"]. A miss goes somewhere. No one man
should usually put a healthy one down in one action: each further round of a burst is 12 points worse, and each further shot in a turn
20 worse, reactions included; a grenade counts as a shot [ours].

- **Frag grenade**: 45 points [trial, from 27 December 2026; it was 30, as smoke still is, and did more for that than any shot]. 22 at the centre, behind cover too; elsewhere 3/4, 1/2, 3/8, 1/4 of it behind each quarter of cover towards it [trial]. The forecast covers everywhere it may burst and warns about our own.
- **Smoke** [ours]: 3 m in radius, thick for three rounds counting the first, thin for one more. Two metres of it hide a man altogether;
  rounds go through, but nobody can aim at somebody it hides. It works both ways. Whoever sees it grows wary and learns nothing about who
  threw it. Each of ours carries one frag and one smoke; how many of theirs do hangs on the difficulty.

**Putting somebody out of it quietly** [Jeff, 27 December 2026, after a raid: "Didn't feel like I had any options to silently neutralize an enemy"]. It
is still no stealth game: each of these is for one moment, runs out, and can go wrong. Each has its own switch in `QuietRules` [all trial]:

- **Knife**, 25 points with the turn: somebody in the next hex, or the next but one with a last step at its usual price (right behind a man he would be
  heard). It is sure if the man has no idea of him; if he is awake it is a struggle, 75% from behind, 55% from the side and 50% while he still stares. If
  it fails he cries out and is in the fight. The struggle is heard 3.5 m, the fall 6 m, and there is no cry. A man who looks at his attacker is not to be
  had that way. Guards may do it to ours.
- **Silenced pistol**, beside the rifle, ours only, eight rounds and one magazine: aimed (45, and 5 to draw it) at somebody within 12 m who suspects
  nothing it puts him down if it hits: 95% at 5 m, about 80 at 10, 70 at 12. From further off the walk nearer is the price. So does any hit with it within 8 m on a guard who has just been startled and
  is not through with what he does about it, or who has only heard a door. In a fight it does 10 a hit against the rifle's 14. Heard 14 m, without a
  flash; further off nobody knows of it. The raid stays a secret. Chosen before overwatch or ambush, it is what he
  waits with, drawn as part of it; otherwise he waits with the rifle.
- **Gas**, one canister each for two of ours, 30 points, thrown as a grenade is. It takes a room at once (60 square metres of floor, through open doors
  too) and stands three rounds, two with a door open on it. Whoever breathes it coughs: he cannot call, reach for the alarm, aim or act out of turn, and has
  half a turn. If his turn begins in it he is out cold for the rest of the raid: down, not killed. In the open it only makes them cough and is gone next
  round. Ours have no masks either. Whoever opens a door on it gets it in the face. The canister is heard 8 m, and so is the coughing.
- **After gas through a door** the squad knows what it hears and no more: coughing within 8 m, and a man going down within 6.
- **The plan for opening a door** says so when he would have too little left to fire at whoever stands behind it.
- **A silent man is missed in time** [lead, 27 December; the quiet way's clock]. The bodies stay, and whoever comes upon one is as alarmed as by any other.
  About every fourth round, while nothing is the matter, the officer calls round by radio and everybody who can answers. Who does not answer twice running (once, if the
  officer is wary) is looked for: the nearest free man walks to his post, and no alarm goes. An off-duty man or the patrol first, somebody off
  another post if there is nobody else, never the one at the core. If he does not answer either, another goes. With the officer silent nobody calls round. The squad hears
  the calls from any handset within 8 m, the dead man's too: who has just silenced somebody hears him called, and called again. Among the specialists Reyes has a set and
  hears it anywhere.

## The mission [Jeff: "sounds good"]

**Raid.** Get into a small outpost, take the data core from the main building, get back out. Start the fight whenever you like. The
alarm makes it harder and does not end it.

- **Trainees on both sides** [Jeff, 2026-12-26, after finishing it: "Different unit speeds and abilities needed working up to"]. Yours and theirs
  have the same body, skill, pace, rifle and hit points (26), and who goes first in a round is nothing but dice. What differs is what each is there to
  do. Morgan leads; Reyes, Okafor and Lindqvist are trainees like the leader.
- Theirs: a sentry on the gate, one on the pad, one at the back door, one on the core, a man in the tower, a walking patrol, off-duty men in the
  barracks, an officer. Each has a post or a routine and a job when trouble starts. After the alarm a relief team comes by the south road: 9 rounds
  later, 11 on Easy, and 4 more when the squad came by the gate [ours].
- Whoever guards the core can be read [ours]: two rounds he watches the one door of the room, one round the other, and every fourth (on Hard every sixth) he walks across the
  room and back with no door held, and his steps are heard. With somebody near him or in his sight he fights as anybody does.
- **Paces**, points a metre: run 4.3, walk 6.5, sneak 9 [trial, 2 January 2027; at 6 nobody ran]. The player settles the stance first, and the pace follows [Jeff, 2 January 2027]: standing he walks or runs,
  crouching he sneaks, and no order of the player's changes the stance by itself. In the rules, and for the minds, one move may still do both. What a run costs besides: heard at 12 m instead of 6, no aimed shot that turn,
  and he notices less to his sides; with the core in his arms he cannot run [Jeff, 2 January 2027]. On the way he is 20 points harder to hit, walking 10. Nothing is left over for the next turn.
- The **specialists** are the same raid with everybody's own strengths and weapons: leader (energy carbine), scout (quick, quiet, SMG), gunner
  (automatic rifle), marksman (long rifle), and guards of several sorts. They wait until there is a way up to them, and a loadout screen [Jeff: "Or
  maybe a loadout screen"]. The rules keep both (`Force`).
- Four ways in: the front gate, a gap in the fence, over the rear wall, round by the landing pad. The player picks one on the briefing and
  starts about 25 m from it, so the walking is short; no patrolman comes within 30 m of the start in the first two rounds [ours].
  The gate is the bold and hardest way, the gap in between, the rear and the pad (down a gully) reward patience. The briefing says so.
- One sees far across the open ground, over cover that comes to the waist [trial, 2026-12-26: Jeff found that seeing was too short]. What is taller
  than a man stands along the fence, along the buildings or end on to the long views: gate to command block, the length of the yard, command block
  across the pad, gully to yard. The starts stay hidden from posts and patrol, and so does the way down the gully.
- **Running** [open; Jeff, 27 December 2026: "I think movement was too cheap, was easier to run rather than fight"]. True: a bot that runs in and out and never
  shoots wins 57 of 160 on Normal in 6 rounds, the careful bot 90 in 18. Wanted: 30 at most, against 75 to 85. Tried, one at a time, and not taken (won by
  the runner; of 160 unless said):

  | Tried | Runner | Careful bot |
  |---|---|---|
  | as it is | 57 (33 of the first 80) | 90 (45 of the first 80) |
  | strides 20 % dearer | 47 | |
  | easier to hit while moving | 61 | |
  | heard running at 20 m | 60 of 157 | |
  | relief three rounds sooner | 23 of 60 | |
  | exits 4 m wide again | 55 | |
  | the core slows its carrier by half | 7 of 80 | 2 of 35 |
  | 95 points of work at the core, in one go | 31 of 135 (14 of the first 80) | |
  | the same, shared and in pieces | 32 of 80 | 35 of 80 |
  | the same, no more than 50 a round | 28 of 80 | 14 of 32 |
  | the same, shared, strides 15 % dearer | | 59 |
  | once the alarm is up the core comes free only at his next turn | 29 of 80 | |

  With the cheap run of 2 January 2027 the runner won 35 of 60 (6 of 60 before it); since whoever has the core gains nothing by running, 8 of 60. The careful bot: 44 of 80 (42 before). With everything of 15c it wins 34 of 80, and 32 since cover no longer halves the damage too.
  Tried again once they hunt whoever has the core (below): without that rule the runner still won 33 of 60, out within 3 rounds of lifting it. So the rule stays.

  Only what takes a whole turn from them at the core, or makes them go home slowly, stops the runner: the rest of the turn he arrives in is worth little to him.
  Next to try: after the alarm it takes a whole turn of his. He starts, stands there through his next turn and has the core as the one after begins; whoever comes
  quietly pays nothing. And guards who cut him off better, which is not a matter of price. Freeing the core is work that can be shared, left and gone on
  with, and is heard about 8 m off like a door; for now it is only 20 points of it.
- **The way home** [trial, 2 January 2027; the play-tester met nobody for six rounds]. Lifting the core silences the relay, and the player is told so beforehand. Whoever is at his post, by a panel or in the
  building knows that it is gone, and not who has it or where; the others are told by radio. Whoever leads sends people to the ways out by what he heard last, and two after the core. No more people than
  before, and the relief comes by the road named in the briefing. In 40 raids begun in the core room with nobody alerted there was one fight on the way home in 29, two in 9, three in 2, and the bot won 30.
  The squad overhears on the radio what is ordered, and never where anybody is or whether he got there.
- A generator switch in the shed cuts the energy fence, the alarm and the lamps, and everybody notices. The relief then comes after 5
  rounds, because the station no longer answers; everybody is suspicious at once, they carry lamps, and one goes to look to the core [ours, trial].
  Measured with one at the switch who throws it in round 1, by all four ways. Begun in the core room, 60 raids each: won 97 % with the power cut against 82 % without before, 85 against 78 now. Whole
  raids, 80 each: 45 % with it before, 30 now, against 38 without (good to about 11 points each). So it is another way and no longer the better one.
- Easy, Normal and Hard change how fast the guards settle on something, when the relief comes and, among trainees, **how many there are and how many
  have grenades**: never what they are allowed to know [ours]. On Easy, and only there, they also shoot worse than ours. (Among specialists how well they shoot goes by the level throughout.)
  On every level they act at once on what they see in their own turn: no guard is made dumber to make it easier [decided 2 January 2027].

  | Trainees | In the station | Relief | With a frag and a smoke | The squad bot wins, of 160 |
  |---|---|---|---|---|
  | Easy | 7: nobody at the back door, one on patrol, one off duty | 1 | none | 128 |
  | Normal | 8: one on patrol, one off duty | 2 | 1 | 173 of 320 |
  | Hard | 10: two on patrol, two off duty | 3 | all, as ours | 27 |

  Measured 29 December 2026 with the paces above. Running straight in wins 47 of 160 on Easy, 37 on Normal; on Hard 12, before
  its guards were made a little less sharp. By the gate the careful bot wins about a third on Normal:
  it is the hard way, and stays so.

  What each level changes, among trainees:

  | | Easy | Normal | Hard |
  |---|---|---|---|
  | Of theirs in all, relief counted | 8 | 10 | 13 |
  | With a frag and a smoke | none | 1 | all |
  | Relief after the alarm, rounds (4 more by the gate) | 11 | 9 | 9 |
  | Their aim against ours, points of the chance to hit | 7 worse | the same | the same |
  | Chance to do nothing but stare, taken by surprise in our turn | 50 % | 30 % | 20 % |
  | Worst chance they still fire at, further off than 6 m | 24 % | 17 % | 16 % |
  | How far out their judgement of a place can be, hit points | 4.5 | 2.8 | 1.9 |
  | Somebody goes round the side | never | yes | yes |
  | A search is given up after, rounds | 4 | 6 | 6 |
  | After one is down they avoid the spot for, rounds | 1 | 3 | 3 |
  | A post that has seen nothing goes to cut us off after, rounds | 6 | 3 | 2 |
  | Without their officer each team fights for itself for, rounds | 6 | 4 | 3 |
  | Off-duty people need to get their boots on, rounds | 3 | 2 | 2 |
  | The one at the core walks through the room every, rounds | 4 | 4 | 6 |

  The two seconds somebody stares who expected nobody are the same on all three. Twice as long on Easy was tried and hardly mattered to the bot (55 of 100 won against 53).

  Jeff found the specialists on Normal about right; before the paces the bot won 73 of 160 there, 115 on Easy and 22 on Hard.
- Ends: out with the core (won, better with everyone alive), everyone down (lost), out without it (abandoned). Then a summary.

**Out, and how much it takes.** A way out is drawn round exactly the hexes one can leave from. Once the core is ours, or somebody is near one, the hexes from which he still gets out this turn are marked
apart, and the card of such a hex says first what he has left after leaving, or that it is too little. A right click there asks whether he is to go and leave or only to go, since leaving is not taken back. End
turn says so once if somebody stands there with the points to leave. The line at the top says in how many turns whoever has the core is out, walking.

## Enemy minds

- Each enemy acts only on his own contacts and what he has been told. No cheating.
- Before trouble: posts, patrols with pauses, turning heads, chatting. Never frozen, never clairvoyant.
- Suspicious: stops, turns, looks. Searching: goes to look, usually in pairs, another covers. Alerted: cover, call it in.
  Engaged: fights by role: hold, suppress, flank, fall back when hurt.
- After losing you: search outwards from the last place, then a wary guard, never relaxed again; suspicious to the end if one of theirs is down.
- Nobody goes on waiting beside a killing, fires through a mate, or takes a second shot from the open when it is not worth the risk.
- Once the alarm is up, one of them covers the way the squad came in, if he saw it, was told, or found a sign of it.
- The player should be able to tell why each one did what he did. After the raid "What they knew" tells it round by round.
