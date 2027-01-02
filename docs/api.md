# The rules library, from the caller's side

Everything is in `Hexcom.Rules.Battles` (the battle), `Hexcom.Rules.Grounds` (hexes over a site, sight lines, paths) and
`Hexcom.Rules.Sites` (the authored battlefield). `Hexcom.Rules/Old/` serves only the old Board and goes with it.

## The types

| Type | What it is |
|---|---|
| `Battle(site, roster, seed)` | the referee. `Phase`, `Active`, `Window`, `Plan`, `Commit`, `Answer`, `Log`. Holds the truth |
| `SideView` = `battle.View(side)` | **what a screen or a mind reads.** Own soldiers, contacts, events, reach, hex reports, shots from elsewhere |
| `RosterEntry`, `SoldierStats`, `Firearm`, `Armoury` | who is there and with what. `Title` is what to call somebody instead of the word for his `Role` |
| `OutpostRoster.Build(…, model, force)`, `Force` | the roster of the raid: `Trainees` (the default) or `Specialists`. Give it the same `MindModel` as the mind |
| `Soldier` | one of your own, read only: hex, facing (compass degrees, any angle), stance, HP, `Ap`, `Bank`, weapon, `Alertness`, `Activity`, `Record` |
| `Contact`, `Rung`, `MindReading` | what is known of an opponent, and of his mind |
| `Where` | where somebody stands: his `Hex`. A hex is one by itself |
| `Awareness`, `NoticeLevel`, `Noticed` | what a guard knows, and what he would make of one of ours in a hex |
| `Order` and its kinds | `MoveOrder TurnOrder LeanOrder StanceOrder FireOrder DrawOrder KnifeOrder ReadyWeaponOrder OverwatchOrder ArmAmbushOrder SpringAmbushOrder ThrowOrder ThrowInOrder WindowOrder DoorOrder UseOrder CallOrder LeaveOrder DeclareOrder PassOrder EndTurnOrder` |
| `OrderPlan` | cost, points and bank left, refusal in the player's words, witnesses, and the move, shot or blast in detail |
| `ReactionWindow`, `ReactionOffer`, `ReactionOption` | a moment waiting for answers |
| `BattleEvent` and its kinds | what happened (Events.cs) |
| `MissionState` | core, exits, alarm, relief, verdict, statistics |
| `IMind`, `MatchRunner` | something that plays a side; a headless match |

Units: metres (X east, Y up, Z south), compass bearings (0 north, clockwise), ticks (1 AP = 1 tick = 0.1 s). Soldiers are ints.

## A turn

```csharp
var battle = new Battle(site, roster, seed);
var view = battle.View(Side.Player);
var seen = 0;

while (battle.Phase != Phase.Over)
{
    if (battle.Phase == Phase.Reaction)                  // battle.Window is open
    {
        foreach (var offer in battle.Window!.Open.ToList())
            battle.Answer(offer.Reactor, offer.Suggested); // the last answer sends the battle on
        continue;
    }

    var plan = battle.Plan(new MoveOrder(hex, Gait.Crouched)); // free of side effects: call it on every hover
    if (plan.Allowed) battle.Commit(plan.Order);
    else battle.Commit(new EndTurnOrder());

    foreach (var e in view.EventsFrom(seen)) Play(e);
    seen = view.LogLength;
}
```

**Our turn and then theirs.** `battle.Turn` is the side whose turn it is; ours is always first in a round. In ours `view.Choose(id)` makes any of ours who is up the `Active` one, as
often as you like and for nothing; what each has left stays his. `EndTurnOrder` ends the turn of the whole squad, and everybody banks what he has left. `PassOrder` is one soldier
done for now: the next who is not (`Soldier.Acted`) is active, and he himself can be chosen again. `view.AllThrough` says that nobody is left to choose by himself; it ends nothing.
The guards then have theirs one after another, each with his own `EndTurnOrder`, and the log has `SideTurnBegan` and `SideTurnEnded`. Initiative, the order list and its keys are gone.

`Commit` works everything out at once and logs it; the picture then plays the log at its own pace. A window can open in the middle of a
move: `Commit` returns with the mover part of the way, the log up to that moment, and `Phase == Reaction`. If `Window.Asked` is the
player, ask; if hostile, let its mind answer. After the last `Answer` the move goes on, perhaps to another window.
The player is only asked when it matters (below); every offer has a `Suggested` option and a `Hold` option.

**When the player is asked.** The squad's soldiers settle most moments themselves, without a window. One opens only for
- a shot of at least 15% (`ReactionRules.AskChance`); while nobody knows of the squad (`view.Hidden`) only for whoever has been told to watch or lie in ambush;
- getting down, when the mover is a danger to him: he is alerted (and getting down would hide some of him), or on the way he is going he will notice him;
- a call, when this is the first opponent he has met and none of the others has an inkling of him;
- an ambush, which closes only on a shot of 15% or more, or on the signal;
- **stopping somebody** (`ReactionKind.Interrupt`): see "Quiet ways". `Subject` is the guard, who is doing nothing but standing there, and `Ends` how long there is.

Otherwise he does nothing. He never fires unasked. A shot let go is not offered again in the same enemy turn
unless it gets 15 points better. Hostile minds are asked everything.

`Suggested` never is a shot while the raid is a secret (no shot, no alarm, nobody readable alerted) and the man has noticed nobody; on overwatch, unless he is
about to see the watcher. An ambush always suggests its shot: the player gave the word.

**The way in.** `new Battle(site, roster, seed, start: "rear")` puts the squad at the start places of that `Place.Group` ("gate", "gap", "rear", "pad"):
one each, in the roster's order, or all together round the first if there are fewer places than soldiers. Left out, the roster decides. A way the site does not have throws. `MatchRunner.Play` takes it too.
`Commit` of a refused order does nothing and returns the refusal.

## A move is points and ticks

Soldiers go in twelve directions: the six neighbours (1 m) and the six diagonals between them (1.73 m). A `PathStep` has the hex, the
exact `Spot` for the feet, the `Tick` it is reached, the bearing and the kind (walk, vault, ladder, stairs, doorway). Draw the points; do
not assume a hex every 5 ticks. Near a wall the spot is a little off the hex's centre, so bodies never stand in walls: use `Spot`, or
`Field.Stand(hex)`, never `hex.Centre`.

## Looking out

`SideView.Peek(Hand side)` plans the one that fits where he stands and looks: a shut door right before him opened a crack, otherwise a lean to that side. Commit the plan's own `Order`.

- **`LeanOrder(Side, Far = 1)`**: out past the corner beside him, on the side as he looks now, or, without one, up to 0.3 m aside. 3 points each time he goes out; `Far` in quarters, and changing it
  while he is out is free; `Far: 0` is back, free. Any step, a change of stance, overwatch and the end of his turn take him back first.
- **`DoorOrder(id, DoorState.Crack)`**: opens a shut door a hand's breadth and puts his eyes to the gap. 6 points, heard 3 m. He sees a slice of about 30°, straight in; a `LeanOrder` to the right then
  moves his head beside the gap, and what he sees to the left, by quarters and free. `Far: 0` takes his head away and leaves the door as it is; to look again costs 3 and is not heard.
- **From a crack**: `DoorOrder(id, DoorState.Shut)` 2 points, 3 m; `DoorOrder(id)` opens it for the other 2, 8 m; `ThrowInOrder` as from a shut door, for that much less.
- **The plan**: `Cost`; `Heard` in metres (every `DoorOrder` has it, 0 is not at all); `Witnesses`; `Peek.Eyes`, where his eyes would be, `Peek.Round`, false when there is nothing to look round
  here and he only leans aside, and `Peek.DoorId`. A `DoorOrder` to `Open` has `Door` as before.
- **Refusals**: "Locked", "It stands open", "He has to stand closer, before the middle of it", "Too far away", "Too big to open a crack", "He is looking through it already"; "There is no room to lean",
  "He is there already", "He is not leaning".
- **While he is out**: `Soldier.Lean` is the place of his eyes, not of his feet; `Leans` side and share; `PeeksAt` the door. He sees, shoots, throws and calls from there, whichever way he turns, and shows
  0.2 there. The log has `Leaned` (`Eyes` null when he is back) and `DoorMoved` with `Crack`; `Field.StateOf` and `IsCracked` say how a door stands.

## Events

In order, with `At` in battle ticks (when it begins) and `KnownTo`. `View.EventsFrom` has already filtered them. Rules for the picture:

- `Stepped` covers `At` to `At + Ticks`. For an opponent it comes only when he is in view at one end; `ToView` false means fade him out.
- `ShotFired` is one round, one event each. If your side could not see the shooter you get `ShotGlimpsed` instead: an end, and `From`, which is only the nearest of the eight winds it
  came from (a point 20 m that way from the end, never on the line of the shot). For a wall `Face` says which way the side faces that was hit. A far one is told only if your side can know of it.
- `Hurt` and `WentDown` follow the round that did it, at the same tick. `By` is null for a side that did not see who it was; then the log has one event for each side.
- `ContactChanged` carries the whole new `Contact`: move the marker or figure from it. `NoiseHeard` is a sound marker.
- `Reacted` names the reaction; its shot, turn or call follows as ordinary events.
- Turn, stance, door, glass, alarm, grenade, core and exits each have their own.

## Doors, windows and the power

`view.Field` is the ground **as that side knows it**. A door somebody else moved stands there as it was last known to stand, until one of the
side sees it, hears it from within 10 m, or sees somebody through it. `battle.Field` is the truth: for the referee and tests only. Draw doors and
glass from `view.Field` and the view's own events.

- `DoorMoved` and `GlassBroken` come to each side separately. `FoundSo` true means it happened earlier, unnoticed: set it so, without sound or
  movement. `By` is null unless the doer was seen.
- `WentDown.FoundSo`: a body come upon. `ShotFired.StruckSoldier` is null when the round struck somebody your side cannot see. It is then told as if it had gone
  on past him: `End` and `Struck` are what it would have come to.
- `SeenCalling`: an opponent in view is on the radio or shouting. Your own side's calls are `WordPassed`, which the other side never gets.
- `UseOrder` at the generator (`PlaceKind.Power`) sets `Mission.PowerCut`, for good: every `Matter.Field` wall is gone, the alarm panels are dead,
  the lamps should dim. `PowerCut` goes to both sides. Every guard is warier, and the nearest who is not alerted is suspicious of the
  switch and goes to look.

## Knowing

**Ours.** Whoever one of ours sees all of them see. Each looks all round, 40 m, and needs a line. `view.Contacts` is the squad's picture and the same for everybody; `ContactsOf(id)`
differs only in `InView`, which is that soldier's own line. Draw a solid figure while any of them has the man in view; a faded one at `Place` when not, until one of ours sees the place
empty (then the contact is gone); below `Rung.Alerted` it was only heard: a sound marker `Blur` metres wide, for three rounds. A shot needs the shooter's own line: otherwise the
plan is refused with the reason, "No line from here: he is behind the freight pod", or "Nobody sees him".

**Theirs.** Each guard is for himself `Unaware`, `Suspicious` or `Alerted`: `Contact.Mind.Awareness`, as last seen, and null if it cannot be told; `Mind.Warier` that he has been suspicious
before. No dice and nothing that builds up:

| | standing, walking, running | crouched |
|---|---|---|
| alerted, in the 120° before him | 12 m | 7 m |
| alerted, all round | 3 m | not at all |
| suspicious, in the 120° before him | 25 m | 15 m |

Half of it out of a lit room, one and a half times for a warier one (not the 3 m). He hears a walk at 6 m and a run at 12 m and is suspicious. It counts at every step, and where each
of ours stands when our turn ends.

- `view.EndsBlind(move)`: its way ends with a room before him that nobody of the squad has looked into in this round or the two before, and none is in, by an open door, an arch or a window (`Battle.Unlooked.cs`).
  A door the move itself opens is in `OrderPlan.Door`; `Door.Gas` says that gas the squad knows of comes out (`ReachesHim`, `Others`), and `OrderPlan.IntoGas` that the way goes into some. `view.NoticesHim(soldier)` is what each known guard sees of one of ours where he stands.
- `view.Notices(hex, gait)` says which known guards would make what of the chosen one there (`Guard`, `Notice`, `ByEar`, and `InView`: if false it holds if he is still there), and
  `view.NoticeMarks(hexes, gait)` the worst for each hex: the marks on the ground. The battle asks the same question, so **what is marked is what happens**. `Plan(...).Witnesses` is the same
  for a whole order. Nothing is said of guards nobody has found.
- **Suspicious**: he stops where he is, looks, and goes to see on his turn. He tells nobody until he has found something. Two of his turns with nothing found and he goes back, warier.
  Where he can get no nearer he looks for one round and no more.
- **Alerted**: he has seen one of ours, was shot at or hit, had a blast within 10 m, found a body, heard a shout from an alerted one within 25 m, or hears the siren. He sees as ours do
  from then on, and does not cool down.
- **A call on the radio alerts nobody.** It makes whoever it reaches suspicious with a place, and so do shots heard from anywhere. Whoever is in charge (the officer, else the sergeant)
  sends one or two of the nearest who are free; the others stay at their posts, look that way and are wary. With each further call he may send more, and as his third order has the alarm
  raised, which takes its time and can be stopped. The siren alerts everybody.
- **A man down** (`Soldier.Shaken`). Who knows that one of theirs is down, or has heard one of ours shoot, stays suspicious for the rest of the raid, however quiet it is. Whoever is in charge then waits
  for no further call: he sends two, two more when he has heard nothing for two rounds, and from two rounds after the loss has the alarm raised by the nearest who is free; at once if there is nobody to
  send. Who is sent goes from cover to cover from 45 m on, and the posts keep their man.
- `view.Hidden`: nobody is alerted, as far as the squad can know.

`AskRange(soldier, hex, stance)` and then `Ranges.Answer(question)`, on any thread, give the chance of a shot from there at a man standing in every hex of the site,
and whether he would be seen: some 20 ms for all of it.
`Report(hex, stance)` gives a line to every known opponent (for hover sight lines) and the danger of standing there.
`Plan(...).Witnesses` says which known opponents would see or hear the order. `Plan(...).Threats`, on every order, says who already knows of him, as
far as can be told, and could shoot him while he does it or where it leaves him, with about the chance of a standard shot. A door the order itself
opens, or smoke it throws, is not reckoned with there.
`CouldFire`, on a move, has those last known to be suspicious who would be alerted on the way and then have a shot at him: `OnTheWay` is the best of it from that step on, and
`IfLooking` says that it is so only if the man has turned since he was last seen. An alerted one is among the `Threats`, with `OnTheWay` too. It never says that somebody is on
overwatch, for the squad cannot know.
`Back`, on a shot, the knife, a throw, a door, a lean and a move, has the known guards who could **fire at him for it before their own turn**, the worst first (`ShotBack`): `Chance` and `DownChance` with the
health he has, `Damage` of one hit, `Mode`, `InView`, `IfLooking`, and for a move `At`, where on the way it is worst. In it are the alerted ones with a line, who may be waiting for him and may take aim, and
those whom the order itself would alert: these have a snap shot at most, and stare for two seconds first if they were shot at. `view.MayFireBack(enemy)` is No once he has been seen to fire out of turn
since his last turn, and null for somebody nobody has a place for. It is not said who is waiting or has the points, for the squad cannot know. It says all that `CouldFire` does, and more.
`Witnesses` of a shot and of the knife name those who have the shooter plainly before them, and those who would see or hear the man fall, if it may well put him down.
`Door`, on an order that opens one and on a move through one (the first on the way), has in `Lines` the known opponents who get a line to him only through
it, with their chance, and in `Unseen` whether it leads indoors where nobody of the squad has looked in this round or the two before (2 m behind the door, through a
window or another door too). Neither says a word about anybody the squad does not know of.
`Plan(a move).Move.Shots` has the best three shots he would have from its end, with the points left. `StoppedBy` on a shot, a threat and an exposure
says why somebody can be seen and not hit: the energy fence stops everything, a pane only the first round. A shot is promised only when `Refusal` is
null and `Affordable` true. Shots and threats at somebody out of view
suppose him still where he was last known to be: show `RoundsOld`.
A mind should decide from `ContactsOf(me)`, and declare what it is doing with `DeclareOrder` (free).

## Quiet ways

All on trial, each with a switch in `RuleBook.Quiet`: `Knife`, `Pistol`, `Gas`, `Moment`, `RollCall`, `TellsOfFalls`, `WarnsAtDoors`. With a switch off nobody has the thing, and it is as before.

- **Second weapon.** `Soldier.Main`, `Sidearm`, `Drawn`; `Weapon` and `Loaded` are what is in his hands, `LoadedIn(weapon)` either, `SidearmMagazines` what is
  left for it. `FireOrder(target, mode, Sidearm)`: true or false picks the weapon and has the drawing in its price; null is what he holds. A mode's name is looked
  up in the weapon picked. `DrawOrder(bool)` only takes it in hand. `OverwatchOrder` and `ArmAmbushOrder` take `Sidearm` as well, the drawing in their price; whether a shot out of turn
  puts a man down is said for the moment it lands, by what he will have seen of the one who waits. `ShotFrom` takes `sidearm` too. `ShotPlan.Weapon` says which, and
  `Unsuspecting` that he is off his guard (suspects nothing; or, within 8 m, has just been startled or only heard something) and a hit puts him down: show `DownChance` beside `Chance`. Refusals: "He has no second weapon", "No magazine left for it".
- **Knife.** `KnifeOrder(target)`, `OrderPlan.Knife`: `Chance`, `Sure`, `From` (`Unawares Behind TheSide InFront`), `StepsTo` if he takes a last step for it (a
  `Stepped` before `Knifed`). Refusals: "He has to be right beside him",
  "He is looking straight at him", "Something is in the way". The forecast goes by what can be read of him; the outcome by what is so.
- **Gas.** `ThrowOrder(hex, GrenadeKind.Gas)`, `Soldier.Gases`, `OrderPlan.Gas`: `Cloud` (shape and `Covers`), `Thin`, `Closed`, `GoneRound`, `Core`, `Landings` and
  `Inside`, everybody believed to be where it goes, with `Chance` to cough and to be `OutCold`. `SideView.Gas` is what the side knows to hang there: `Reach` leaves it out,
  and a `MoveOrder` into it is allowed with a warning. `Soldier.Coughs`; orders he cannot give are refused with "He can do nothing but cough".
- **Out cold.** `Soldier.OutCold` is `Down` with hit points left. `WentDown.OutCold` tells the two apart, in the debrief too; statistics count both as down and have `SquadCold` and `HostilesCold` besides.
- **Time to stop him.** `SideView.Pressing` lists whoever in view is `Staring`, `Acting`, `Calling` or `AtTheAlarm`, with the ticks he still needs. `OrderPlan.InTime`, on a shot or
  the knife at such a one, says whether it lands first; for one who stares it counts to the soonest anything could come of it. `EndTurnOrder`, overwatch and ambush warn: "By then
  the alarm goes". The clock moves with orders and with the unused points of whoever ends his turn, and stops while you think.
- **Events.** `Knifed`, `WeaponDrawn`, `GasGrew` (again under its id when a door lets it spread), `GasGone`, `Coughing`, `Recovered`, `Stared(Soldier, Whom, Ticks)`, `SeenCalling.Takes`
  (0: said already), `CallCutShort`. `WentDown.Quietly` and `Hurt.Quietly`: no cry. `GrenadeThrown.Kind` is `Gas`. Noises: `Muffled` 14 m, `Struggle` 3.5, `Fall` 6,
  `Canister` 8, `Cough` 8.
- **The officer calls round.** `RadioTalk` goes to the squad if one of them hears it (a handset within 8 m, also on a dead man's belt: `Place`, `Blur`; or on his own set,
  `Soldier.Listens`: `Place` null). `Topic.RollCall`: `Answers`, `Unanswered`, and `Silent`, those of them the squad has met. `Topic.GoAndSee`: somebody is sent to `Where` to see
  after `Silent[0]`. Whoever speaks within 8 m is besides a `NoiseHeard` (`Voice`), and in view a `SeenCalling` with `Calmly` true: he reports nobody, and there is nothing to
  stop. The garrison has it as `WordPassed` with those topics; `MindModel.CallRoundEvery`, `Unanswered` and `LooksFor` are its numbers.
- **Behind a door.** `NoiseHeard` of a `Fall` or a `Cough` has `Behind`, the shut door it came from ("Somebody falls behind the door"), or null. A fall says nothing of who it was, and he stays a contact.
- **Throwing in at a door.** `ThrowInOrder(doorId, hex, kind)`: open it, throw gas, a frag or smoke in, pull it shut, one order of 42 points (57 with a frag; 8 less at a door
  that stands open). `view.BestThrowIn(doorId, kind)` picks the hex for whoever is up and gives the plan. The plan has the usual `Cost`, `Throw`, `Blast`, `Gas` or
  `Smoke` (with whoever of ours would be hit or breathe it, reckoned with the door shut), `Door` (`Lines`: known opponents who could shoot at him through it; `Unseen`: nobody
  has looked in there), `Witnesses`, `Warning`, and `In`: `Opens`, `OpenAt`, `ThrownAt`, `ShutAt`, `StandsOpen` (points), `DoorHeard` and `Heard` (metres), `Thin`, `Inside`
  (`Soldier`, `InView`, `StillThere`, `RoundsOld`: who is known of in there; empty is not nobody). Refusals: "Locked", "Too far away", "That is not behind the door",
  "Dunne stands in the doorway: it cannot be shut", and those of a throw. The log has `DoorMoved`, `GrenadeThrown`, `DoorMoved` at their own ticks, then what goes off.
- **Windows.** `WindowOrder(paneId, gait)` from right before an unbroken one: breaks it with the butt (12 points, heard 15 m) and climbs through, one order; `Move`, `Witnesses` and
  `Warning` as for a move. Ways never lead through an unbroken pane by themselves.
- **Who goes on watching.** `view.GoesOn(soldier)`: the arc he takes up again when the turn ends and its price, or null. `view.Behind(doorId, hex)`: pointing there means in at that door.
- **Doors.** `Warning` of a `DoorOrder` that opens one, and of a move through one: "11 left: nothing to answer with", when what is left is less than his quickest shot.
- A silenced shot does not end the secret: `FirstShotRound` is the first loud one. A guard who calls or stares is not told that he is watched.

## Quickness

About 5 µs for a new sight line, remembered until a door moves or a pane breaks; about 2 ms for a turn's reach; a hover (`Plan` of a move and
`Report`) well under a millisecond. One caller at a time: reading a view fills caches. There is no static state, so battles may run side by side.

## The audit

`StressTests` plays random battles and checks after every order that nothing impossible happened and nobody knows what he could not (`Audit.cs`).
Two run with the suite; `HEXCOM_STRESS=1-50 dotnet test rules/Hexcom.Rules.Tests --filter StressTests` runs those seeds (and, without the filter, the long versions of the other slow tests), and several such ranges can go
side by side.

## Choices

- **Ours, and guards who are alerted, lean all round** to see and to shoot. A guard who is not alerted does not see a head put out past a corner, so looking round one is safe.
- Creeping makes no noise and does not count within 3 m, or nobody could come up behind a guard with a knife.
- Guards do not turn in our turn, whatever they hear: the marks stay true until it ends. One who is walking stops where he notices something.
- A shot by ours needs a line and the weapon's range, and may go beyond 40 m at somebody a mate sees.
- Turning is free for ours and is only for the picture, the arcs and the knife. Guards pay for it.
- In their turn the alerted go first, then those who are nearest to somebody they know of, then the rest in a fixed order, which gives away nothing.
- The guards give no hand signals: what an alerted one sees the man beside him learns by a shout, and a shout is heard by ours too.
- An alerted guard with no mate within 25 m does not walk up to where he thinks one of ours is: he goes to where he sees the place from behind something, and waits there.
- The two turns without finding anything count from when he no longer gets nearer to the place.
- A suspicious guard goes as far as 30 m from his post to see what it was, since he can notice somebody at 25; with a man down he who has a post goes no more than a few steps from it.
- Whoever was not alerted when our order began answers it with a snap shot at most, whether he was shot at or has only now seen somebody.
- A sentry who has looked the same way for a round or two has a look to one side, and the next time to the other, so that whoever waits for a chance beside him waits two rounds or three.
- A figure seen going out of sight stays where it was lost, however far he would have gone since.
- Whoever stares at one of ours is off his guard for as long as the plan says, whatever he then does, also if nothing comes of it.
- An ambush is sprung in our own turn with the points each has left, in theirs with what he kept.
- `LeanOrder` and the crack of a door stay, with their prices; to see past a corner nobody needs the order any more, but from a crack the eye goes where it is put.

- Three paces, `Gait`: `Walk` 6.5 points a metre, heard to 6 m; `Run` 4.3, heard to 12 m; `Crouched` 9, not heard; the player reads "sneak" (`MovePrices.At`, `NoiseRules.Of`). Whoever has run has no aimed
  shot (`FireMode.Careful`) for the rest of that turn, `Soldier.Ran`; on his way he is `ShootingRules.Running` 20 points harder to hit, a walker 10. Nothing of it reaches the next turn
  or the bank. `OrderPlan.Running` says it in words for a run.
- **Shots out of turn hold what they promise.** `ReactionOption.Shot` is the chance at the worst place a guard may stop at before the shot lands (`IfHeStops`); if at one of them there is no
  line, `MayHold`. Whoever finds no line, or nobody, when his moment comes keeps the round, the points and his one shot (`HeldFire`, and an ambusher his arc). An ambush asks one man at a
  time, the best shot first, the next when that one has landed: one window after another, each with one offer.
- **Glass.** The chance of a single round through a pane is 0 (`ShotPlan.BreaksGlass`, `Rounds` empty), of a burst what is left after the first round; the same in forecasts, range and for guards.
- `view.Surest(soldier, weapon, target)`: the slowest way of firing he can still pay for, drawing it included. The pistol comes up with that.
  Whoever has the core pays for a run what a walk costs.
- The guard of the core goes to where he sees it when smoke comes up within 14 m of it, and holds the door on that side (`MindModel.KeepsCoreInSmoke`). Who is sent to cut
  off somebody who has the core walks the last 20 m and keeps 45 points, of which the bank makes a shot (`ShotKept`); no guard runs a way under 15 m in a fight
  (`WalksUnder`), but for the alarm.
- A guard told to hold them who sees them only through a fence of force, which stops everything he fires, looks for another line after a round of it instead of holding on.
- From 28 December the careful bot goes into a room that is held, or that the briefing says is guarded, only after something was thrown in (gas while nobody has noticed
  them, else a frag, else smoke; at a shut door with `ThrowInOrder`, and to gas they go in when it is gone), or with nothing left to throw together and with the door watched. It knows no more than a player. *Its figures from before and after that day
  cannot be compared*: a higher one says that it plays better, not that the raid is easier.
- Whoever runs into somebody he had not seen opens the door between them first, if there is one, and pays for it. He does not try the same hex again that turn.
- A crack lets looks, rounds and beams through, but nobody, no gas and no more sound than a shut door. Opponents learn of it if they look at it from within 6 m (`Noticing.CrackMetres`) or
  are within 3 m; then it is a sign like an open door. Of somebody behind it shows from far off a strip no wider than the gap; of him who has his eye to it, his head.
- A move through a door that stands a crack open pays for the whole door. By `DoorOrder` first it is the rest only.
- **Somebody in the line of a shot** stops the round. `ShotPlan.Covered` is how much of the target he hides, and is out of the chances; `Risks` whom of one's own the burst may hit, by name and chance,
  also in `Warning` ("May hit Reyes 35%"). Nobody fires unasked above `Reactions.FriendRisk`, a tenth; the player may tell him to. Those within 2 m of the shooter are hit only if they stand right in the way.
- `MoveOrder.KeepFacing`: he goes with his eyes where they were, and does not turn to somebody he comes upon either. At a run only forward and aside, "He cannot run backwards".
- `Stepped.Gait` says how each stride is made. A step aside to let somebody by is a walk.
- Facing is any compass bearing. A guard pays 4 points a sixth of a turn, and a shot of his has no turning in it: who is alerted sees all round.
- A walk through a shut, unlocked door opens it as part of the move, at the price of opening it. A locked one is kicked in with `DoorOrder`,
  loudly, by the squad, and locks no more; the hostile side has the keys.
- A way planned through a door that has been shut since stops at it, and the points not spent come back.
- A hostile who finds a door or a pane not as his side left it is suspicious of the place (`LearnedBy.Sign`). The squad gets no such contact, since guards use their own doors: it only
  learns how the door stands.
- The switch works once and for good, and only for the squad. A relief team already called still comes. Dim lamps do not affect sight.
- A guard who is not alerted never has anybody in view: what he is suspicious of is a place.
- A shot or a blast within 35 m tells who hears it roughly where (60, blur 0.12 a metre); further off it is only shooting, that way: 35, blur 0.3 a metre. Either makes him suspicious and
  no more, friends of the shooter too; a blast within 10 m alerts.
- Told news is as old as it was with the teller (`Contact.RoundsOld`). A soldier reports by himself only what he saw this round or last, and not when
  he has just gone on overwatch: then it waits for his next turn. Only guards report. `OrderPlan.BankAfter` counts it.
- `CallOrder` with a `Topic` (`CoreGone`, `ManDown`, `Shooting`, `Orders`; for the officer also `RollCall` and `GoAndSee`) is the garrison's news other than contacts, at the same price and overheard the same way. The
  referee refuses what the caller cannot know: the core only if he has seen the stand empty or been told; a man down if he fell within 13 m or in his
  sight or was found; shooting if he heard some in the last two rounds; orders never. It makes no contact. It alerts nobody, like any other call.
- The relief takes 9 rounds from the alarm on Normal and Hard, 11 on Easy, and 4 more if the squad came by the gate (`MindModel.ReliefAfter`, `GateGrace`). A battle set up without a level has 5.
- `OrderPlan.TurnsTo` is the way he turns for a door, switch, panel or the core: at a door the middle of the opening as he sees it from there. `Turned` comes
  before `DoorMoved`. A walk through a door keeps its own facing.
- **Work at the core.** `UseOrder` on the core in its stand puts in what points he has, up to what is left (`Prices.TakeCore`, 20; 95 was tried) and what can still be done this
  round by everybody together (`Prices.CoreARound`, 0 for no limit, which is the default; 50 was tried). `OrderPlan.WorkLeft` is what would be left after it (0: he has it; null for every other
  order), `Cost` what he puts in, and `Warning` says it in words, with both on: "45 of 95 points of work left after this, no more than 50 in a round. What is done stays done".
  Refused: "The next lock lets go next round: 45 of 95 left". `MissionState.WorkLeft`, `WorkNow` and `WorkInAll` are for the card and the marker. The log has
  `CoreLoosened(By, Left)` each time, and `CoreTaken` after it when nothing is left. Guards who hear it get `NoiseHeard` with `NoiseKind.Work`.
  A dropped core is still picked up for 8.
- **The locked stand** (`Mission.StandLocks`, off). With it on and the alarm up, `UseOrder` on the core takes `Prices.TakeCore` and all he has left: `OrderPlan.FreeNextTurn`,
  `Warning` "Alarm: the stand is locked. Free at his next turn", `CoreUnlocking(By)` in the log, and `CoreTaken` right after his next `TurnBegan`. Hit but on his feet he goes on;
  if he goes down the next has to start again. `MissionState.StandLocked` and `Unlocking` say so.
- `Minds.Runner` is a yardstick, not an opponent: runs in and out and never shoots. If it wins half as often as the bot, running is too good.
- `SideView.ExitAt(hex)` is the way out that can be taken from there. A refused `LeaveOrder` keeps its cost and says "6 m short of the way out" or "5 points
  needed, 3 left".
- One shot out of turn until his own turn comes: `Rules.Reactions.ShotsBetweenTurns` is 1, and 0 is for as often as his bank pays for, as it was. It counts from
  his turn and not from the round, or a man who had fired before his turn could not go on overwatch after it. Having fired he drops the arc he held.
  `SideView.MayFireOutOfTurn` says whether one of ours still may: points in the bank are no promise of a shot any more.
- A frag costs `Rules.Grenades.Ap`, 45, on trial (it was 30); smoke `Rules.Smoke.Ap`, 30. The minds throw one only if it does more than those points of shooting.
- `SideView.HealthSeen(id)` is what an opponent had left when any of ours last had him in view, and what every forecast of putting him down goes by.
- The officer, off on his round of the posts, goes to any sentry as likely as to any other, the gate and the pad included.
- **Trainees.** Both sides have `OutpostRoster.Trainee` and `Armoury.ServiceRifle`, at every level; `MindModel.Men` and `Kits` make a raid harder, and
  `Marksmanship` is for specialists only. The rifle fires no bursts: a burst with nobody better at it than anybody else is only another number to compare.
- `Role` says what somebody is there to do and is what the minds and the figures go by. It says nothing about his body or his weapon, so among trainees
  our four keep theirs, but `Title` ("Trainee") is what a player should read.
- An opponent whose weapon nobody has made out is taken to carry what most of his side carry: `SideView.UsualWeapon`.
- **Cover** is by the side of the hex: `Field.CoverOf(hex)[side]` is `None Quarter Half ThreeQuarters Full`, 0 to 4 quarters of him hidden (`cover.Name()` in words), side 0 to 5 in the order of `Hex.Directions` (from `Corner(i)` to `Corner(i + 1)`), for the
  shields. It is kept until a door, a pane or the power changes, which `Field.Version` counts. `Field.CoverAgainst(hex, from, out side)` is what counts against a shooter there: the
  same reckoning the very way he lies, so the two agree over the middle of a side; `side` is the one towards him, or -1. `Tall(side)`: too high to look over, which the quarters do not say. Doorways count as open, and `BeforeDoor`, `Door(side)` say that he would stand right before one.
- **Chance to hit** is a sum of whole points: `ShotPlan.Terms` has them (`Kind`, `Label`, `Points`), the weapon's first, and they add up to `Chance`. `Behind` and `BehindSide` say what he has
  against this shot, `Flanked` that he has nothing (also in `ShotAfter` and `SideView.Exposure`). Whoever suspects nothing has no cover and is not called flanked. How much of him shows is no
  part of it: `Exposure` above 0 means only that there is a line. A move, a reaction, a forecast, the range overlay and the guards all take the same sum (`Battle.Chance.cs`, numbers in `ShootingRules`).
- Bursts climb: `ShotPlan.Rounds` has each round's chance, 12 points less than the one before. Every shot (one `FireOrder` or one shot from the bank)
  after a man's first in the same turn, whoever's turn it is, is 20 points worse, and a frag grenade counts as one. `ShotPlan.Chance` is the first round's.
- What somebody leaves behind is not where he is. A blast, a pop of smoke, a door or a pane found otherwise, a body: none moves a contact that the side has
  of him. Guards who had none at all grow suspicious of the place (35, `LearnedBy.Sign`); the squad gets no contact from any of them, only the event.
  A shot, a step, a voice, a kicked door and the generator's switch do tell where the man is, for he is there.
- Somebody hurt out of the other side's sight cries out: `NoiseHeard` with `NoiseKind.Cry`, 20 m whether it kills him or not, by the usual rules of hearing.
  One burst or salvo, one cry. If the side has him as a contact already, that contact moves to the place of the cry; if not, it gets none, since a cry says
  neither who nor how badly. A side that saw him hurt has `Hurt` instead. A voice overheard moves the contact likewise, whichever of the side hears it.
- `OrderPlan.Throw` says how a frag or smoke grenade goes: `From` (over his feet, or out where he leans), `Peak` (rise above the straight line, one of
  `GrenadeRules.Peaks`) and `Leans`. `GrenadeThrown` has the same `From` and `Peak`, and `Leaning`. All of it comes from one function, `Battle.ThrowAt`,
  asked over the ground as the thrower's side knows it. A refused throw says what the usual arc runs into.
- **A man killed unseen is still reckoned with.** Until one of the other side sees the body, he keeps his contact, his part in a grenade's forecast and his faint mark, and all of it fades as it would for somebody who had walked away.
  `SideView.Mission` counts only the dead the side knows of until the raid is over. `Soldier.Record` counts everything: it is for the debrief.
- **Reasons.** A move too far for this turn is refused with "Too far by 23 points: the way goes round by the fence", and `OrderPlan.Far` has the same in
  parts: `Cost`, `Short`, `Metres`, `By`, `Turning` and the whole way in `Steps`. The way is named only when it is a quarter longer than the straight line and
  2 m more. If no way goes there it says so, or that a locked door is in it. `OrderPlan.Short` is what is lacking for any order. The first such question after
  each order takes about 7 ms, all others none: ask one while the referee is idle.
- `SideView.ThrowFrom(soldier, hex, stance, at, kind)` is the plan of a throw from a hex he could walk to, with the points he would have left there and the
  doors as they stand now. Refused, it gives the same reason that he would get on the spot, or that the hex is too far.
- `ShotPlan.Earlier`, `WorseBy` and `Worse` ("Second attack this turn: 20 points worse") say what his earlier shots and frags this turn take off the chance.
- A grenade does 22 at the centre. `BlastPlan.Landings` lists every hex it may burst in, falling short included, and each `BlastVictim` has the least
  and the most it may do him, the chance that it hurts him and the chance that it puts him down. The warning says if one of ours could be caught.
  An opponent out of view may have gone: `StillThere` (0.8 this round, 0.6 of that for each round since; 0.95 and 0.9 for a post not known to be
  roused; less for a rough place) is in the chances and the expected damage already, and `RoundsOld` says how old the sighting is.
- Putting the power out brings the relief 5 rounds later, unless the alarm brings it sooner. The plan's warning says so, and `PowerCut.ReliefRound`.
- The squad knows from the start which way the relief will come: `Mission.ReliefBy` is the place, and `From` on `AlarmRaised`, `PowerCut` and
  `ReliefArrived` its name. How long it takes is `MissionRules.ReliefAfter`: whoever sets up the battle gives it by difficulty and way in.
- Out of a lit room (a lamp of the same building reaches him) he sees half as well beyond 8 m, anybody outside it, until the power is cut. Both sides.
  `Witness.FromLitRoom` says that a forecast is milder for that.
- Whoever was on overwatch and gives no order but to end his turn goes on watching the same arc at the same price: `OrderPlan.Keeps`, and
  `Soldier.Watches` during his turn. Any other order ends it. The same goes for an ambush (`HeldArc.Ambush`), which
  also ends for everybody it was sprung for, whether or not he fired.
- An alerted guard surprised by somebody within 4 m of him or about to be, and any of ours so surprised, has his whole bank and loses no beat.
- **Leaning.** `Field.LookAt` and `Field.Exposure` take `eyeLeans` and `bodyLeans`; without them the answer is plain geometry. Do not ask them for who
  sees whom: that a man leans depends on how awake he is and where he faces, and `Battle.Leaning.cs` is the one place that says so. What is
  told of it: `ShotPlan.LeansTo` (where his head would be) and `AtLeaning` (the target's head is all there is to hit), `ShotAfter.Leaning`,
  `ShotFired.Leaning` (its `Muzzle` is out there), `RangeAnswer.Leaning` for each place, and on a line of a `Report` `Leaning` (he leans, `Eye` is his head),
  `ShowsLeaning` (yours is what he would see, `Body` is that head) and `SeenLeaning` (you would lean to see him). `Report` takes it that you look at each
  opponent in turn; pass `facing` to have it as it is with your front one way. `Field.LeansFrom(hex, stance)` gives the places a head can go.
- A corner counts if it is within 0.95 m of where he stands, and his eye then goes 0.2 m past it. That is 0.75 m from its own place at the middle, more than
  the half metre first thought of: with half a metre many corners would have had no hex to look round them from.
- Whether an opponent leans is known as he was last seen, awake or not and facing where. Somebody only heard is taken to lean when he would shoot and not to when he
  is the target.
- A move of ours runs to its end whoever comes into view.
- Smoke is `ThrowOrder(at, GrenadeKind.Smoke)`, from `RosterEntry.Smokes` and `Soldier.Smokes`, at the price and reach of the other kind. The cloud (3 m,
  2.6 m high) stands at once and takes half of what is seen for each metre of it on the line from eye to chest: two metres hide a man. That share comes off
  `Field.LookAt`, so off everything worked out from it, aiming included. Rounds, beams and blasts go through. It stands thick for three rounds, the
  one it was thrown in counted, and thinly (each metre worth 0.4) for one more; it changes at the start of a round.
- `Field.Clouds` is the smoke there is, and on a side's field the smoke it knows of: a side that has not seen it plans without it. `Cloud.Over(point)`
  gives its true shape, bounded by walls, shut doors and panes. `OrderPlan.Smoke` has the cloud as it would stand and every line it would cut.
- `SmokeGrew`, `SmokeThinned` and `SmokeGone` go to each side that knows of the cloud. An opponent who hears the pop (15 m) or sees the cloud is suspicious.
  He gets no contact by it.
- Whether a door between two rooms stands open is noticed within 15 m, any other door or window within 60.
- Told and heard certainty stop at 70 and 60: nobody is startled by, or can shoot at, what he was only told.
- A surprise happens once, when a contact first passes 75, and again only after it has faded below 50.
- Overwatch answers a move, a shot or anything else done in the arc by somebody in view; the option waits for the best moment on the way left.
- Reactions are not themselves reacted to. After a shot from the bank a watcher keeps his arc only if the rules allow him another and he can afford it.
- Out of turn, calling it in is a choice made with the bank; on his own turn a guard reports by himself (8 AP) what he was alerted by. So one dealt with before his next turn never makes
  the call. Ours need no calls: what one sees all know.
- The first round through glass only breaks it. Somebody of whom anything shows is hit at full force: his cover has had its points. Wholly behind something light (a door, sheet iron, a
  crate) he takes half, and `ShotPlan.Through` says so ("through the crate"). `Damage`, `Least` and `Most` are what a hit does; no hit does less or more. `ShotBack.Damage` goes by the same.
- A near miss takes 5 points from the target's bank: that is what suppression is.
- A way goes round a friend if that costs no more than `Moving.RoundFriend` (10) besides; otherwise he squeezes past for `Moving.PastFriend` (4), which the plan
  has in it. `PathStep.Squeezes` is then the friend's id and `Room` the side of him to go by, as the walker goes; `PathStep.Over` is somebody fallen whom he
  steps over. `Stepped` has the same three, and tells the other side only of men it sees. A walk onto a body his side does not know of stops one step short.
- Nobody slips past an enemy closer than 0.6 m, or diagonally between two soldiers.
- Walking into somebody unseen stops the move, gives back what was not spent, and both know it.
- The verdict comes when nobody of the squad is left in play. `WithdrawOrder` ends it at once: those standing in an exit are out.
- A thing thrown in at a door goes off when the door is shut. For the points it stands open he is looked at every 10, and whoever notices may act by the usual rules; a shot
  that would come after the door is shut is not offered to those behind it. If he is stopped before it has left his hand nothing is thrown; after that it goes off, and the door
  stays open.
- Splinters are stopped by whatever stops a beam, but come through a thin door that is shut at half their worth. On the outpost every door of a building is of steel.
- The guards may throw in at a door by the rules, but do not think of it: their minds throw at 7 m and more.
- Gas that comes out at a door is breathed by whoever stands there. It was shown there before 28 December and did nothing.
- Whoever keeps the core has a habit, as long as nobody is near him or in his sight: two rounds he watches the first door of the room, one round the other, and every fourth round
  (every sixth on Hard) he walks across it and back with no door held. `MindModel.WalkByTheCoreEvery`.
- A body tells of its killer only to whoever has known nothing of him since the fall: somebody seen going away is not put back beside the man he shot.
- In a fight a guard runs when he is seen anyway, is under fire, or is still a good way off (`MindModel.CreepsUpFrom`); nearer than that he goes under cover at a walk. Open ground that is
  looked at is crossed at a run.
- `Nobody_in_a_whole_match_knows…` plays 21 raids with the audit. `HEXCOM_NIGHTS=1-50` plays that range of seeds by all four ways instead.
- **The relay falls silent.** When the core comes out of its stand with the power on, `RelaySilent` is noted: whoever is within 4 m of his post, of a place with a panel or of the switch, and everybody in
  the building, knows that it is gone (`MissionRules.SilenceNoticed`), and nobody who has it or where. The rest are told by radio, which takes its time and can be stopped. With the power off the relay is
  silent already, so nobody notices it at once (see "The dark" below). The hum and the lamps on the sets stop; the lamps of the yard do not.
- Whoever leads then sends his people to the ways out by what he heard last, one or two of them after the core by the likeliest way (`MindModel.OnTheTrail`). With nobody leading, whoever knows it goes by
  himself. The relief still comes by its own road, as the briefing says, and goes from there to the nearest way out.
- `MayFireBack` is No, Perhaps or Yes. What a guard has been seen to spend in his own turn counts against him; Yes needs somebody who had him in view all through it. Only what is seen counts, so he may have
  less than it says and never more.
- `ShotBack.Near`: somebody heard or seen in the last two rounds who has no line from there, when a third or more of the ground he may have got to has one. It has no chance. Nothing is said as long as nobody
  is alerted.
- `LooksNext`: a guard at his post settles a turn ahead where he will look, so what the squad is told of it is what he does, unless something disturbs him. It is told only of one in view who was watched all
  through his last turn.
- **Their radio is overheard.** `OrdersHeard(Round, Channel, Listener, Orders)` comes at the end of their turn, at most one a turn, only after the alarm or once the core is out, if one of ours has a set or is
  near a handset (that of a fallen guard counts), or is within earshot of whoever gives the orders by voice. `OrderSaid`: `Close` a way out (`ExitId`, `People`), `Follow` from a landmark, `GoTo` a landmark;
  `Close` first. It is what was said and nothing more: no place of anybody, no answer, no word of who arrived. Of a second order only what is new is said. Whoever leads settles who goes where before he
  speaks, so what is heard is what is ordered; if it is cut short, nobody hears it and nobody goes.
- `view.WaysOut(soldier)`: every way out by walking distance, the nearest first, with what it costs him walking (`Cost`). `Manned`: one of them was seen or heard within 12 m of its last 30 m in the last four rounds and is not known to be down; false
  says nothing. `OrderedClosed`: the round in which the squad heard it ordered closed. Which one to take is for the player.
- **Who has no idea of us does not fire.** `MayFireBack` is No for a guard who was not alerted when he was last read, as long as there is no alarm. He is in `Back` only if the order gives him away, and then
  with `IfHeNotices`: what there is to name is the notice (`Witnesses`). Whoever a grenade would hurt, or burst within 10 m of, is in `Back` with a snap shot.
- **The dark.** With the power off every guard is suspicious at once and the warier for good (`MissionRules.InTheDark`), they carry lamps (within 15 m before him a guard sees one who crouches as one who
  stands, `NoticeRules.LampMetres`), one of them goes to look to the core and calls it in if the stand is empty, and the relief comes 5 rounds later.
- Nobody gets up and down again and again for a shot he does not get: once from each place.
- **Who sees one of ours in his own turn acts in that turn** (Jeff, 2 January 2027: "If he had AP when he saw me he should have done something intellegent with it. Either get behind cover or shoot me").
  A guard's walk stops when one of ours comes into his own view, also if he is alerted already, and he plans again with the points he has left. Before he ends his turn, or holds his arc, in plain sight
  (within 25 m, no half cover or better) he shoots if it is worth it, and within 6 m it nearly always is; else he gets down or out of the line, and shuts the door on them if he has his hand on it; else he
  calls. Before this a guard had a 30 % chance to freeze at the first sight of anybody: the 45 points he did not use went into his bank, and he fired with them in our turn. That number is gone.
- **The stare in his own turn.** A guard who expected nobody pays the two seconds out of his own points (`Stared`), and uses what is left at once. If he has not that much left he has nothing in the bank either.
- **`RaidLog`** (Minds): a raid in words for a file, with the points each guard had left, whom he saw and what he had in mind when he ended his turn. It knows everything and is never for the screen.
- **At arm's length.** Doors, windows, panels, the switch and the core are used from within `MissionRules.Reach`, 1.1 m from the middle of him to the nearest edge, and not through anything solid
  (`Field.ToTouch`). At 1.0 five of the eleven doors could not be opened from beside the frame on one side; at 1.1 it is three: the front door of the command block from inside (1.15 m), the north door of the
  barracks from outside (1.18 m), and the west door of the command block from inside, where the corridor is no wider than the door. There he stands before it.
- **`GoToOrder(Then, Gait)`**: go to where he can do it from, and do it. One price: `First.Cost` is the way, the rest is the thing itself. He takes the place that costs the fewest points to get to, beside the frame
  if two cost the same, and never goes through the door he is sent to. If somebody new comes into sight on the way, or he is hit, he does not do it (`StoppedBefore`) and keeps the points for it. If he can
  do it from where he stands, he does.
  With `LeaveOrder` it is "go and leave": to the hex pointed at (`To`), or without one to the nearest he can leave from. Whoever carries the core cannot be sent running.
