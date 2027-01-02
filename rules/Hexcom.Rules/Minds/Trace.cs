using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;

namespace Hexcom.Rules.Minds;

/// <summary>What somebody decided, and why. <paramref name="At"/> is his place in the battle's log, so the two can be read together.</summary>
public sealed record Thought(int At, int Round, int Soldier, string Name, string Mood, Hex Hex, string Order, string Reason, string Detail)
{
    public override string ToString() => $"R{Round} {Name,-8} [{Mood}] {Reason}: {Order}" + (Detail.Length > 0 ? $"  ({Detail})" : "");
}

/// <summary>A mind's diary. For people reading a match afterwards; nothing decides from it.</summary>
public sealed class Trace
{
    private readonly List<Thought> _thoughts = new();

    public IReadOnlyList<Thought> Thoughts => _thoughts;

    /// <summary>What the squad planner settled, one line each time it changed its mind.</summary>
    public List<(int At, int Round, string Words)> Plans { get; } = new();

    internal void Think(SideView view, Soldier me, string mood, Order order, string reason, string detail)
        => _thoughts.Add(new Thought(view.LogLength, view.Round, me.Id, me.Name, mood, me.Hex, Say(order), reason, detail));

    internal void Settle(SideView view, string words)
    {
        if (Plans.Count == 0 || Plans[^1].Words != words) Plans.Add((view.LogLength, view.Round, words));
    }

    public static string Say(Order order) => order switch
    {
        MoveOrder m => $"{(m.Gait switch { Gait.Crouched => "sneaks", Gait.Run => "runs", _ => "walks" })} to {m.To}",
        TurnOrder t => $"turns {Grounds.Bearing.Name(t.Bearing)}",
        StanceOrder s => s.Stance == Stance.Crouching ? "gets down" : "stands up",
        FireOrder f => $"fires {f.Mode.ToLowerInvariant()} at #{f.Target}",
        ReadyWeaponOrder => "readies his weapon",
        OverwatchOrder o => $"holds {o.Degrees:0} degrees {Grounds.Bearing.Name(o.Bearing)}",
        CallOrder c => $"calls by {c.Channel.ToString().ToLowerInvariant()}{(c.Topic == Topic.Contacts ? "" : ": " + c.Topic)}",
        UseOrder u => $"uses {u.PlaceId}",
        GoToOrder g => $"goes there and {Say(g.Then)}",
        ThrowOrder t => $"throws {(t.Kind == GrenadeKind.Smoke ? "smoke " : "")}at {t.At}",
        ThrowInOrder t => $"throws {t.Kind.ToString().ToLowerInvariant()} in at door {t.DoorId}, at {t.At}",
        DoorOrder d => $"door {d.DoorId}",
        WindowOrder w => $"through window {w.PaneId}",
        LeaveOrder => "leaves",
        EndTurnOrder => "ends his turn",
        PassOrder => "waits",
        _ => order.ToString() ?? "",
    };
}
