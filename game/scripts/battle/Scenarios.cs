using System;
using System.Linq;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Side = Hexcom.Rules.Side;

namespace Hexcom.Game.Play;

/// <summary>Moments worth a picture. The match is played by bots without one until the moment comes, then the picture takes over from there.</summary>
public static class Scenarios
{
    public const string Names = "start gap fallen contact shot aiming burst overwatch watching remembered grenade smoke reaction firefight inside indoors lifting gassed overheard core debrief account ago round ambush within power short lost heard stranger signs lean vault barrier window wounded bled spent second leaving knife silenced gas stopping";

    /// <summary>Whether a battle has got to a scenario's moment. Null for a name that is not one.</summary>
    public static Func<Battle, bool>? Reached(string name) => name switch
    {
        "start" => b => Ours(b),
        "contact" or "overwatch" => b => Ours(b) && Sees(b),
        "mate" => b => Ours(b) && Sees(b) && b.View(Side.Player).ContactsOf(b.Active!.Id).Any(c => c.InView && b.Plan(new FireOrder(c.Subject)) is { Allowed: true, Shot: { Chance: > 0.05, Risk: > 0.1 } }),
        "aiming" or "shot" or "burst" => b => Ours(b) && Sees(b) && b.View(Side.Player).ContactsOf(b.Active!.Id).Any(c => c.InView && b.Plan(new FireOrder(c.Subject)) is { Allowed: true, Shot.Chance: > 0.3 }) && (name != "burst" || b.Active!.Weapon.Mode("Burst") is not null),
        // The same once more in one turn.
        "second" => b => Ours(b) && Sees(b) && b.View(Side.Player).ContactsOf(b.Active!.Id).Any(c => c.InView && b.Plan(new FireOrder(c.Subject)) is { Allowed: true, Shot.Worse: not null }),
        "grenade" => b => Ours(b) && Sees(b) && b.Active!.Grenades > 0 && b.View(Side.Player).ContactsOf(b.Active.Id).Any(c => c.InView && c.Rung >= Rung.Alerted && b.Plan(new ThrowOrder(c.Place)).Allowed),
        "smoke" => b => Ours(b) && Sees(b) && b.Active!.Smokes > 0,
        "reaction" => b => b.Phase == Phase.Reaction && b.Window!.Asked == Side.Player,
        "watching" => b => Ours(b) && b.Plan(new EndTurnOrder()).Keeps is not null,
        "remembered" => b => Ours(b) && false,
        // Somebody gone from sight whom a grenade would still find, if he has not moved.
        "ago" => b => Ours(b) && b.Active!.Grenades > 0 && b.View(Side.Player).ContactsOf(b.Active.Id)
            .Any(c => c is { InView: false, RoundsOld: > 0 } && b.Plan(new ThrowOrder(c.Place)) is { Allowed: true, Blast.Victims.Count: > 0 }),
        // Somebody a grenade reaches only if he leans out past a corner for it.
        "round" => b => Ours(b) && b.Active!.Grenades > 0 && Round(b) is not null,
        // The core, or the power, a click away.
        "within" => b => Ours(b) && b.Mission.Core == CoreState.InPlace && b.Plan(new UseOrder(b.Site.Places.First(p => p.Kind == PlaceKind.Objective).Id)).Allowed,
        "power" => b => Ours(b) && b.Site.Places.Any(p => p.Kind == PlaceKind.Power && b.Plan(new UseOrder(p.Id)).Allowed),
        // A grenade and smoke on him, and not the points to throw either.
        "short" => b => b.Phase == Phase.Order && b.Active is { Side: Side.Player, Grenades: > 0, Smokes: > 0, Ap: > 0 and < 25 },
        // Those out of sight: known and last seen; known and heard since; never seen. "signs" is as many of them at once as ever come together, beside
        // one the active soldier sees and one only a mate does.
        "lost" => b => Ours(b) && Out(b, c => c is { Identified: true, How: LearnedBy.Sight }),
        "heard" => b => Ours(b) && Out(b, c => c is { Identified: true, How: LearnedBy.Sound, Blur: > 0.6 }),
        // A guard hurt already: in sight, and gone from it.
        "wounded" => b => Ours(b) && b.View(Side.Player).Contacts.Any(c => c.InView && Hurt(b, c)),
        "bled" => b => Ours(b) && Out(b, c => c is { Identified: true, How: LearnedBy.Sight } && b.View(Side.Player).EventsFrom(0).OfType<Hurt>().Any(h => h.Soldier == c.Subject)),
        // One of ours who has had his shot out of turn.
        "spent" => b => Ours(b) && b.View(Side.Player).Own.Any(o => o.InPlay && o != b.Active && b.Log.OfType<Reacted>().LastOrDefault(r => r.Soldier == o.Id && r.Action == ReactionAction.Fire) is { } r
            && b.Log.OfType<TurnBegan>().LastOrDefault(t => t.Soldier == o.Id) is { } t && t.Index < r.Index),
        "stranger" => b => Ours(b) && Out(b, c => c.How == LearnedBy.Sound && Stranger(b, c)),
        "signs" => b => Ours(b) && Sees(b) && b.View(Side.Player).Contacts.Any(c => c.InView && b.View(Side.Player).ContactsOf(b.Active!.Id).All(o => o.Subject != c.Subject || !o.InView))
            && Out(b, c => c is { Identified: true, How: LearnedBy.Sight }) && Out(b, c => c is { Identified: true, How: LearnedBy.Sound, Blur: > 0.6 }) && Out(b, c => Stranger(b, c))
            && false,
        // A shot worth taking that he has to lean out for.
        "lean" => b => Ours(b) && Sees(b) && b.View(Side.Player).ContactsOf(b.Active!.Id).Any(c => c.InView && b.Plan(new FireOrder(c.Subject)) is { Allowed: true, Shot: { Chance: > 0.3, LeansTo: not null } }),
        // A low wall in his way: he is sent over it.
        "vault" or "barrier" or "window" => b => Ours(b) && Over(b, name) is not null,
        "gap" => BeforeShots(),
        "ambush" => b => Ours(b) && b.Plan(new EndTurnOrder()).Keeps is { Ambush: true },
        // One of ours behind a wall or a corner from somebody in sight.
        "pressed" => b => Ours(b) && Sees(b) && b.View(Side.Player).Contacts.Any(c => c.InView && c.Mind.Awareness == Awareness.Alerted && b.Field.CoverAgainst(b.Active!.Hex, c.Place.Point(), out _) == Rules.Grounds.Cover.Full),
        "firefight" => b => Ours(b) && Sees(b) && b.Mission.Statistics.Shots >= 8,
        "inside" => b => Ours(b) && b.Field.BuildingAt(b.Active!.Hex)?.Id == "main" && b.Mission.Statistics.Shots > 0
            && b.View(Side.Player).ContactsOf(b.Active.Id).Any(c => c.InView && b.Field.BuildingAt(c.Place)?.Id == "main"),
        // Somebody up on the watchtower who can be shot at: his parapet is before him for every lens that stands on the ground.
        "tower" => b => Ours(b) && b.View(Side.Player).ContactsOf(b.Active!.Id).Any(c => c.InView && b.Field.Stand(c.Place).Y > 3 && b.Plan(new FireOrder(c.Subject)) is { Allowed: true, Shot.Chance: > 0.25 }),
        "indoors" => b => Ours(b) && b.Field.BuildingAt(b.Active!.Hex)?.Id == "main",
        // A few metres short of a way out, where Leave is on the bar and cannot be done yet.
        "leaving" => b => Ours(b) && b.Round > 1 && b.View(Side.Player) is var v && v.ExitAt(b.Active!.Hex) is null && b.Mission.Exits.Any(e => e.At.DistanceTo(b.Field.Stand(b.Active!.Hex).Plan) < 18),
        // The core is ours and he could be out this very turn, from a few metres off.
        "out" => b => Ours(b) && b.Mission.Core is CoreState.Carried or CoreState.Out && b.View(Side.Player) is var v && v.ExitAt(b.Active!.Hex) is null && v.Plan(new GoToOrder(new LeaveOrder())) is { Allowed: true, ApAfter: > 20 },
        // Somebody near who has no idea; somebody the silenced pistol is for; people in a room gas would fill; somebody who can still be stopped.
        "knife" => b => Ours(b) && Off(b, c => c.Mind.Awareness == Awareness.Unaware && Enumerable.Range(0, 6).Select(c.Place.Neighbour)
            .Any(b.View(Side.Player).Reach(b.Active!, b.Active!.Stance == Stance.Crouching ? Gait.Crouched : Gait.Walk).Contains)),
        // A guard whose beat has been watched, and somewhere to go that he turns to next.
        "beat" => b => Ours(b) && b.View(Side.Player) is var v && v.Contacts.Any(c => c.InView && v.LooksNext(c.Subject) is not null)
            && v.Reach(b.Active!, Gait.Walk).All.Any(r => r.Cost > 0 && v.NoticesAhead(r.Hex, Gait.Walk).Any(n => n is { Next: true, Notice: NoticeLevel.Nothing })),
        "silenced" => b => Ours(b) && Off(b, c => b.Plan(new FireOrder(c.Subject, "Aimed", true)) is { Allowed: true, Shot: { Unsuspecting: true, Chance: > 0.4 } }),
        "gas" => b => Ours(b) && b.Active!.Gases > 0 && Roomful(b) is not null,
        // At a shut door with something to throw in at it, and at a locked one.
        "door-gas" => b => Ours(b) && b.Active!.Gases > 0 && AtDoor(b, GrenadeKind.Gas) is not null,
        "door-frag" => b => Ours(b) && b.Active!.Grenades > 0 && AtDoor(b, GrenadeKind.Frag) is not null,
        "door-smoke" => b => Ours(b) && b.Active!.Smokes > 0 && AtDoor(b, GrenadeKind.Smoke) is not null,
        // Before an unbroken window that he could break and climb through.
        "overheard" => b => Ours(b) && b.Mission.Core == CoreState.Carried && b.View(Side.Player).EventsFrom(0).OfType<OrdersHeard>().Any(o => o.Round >= b.Round - 1 && o.Orders.Any(s => s.What == Said.Close)),
        "gassed" => b => Ours(b) && Gassed(b) is not null,
        "pane" => b => Ours(b) && b.Site.Walls.Any(w => w.Matter == Matter.Glass && b.Plan(new WindowOrder(w.Id)).Allowed),
        "door-locked" => b => Ours(b) && b.Active!.Gases > 0 && AtDoor(b, null) is not null,
        "stopping" => b => b.Phase == Phase.Order && b.Active is { Side: Side.Player } && b.View(Side.Player).Pressing.Any(p => b.Everyone[p.Soldier].Side == Side.Hostile),
        // One of ours is down already, and the others go on.
        "fallen" => b => Ours(b) && b.View(Side.Player).Own.Any(o => o.Down),
        "lifting" => b => Ours(b) && b.Mission.Core == CoreState.InPlace && b.Mission.WorkLeft < b.Mission.WorkInAll,
        "core" => b => Ours(b) && b.Mission.Core == CoreState.Carried,
        "debrief" or "account" => b => b.Phase == Phase.Over,
        // The first turn of ours in that round, for what is known to come soon after it with that seed.
        _ when name.StartsWith("round-") && int.TryParse(name[6..], out var round) => b => b.Phase == Phase.Order && b.Active is { Side: Side.Player } && b.Round >= round,
        _ => null,
    };

    /// <summary>The action to have chosen once there, or null.</summary>
    public static string? Then(string name) => name switch { "aiming" or "mate" or "lean" or "second" => "fire:Standard", "burst" => "fire:Burst", "overwatch" => "overwatch", "grenade" or "round" => "grenade", "smoke" => "smoke", "knife" => "knife", "silenced" => "pistol", "gas" or "door-gas" => "gas", "door-frag" => "grenade", "door-smoke" => "smoke", _ => null };

    /// <summary>A shut door in reach with gas behind it that he knows of.</summary>
    public static Door? Gassed(Battle b) => b.Site.Doors.FirstOrDefault(d => b.Plan(new DoorOrder(d.Id)) is { Allowed: true, Door.Gas: not null });

    /// <summary>A door in reach where that can be thrown in, or a locked one for null.</summary>
    public static Door? AtDoor(Battle b, GrenadeKind? kind)
    {
        var view = b.View(Side.Player);
        return b.Site.Doors.FirstOrDefault(d => !view.Field.IsOpen(d.Id) && view.Field.ToTouch(d.Id, b.Active!.Hex) <= b.Rules.Mission.Reach && (kind is { } k ? view.BestThrowIn(d.Id, k).Allowed : view.Field.IsLocked(d.Id)));
    }

    private static bool Off(Battle b, Func<Contact, bool> so) => b.View(Side.Player).ContactsOf(b.Active!.Id).Any(c => c.InView && so(c));

    /// <summary>Whom he could reach indoors with gas.</summary>
    public static Contact? Roomful(Battle b) => b.View(Side.Player).Contacts.FirstOrDefault(c => b.Plan(new ThrowOrder(c.Place, GrenadeKind.Gas)) is { Allowed: true, Gas: { Thin: false, Inside.Count: > 0 } });

    private static bool Hurt(Battle b, Contact c) => b.Everyone[c.Subject] is var him && him.HitPoints < him.Stats.HitPoints;

    /// <summary>Whom the active soldier would lean out to throw a grenade at.</summary>
    public static Contact? Round(Battle b) => b.View(Side.Player).Contacts.OrderByDescending(c => c.InView)
        .FirstOrDefault(c => c.Rung >= Rung.Alerted && b.Plan(new ThrowOrder(c.Place)) is { Allowed: true, Throw.Leans: true, Blast.Victims.Count: > 0 });

    /// <summary>A walk that takes him over a low wall, a road barrier or out through a window and on, or null.</summary>
    public static MoveOrder? Over(Battle b, string what)
    {
        bool Crosses(Point at, Hex from, Hex to) => what switch
        {
            "barrier" => b.Site.Props.Any(p => p.Look == "barrier" && Math.Abs(Plan.ToLocal(p.Centre, p.TurnDegrees, at).Item1) < p.Width / 2 && Math.Abs(Plan.ToLocal(p.Centre, p.TurnDegrees, at).Item2) < 0.8),
            "window" => b.Field.BuildingAt(from) is not null && b.Field.BuildingAt(to) is null,
            _ => b.Site.Walls.Any(w => w.Matter == Matter.Solid && w.Building is null && Plan.DistanceTo(w.A, w.B, at) < 0.5),
        };
        var here = b.Active!.Hex;
        foreach (var hex in Enumerable.Range(-7, 15).SelectMany(q => Enumerable.Range(-7, 15).Select(r => new Hex(here.Q + q, here.R + r))))
        {
            var order = new MoveOrder(hex);
            if (b.Plan(order) is not { Allowed: true, Move.Steps: { Count: > 2 } steps }) continue;
            for (var i = 1; i < steps.Count - (what == "barrier" ? 0 : 1); i++)
                if (steps[i].Kind == StepKind.Vault && Crosses(new Point((steps[i].Spot.X + steps[i - 1].Spot.X) / 2, (steps[i].Spot.Z + steps[i - 1].Spot.Z) / 2), steps[i - 1].Hex, steps[i].Hex)) return order;
        }
        return null;
    }

    /// <summary>
    /// One of ours who is about to be shot at as he goes: how far the log had got when he was told to, and which way that was. Nobody can tell before it comes,
    /// so the match is played till it has come, and then once more, up to there.
    /// </summary>
    public static (int Log, double Bearing)? Gap { get; private set; }

    private static Func<Battle, bool> BeforeShots()
    {
        Gap = null;
        (int Log, int Who, Point From)? told = null;
        return b =>
        {
            if (Gap is { } gap) return b.Log.Count == gap.Log && Ours(b);
            if (b.Phase == Phase.Reaction) return false;
            if (told is { } last && b.Log.Skip(last.Log).OfType<Reacted>().FirstOrDefault(x => x.Action == ReactionAction.Fire && b.Everyone[x.Soldier].Side == Side.Hostile) is { } shot
                && b.Log.Skip(last.Log).OfType<Stepped>().LastOrDefault(x => x.Soldier == last.Who && x.Index < shot.Index) is { } step && step.ToSpot.Plan.DistanceTo(last.From) is > 1.5 and < 8)
                Gap = (last.Log, Bearing.Of(last.From, step.ToSpot.Plan) ?? 0);
            told = Ours(b) ? (b.Log.Count, b.Active!.Id, b.Field.Stand(b.Active.Where).Plan) : null;
            return Gap is not null;
        };
    }

    private static bool Ours(Battle b) => b.Phase == Phase.Order && b.Active is { Side: Side.Player } a && a.Ap >= 60;

    private static bool Stranger(Battle b, Contact c) => !b.View(Side.Player).Own.Any(o => b.View(Side.Player).ContactsOf(o.Id).Any(k => k.Subject == c.Subject && k.Identified));

    private static bool Out(Battle b, Func<Contact, bool> so) => b.View(Side.Player).Contacts.Any(c => !c.InView && c.Rung >= Rung.Suspicious && so(c));

    private static bool Sees(Battle b) => b.View(Side.Player).ContactsOf(b.Active!.Id).Any(c => c.InView && c.Rung >= Rung.Alerted);
}
