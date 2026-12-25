using System;
using System.Collections.Generic;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Battles;

/// <summary>How a headless match came out.</summary>
public sealed record MatchResult(int Seed, Verdict Verdict, MissionStatistics Statistics, int Orders, TimeSpan Took, bool TimedOut);

/// <summary>Plays a raid with a mind on each side and nobody watching.</summary>
public static class MatchRunner
{
    public static MatchResult Play(Site site, IReadOnlyList<RosterEntry> roster, IMind player, IMind hostile, int seed, RuleBook? rules = null, int roundLimit = 40)
        => throw new NotImplementedException();
}
