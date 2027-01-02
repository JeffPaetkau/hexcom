using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Battles;

/// <summary>How a headless match came out.</summary>
public sealed record MatchResult(int Seed, Verdict Verdict, MissionStatistics Statistics, int Orders, int Refusals, TimeSpan Took, bool TimedOut)
{
    public override string ToString()
        => $"seed {Seed}: {(TimedOut ? "ran out of rounds" : Verdict)} after {Statistics.Rounds} rounds, {Statistics.SquadOut} out, {Statistics.SquadDown} down, "
         + $"{Statistics.HostilesDown} hostiles down, {Statistics.Hits}/{Statistics.Shots} hits, spotted {Statistics.FirstSpottedRound}, first shot {Statistics.FirstShotRound}, "
         + $"alarm {Statistics.AlarmRound}; {Orders} orders, {Refusals} refused, {Took.TotalSeconds:F2} s";
}

/// <summary>Plays a raid with a mind on each side and nobody watching.</summary>
public static class MatchRunner
{
    /// <summary>More refusals than this in one turn and it is over: a mind that keeps asking for the impossible must not hang the match.</summary>
    private const int Refused = 5;

    private const int Declared = 10;
    private const int PerTurn = 60;

    public static MatchResult Play(Site site, IReadOnlyList<RosterEntry> roster, IMind player, IMind hostile, int seed, RuleBook? rules = null, int roundLimit = 40, string? start = null)
        => Play(new Battle(site, roster, seed, rules, start), player, hostile, roundLimit);

    /// <summary>
    /// What a mind has the active soldier do. To a mind an <see cref="EndTurnOrder"/> is the end of this man's turn: in the squad's he waits then and the next is asked, and when all
    /// of them wait it is over.
    /// </summary>
    public static Order Next(Battle battle, IMind mind)
    {
        if (battle.AllThrough) return new EndTurnOrder();
        var active = battle.Active!;
        return mind.Decide(battle.View(active.Side), active) is var order and not EndTurnOrder ? order : Through(battle);
    }

    /// <summary>What ends the active soldier's turn and nobody else's.</summary>
    public static Order Through(Battle battle) => battle.Turn == Side.Player && !battle.AllThrough ? new PassOrder() : new EndTurnOrder();

    public static MatchResult Play(Battle battle, IMind player, IMind hostile, int roundLimit = 40)
    {
        var clock = Stopwatch.StartNew();
        int orders = 0, refusals = 0;
        var turn = (Who: -1, Round: 0);
        int refused = 0, declared = 0, given = 0;

        while (battle.Phase != Phase.Over && battle.Round <= roundLimit)
        {
            if (battle.Window is { } window)
            {
                var asked = window.Asked == Side.Player ? player : hostile;
                foreach (var offer in window.Open.ToList()) battle.Answer(offer.Reactor, asked.React(battle.View(window.Asked), offer));
                continue;
            }

            var active = battle.Active!;
            if (turn != (active.Id, battle.Round))
            {
                turn = (active.Id, battle.Round);
                refused = declared = given = 0;
            }

            var order = Next(battle, active.Side == Side.Player ? player : hostile);
            if (order is DeclareOrder && ++declared > Declared || ++given > PerTurn) order = Through(battle);
            orders++;
            if (battle.Commit(order).Allowed) continue;

            refusals++;
            if (++refused >= Refused) battle.Commit(Through(battle));
        }

        return new MatchResult(battle.Seed, battle.Mission.Verdict, battle.Mission.Statistics, orders, refusals, clock.Elapsed, battle.Phase != Phase.Over);
    }
}
