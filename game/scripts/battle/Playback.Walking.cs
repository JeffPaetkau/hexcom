using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Awareness = Hexcom.Rules.Battles.Awareness;

namespace Hexcom.Game.Play;

// What of all that is still to be shown lets the next order be given while one of ours is still on his way.
public sealed partial class Playback
{
    /// <summary>Whom the player has turned to: the camera does not go after another of ours who walks meanwhile.</summary>
    public int? TurnedTo { get; set; }

    /// <summary>
    /// All that is left to show is some of ours walking where they were sent, and nothing comes of it that the squad does not know yet: the next order can be asked
    /// for already. Anybody new, a noise of theirs, a shot, and it waits until that has been seen.
    /// </summary>
    public bool OnlyWalking()
    {
        if (!_referee.Drained || Action is { Holding: true } || _stage.Turn != Rules.Side.Player) return false;
        foreach (var act in _acts) if (act.Holds) return false;
        foreach (var act in _begun) if (act.Holds) return false;
        foreach (var item in _waiting) if (!OfAWalk(item)) { WaitsFor = item; return false; }
        WaitsFor = null;
        return true;
    }

    /// <summary>What has to be seen before the next order, for the tests.</summary>
    public object? WaitsFor { get; private set; }

    private bool OfAWalk(object item) => item switch
    {
        Snapshot or MoveEnded or ArcDropped => true,
        Stepped s => _stage.IsOurs(s.Soldier),
        Turned t => _stage.IsOurs(t.Soldier),
        StanceChanged c => _stage.IsOurs(c.Soldier),
        NoiseHeard n => n.Friendly,
        DoorMoved { Forced: false, FoundSo: false, By: { } by } => _stage.IsOurs(by),
        // One more of ours sees somebody who is in sight already, or loses him: where he is and what he makes of it stays as it was.
        ContactChanged c => _stage.Best(c.Subject) is { } known && (c.Contact.InView ? known.InView && known.Place == c.Contact.Place && known.Stance == c.Contact.Stance : true)
            && c.Contact.Mind.Awareness <= known.Mind.Awareness,
        AlertnessChanged a => _stage.IsOurs(a.Soldier),
        HealthSeen h => _stage.Best(h.Soldier) is { InView: true },
        _ => false,
    };
}
