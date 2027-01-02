using System;
using System.Collections.Generic;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// What of all that is still to be shown lets one of ours have his next order while he is still on his way.
public sealed partial class Playback
{
    /// <summary>All that is left to show is one of ours finishing his walk, so his next order can be asked for already.</summary>
    /// <param name="on">He is walking on by a key held down: then also with somebody about, for whatever is new is waited for all the same.</param>
    public bool OnlyWalking(int soldier)
    {
        if (!Quiet || !_referee.Drained) return false;
        foreach (var act in _acts) if (act.Holds) return false;
        foreach (var item in _waiting) if (!OfHisWalk(item, soldier)) return false;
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
}
