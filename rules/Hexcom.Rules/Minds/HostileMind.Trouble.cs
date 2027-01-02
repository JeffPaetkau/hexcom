using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Minds;

/// <summary>Going to look, fighting, and doing as he has been told.</summary>
public sealed partial class HostileMind
{
    // ---- looking for somebody ----

    /// <summary>Somebody is out there and nobody has told him what to do about it: he goes to see, not too far from his post.</summary>
    private Act LookFor(SideView view, Soldier me, Head head, List<Contact> contacts, List<Threat> threats)
    {
        var (subject, place, blur, since) = head.Trail!.Value;
        var c = contacts.FirstOrDefault(x => x.Subject == subject);
        var age = view.Round - since;

        // Told or not, somebody else should hear of it once he is this sure.
        if (me.Alertness == Alertness.Combat && c is not null && c.Certainty >= Model.WorthTelling && c.How != LearnedBy.Told && CallIn(view, me, head, c) is { } call) return call;

        if (age <= 2 && Blind(view, me, head, threats, null, place) is { } closer) return closer;
        if (age > Model.SearchRounds) return GiveUp(view, me, head, subject, place);

        // With a mate beside him, the nearer one goes and the other covers.
        var mate = Mates(view, me).Where(m => _lay.Metres(m.Hex, me.Hex) < 12 && _heads[m.Id].Mood is Mood.Searching or Mood.Suspicious or Mood.Guarding
                                              && (_heads[m.Id].Route.Count > 0 || head.Route.Count == 0))
            .OrderBy(m => _lay.Metres(m.Hex, me.Hex)).FirstOrDefault();
        if (mate is not null && _heads[mate.Id].Mood == Mood.Searching
            && ((_lay.Walk(mate.Hex, place) ?? 99), mate.Id).CompareTo(((_lay.Walk(me.Hex, place) ?? 99), me.Id)) < 0)
            return CoverMate(view, me, head, threats, mate, place);

        if (me.Alertness == Alertness.Combat && mate is null && Mates(view, me).All(m => _lay.Metres(m.Hex, me.Hex) > Model.AloneBeyond)) return Overlook(view, me, head, threats, place);

        var leash = head.Route.Count > 0 || _heads[me.Id].Duty == Role.Trooper || PostIsGone(head, me) ? 999 : Model.GuardLeash;
        if (IsLastAtCore(view, me)) leash = 4;
        return Search(view, me, head, threats, place, blur, age, leash);
    }

    /// <summary>
    /// With nobody by him he does not walk up to where one of them is thought to be. He goes to where he sees it from behind something, and waits there for what comes.
    /// </summary>
    private Act Overlook(SideView view, Soldier me, Head head, List<Threat> threats, Hex place)
    {
        var words = $"on his own, watching {_marks.Of(place)}";
        var believed = threats.Count > 0 ? threats : new List<Threat> { new(-1, place, 4, Stance.Standing, 0.4, false, false, 50, null) };
        if (head.Moves == 0 && me.Ap > 30 && !(_lay.Peek(me.Hex, place) > 0.25 && Behind(me.Hex, place) >= 0.5) && LineTo(view, me, place, 26) is { } spot
            && _mover.Covered(view, me, spot, me.Ap - 28, believed, Mates(view, me), 1.3) is { } leg && leg != me.Hex && _lay.Metres(leg, place) > 7)
        {
            head.Moves++;
            return Again(head, new MoveOrder(leg, _mover.Pace), Activity.Searching, words);
        }

        return Settle(view, me, head, believed, Towards(me, place), Activity.Searching, words, hold: true);
    }

    /// <summary>His post was the core and the core is gone: nothing there is worth going back to.</summary>
    private bool PostIsGone(Head head, Soldier me)
        => _net.KnowsCoreGone(me.Id) && _net.AtCore(head.Home) && _heads[me.Id].Duty != Role.Officer;

    private bool IsLastAtCore(SideView view, Soldier me)
        => !_net.KnowsCoreGone(me.Id) && _net.AtCore(_heads[me.Id].Home) && _heads[me.Id].Duty != Role.Officer;


    private Act GiveUp(SideView view, Soldier me, Head head, int subject, Hex place)
    {
        head.Dismissed[subject] = (view.ContactsOf(me.Id).FirstOrDefault(c => c.Subject == subject)?.Certainty ?? 0, place, view.Round);
        head.Trail = null;
        head.SearchSpot = null;
        head.Mood = Mood.Guarding;
        head.MoodSince = view.Round;
        return End(Activity.Guarding, "nothing there; back to his job, warily");
    }

    /// <summary>
    /// From cover to cover towards the likely places, nearest the last known one first. He keeps enough back to answer what he finds.
    /// </summary>
    private Act Search(SideView view, Soldier me, Head head, List<Threat> threats, Hex place, double blur, int age, double leash)
    {
        bool Allowed(Hex h) => leash > 100 || _lay.Metres(h, head.Home) <= leash;
        if (head.SearchSpot is not { } spot || _net.IsClear(spot, view.Round) || view.Round - head.SearchSpotSince > 3 || _lay.Metres(spot, me.Hex) < 1.5)
        {
            if (head.Moves > 0) Look(view, me, head);
            head.SearchSpot = _net.NextSpot(me, place, blur, age, Allowed);
            head.SearchSpotSince = view.Round;
        }

        if (head.SearchSpot is { } bound) _net.GoesTo(me.Id, bound, view.Round);
        var goal = head.SearchSpot ?? place;
        var words = _lay.Metres(goal, place) < 6 ? $"going to look {_marks.Of(place)}" : $"searching {_marks.Of(goal)}";
        var believed = threats.Count > 0 ? threats : new List<Threat> { new(-1, place, blur, Stance.Standing, 0.4, false, false, 50, null) };
        // Over there he keeps enough back to answer what he finds. He need not as long as he is well away from it.
        var spend = _lay.Metres(me.Hex, place) > (me.Shaken ? Model.CreepsUpFrom : Model.RunsUpTo) ? me.Ap - 15 : 62 - (head.StartAp - me.Ap);
        if (head.SearchSpot is not null && head.Moves < 2 && spend > 12)
        {
            head.Moves++;
            // The last of the way he goes low.
            var near = _lay.Metres(me.Hex, goal) < 12;
            if (_mover.Covered(view, me, goal, spend, believed, Mates(view, me), 0.8, near ? Gait.Crouched : _mover.Pace) is { } leg && (leash > 100 || Allowed(leg)))
                return Again(head, new MoveOrder(leg, near ? Gait.Crouched : _mover.Pace), Activity.Searching, words);
        }

        if (head.SearchSpot is null) words = $"watching {_marks.Of(place)}";
        if (_net.TrapBy(me.Hex, view.Round) is { } door)
        {
            // Somebody has just been shot going out that way. Let them come in if they want to.
            return Settle(view, me, head, believed, Towards(me, door), Activity.TakingCover, $"not going out the way {(NameAt(view, door) is { } gone ? gone : "the last one")} did; watching it", hold: true);
        }

        return Settle(view, me, head, believed, Towards(me, goal), Activity.Searching, words, hold: true);
    }

    private static string? NameAt(SideView view, Hex hex) => view.Own.FirstOrDefault(s => s.Down && s.Hex == hex)?.Name;

    private Act CoverMate(SideView view, Soldier me, Head head, List<Threat> threats, Soldier mate, Hex place)
    {
        var words = $"covering {mate.Name}";
        var believed = threats.Count > 0 ? threats : new List<Threat> { new(-1, place, 4, Stance.Standing, 0.4, false, false, 50, null) };
        if (head.Moves == 0 && (_lay.Metres(me.Hex, mate.Hex) > 9 || _lay.Exposure(me.Hex, Stance.Standing, place, Stance.Standing) < 0.2))
        {
            head.Moves++;
            var want = new Want(_lay.Flood(mate.Hex), Room: 7, Pull: 0.9);
            var to = _fighter.Choose(view, me, believed, want, Mates(view, me), Salt(me, view), Math.Min(me.Ap, 60), Model.Mistake);
            if (to.End != me.Hex) return Again(head, new MoveOrder(to.End, _mover.Pace), Activity.Searching, words);
        }

        return Settle(view, me, head, believed, Towards(me, place), Activity.Searching, words, hold: true);
    }

    private int Salt(Soldier me, SideView view) => unchecked(_seed * 397 + me.Id * 7331 + (view.Round + me.Id) / 3 * 91);

    // ---- a fight ----

    private Act Fight(SideView view, Soldier me, Head head, List<Contact> contacts, List<Threat> threats, Errand? errand)
    {
        var on = contacts.Where(c => c.Rung >= Rung.Alerted).OrderByDescending(c => c.InView).ThenByDescending(c => c.Certainty).FirstOrDefault() ?? contacts[0];
        var where = _marks.Of(on.Place);

        // The first shock costs some of them most of a turn. They get down, shout, and stare.
        if (!head.HadHisFright)
        {
            head.HadHisFright = true;
            if (head.Luck.NextDouble() < Model.HesitateChance) head.Frozen = Model.HesitateAp;
        }

        // Going for the alarm comes before shooting back, unless they are on top of him.
        if (errand is { Job: Job.Alarm } && !contacts.Any(c => c.InView && _lay.Metres(c.Place, me.Hex) < 9)) return RunForAlarm(view, me, head, threats, errand);

        var first = contacts.Where(c => c.InView && c.Rung >= Rung.Alerted).ToList();
        if (first.Count == 0 || me.Ap >= 65)
        {
            var news = contacts.Where(c => c.Rung >= Rung.Alerted && c.How != LearnedBy.Told).OrderByDescending(c => c.InView).ThenByDescending(c => c.Certainty).FirstOrDefault();
            if (news is not null && CallIn(view, me, head, news) is { } call) return call;
        }

        // Going round is only worth anything if they do not see him at it: with nobody in his sights he keeps to the covered way.
        if (errand is { Job: Job.Flank } && first.Count == 0) return GoRound(view, me, head, threats, errand);

        var hurt = (double)me.HitPoints / me.Stats.HitPoints < Model.FallBackAt;
        // Seeing him through an energy fence is not holding him.
        if (!hurt && Blind(view, me, head, threats, errand is null ? null : errand with { Trouble = on.Place }, on.Place) is { } round) return round;
        var (want, activity, words) = Purpose(view, me, head, errand, on.Place, where, hurt);

        if (hurt && head.Moves == 0 && Screen.Between(view, _lay, me, threats) is { } smoke) return Again(head, smoke, Activity.FallingBack, "hurt, throwing smoke to get out of it");

        if (Grenade(view, me, threats) is { } bomb) return Again(head, bomb, Activity.Fighting, $"grenade at the one {where}");

        var ap = Math.Max(0, me.Ap - head.Frozen);
        if (head.FutileAt != me.Hex) head.Futile.Clear();
        head.FutileAt = me.Hex;
        // A shot that comes to nothing from here (a mate in the way, too poor) is not weighed again from here: he takes another, or another place.
        Intent intent;
        while (true)
        {
            var live = threats.Where(t => !head.Futile.Contains(t.Id)).ToList();
            var open = head.Futile.Count == 0 ? threats : threats.Select(t => head.Futile.Contains(t.Id) ? t with { Shootable = false } : t).ToList();
            intent = _fighter.Choose(view, me, open, want, Mates(view, me), Salt(me, view), ap, Model.Mistake);

            // Standing in the open and getting the worse of it, he looks for somewhere to be instead of trading shots.
            if (intent.End == me.Hex && intent.Risk > intent.Gain && head.Moves < 2 && !_lay.HasCover(me.Hex))
            {
                var away = _fighter.Choose(view, me, open, want, Mates(view, me), Salt(me, view), ap, Model.Mistake, leave: true);
                if (away.End != me.Hex && away.Risk < intent.Risk * 0.7)
                {
                    head.Moves++;
                    var out_ = new MoveOrder(away.End, _mover.Pace);
                    if (Can(view, out_)) return Again(head, out_, Activity.TakingCover, "caught in the open, getting behind something", away.Detail);
                }
            }

            if (intent.Target is { } target && (intent.ShootFirst || intent.End == me.Hex) && live.Any(t => t.Id == target))
            {
                // Up or down for it once from here. If there is still no shot then there is none, and he does not bob.
                if (intent.ShootStance != me.Stance && head.Futile.Add(Head.HasBobbed) && Can(view, new StanceOrder(intent.ShootStance)))
                    return Again(head, new StanceOrder(intent.ShootStance), activity, words, intent.Detail);
                var fire = new FireOrder(target, intent.Mode);
                var plan = view.Plan(fire);
                if (plan.Allowed && !FriendInTheWay(plan) && plan.Shot is { } shot && (shot.Chance >= Model.PoorShot * 0.7 || (want.Suppress && shot.Mode.Rounds > 1 && shot.Chance > 0.04)))
                    return Again(head, fire, activity, $"firing at the one {_marks.Of(threats.First(t => t.Id == target).At)}{(want.Suppress ? " to keep his head down" : "")}", $"{shot.Chance:P0}, {intent.Detail}");
                head.Futile.Add(target);
                continue;
            }

            break;
        }

        // Once settled he does not fidget: a second move has to be worth getting up for.
        if (intent.End != me.Hex && (head.Moves == 0 || (head.Moves == 1 && _lay.Metres(intent.End, me.Hex) > 3)))
        {
            head.Moves++;
            var run = _fighter.Go(view, me, intent);
            if (Can(view, run)) return Again(head, run, activity, words, intent.Detail);
        }

        if (Fighter.RoundsReady(me) < me.Weapon.Modes.Max(m => m.Rounds) && Can(view, new ReadyWeaponOrder()))
            return Again(head, new ReadyWeaponOrder(), activity, me.Weapon.Magazine > 0 ? "changing his magazine" : "letting his weapon cool");

        var best = threats.OrderByDescending(t => t.Credence).First();
        return Settle(view, me, head, threats, Towards(me, best.At), activity == Activity.Fighting && !best.Shootable ? Activity.TakingCover : activity, words, hold: true,
            width: best.Blur < 3 ? 60 : 90, stance: intent.End == me.Hex ? intent.EndStance : null);
    }

    /// <summary>It would be likely enough to hit one of his own.</summary>
    internal static bool FriendInTheWay(OrderPlan plan) => plan.Shot is { } shot ? shot.Risk > RuleBook.Default.Reactions.FriendRisk : plan.Warning?.Contains("friend", StringComparison.OrdinalIgnoreCase) == true;

    private static Act Again(Head head, Order order, Activity activity, string reason, string detail)
    {
        head.Closed = false;
        return new Act(order, activity, reason, detail);
    }

    /// <summary>What he is trying to do in this fight, by his job and what he has been told.</summary>
    private (Want Want, Activity Activity, string Words) Purpose(SideView view, Soldier me, Head head, Errand? errand, Hex enemy, string where, bool hurt)
    {
        if (hurt)
        {
            // Away from them, towards friends or a building, whichever is nearer.
            var refuge = Mates(view, me).Where(m => _lay.Metres(m.Hex, enemy) > _lay.Metres(me.Hex, enemy) + 4).Select(m => (Hex?)m.Hex)
                .Append(head.Home).OrderBy(h => (_lay.Walk(me.Hex, h!.Value) ?? 99) - _lay.Metres(h.Value, enemy)).First()!.Value;
            return (new Want(_lay.Flood(refuge), Room: 4, Pull: 0.35, Nerve: 1.9), Activity.FallingBack, "hurt, getting out of it");
        }

        switch (errand?.Job)
        {
            case Job.GuardCore:
                return (new Want(_lay.Flood(errand.Where), 1.5, 1.2, errand.Where, 4, InSightOf: _net.Core), Activity.Guarding,
                    _lay.Metres(me.Hex, errand.Where) > 9 ? "wanted at the core, and held up by a fight" : "staying with the core and fighting from there");
            case Job.Direct:
                return (new Want(_lay.Flood(errand.Where), 2.5, 0.7, Nerve: 1.5), _lay.Metres(enemy, me.Hex) < 20 ? Activity.FallingBack : Activity.Fighting,
                    _lay.Metres(enemy, me.Hex) < 20 ? $"too close to run it from here, one {where}" : $"directing, with one {where} in his own sights");
            case Job.Hold:
                return (new Want(_lay.Flood(errand.Where), 4, 0.5, errand.Where, Model.FightingLeash), Activity.Fighting, $"holding his post against the one {where}");
            case Job.CutOff:
                return (new Want(_lay.Flood(errand.Where), 6, 0.45), Activity.Fighting, errand.Why);
            case Job.DigIn:
                return (new Want(_lay.Flood(errand.Where), 2, 0.8, errand.Where, 5, Suppress: errand.Heavy), Activity.TakingCover, errand.Why);
            case Job.Fix:
                return (new Want(_lay.Flood(enemy), 16, 0.45, Suppress: errand.Heavy), Activity.Fighting, errand.Why);
            case Job.Flank:
                return (new Want(_lay.Flood(errand.Where), 3, 0.35), Activity.Flanking, errand.Why);
            case Job.Assault:
                return (new Want(_lay.Flood(enemy), 7, 0.75, Nerve: 0.8), Activity.Flanking, errand.Why);
        }

        // On his own with it: a guard stays by his post, anybody else keeps his distance and his cover.
        if (head.Route.Count == 0 && _heads[me.Id].Duty != Role.Trooper && !PostIsGone(head, me))
            return (new Want(_lay.Flood(head.Home), 4, 0.5, head.Home, Model.FightingLeash), Activity.Fighting, $"fighting from his post, one {where}");
        return (new Want(_lay.Flood(enemy), 15, 0.35), Activity.Fighting, $"in a fight with one {where}");
    }

    private Order? Grenade(SideView view, Soldier me, List<Threat> threats)
    {
        if (me.Grenades == 0) return null;
        foreach (var t in threats.Where(t => t.Fresh && t.Blur < 3 && _lay.Metres(t.At, me.Hex) is > 7 and < 25))
        {
            var plan = view.Plan(new ThrowOrder(t.At));
            if (!plan.Allowed || plan.Blast is not { } blast) continue;
            var worth = 0.0;
            foreach (var v in blast.Victims) worth += view.Own.Any(o => o.Id == v.Soldier) ? -2 * v.ExpectedDamage : v.ExpectedDamage;
            // Worth it for two of them, or for one that a rifle cannot get at.
            var open = _lay.Exposure(me.Hex, me.Stance, t.At, t.Stance);
            if (worth > (open < 0.35 ? 7 : 14) && _fighter.BetterThrown(view, me, threats, plan)) return new ThrowOrder(t.At);
        }

        return null;
    }

    // ---- doing as he is told ----

    private Act Run(SideView view, Soldier me, Head head, List<Contact> contacts, List<Threat> threats, Errand errand)
    {
        var trouble = errand.Trouble;
        var believed = threats.ToList();
        if (trouble is { } t && believed.All(b => _lay.Metres(b.At, t) > 10))
            believed.Add(new Threat(-1, t, 5, Stance.Standing, 0.5, false, false, 60, null));

        // What he has found out himself and not passed on goes first.
        var own = contacts.Where(c => c.How != LearnedBy.Told && c.Certainty >= 50 && c.RoundsOld <= 1).OrderByDescending(c => c.Certainty).FirstOrDefault();
        if (own is not null && me.Alertness == Alertness.Combat && CallIn(view, me, head, own) is { } call) return call;

        // Off-duty people have to find their boots first; a man running for the alarm goes without.
        if (head.KitLeft > 0 && errand.Job != Job.Alarm)
        {
            head.KitLeft--;
            head.Orders = 99;
            return Settle(view, me, head, Array.Empty<Threat>(), me.Facing, Activity.Resting, "grabbing his boots and his rifle", hold: false);
        }

        // Somebody who has crawled out of it with half his blood gone is not sent back in. He watches from where he is.
        if (errand.Job is Job.Fix or Job.Flank or Job.Assault or Job.Search && (double)me.HitPoints / me.Stats.HitPoints < Model.FallBackAt)
            return Stand(view, me, head, believed, new Errand(Job.Guard, me.Hex, errand.Trouble, null, "hurt, staying back and watching"));

        // Shooting on the other side of a wall is not something to wait out, whatever he was told to wait for.
        if (me.Alertness == Alertness.Combat && head.CloseBy is { } bang && view.Round - bang.Round <= 1 && errand.Job is Job.Flank or Job.CutOff or Job.Cover or Job.Search or Job.Guard or Job.Hold or Job.DigIn)
        {
            // Where a mate has just been dropped he does not go in after him; he covers the way in, and goes when it has been quiet a moment.
            if (_net.Trap(bang.Place, view.Round))
                return Settle(view, me, head, believed, Towards(me, bang.Place), Activity.Fighting, $"covering the way in {_marks.Of(bang.Place)}, where {NameAt(view, bang.Place) ?? "one of them"} went down", hold: true);
            return Advance(view, me, head, believed, new Errand(Job.Assault, bang.Place, bang.Place, null, $"shooting right beside him, going in {_marks.Of(bang.Place)}"));
        }

        if (Blind(view, me, head, threats, errand) is { } closer) return closer;

        switch (errand.Job)
        {
            case Job.Alarm:
                return RunForAlarm(view, me, head, threats, errand);

            case Job.Direct:
                return Direct(view, me, head, believed, errand);

            case Job.DigIn:
                return Dig(view, me, head, believed, errand);

            case Job.GuardCore:
            case Job.Hold:
            case Job.Guard:
                return Stand(view, me, head, believed, errand);

            case Job.Search:
            {
                var report = _net.About(me.Id);
                var place = head.Trail?.Place ?? report?.Place ?? errand.Where;
                var since = Math.Max(head.Trail?.Round ?? -99, report?.Round ?? -99);
                if (report is not null && report.Round >= (head.Trail?.Round ?? -99)) place = errand.Where;
                return Search(view, me, head, believed, place, report?.Blur ?? 5, Math.Max(0, view.Round - since), 999);
            }

            case Job.Cover:
                // With nobody to cover he keeps watch from about where he is. The place itself is where the trouble is, and no post of his.
                return view.Own.FirstOrDefault(s => s.Id == errand.With) is { } mate && UpForAllHeKnows(me, mate)
                    ? CoverMate(view, me, head, believed, mate, errand.Where)
                    : Stand(view, me, head, believed, errand with { Where = me.Hex });

            case Job.CutOff:
            case Job.Flank:
                return GoRound(view, me, head, believed, errand);

            default:
                return Advance(view, me, head, believed, errand);
        }
    }

    /// <summary>
    /// Holding them from where he cannot see any of them is holding nobody, and nor is waiting where they are not coming. Once he has had a
    /// round of that he looks for something to lie behind with a line to where they are thought to be, or goes to the door that is between.
    /// </summary>
    private Act? Blind(SideView view, Soldier me, Head head, List<Threat> threats, Errand? errand, Hex? about = null)
    {
        if (threats.Any(t => t.Shootable && CouldHit(me, me.Hex, t.At))) head.Busy = view.Round;
        var cuts = errand?.Job == Job.CutOff && !_net.WatchesTheWayOut(me.Id) && !_net.KnowsCoreGone(me.Id);
        var waits = cuts && (head.Line is not null || (_lay.Walk(me.Hex, errand!.Where) ?? 0) < 2);
        // Whoever no post holds goes where he can see them, as soon as he is alerted and has an idea where one of them is.
        var free = me.Alertness == Alertness.Combat && (errand is null ? head.Route.Count > 0 || head.Duty == Role.Trooper || PostIsGone(head, me) : errand.Job is Job.Fix or Job.Search or Job.Cover);
        if ((!free && !waits) || (errand?.Trouble ?? about) is not { } trouble || _lay.Metres(me.Hex, trouble) > 45)
        {
            head.Line = null;
            return null;
        }

        // By what he has been through himself: that they are thought to be somewhere else every other minute is no reason to begin again.
        var idle = view.Round - head.Busy;
        var away = _lay.Metres(me.Hex, trouble);
        var sees = _lay.Peek(me.Hex, trouble) > 0.25 && CouldHit(me, me.Hex, trouble);
        var patience = sees || cuts ? 2 : free && away <= Model.ComesOnWithin ? 0 : 1;
        if (head.Busy == view.Round || head.Moves > 0 || me.Ap <= 30 || (head.Line is null && idle <= patience)) return null;
        if (head.Line is not { } line || _lay.Metres(line.Trouble, trouble) > 8 || _lay.Metres(line.Spot, me.Hex) < 1.5)
        {
            // From one view of nobody to another like it would be no better: if he has one he goes nearer.
            if (LineTo(view, me, trouble, sees ? away - 6 : 26) is not { } spot) return null;
            head.Line = line = (spot, trouble);
        }

        var eyes = _net.Eyes(view.Round, threats, me.Id);
        if (_mover.Covered(view, me, line.Spot, me.Ap - 28, eyes, Mates(view, me), 1.3, also: h => _net.Bloodied(h, view.Round)) is not { } leg || leg == me.Hex) return null;
        head.Moves++;
        return Again(head, new MoveOrder(leg, _mover.Pace), Activity.Fighting, $"{(_lay.Peek(me.Hex, trouble) > 0.25 ? "sees them, but nothing he fires gets there" : "cannot see them from here")}, closing up {_marks.Of(line.Spot)}");
    }

    /// <summary>Whether anything he fires from there gets to somebody standing there: a fence of force lets eyes through and nothing else.</summary>
    private bool CouldHit(Soldier me, Hex from, Hex at)
        => _lay.Field.LookAt(from, Stance.Standing, at, Stance.Standing, eyeLeans: true).For(me.Weapon.Family) > 0.05;

    /// <summary>How much of him is hidden in a hex from where they would shoot, 0 to 1.</summary>
    private double Behind(Hex hex, Hex from) => (int)_lay.Field.CoverAgainst(hex, _lay.Field.Stand(from).Plan, out _) / 4.0;

    private Hex? LineTo(SideView view, Soldier me, Hex trouble, double within)
    {
        var walk = _lay.Flood(me.Hex);
        var mates = Mates(view, me).Select(m => m.Hex).ToList();
        // Somebody has them in front of him already: this one comes from the side, where what they lie behind is no use to them.
        var front = Mates(view, me).Where(m => m.Alertness == Alertness.Combat && _lay.Metres(m.Hex, trouble) < 35 && (_lay.Peek(m.Hex, trouble) > 0.25 || _heads[m.Id].Line is { } his && _lay.Metres(his.Trouble, trouble) < 8))
            .OrderBy(m => _lay.Metres(m.Hex, trouble)).FirstOrDefault();
        var ahead = front is null ? null : Bearing.Of(trouble, _heads[front.Id].Line is { } held && _lay.Metres(held.Trouble, trouble) < 8 ? held.Spot : front.Hex);
        double Beside(Hex h) => ahead is not { } at || Bearing.Of(trouble, h) is not { } side ? 0
            : Math.Max(0, 70 - Bearing.Apart(at, side)) * 0.15 - 8 * _lay.Exposure(h, Stance.Standing, trouble, Stance.Crouching);
        var spot = Lay.Around(trouble, 26).Where(h => _lay.Metres(h, trouble) <= within && walk[h] / 5 < 45 && _lay.Metres(h, trouble) > 7 && _lay.Metres(h, me.Hex) > 1.5 && _lay.HasCover(h) && _lay.Field.CanStand(h)
                                                      && mates.All(m => _lay.Metres(m, h) > 2))
            .OrderBy(h => walk[h]).Take(300).OrderBy(h => walk[h] / 5 + Beside(h) + 10 * (1 - Behind(h, trouble))).Where(h => _lay.Peek(h, trouble) > 0.3 && CouldHit(me, h, trouble)).Cast<Hex?>().FirstOrDefault();
        if (spot is not null || _net.Trap(trouble, view.Round) || view.Field.BuildingAt(trouble) is not { } house) return spot;
        return view.Field.Site.Doors.Where(d => d.Building == house.Id).Select(d => _lay.Near(new Point((d.A.X + d.B.X) / 2, (d.A.Z + d.B.Z) / 2), 2))
            .Where(h => h is not null && walk.Reaches(h.Value) && _lay.Metres(h.Value, me.Hex) > 1.5).OrderBy(h => walk[h!.Value] + _lay.Flood(trouble)[h.Value]).FirstOrDefault();
    }

    private Act RunForAlarm(SideView view, Soldier me, Head head, List<Threat> threats, Errand errand)
    {
        var use = new UseOrder(view.Field.Site.Places.Where(p => p.Kind == Sites.PlaceKind.Alarm).OrderBy(p => p.At.DistanceTo(errand.Where.Point())).First().Id);
        if (Can(view, use)) return new Act(use, Activity.CallingIn, "hitting the alarm");
        if (head.Moves < 3 && _mover.Covered(view, me, errand.Where, me.Ap, threats, Mates(view, me), 0.5) is { } leg)
        {
            head.Moves++;
            return Again(head, new MoveOrder(leg, _mover.Pace), Activity.CallingIn, errand.Why);
        }

        return Settle(view, me, head, threats, me.Facing, Activity.CallingIn, errand.Why, hold: false);
    }

    /// <summary>Stays put and watches: his front if there is no word where the trouble is, otherwise that way if he can see any of it.</summary>
    private Act Stand(SideView view, Soldier me, Head head, List<Threat> believed, Errand errand)
    {
        var activity = Activity.Guarding;
        var room = errand.Job == Job.GuardCore ? 2.0 : 3.5;
        // His post is a few paces wide: he takes the side of it from which he sees them.
        if (me.Alertness == Alertness.Combat && errand.Job is Job.Hold or Job.Guard && head.Moves == 0 && errand.Trouble is { } over && _lay.Metres(me.Hex, over) < 40 && _lay.Peek(me.Hex, over) < 0.2)
        {
            var side = view.Reach(me, _mover.Pace, me.Ap - 30).All.Where(r => _lay.Metres(r.Hex, errand.Where) <= 5 && _lay.HasCover(r.Hex) && Mates(view, me).All(m => m.Hex != r.Hex))
                .Select(r => (r.Hex, Sees: _lay.Peek(r.Hex, over) - r.Cost * 0.003)).OrderByDescending(x => x.Sees).FirstOrDefault();
            if (side.Sees > 0.25 && Can(view, new MoveOrder(side.Hex, _mover.Pace)))
            {
                head.Moves++;
                return Again(head, new MoveOrder(side.Hex, _mover.Pace), activity, $"{errand.Why}, to the side they are on");
            }
        }

        // Guarding it from the wrong side of a shut door is not guarding it.
        if (errand.Job == Job.GuardCore && head.Moves < 2 && _net.Core is { } kept && me.Hex != errand.Where && _lay.Exposure(me.Hex, Stance.Standing, kept, Stance.Standing) < 0.3
            && _mover.Straight(view, me, errand.Where, me.Ap - 20) is { } inside)
        {
            head.Moves++;
            return Again(head, new MoveOrder(inside, _mover.Pace), activity, $"{errand.Why}, going in to it");
        }

        if (ByTheCore(view, me, head, believed, errand) is { } habit) return habit;

        if (head.Moves == 0 && head.DidRound != view.Round)
        {
            head.Moves++;
            var want = new Want(_lay.Flood(errand.Where), room, 0.9, errand.Where, errand.Job == Job.Guard ? 999 : Model.FightingLeash,
                InSightOf: errand.Job == Job.GuardCore ? _net.Core : null);
            var spend = Math.Min(me.Ap, errand.Job == Job.Guard ? 100 : 55);
            var to = _fighter.Choose(view, me, believed, want, Mates(view, me), Salt(me, view), spend, Model.Mistake * 0.5);
            if (to.End != me.Hex && (_lay.Walk(me.Hex, errand.Where) > room || to.Risk < Model.Caution * _fighter.Danger(me.Hex, me.Stance, believed) - 2))
                return Again(head, new MoveOrder(to.End, _mover.Pace), activity, errand.Why, to.Detail);
        }

        // Trouble that is somebody else's for now leaves him his own post to see to, and more than one way of doing it.
        var off = errand.Trouble is { } far && _lay.Metres(far, me.Hex) > 32 ? far : head.Heard is { } h && view.Round - h.Round <= 3 && _lay.Metres(h.Place, me.Hex) > 32 ? h.Place : (Hex?)null;
        if (errand.Job != Job.GuardCore && off is { } noise && !believed.Any(b => b.Fresh && b.Id >= 0 && _lay.Metres(b.At, me.Hex) < 40))
            return MindHisPost(view, me, head, noise, errand.Why, errand.Where, believed);

        var front = errand.Job == Job.Guard && _net.Core is { } core ? Bearing.Wrap(Towards(me, core) + 180) : head.HomeFacing;
        var bearing = front;
        var why = errand.Why;
        if (errand.Job == Job.GuardCore && _net.Core is { } stand)
        {
            bearing = Towards(me, stand);
            // Anybody who wants it has to come through a door, and he cannot watch them all at once.
            var doors = view.Field.Site.Doors.Where(d => d.Building is not null && d.Building == view.Field.BuildingAt(stand)?.Id).OrderBy(d => d.Id, StringComparer.Ordinal).ToList();
            if (doors.Count > 0 && !believed.Any(b => b.Fresh && b.Id >= 0 && _lay.Metres(b.At, me.Hex) < 25) && (view.Round + me.Id) % 3 != 0)
            {
                var smoke = _net.SmokeBy(view)?.Point();
                var door = smoke is { } s ? doors.MinBy(d => new Point((d.A.X + d.B.X) / 2, (d.A.Z + d.B.Z) / 2).DistanceTo(s))! : doors[(view.Round * 2 + me.Id) / 3 % doors.Count];
                bearing = Bearing.Of(me.Hex.Point(), new Point((door.A.X + door.B.X) / 2, (door.A.Z + door.B.Z) / 2)) ?? bearing;
                why += $", watching the {_net.DoorName(door)}";
            }
        }
        else if (errand.Trouble is { } t)
        {
            var there = Towards(me, t);
            // Trouble far off to one side is somebody else's: he keeps an eye on his own front, which is how the exits stay watched.
            if (_lay.Metres(me.Hex, t) < 45 || believed.Any(b => b.Fresh && b.Id >= 0) || Bearing.Apart(there, front) < 60) bearing = there;
        }

        // Somebody who has been staring at one place looks about him now and then.
        if (!believed.Any(b => b.Fresh)) bearing = Bearing.Wrap(bearing + head.Glance);
        return Settle(view, me, head, believed, bearing, activity, why, hold: true, width: 120);
    }

    /// <summary>What he does by the core while nobody shows himself: see <see cref="MindModel.WalkByTheCoreEvery"/>. Null if there is something better to do.</summary>
    private Act? ByTheCore(SideView view, Soldier me, Head head, List<Threat> believed, Errand errand)
    {
        if (Model.WalkByTheCoreEvery <= 0 || errand.Job != Job.GuardCore || _net.Core is not { } core || _net.SmokeBy(view) is not null || me.Coughs) return null;
        // Somebody outside, whom he only hears of, does not change it. Somebody next door or in his sight does.
        if (believed.Any(b => b.Fresh && b.Id >= 0 && (_lay.Metres(b.At, me.Hex) < 9 || _lay.Exposure(me.Hex, Stance.Standing, b.At, b.Stance) > 0.1)) || _lay.Metres(me.Hex, errand.Where) > 9) return null;
        if (me.Hex != errand.Where && head.Strolled != view.Round)
        {
            if (head.Moves++ > 0 || !Can(view, new MoveOrder(errand.Where))) return null;
            return Again(head, new MoveOrder(errand.Where), Activity.Guarding, errand.Why);
        }


        // The doors of this room and no other, the one he was posted to watch first.
        var doors = view.Field.Site.Doors.Select(d => new Point((d.A.X + d.B.X) / 2, (d.A.Z + d.B.Z) / 2)).Where(p => p.DistanceTo(core.Point()) < 6
                && _lay.Near(new Point(p.X + (core.Point().X - p.X) * 0.25, p.Z + (core.Point().Z - p.Z) * 0.25)) is { } within && (within == errand.Where || _lay.Exposure(within, Stance.Standing, errand.Where, Stance.Standing) > 0.3))
            .OrderBy(p => Bearing.Apart(Bearing.Of(errand.Where.Point(), p) ?? 0, head.HomeFacing)).ToList();
        if (doors.Count == 0) return null;

        var turn = view.Round % Model.WalkByTheCoreEvery;
        if (turn < Model.WalkByTheCoreEvery - 1)
        {
            var first = turn % 3 < 2;
            var door = doors[first ? 0 : doors.Count - 1];
            var then = (view.Round + 1) % Model.WalkByTheCoreEvery;
            var later = Bearing.Of(me.Hex.Point(), doors[then % 3 < 2 || then == Model.WalkByTheCoreEvery - 1 ? 0 : doors.Count - 1]);
            return Settle(view, me, head, believed, Bearing.Of(me.Hex.Point(), door) ?? head.HomeFacing, Activity.Guarding, $"{errand.Why}, watching {(first ? "the one door" : "the other door")}", hold: true, width: 100) with { Looks = later };
        }

        const string walks = ", a turn across the room";
        if (head.Strolled != view.Round) (head.Strolled, head.Leg) = (view.Round, 0);
        if (head.Leg == 0)
        {
            head.Leg = 1;
            var over = view.Reach(me, Gait.Walk, 45).All.Where(r => r.Hex != me.Hex && _lay.Metres(r.Hex, core) < 4.5 && view.Field.BuildingAt(r.Hex) is not null && _lay.Exposure(r.Hex, Stance.Standing, me.Hex, Stance.Standing) > 0.3)
                .OrderByDescending(r => _lay.Metres(r.Hex, me.Hex)).ThenBy(r => r.Cost).FirstOrDefault();
            if (over is { Cost: > 0 } && Can(view, new MoveOrder(over.Hex))) return Again(head, new MoveOrder(over.Hex), Activity.Guarding, errand.Why + walks);
        }

        if (head.Leg == 1)
        {
            head.Leg = 2;
            if (me.Hex != errand.Where && Can(view, new MoveOrder(errand.Where))) return Again(head, new MoveOrder(errand.Where), Activity.Guarding, errand.Why + walks);
        }

        return Settle(view, me, head, believed, Bearing.Of(me.Hex.Point(), doors[0]) ?? head.HomeFacing, Activity.Guarding, errand.Why + walks, hold: false) with { Looks = Bearing.Of(me.Hex.Point(), doors[0]) };
    }

    /// <summary>Gets to where he can run it from, tells people what to do, and keeps his head down.</summary>
    private Act Direct(SideView view, Soldier me, Head head, List<Threat> believed, Errand errand)
    {
        var from = $"directing, {_marks.Of(errand.Where)}";
        if (_net.Told() is { } orders) head.Orderly = orders;
        if (head.Moves < 2 && _lay.Metres(me.Hex, errand.Where) > 1.5)
        {
            head.Moves++;
            var eyes = _net.Eyes(view.Round, believed, me.Id);
            if (_mover.Covered(view, me, errand.Where, me.Ap - 20, eyes, Mates(view, me), 1.8, openly: 1.5) is { } leg)
                return Again(head, new MoveOrder(leg, _mover.Pace), Activity.Guarding, $"going where he can see {_marks.Of(errand.Where)}");
        }

        var words = head.Orderly is { } said ? $"{from}, {said}" : from;
        head.Orderly = null;
        if (head.Said is { } last && last.Item2.StartsWith(from, StringComparison.Ordinal) && head.Orders > 1) words = last.Item2;
        return Settle(view, me, head, believed, Towards(me, errand.Trouble ?? errand.Where), Activity.Guarding, words, hold: true);
    }

    private Act Dig(SideView view, Soldier me, Head head, List<Threat> believed, Errand errand)
    {
        if (head.Moves < 2 && _lay.Metres(me.Hex, errand.Where) > 1 && _mover.Covered(view, me, errand.Where, me.Ap - 25, _net.Eyes(view.Round, believed, me.Id), Mates(view, me), 1.5) is { } leg)
        {
            head.Moves++;
            return Again(head, new MoveOrder(leg, _mover.Pace), Activity.TakingCover, errand.Why);
        }

        if (!head.Called && Can(view, new CallOrder(Channel.Radio)))
        {
            head.Called = true;
            return Again(head, new CallOrder(Channel.Radio), Activity.CallingIn, errand.Why);
        }

        return Settle(view, me, head, believed, Towards(me, errand.Trouble ?? errand.Where), Activity.TakingCover, errand.Why, hold: true, stance: Stance.Crouching);
    }

    private Act GoRound(SideView view, Soldier me, Head head, List<Threat> believed, Errand errand)
    {
        var left = _lay.Walk(me.Hex, errand.Where) ?? 0;
        var facing = Towards(me, errand.Trouble ?? errand.Where);
        if (left < 2) return Settle(view, me, head, believed, facing, Activity.Flanking, errand.Job == Job.CutOff ? $"waiting for them {_marks.Of(errand.Where)}" : "in place, waiting for the others", hold: true);
        if (head.Moves < 2 && me.Ap > 20)
        {
            var eyes = _net.Eyes(view.Round, believed, me.Id);
            var trouble = errand.Trouble;
            // Keep out of their sight and well clear of them, however long the way, and off ground where somebody has just been hit.
            double Clear(Hex h) => (trouble is { } t && _lay.Metres(h, t) < Model.FlankDistance * 0.7 ? 12 : 0) + _net.Bloodied(h, view.Round);
            // They have it and are on their way out: the last stretch he walks, and is ready to shoot when he gets there.
            var ready = errand.Job == Job.CutOff && Model.ShotKept > 15 && _net.KnowsCoreGone(me.Id) && left < 20;
            if (ready) Pace(Gait.Walk);
            if (ready && me.Ap <= Model.ShotKept) return Settle(view, me, head, believed, facing, Activity.Flanking, errand.Why, hold: true);
            if (_mover.Covered(view, me, errand.Where, me.Ap - (ready ? Model.ShotKept : 15), eyes, Mates(view, me), 1.6, _mover.Pace, Clear, 1.2) is { } leg)
            {
                if (_mover.Open(Mover.Way(view, leg, _mover.Pace), eyes) > 4 && Screen.Between(view, _lay, me, eyes) is { } smoke) return Again(head, smoke, Activity.Flanking, $"throwing smoke to get across, {errand.Why}");
                if (Bounding(view, me, head, leg, eyes) is { } wait) return Settle(view, me, head, believed, facing, Activity.Flanking, wait, hold: true);
                head.Moves++;
                // Over ground that they look at he is as quick as he can be.
                return Again(head, new MoveOrder(leg, head.Dash ? Gait.Run : _mover.Pace), Activity.Flanking, head.Dash ? $"crossing the open, {errand.Why}" : errand.Why);
            }
        }

        return Settle(view, me, head, believed, facing, Activity.Flanking, errand.Why, hold: true);
    }

    /// <summary>
    /// Ground that somebody may be looking at is crossed one at a time, with the other one watching. Gives the reason to wait if it is not
    /// his turn, and notes it if he is about to run for it.
    /// </summary>
    private string? Bounding(SideView view, Soldier me, Head head, Hex leg, List<Threat> eyes)
    {
        head.Dash = _mover.Open(Mover.Way(view, leg, _mover.Pace), eyes) > 3;
        if (!head.Dash || _net.HisBound(me, view.Round) || _net.Partner(view, me) is not { } mate) return null;
        return $"watching while {mate.Name} crosses";
    }

    /// <summary>Up to where he can do some good, in bounds that end behind something, and not first into the open with nobody watching over him.</summary>
    private Act Advance(SideView view, Soldier me, Head head, List<Threat> believed, Errand errand)
    {
        var assault = errand.Job == Job.Assault;
        var goal = errand.Trouble ?? errand.Where;
        var activity = assault ? Activity.Flanking : Activity.Fighting;
        var away = _lay.Metres(me.Hex, goal);
        if (head.Moves < 2 && me.Ap > 15)
        {
            head.Moves++;
            var eyes = _net.Eyes(view.Round, believed, me.Id);
            if (away > (assault ? 24 : 38))
            {
                if (_mover.Covered(view, me, goal, me.Ap - 28, eyes, Mates(view, me), 1.3, also: h => _net.Bloodied(h, view.Round)) is { } leg) return Again(head, new MoveOrder(leg, _mover.Pace), activity, errand.Why);
            }
            else
            {
                var want = assault
                    ? new Want(_lay.Flood(goal), 6, 0.75, Nerve: 0.8)
                    : new Want(_lay.Flood(goal), 15, 0.5, Suppress: errand.Heavy);
                var to = _fighter.Choose(view, me, believed, want, Mates(view, me), Salt(me, view), me.Ap - 28, Model.Mistake);
                if (to.End != me.Hex)
                {
                    // They go in by turns until they are close enough to go in together.
                    if (assault && away > 11 && Bounding(view, me, head, to.End, eyes) is { } wait) return Settle(view, me, head, believed, Towards(me, goal), activity, wait, hold: true);
                    return Again(head, new MoveOrder(to.End, _mover.Pace), activity, errand.Why, to.Detail);
                }
            }
        }

        return Settle(view, me, head, believed, Towards(me, goal), activity, errand.Why, hold: true);
    }
}
