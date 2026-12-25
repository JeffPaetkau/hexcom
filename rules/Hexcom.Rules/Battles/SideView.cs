using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Battles;

/// <summary>A place in the turn order. The strip shows only those a side knows about, with no gap where the others are.</summary>
/// <param name="Name">His name, or null for a figure not yet identified.</param>
public sealed record StripEntry(int Soldier, Side Side, string? Name, Role? Role, bool Acted, bool Active);

/// <summary>A line between a hex somebody might stand in and one known opponent.</summary>
/// <param name="OfMe">The share of somebody standing there that the opponent's eyes could reach. What is left is cover.</param>
/// <param name="ToRounds">The share his weapon could reach, light walls counting half.</param>
/// <param name="OfHim">The share of him that could be seen from there.</param>
/// <param name="Watching">Whether that lies in front of him, as he was last seen. False when his heading is not known.</param>
/// <param name="HitChance">About what a standard shot of his would have.</param>
/// <param name="Eye">His eye, for drawing the line.</param>
/// <param name="Body">The chest it goes to.</param>
public sealed record Exposure(Contact Enemy, double Metres, double OfMe, double ToRounds, double OfHim, bool Watching, double HitChance, Spot Eye, Spot Body);

/// <summary>What a hex offers somebody standing or crouching in it.</summary>
/// <param name="Worst">The most of him any known opponent could see.</param>
/// <param name="Danger">The chances of being hit from every known opponent, summed: for comparing hexes.</param>
public sealed record HexReport(Hex Hex, Spot Spot, Stance Stance, bool Standable, string? Indoors, double Worst, double Danger, IReadOnlyList<Exposure> Lines);

/// <summary>
/// The battle as one side is entitled to see it. The screen and the minds both read this and nothing else. It is live: the same view
/// can be kept for the whole battle.
/// </summary>
public sealed partial class SideView
{
    private readonly Battle _battle;

    internal SideView(Battle battle, Side side)
    {
        _battle = battle;
        Side = side;
    }

    public Side Side { get; }

    public int Round => _battle.Round;

    public int Clock => _battle.Clock;

    /// <summary>The ground with the hexes on it: what can be stood on, where doors stand open.</summary>
    public Field Field => _battle.Field;

    public RuleBook Rules => _battle.Rules;

    public MissionState Mission => _battle.Mission;

    /// <summary>Everybody on this side, the down and the gone included.</summary>
    public IEnumerable<Soldier> Own => _battle.Everyone.Where(s => s.Side == Side && !s.Waiting);

    /// <summary>The one whose turn it is, if he is ours.</summary>
    public Soldier? Active => _battle.Active is { } a && a.Side == Side ? a : null;

    /// <summary>The window waiting for this side, if one is.</summary>
    public ReactionWindow? Window => _battle.Window is { } w && w.Asked == Side ? w : null;

    /// <summary>What has happened that this side may know, from a place in the log on. Keep <see cref="LogLength"/> as the next place.</summary>
    public IEnumerable<BattleEvent> EventsFrom(int index)
    {
        for (var i = index; i < _battle.Log.Count; i++)
            if (_battle.Log[i].KnownTo.Includes(Side)) yield return _battle.Log[i];
    }

    public int LogLength => _battle.Log.Count;

    /// <summary>What an order to the active soldier would come to. Refused if it is not this side's turn.</summary>
    public OrderPlan Plan(Order order) => _battle.Plan(order);

    // ---- knowing ----

    /// <summary>The side's contacts: for each opponent, what the best informed of ours holds, in view if anybody has him in view.</summary>
    public IReadOnlyList<Contact> Contacts => throw new NotImplementedException();

    public Contact? ContactOn(int subject) => throw new NotImplementedException();

    /// <summary>What one of ours holds himself. A mind decides for a soldier from these, not from the side's.</summary>
    public IReadOnlyList<Contact> ContactsOf(int observer) => throw new NotImplementedException();

    /// <summary>The turn order, as far as this side can know it.</summary>
    public IReadOnlyList<StripEntry> Strip => throw new NotImplementedException();

    // ---- the ground ----

    /// <summary>Where one of ours can get to with a budget (default: his points left), and what it would leave him.</summary>
    public Grounds.Reach Reach(Soldier soldier, Gait gait = Gait.Walk, int? budget = null) => throw new NotImplementedException();

    /// <summary>What a hex offers against the known opponents, or only against those one of ours knows of himself.</summary>
    public HexReport Report(Hex hex, Stance stance, int? asKnownTo = null) => throw new NotImplementedException();

    /// <summary>How a shot by one of ours would stand from a hex he might be in, at a contact where it was last known to be.</summary>
    public ShotPlan? ShotFrom(Soldier soldier, Hex hex, Stance stance, int target, FireMode mode) => throw new NotImplementedException();
}
