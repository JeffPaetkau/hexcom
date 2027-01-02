using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

// Our turn and then theirs. In ours all of ours have their points at once and are given orders in any order; it ends for all of them together. In theirs the
// guards act one after another.
public sealed partial class Battle
{
    /// <summary>Whose turn it is: the squad's, in which any of them may be given orders, or the guards'.</summary>
    public Side Turn { get; private set; }

    /// <summary>The one orders go to. In the squad's turn whoever was chosen last, in the guards' the one who acts. Null only when it is over.</summary>
    public Soldier? Active { get; private set; }

    /// <summary>Every one of the squad has been told to keep what he has left, or can do nothing more. The turn ends only by an <see cref="EndTurnOrder"/> all the same.</summary>
    public bool AllThrough => Turn == Side.Player && Squad.Where(s => s.InPlay).All(s => s.Acted);

    /// <summary>
    /// Orders go to this one of the squad from now on. Free, as often as one likes, and whether or not he has been told to wait. False when it cannot be: in the
    /// guards' turn, while somebody has to answer, and for somebody who is down or gone.
    /// </summary>
    public bool Choose(int soldier)
    {
        if (Phase != Phase.Order || Turn != Side.Player || Someone(soldier) is not { Side: Side.Player, InPlay: true } chosen) return false;
        if (chosen == Active) return true;

        Active = chosen;
        return true;
    }

    private void BeginRound()
    {
        Round++;
        Note(new RoundBegan(Round), Sides.Both);
        ThinTheSmoke();
        AirTheGas();
        BringRelief();
        foreach (var s in _everyone) s.Acted = false;
        BeginOurs();
    }

    private void BeginOurs()
    {
        BeginSide(Side.Player);
        foreach (var s in Squad.Where(s => s.InPlay).ToList()) Ready(s);
        ChooseAnother();
    }

    private void BeginSide(Side side)
    {
        Turn = side;
        _passedUp.Clear();
        _ranInto.Clear();
        _fired.Clear();
        MarkTheUnaware();
        Note(new SideTurnBegan(side, Round), Sides.Both);
    }

    /// <summary>The one chosen can do nothing more: the next of ours who can. If there is none he stays chosen, as long as he is up.</summary>
    private void ChooseAnother()
    {
        CheckVerdict();
        if (_verdict != Verdict.Undecided)
        {
            Active = null;
            return;
        }

        var ours = Squad.Where(s => s.InPlay).ToList();
        if (ours.Count == 0)
        {
            EndOurs();
            return;
        }

        var after = Active is { Side: Side.Player } had ? had.Id : -1;
        Active = ours.Where(s => !s.Acted).OrderBy(s => s.Id <= after).ThenBy(s => s.Id).FirstOrDefault() ?? (Active is { InPlay: true, Side: Side.Player } same ? same : ours[0]);
    }

    /// <summary>He has done for now, and the others go on.</summary>
    private void Through(Soldier soldier)
    {
        soldier.Acted = true;
        ChooseAnother();
    }

    /// <summary>The squad's turn is over for all of them at once.</summary>
    private void EndOurs()
    {
        // Whoever was watching an arc and has done nothing else since goes on with it.
        foreach (var s in Squad.Where(s => s.InPlay && s.Held is null).ToList())
        {
            if (KeepsWatching(s) is not { } again) continue;
            s.Ap -= again.Cost;
            TakeUp(s, again.Arc);
        }

        // The points nobody has used are time as well, and it goes by for all of them together: whatever would be done by then is done.
        if (Squad.Any(s => s.InPlay)) Overtake(Clock + Squad.Where(s => s.InPlay).Max(s => s.Ap));
        foreach (var s in Squad.Where(s => s.InPlay).ToList())
        {
            LeanBack(s);
            Rest(s);
        }

        // Where the squad has stopped the guards notice them, as they did at every step there.
        foreach (var guard in InPlay.Where(g => g.Side == Side.Hostile).ToList())
            foreach (var s in Opponents(guard).ToList()) Look(guard, s);
        ForgetOldSounds();

        Note(new SideTurnEnded(Side.Player), Sides.Both);
        CheckVerdict();
        if (_verdict != Verdict.Undecided)
        {
            Active = null;
            return;
        }

        BeginSide(Side.Hostile);
        NextGuard();
    }

    /// <summary>
    /// Those who are fighting first, and among them the nearest, then the rest. Asked again before each, so that somebody whom a shout has reached meanwhile has his
    /// turn with the others.
    /// </summary>
    private void NextGuard()
    {
        while (true)
        {
            CheckVerdict();
            if (_verdict != Verdict.Undecided)
            {
                Active = null;
                return;
            }

            if (InPlay.Where(s => s.Side == Side.Hostile && !s.Acted).OrderBy(s => s.Alertness == Alertness.Combat ? 0 : 1).ThenBy(ToTheNearest).ThenBy(s => s.Id).FirstOrDefault() is not { } next)
            {
                Note(new SideTurnEnded(Side.Hostile), Sides.Both);
                Active = null;
                BeginRound();
                return;
            }

            Active = next;
            BeginTurn(next);
            if (_running is not null || next.InPlay || Active != next) return;
            next.Acted = true;
        }
    }

    /// <summary>How far he is from the nearest of ours he knows of. Of those who know of nobody it must not show by their order where we are, to them or to us.</summary>
    private double ToTheNearest(Soldier guard)
        => ContactsOf(guard).Where(c => c.Rung >= Rung.Suspicious).Select(c => Metres(c.Place, guard.Where)).DefaultIfEmpty(double.MaxValue).Min();

    /// <summary>Points fewer he will have in his next turn, for what he has run by now.</summary>
    internal int TiresBy(Soldier soldier) => TiresAfter(soldier.MetresRun);

    /// <summary>For so many metres on the plan, whatever they rise. Twelve steps of a metre are twelve metres, however they add up.</summary>
    private int TiresAfter(double metres) => metres > Rules.Paces.LongRun + 0.05 ? Rules.Paces.LongRunCosts : 0;

    private void BeginTurn(Soldier soldier)
    {
        Note(new TurnBegan(soldier.Id), Audience(soldier));
        Ready(soldier);
        if (!soldier.InPlay) return;

        // Somebody has begun to call, he or the man before him: the others may stop him before this one does anything.
        if (_due.All(d => d.Asked)) return;
        var begins = new Running(soldier, Clock, Array.Empty<PathStep>());
        begins.Asked.UnionWith(_everyone.Select(s => s.Id));
        Run(begins);
    }

    /// <summary>His points, and everything that goes with a new turn.</summary>
    private void Ready(Soldier soldier)
    {
        soldier.TiredBy = TiresBy(soldier);
        soldier.Ap = Soldier.FullTurn - soldier.TiredBy;
        soldier.MetresRun = 0;
        soldier.Bank = 0;
        soldier.Ran = soldier.Winded = false;
        _shotsOut.Remove(soldier.Id);
        _seenToFireBack.Remove(soldier.Id);
        soldier.Heat = Math.Max(0, soldier.Heat - soldier.Weapon.CoolsPerTurn);
        DropArc(soldier);
        if (Overcome(soldier)) return;
        LetGo(soldier);
        CoolDown(soldier);
        FinishWhatHeWasAt(soldier);
        if (!soldier.InPlay) return;
        Report(soldier);
        foreach (var other in Opponents(soldier).ToList()) Look(soldier, other);
    }

    private void DropArc(Soldier soldier)
    {
        if (soldier.Held is null) return;
        soldier.Held = null;
        Note(new ArcDropped(soldier.Id), soldier.Side.Flag());
    }

    /// <summary>The active one can do nothing more, by order or because he is down or gone.</summary>
    private void EndTurn()
    {
        var soldier = Active!;
        if (soldier.Side == Side.Player)
        {
            Through(soldier);
            return;
        }

        // The points he has not used are time as well: whatever would be done by then is done.
        if (soldier.InPlay) Overtake(Clock + soldier.Ap);
        if (soldier.InPlay)
        {
            Rest(soldier);
            Note(new TurnEnded(soldier.Id, soldier.Bank), soldier.Side.Flag());
        }

        soldier.Acted = true;
        NextGuard();
    }

    /// <summary>His last look round, and the bank.</summary>
    private void Rest(Soldier soldier)
    {
        LookRound(soldier);
        Report(soldier);
        soldier.Bank = soldier.Coughs ? 0 : Kept(soldier, soldier.Ap);
        soldier.Winded = false;
        CatchHisBreath(soldier);
        soldier.Ap = 0;
        soldier.Acted = true;
    }

    /// <summary>What he keeps for acting out of turn of so many points.</summary>
    /// <param name="runs">He is about to run, if he has not yet.</param>
    internal int Kept(Soldier soldier, int left, bool runs = false)
        => Rules.Turns.Banked(soldier.Ran || runs ? (int)(left * Rules.Paces.BankAfterRun) : left);
}
