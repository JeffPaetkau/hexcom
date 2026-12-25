# Hexcom: the design

Marks: **[Jeff]** they said it, settled. **[trial]** agreed as a start, may change. **[ours]** our choice, for Jeff to review.

## The idea

A squad tactics game whose improvement on the genre is **how enemies behave** [Jeff]. The two things to avoid:

- You sneak up on an enemy, and the moment you see them they see you.
- Enemies oblivious to the war happening next door, until you step in the wrong place and fight a legion.

It is **not a stealth game** [Jeff], but awareness is a major component. Fighting is expected; who knows what decides
how the fight goes. Each unit has its own field of view, awareness and place in the turn order [Jeff]. It is an
action-point game that **rewards caution and punishes hasty orders** [Jeff].

Theme: generic sci-fi, energy and kinetic weapons side by side [Jeff].

### How a contact should play [Jeff: "fine for now"]
1. You see a guard. His mind is off duty, so he is slow to notice, and you get time to act on it.
2. Each step in his view builds his suspicion. He pauses, turns, then comes to look.
3. You fire. Everyone in earshot knows there is a fight and roughly where, not where each soldier is.
4. They react by job: one holds his post, one takes cover, a team moves to flank. They arrive when they have had time
   to walk there.
5. Break contact and they search where they last saw you.

## Scale

A hex is 1 m, centre to centre; one soldier standing or crouching fills it. 100 action points (AP) is a turn and stands
for ten seconds, so **1 AP is a tenth of a second**. A stride is 5 AP. The grid is how the game works, not something it
shows [Jeff]: walls, buildings and props stand at any angle and size, and the hexes work underneath.

Stances: standing (eye 1.65, body 1.80 m) and crouching (eye 1.10, body 1.25; strides cost 1.6 times; changing costs 8).
No prone for now [ours].

## Turn order

Individual initiative: everybody acts once a round, in an order rerolled each round from skill plus a little luck, shown on
screen [Jeff: "yes, mostly"]. The strip shows only units the squad knows about, and never leaks how many it does not.
A quick soldier pays less for some actions, as a skill [Jeff].

A move, once ordered, **runs to its end** even if the soldier spots somebody on the way [Jeff].

## Sight

Sight is geometry: lines from the eye to several points on the body, through ground, walls and props. The share that gets
through is the **exposure** (0 to 1). Cover is what is not exposed. Glass and energy fences are seen through but stop
kinetic rounds as their material says. Facing matters: 120° watched properly, out to 200° in the corner of the eye, almost
nothing behind.

**There is no fog of war on the ground** [Jeff: "abandon all of that"]. The ground is always clear [trial]:
- an enemy the active soldier sees is drawn solid;
- one only a squadmate sees is an outline;
- one lost is a faint marker where last seen, fading as it goes stale;
- one half noticed is a "movement" or "sound" marker, not a figure;
- pointing at a hex draws lines from there to every known enemy who could see you there.

On the enemy's turn you see whatever any of your soldiers sees [Jeff].

## Noticing

Every unit keeps a **contact** on each opponent: a certainty from 0 up, where he last was, how it was learned, how old it is.
Rungs: suspicious 25, searching 50, alerted 75, engaged 100. The same rules bind both sides [Jeff]; your squad simply starts
alert, and bored guards do not.

- **Noticing happens as things happen, not on the watcher's turn.** Each step of a move gives everybody with a view of it a
  look worth its duration. Someone standing still is looked at as each observer's own turn ends.
- A look is worth: time × exposure × distance × facing × how conspicuous the target is (stance, moving, firing) × the
  observer's **alertness** (relaxed, wary, alert, combat).
- Feel to aim for: a relaxed guard ahead of you at 30 m lets you cross 10 to 15 m before he is suspicious; at 8 m, facing you, he
  has you within a few strides; from behind, he does not notice until you are nearly on him or he hears you. A soldier in combat
  sees a man in the open at 40 m at once.
- **Sound** is immediate and gives a place, not a view, blurred by distance. Footsteps carry a few metres, a crouched walk
  less; a kinetic shot is heard over the whole map, but past about 35 m only as "shooting, that way"; an energy shot carries a short way but its beam shows the shooter to anyone
  looking.
- Certainty decays when nothing confirms it. An alerted unit never goes back to relaxed.

**Knowing his mind** [Jeff]. As your certainty about an enemy grows, so does what you know of *his* awareness: first a shape,
then who he is, then what he is doing, then whether he has noticed anyone, and whom. A man hidden in a tower who watches an enemy
cross a field knows he has no idea. The screen shows words and a marker for where he thinks you are, never his numbers.

## Passing it on

Everybody has a radio, but telling takes effort and can give you away [Jeff]:

| Channel | Reaches | Cost | Who else notices |
|---|---|---|---|
| Hand signal | squadmates who can see you | free, automatic | nobody |
| Shout | anyone within about 25 m | small | everyone it reaches |
| Radio | the whole side | small, automatic when a new contact is made and points allow | anyone very near hears him talking |
| Alarm panel | the whole map, siren | an action at the panel | everyone, and it calls reinforcements |

What arrives is second hand: a rough place at a share of the caller's certainty. You cannot shoot what your own soldier does not see.

## Acting out of turn

Taken from version 1 [Jeff: "as per old system"]. **Unspent points are banked at the end of a turn (70%) and spent during
other people's moves, on one clock: AP are time.** A move is committed and known; a reaction that starts at tick *t* and
costs *k* lands at *t + k*, against wherever the mover is by then. A snap shot catches a runner in the open; an aimed one may
land after he reaches cover.

- **Surprise**: a contact crossing into being noticed. Everyone has it. Half the bank, a beat late: fire, turn, crouch, call it in.
- **Overwatch**: declared arc (60/120/180°), the whole bank, on time, with an aim bonus for a narrow arc.
- **Ambush**: several soldiers hold for one signal and all fire before anyone answers.
- Once per crossing, only units who can act are asked, and holding fire is always allowed for the deliberate ones.

The game pauses for the player only when one of theirs has points and a real choice (a shot worth taking, getting out of sight
in time, a first call), with a suggested answer taken by one key. The rest happens by itself.

## Weapons [ours, "not stuck on a solution"]

The two families fit the awareness system rather than a table of counters:

| | Kinetic | Energy |
|---|---|---|
| Hurts | more a hit | less a hit, but steadier with distance |
| Gives you away | by noise: everyone hears a fight, roughly where | by light: the beam points at the shooter for anyone looking; barely heard |
| Runs on | magazines, reload | a cell that heats; too many shots and it must cool |

Shields and armour come later. **About two hits put a man down** [ours, tuned by play]. Shooting is a hit chance: range × exposure ×
aim (snap 25 AP, standard 40, aimed 60); adjacent in the open cannot miss [Jeff: "happy for now"]. A miss goes somewhere. Grenades: one each for some.

## The mission [Jeff: "sounds good"]

**Raid.** Get into a small outpost, take the data core from the main building, get back out. Start the fight whenever you like. The
alarm makes it harder and does not end it.

- Your 4: leader (energy carbine), scout (quick, quiet, kinetic SMG), gunner (kinetic automatic rifle), marksman (long kinetic rifle).
- Their 10 or so: gate sentries, a tower watch, a walking patrol, an off-duty team in the barracks, an officer, a guard on the core.
  Each has a post or a routine and a job when trouble starts. After the alarm a relief team arrives a few rounds later.
- Four ways in: the front gate, a gap in the fence, over the rear wall, round by the landing pad. The player picks one on the briefing and
  starts about 25 m from it, so the walking is short [ours].
- A generator switch in the shed cuts the energy fence, the alarm and the lamps, and everybody notices [ours].
- Ends: out with the core (won, better with everyone alive), everyone down (lost), out without it (abandoned). Then a summary.

## Enemy minds

- Each enemy acts only on his own contacts and what he has been told. No cheating.
- Before trouble: posts, patrols with pauses, turning heads, chatting. Never frozen, never clairvoyant.
- Suspicious: stops, turns, looks. Searching: goes to look, usually in pairs, another covers. Alerted: cover, call it in.
  Engaged: fights by role: hold, suppress, flank, fall back when hurt.
- After losing you: search outwards from the last place, then a wary guard, never relaxed again.
- The player should be able to tell why each one did what he did.
