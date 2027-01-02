using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Minds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Tests;

/// <summary>Small grounds and matches for the tests of the minds.</summary>
internal static class MindsPlay
{
    /// <summary>A bare field sixty metres square with what a test puts on it.</summary>
    public static Site Meadow(IEnumerable<Wall>? walls = null, IEnumerable<Prop>? props = null, IEnumerable<Place>? places = null) => new(
        "Meadow", new Flat(), (walls ?? Array.Empty<Wall>()).ToList(), Array.Empty<Door>(), (props ?? Array.Empty<Prop>()).ToList(), Array.Empty<Deck>(), Array.Empty<Climb>(),
        Array.Empty<Building>(), (places ?? Array.Empty<Place>()).ToList(), Array.Empty<Lamp>(), new Point(-30, 30), new Point(30, -30));

    /// <summary>
    /// The rules the game is played by. HEXCOM_RELIEF tries another number of rounds for the relief to come in, and HEXCOM_QUIET only some of the quiet ways: "knife,gas", or "none".
    /// </summary>
    public static readonly RuleBook Rules = Quietly(Environment.GetEnvironmentVariable("HEXCOM_RELIEF") is { Length: > 0 } after
        ? RuleBook.Default with { Mission = RuleBook.Default.Mission with { ReliefAfter = int.Parse(after) } } : RuleBook.Default);

    private static RuleBook Quietly(RuleBook rules)
        => Environment.GetEnvironmentVariable("HEXCOM_QUIET") is { Length: > 0 } only
            ? rules with { Quiet = rules.Quiet with { Knife = only.Contains("knife"), Pistol = only.Contains("pistol"), Gas = only.Contains("gas"), Moment = only.Contains("moment"), RollCall = only.Contains("roll"), TellsOfFalls = only.Contains("falls"), WarnsAtDoors = only.Contains("doors") } } : rules;

    public static Rehearsal Raid(int seed, string way = "gate", bool rash = false, MindModel? model = null, Func<Battle, Action<string>>? watcher = null, Force force = Force.Specialists, bool runs = false)
    {
        var site = Outpost.Build();
        return new Rehearsal(site, OutpostRoster.Build(site, seed, way, model, force), runs ? new Runner() : new SquadBot(seed, Approach.Outpost.First(a => a.Name == way), rash), new HostileMind(seed, model), seed, way, (model ?? MindModel.Normal).Rules(Rules, way), watcher: watcher);
    }

    /// <summary>A squad that does nothing at all, so that the others can be watched at their own business.</summary>
    public sealed class Statue : IMind
    {
        public Order Decide(SideView view, Soldier soldier) => new EndTurnOrder();
        public ReactionOption React(SideView view, ReactionOffer offer) => offer.Options.First(o => o.Action == ReactionAction.Hold);
    }
}

/// <summary>A squad that does as it is told by a test: orders by soldier and round, and otherwise nothing.</summary>
internal sealed class Puppet : IMind
{
    private readonly Dictionary<(string Name, int Round), Queue<Order>> _orders = new();

    /// <summary>What he does in a round, in order; a move is cut down to what he can reach.</summary>
    public Puppet Do(string name, int round, params Order[] orders)
    {
        _orders[(name, round)] = new Queue<Order>(orders);
        return this;
    }

    public Order Decide(SideView view, Soldier me)
    {
        while (_orders.TryGetValue((me.Name, view.Round), out var queue) && queue.TryDequeue(out var order))
        {
            if (order is MoveOrder { } far && !view.Plan(far).Allowed)
            {
                var goal = far.To.Point();
                var near = view.Reach(me, far.Gait).All.OrderBy(r => r.Hex.Point().DistanceTo(goal)).First().Hex;
                if (near == me.Hex) continue;
                order = far with { To = near };
            }

            if (view.Plan(order).Allowed) return order;
        }

        return new EndTurnOrder();
    }

    public ReactionOption React(SideView view, ReactionOffer offer) => offer.Options.First(o => o.Action == ReactionAction.Hold);
}
