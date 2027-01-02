using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Battles;

// Doors, windows and the power: what each side knows of how they stand. The truth is Field; each side has a field of its own in which things
// are as it last knew them, and everything it plans is worked out on that.
public sealed partial class Battle
{
    private readonly Field[] _asKnown;

    /// <summary>For each side, the doors and panes that are not as it thinks.</summary>
    private readonly HashSet<string>[] _mistaken = { new(), new() };

    private readonly Dictionary<string, int> _lastTouched = new();

    internal Field FieldOf(Side side) => _asKnown[(int)side];

    /// <summary>A door moves or a pane breaks. The doer's side knows; the other learns of it only by eye or ear.</summary>
    private void Alter(Soldier doer, string id, bool open, bool forced, int at, bool crack = false)
    {
        var locked = Field.HasLock(id) && !forced;
        var told = crack || !open && Field.IsCracked(id) ? Rules.Noise.Crack : Rules.Noise.TellsWhich;
        Field.SetOpening(id, open, locked, crack);
        _lastTouched[id] = doer.Id;

        foreach (var side in new[] { Side.Player, Side.Hostile })
            if (Field.Agrees(FieldOf(side), id)) _mistaken[(int)side].Remove(id);
            else _mistaken[(int)side].Add(id);

        Learn(doer, id, at, asItHappened: true, forced);
        GasComesOut(id, at);
        foreach (var other in Opponents(doer).ToList())
            if (_mistaken[(int)other.Side].Contains(id) && (SeesOpening(other, id) || Near(other, id) <= told))
                Learn(other, id, at, asItHappened: true, forced);

        foreach (var a in InPlay.Where(s => s.Side == Side.Player))
            foreach (var b in Opponents(a))
            {
                Settle(Of(a, b));
                Settle(Of(b, a));
            }
    }

    /// <summary>The pane first. Everybody near hears that, and whoever had begun something gets on with it; then the climb is a step like any other.</summary>
    private void ThroughTheWindow(Soldier s, WindowOrder window, MovePlan move)
    {
        if (move.StanceCost > 0) TakeStance(s, StanceOf(move.Gait), move.StanceCost);
        var (began, broken) = (Clock, Clock + move.Steps[0].Tick);
        Overtake(broken - 1);
        if (!s.InPlay)
        {
            Run(new Running(s, Clock, Array.Empty<PathStep>()));
            return;
        }

        Clock = broken;
        // Somebody may have shot it out meanwhile.
        if (!Field.IsBroken(window.PaneId)) Alter(s, window.PaneId, true, forced: false, Clock);
        Sound(s, s.Where, NoiseKind.Glass, Rules.Noise.Pane);
        Watch(s);
        if (move.Gait == Gait.Run) s.Ran = true;
        Run(new Running(s, began, move.Steps) { Gait = move.Gait });
    }

    private double Near(Soldier listener, string id)
        => Field.Stand(listener.Where).Plan.DistanceTo(Field.MiddleOf(id));

    private bool SeesOpening(Soldier observer, string id)
    {
        var feet = Field.Stand(observer.Where);
        var middle = Field.MiddleOf(id);
        var metres = feet.Plan.DistanceTo(middle);
        if (metres > (Field.IsInner(id) ? Rules.Noticing.InnerOpeningMetres : Rules.Noticing.OpeningMetres)) return false;

        // A hand's breadth more or less is seen only from near, by somebody who looks at it.
        if (!Field.IsOpen(id) && !FieldOf(observer.Side).IsOpen(id) && Field.IsCracked(id) != FieldOf(observer.Side).IsCracked(id)
            && (metres > Rules.Noticing.CrackMetres || Attention(observer, middle.Hex()) <= 0)) return false;

        // Beside a door he knows how it stands whichever way he is looking.
        if (metres > 2 && Attention(observer, middle.Hex()) <= 0) return false;
        return EyesToward(observer, middle.Hex()).Any(eye => Field.SeesOpening(eye, id));
    }

    /// <summary>He looks about him, and may see that something is not as his side left it.</summary>
    private void SeeOpenings(Soldier observer)
    {
        if (_mistaken[(int)observer.Side].Count == 0 || !observer.InPlay) return;
        foreach (var id in _mistaken[(int)observer.Side].OrderBy(i => i, StringComparer.Ordinal).ToList())
            if (SeesOpening(observer, id)) Learn(observer, id, Clock, asItHappened: false, forced: false);
    }

    /// <summary>He sees somebody, so whatever he had thought was shut between them is not.</summary>
    private void SeeThrough(Soldier observer, Soldier subject)
    {
        if (_mistaken[(int)observer.Side].Count == 0) return;
        if (FieldOf(observer.Side).Exposure(observer.Where, observer.Stance, subject.Where, subject.Stance, Leans(observer), Leans(subject)) >= Rules.Noticing.LeastExposure) return;

        var look = LookBetween(observer, subject);
        var eye = Field.EyeOf(observer.Where, observer.Stance, look);
        var lines = Field.SeenParts(eye, Field.Stand(subject.Where), subject.Stance, Field.HeadOf(subject.Where, subject.Stance, look)).ToList();
        foreach (var id in _mistaken[(int)observer.Side].OrderBy(i => i, StringComparer.Ordinal).ToList())
            if (lines.Any(part => Field.Through(id, eye, part))) Learn(observer, id, Clock, asItHappened: false, forced: false);
    }

    private void Learn(Soldier observer, string id, int at, bool asItHappened, bool forced)
    {
        var side = observer.Side;
        _mistaken[(int)side].Remove(id);
        FieldOf(side).SetOpening(id, Field.IsOpen(id), Field.HasLock(id), Field.IsCracked(id));

        var doer = _lastTouched.TryGetValue(id, out var d) ? _everyone[d] : null;
        var seen = doer is not null && (doer.Side == side || (asItHappened && InViewOf(side, doer)));
        if (Field.IsPane(id)) Note(new GlassBroken(id, !asItHappened), side.Flag(), at);
        else Note(new DoorMoved(id, Field.IsOpen(id), forced, seen ? doer!.Id : null, !asItHappened) { Crack = Field.IsCracked(id) }, side.Flag(), at);

        // His own side's comings and goings he knows about, so this was somebody else. The squad expects guards to use their doors.
        if (side != Side.Hostile || seen || doer is null) return;
        Rouse(observer, Alertness.Alert);
        if (doer.InPlay) Suspect(observer, doer, Rules.Noticing.SignWorth, Field.MiddleOf(id).Hex(), 3);
    }

    /// <summary>
    /// Something makes him think somebody has been at a place: a door, a broken pane, a body, a grenade gone off. It is no sighting. If any of his
    /// side has an idea where the man is, that stands, and is not moved to where he only left his mark.
    /// </summary>
    private void Suspect(Soldier observer, Soldier whom, double worth, Hex place, double blur, LearnedBy how = LearnedBy.Sign)
    {
        if (ContactOf(observer.Side, whom) is null) Think(observer, whom, worth, place, blur, how);
    }

    private void Think(Soldier observer, Soldier whom, double worth, Hex place, double blur, LearnedBy how)
    {
        var track = Of(observer, whom);
        if (track.InView || track.Certainty >= worth) return;
        Raise(track, worth, how, place, blur);
        Settle(track);
    }

    // ---- the power ----

    private bool _powerCut;

    /// <summary>Whether putting the lights out now would bring the relief, and sooner than it is coming already.</summary>
    private bool PowerBringsRelief => _everyone.Any(s => s.Waiting) && !(_reliefRound <= Round + Rules.Mission.ReliefAfterPower);

    private void CutPower(Place place, Soldier by)
    {
        _powerCut = true;
        Field.CutPower();
        foreach (var field in _asKnown) field.CutPower();

        // Nobody can miss the lights going.
        var seen = InViewOf(by.Side.Other(), by);
        int? relief = PowerBringsRelief ? Round + Rules.Mission.ReliefAfterPower : null;
        var from = relief is null ? null : ReliefBy?.Name;
        _reliefRound = relief ?? _reliefRound;
        Note(new PowerCut(by.Id, relief, from), by.Side.Flag());
        Note(new PowerCut(seen ? by.Id : null, relief, from), by.Side.Other().Flag());

        var guards = Opponents(by).ToList();
        foreach (var guard in guards)
        {
            Rouse(guard, Rules.Mission.InTheDark);
            guard.Warier = true;
        }

        var goes = guards.Where(g => g.Alertness < Alertness.Combat).OrderBy(g => Field.Stand(g.Where).Plan.DistanceTo(place.At)).ThenBy(g => g.Id).FirstOrDefault();

        // Whoever threw the switch had his hand on it: that is where he is.
        if (goes is not null) Think(goes, by, Rules.Noticing.Searching, Field.Nearest(place.At) ?? place.At.Hex(), 3, LearnedBy.Sign);
        SettleAll(by);
    }
}
