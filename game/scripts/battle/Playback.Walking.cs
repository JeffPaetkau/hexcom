using System;
using System.Collections.Generic;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// What of all that is still to be shown lets one of ours have his next order while he is still on his way.
public sealed partial class Playback
{
    /// <summary>Whether a change in what one of ours knows of somebody would make him stand still if he walks by a key held down.</summary>
    public Func<ContactChanged, bool> WouldStop { get; set; } = _ => true;

    /// <summary>All that is left to show is one of ours finishing his walk, so his next order can be asked for already.</summary>
    /// <param name="on">He is walking on by a key held down: then also with somebody about, for whatever is new is waited for all the same.</param>
    public bool OnlyWalking(int soldier, bool on = false)
    {
        if (!(on || Quiet) || !_referee.Drained) return false;
        foreach (var act in _acts) if (act.Holds) return false;
        foreach (var item in _waiting) if (!(OfHisWalk(item, soldier) || on && NothingNew(item))) return false;
        return true;
    }

    private static bool OfHisWalk(object item, int soldier) => item switch
    {
        Snapshot or MoveEnded => true,
        Stepped s => s.Soldier == soldier,
        MadeRoom m => m.For == soldier,
        Turned t => t.Soldier == soldier,
        StanceChanged c => c.Soldier == soldier,
        _ => false,
    };

    /// <summary>
    /// An update the player loses nothing by, whenever he gets it: a man known already seen a little better or worse, or gone from view. It comes after every
    /// fifth step with somebody about, and he who waited for it stood still on that hex. It is shown at its own time all the same.
    /// </summary>
    private bool NothingNew(object item) => item switch
    {
        HealthSeen => true,
        ContactChanged c when !_stage.IsOurs(c.Observer) => true,
        ContactChanged c => !(Cast.Drawn(c.Contact) && (!_announced.Contains(c.Subject) || Four is not null && !c.WasInView))
            && !(c.Contact.Mind.Noticed > _knewUs.GetValueOrDefault(c.Subject, Rung.Unaware)) && !WouldStop(c),
        NoiseHeard n => _stage.Explained(n),
        // A friend on the radio: a hand to the ear and a word over his head, which stop nobody.
        WordPassed w => _stage.IsOurs(w.Caller),
        // He raises his weapon, and that is all: the shot comes when it comes, wherever the other is by then.
        Reacted => true,
        _ => false,
    };

    /// <summary>What keeps his next order back just now, in a word or two. For the tests.</summary>
    public string? WaitsFor(int soldier)
    {
        if (!_referee.Drained) return _referee.Busy ? "rules" : "not taken";
        foreach (var act in _acts) if (act.Holds) return "held after " + LastPlayed;
        foreach (var item in _waiting)
            if (!(OfHisWalk(item, soldier) || NothingNew(item)))
                return item is ContactChanged c ? $"ContactChanged {c.Subject} {c.Before}>{c.Contact.Rung} {(c.WasInView ? "in" : "out")}>{(c.Contact.InView ? "in" : "out")} noticed {c.Contact.Mind.Noticed}" : item.GetType().Name;
        return null;
    }
}
