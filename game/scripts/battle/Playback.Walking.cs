using System;
using System.Collections.Generic;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// What of all that is still to be shown lets one of ours have his next order while he is still on his way.
public sealed partial class Playback
{
    /// <summary>One of ours is up and walked by keys. Then nothing that only wants to be seen holds up the picture, or he would falter with the key down.</summary>
    private bool OnFoot => _stage.Active is { } who && ByKeys(who);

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
    /// What he need not wait for: it is shown at its own time, while he walks on. Somebody comes in sight, or notices him, or is heard, or gives a start and
    /// calls. Only what stops him in <see cref="Intent.Heed"/> has to be seen first, and whatever changes the ground under him.
    /// </summary>
    private bool NothingNew(object item) => item switch
    {
        HealthSeen or ContactChanged or NoiseHeard or Stared or SeenCalling or CallCutShort or RadioTalk or AlertnessChanged or ActivityDeclared or WeaponDrawn => true,
        // One of theirs turns to him, or gets down.
        Turned t => !_stage.IsOurs(t.Soldier),
        StanceChanged c => !_stage.IsOurs(c.Soldier),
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
