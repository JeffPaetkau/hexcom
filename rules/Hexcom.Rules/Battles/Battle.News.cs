using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Battles;

// News that is not about where somebody is: the core is gone, a man is down, there is shooting. The referee keeps who can honestly say so and
// carries the words; what the hearers make of them is for their minds. Only the garrison has a use for it: the player hears everything.
public sealed partial class Battle
{
    /// <summary>Who has learned what for himself, and in which round he last did.</summary>
    private readonly Dictionary<(int Soldier, Topic Topic), int> _learned = new();

    private void LearnNews(Soldier soldier, Topic topic) => _learned[(soldier.Id, topic)] = Round;

    private static void Shake(Soldier guard) => guard.Shaken |= guard.Side == Side.Hostile;

    /// <summary>He looks about him: is the core where it should be?</summary>
    private void MissTheCore(Soldier observer)
    {
        if (observer.Side == Side.Hostile && observer.InPlay && _core != CoreState.InPlace && SeesTheStand(observer)) LearnNews(observer, Topic.CoreGone);
    }

    private bool SeesTheStand(Soldier observer)
        => _stand is { } stand && Metres(observer.Where, stand) <= Rules.Noticing.BodyMetres && Attention(observer, stand) > Rules.Noticing.RearShare
           && Sees(Field, observer, stand, Stance.Standing) >= Rules.Noticing.LeastExposure;

    /// <summary>Those near enough to see a friend fall, or to hear him go down.</summary>
    private void MissAFriend(Soldier fallen)
    {
        foreach (var friend in Friends(fallen).Where(f => KnowsOfFall(f, fallen)))
        {
            LearnNews(friend, Topic.ManDown);
            Shake(friend);
            _sawFall.Add((friend.Id, fallen.Id));
            if (friend.Side == Side.Hostile) Rouse(friend, Alertness.Combat);
        }
    }

    /// <summary>Who saw or heard whom go down as it happened. Whoever finds him later is in <see cref="_bodiesFound"/>.</summary>
    private readonly HashSet<(int Soldier, int Fallen)> _sawFall = new();

    /// <summary>Whether he knows from his own eyes and ears that this friend is down: saw it, heard it from close by, or has come upon him since.</summary>
    internal bool SawFall(int soldier, int fallen) => _sawFall.Contains((soldier, fallen)) || _bodiesFound.Contains((soldier, fallen));

    /// <summary>Whether he would have seen something happen there: near enough, not behind his back, and with a line to it.</summary>
    internal bool LooksOn(Soldier soldier, Where place)
        => soldier.InPlay && Metres(soldier.Where, place) <= Rules.Noticing.FarthestMetres && Attention(soldier, place) > Rules.Noticing.RearShare
           && Field.CanStand(place.Hex) && Sees(Field, soldier, place, Stance.Standing) >= Rules.Noticing.LeastExposure;

    private bool KnowsOfFall(Soldier friend, Soldier fallen)
        => !_fellQuietly.Contains(fallen.Id) && Metres(friend.Where, fallen.Where) <= Rules.Noticing.FallMetres || SeesBody(friend, fallen) || _bodiesFound.Contains((friend.Id, fallen.Id));

    /// <summary>Whether he can say such a thing from what he has seen and heard himself, or for the core, been told.</summary>
    private bool CanTell(Soldier caller, Topic topic)
    {
        if (caller.Side != Side.Hostile) return false;
        var learned = _learned.TryGetValue((caller.Id, topic), out var round);
        return topic switch
        {
            Topic.CoreGone => learned || (_core != CoreState.InPlace && SeesTheStand(caller)),
            Topic.ManDown => learned || _everyone.Any(s => s.Side == caller.Side && s.Down && KnowsOfFall(caller, s)),
            Topic.Shooting => learned && Round - round <= Rules.Talk.ShootingIsNews,
            Topic.Orders => true,
            Topic.RollCall or Topic.GoAndSee => Rules.Quiet.RollCall && caller.Role == Role.Officer,
            _ => false,
        };
    }

    private void Spread(Soldier caller, CallOrder call)
    {
        if (call.Topic is Topic.RollCall or Topic.GoAndSee)
        {
            CallRound(caller, call);
            return;
        }

        Seen(caller, call.Channel);
        var reached = Friends(caller).Where(f => Reaches(caller, f, call.Channel)).ToList();
        foreach (var friend in reached)
        {
            if (call.Topic == Topic.CoreGone)
            {
                LearnNews(friend, Topic.CoreGone);
                Rouse(friend, Alertness.Alert);
            }

            if (call.Topic == Topic.ManDown) Shake(friend);
            if (call.Topic == Topic.Shooting) Rouse(friend, Alertness.Alert);
            else Word(caller, friend, call.Channel);
        }

        Note(new WordPassed(caller.Id, call.Channel, -1, call.Place ?? caller.Hex, reached.Select(f => f.Id).ToArray(), call.Topic), caller.Side.Flag());
        Overheard(caller, call.Channel);
        if (call.Topic == Topic.Orders) ListenIn(caller, call);
    }

    private List<Soldier> Handsets(Soldier caller) => _everyone.Where(o => o.Side == caller.Side && !o.Left && !o.Waiting).ToList();

    /// <summary>Who of a side hears best what comes over the other side's radio: with a set of his own, or near a handset. Nobody if nobody does.</summary>
    private (Soldier Who, Soldier Near, double Far) NearestToAHandset(List<Soldier> handsets, Side side)
        => InPlay.Where(o => o.Side == side && !o.Coughs).Select(o =>
        {
            var near = handsets.OrderBy(h => Earshot(o, h.Where)).ThenBy(h => h.Id).First();
            return (Who: o, Near: near, Far: o.Listens ? -1 : Earshot(o, near.Where));
        }).Where(h => h.Far < Rules.Quiet.HandsetHeard * Ears(h.Who)).OrderBy(h => h.Far).ThenBy(h => h.Who.Id).FirstOrDefault();

    // ---- what they order, overheard ----

    /// <summary>What the squad has overheard in this turn of theirs.</summary>
    private readonly List<(Channel Channel, int Listener, OrderSaid What)> _overheard = new();

    /// <summary>In which round the squad last heard them order a way out to be closed.</summary>
    private readonly Dictionary<string, int> _orderedClosed = new();

    private void ListenIn(Soldier caller, CallOrder call)
    {
        if (caller.Side != Side.Hostile || call.Says.Count == 0 || !(_alarm || _core != CoreState.InPlace)) return;
        var who = call.Channel switch
        {
            Channel.Radio => NearestToAHandset(Handsets(caller), Side.Player).Who,
            Channel.Shout => InPlay.Where(o => o.Side == Side.Player && !o.Coughs && Earshot(o, caller.Where) < Rules.Talk.ShoutMetres * Ears(o)).OrderBy(o => Earshot(o, caller.Where)).ThenBy(o => o.Id).FirstOrDefault(),
            _ => null,
        };
        if (who is not null) _overheard.AddRange(call.Says.Select(s => (call.Channel, who.Id, s)));
    }

    /// <summary>At the end of their turn, all of it at once.</summary>
    private void TellWhatWasOverheard()
    {
        if (_overheard.Count == 0) return;
        var first = _overheard.OrderBy(o => o.Channel == Channel.Radio ? 0 : 1).First();
        var orders = _overheard.Select(o => o.What).Distinct().OrderBy(o => o.What).ToList();
        foreach (var close in orders.Where(o => o.ExitId is not null)) _orderedClosed[close.ExitId!] = Round;
        Note(new OrdersHeard(Round, first.Channel, first.Listener, orders), Sides.Player);
        _overheard.Clear();
    }

    /// <summary>
    /// Nothing that anybody would jump up for: a name, and "here". Only the one sent to look, and the officer who sends him, are the warier for it.
    /// </summary>
    private void CallRound(Soldier caller, CallOrder call)
    {
        var sent = call.Topic == Topic.GoAndSee;
        var answered = Friends(caller).Where(f => !f.Coughs && (!sent || f.Id == call.Sent)).ToList();
        Note(new WordPassed(caller.Id, call.Channel, call.About ?? -1, call.Place ?? caller.Hex, answered.Select(f => f.Id).ToArray(), call.Topic), caller.Side.Flag());
        foreach (var man in answered.Prepend(caller))
        {
            if (sent) Rouse(man, Alertness.Wary);
            if (InViewOf(caller.Side.Other(), man)) Note(new SeenCalling(man.Id, call.Channel, Calmly: true), caller.Side.Other().Flag());
            Sound(man, man.Where, NoiseKind.Voice, Rules.Quiet.HandsetHeard);
        }

        // Every handset says it, on the belt of a man who is down too: whoever has just put him there hears him called.
        var side = caller.Side.Other();
        var handsets = Handsets(caller);
        var best = NearestToAHandset(handsets, side);
        if (best.Who is null) return;

        var blur = Rules.Noise.BlurPerMetre * Math.Max(0, best.Far);
        var missing = sent ? _everyone.Where(o => o.Id == call.About).ToList() : handsets.Where(o => o != caller && !answered.Contains(o) && !(o.Down && KnowsOfFall(caller, o))).ToList();
        Note(new RadioTalk(call.Topic, best.Who.Id, best.Far < 0 ? null : Smear(best.Near.Hex, blur, _echoes), blur, sent ? 0 : answered.Count, missing.Count,
            missing.Where(o => _fallKnown.Contains((side, o.Id)) || _everyone.Any(m => m.Side == side && Of(m, o).Identified)).Select(o => o.Id).ToArray(), sent ? call.Place : null), side.Flag());
    }
}
