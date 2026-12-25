using System;
using System.Collections.Generic;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Battles;

/// <summary>What the battle is waiting for.</summary>
public enum Phase
{
    /// <summary>An order for <see cref="Battle.Active"/>.</summary>
    Order,

    /// <summary>Answers to <see cref="Battle.Window"/>.</summary>
    Reaction,

    Over,
}

/// <summary>
/// One raid, from its first turn to its verdict. Driven from outside by orders and answers, and wholly decided by the seed and those.
/// </summary>
public sealed partial class Battle
{
    public Battle(Site site, IReadOnlyList<RosterEntry> roster, int seed, RuleBook? rules = null)
    {
        Rules = rules ?? RuleBook.Default;
        Field = new Field(site);
        throw new NotImplementedException();
    }

    public RuleBook Rules { get; }

    public Field Field { get; }

    public Phase Phase => throw new NotImplementedException();

    public int Round { get; private set; }

    /// <summary>Ticks since the battle began. Every action moves it on by what it cost.</summary>
    public int Clock { get; private set; }

    /// <summary>Whose turn it is. Null only when it is over.</summary>
    public Soldier? Active { get; private set; }

    public ReactionWindow? Window { get; private set; }

    /// <summary>Everybody, both sides: the truth. For the referee, the runner and tests; a screen or a mind reads a <see cref="SideView"/>.</summary>
    public IReadOnlyList<Soldier> Everyone => throw new NotImplementedException();

    /// <summary>Everything that has happened, in order, both sides' secrets included.</summary>
    public IReadOnlyList<BattleEvent> Log => throw new NotImplementedException();

    public MissionState Mission => throw new NotImplementedException();

    public SideView View(Side side) => throw new NotImplementedException();

    /// <summary>What an order to the active soldier would come to. Changes nothing.</summary>
    public OrderPlan Plan(Order order) => throw new NotImplementedException();

    /// <summary>Do it, if its plan allows. Check <see cref="Phase"/> afterwards: it may be waiting for reactions.</summary>
    public OrderPlan Commit(Order order) => throw new NotImplementedException();

    /// <summary>Answer one offer of the open window with one of its options. The last answer sends the battle on.</summary>
    public void Answer(int reactor, ReactionOption option) => throw new NotImplementedException();

    /// <summary>Answer everything still open with its suggestion.</summary>
    public void AnswerSuggested() => throw new NotImplementedException();
}
