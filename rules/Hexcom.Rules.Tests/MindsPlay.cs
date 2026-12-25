using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Minds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Tests;

/// <summary>Small grounds and matches for the tests of the minds.</summary>
internal static class MindsPlay
{
    private sealed class Flat : IGround
    {
        public double HeightAt(double x, double z) => 0;
    }

    /// <summary>A bare field sixty metres square with what a test puts on it.</summary>
    public static Site Meadow(IEnumerable<Wall>? walls = null, IEnumerable<Prop>? props = null, IEnumerable<Place>? places = null) => new(
        "Meadow", new Flat(), (walls ?? Array.Empty<Wall>()).ToList(), Array.Empty<Door>(), (props ?? Array.Empty<Prop>()).ToList(), Array.Empty<Deck>(), Array.Empty<Climb>(),
        Array.Empty<Building>(), (places ?? Array.Empty<Place>()).ToList(), Array.Empty<Lamp>(), new Point(-30, 30), new Point(30, -30));

    public static Rehearsal Raid(int seed, string way = "gate", bool rash = false, MindModel? model = null)
    {
        var site = Outpost.Build();
        return new Rehearsal(site, OutpostRoster.Build(site), new SquadBot(seed, Approach.Outpost.First(a => a.Name == way), rash), new HostileMind(seed, model), seed, way);
    }

    /// <summary>A squad that does nothing at all, so that the others can be watched at their own business.</summary>
    public sealed class Statue : IMind
    {
        public Order Decide(SideView view, Soldier soldier) => new EndTurnOrder();
        public ReactionOption React(SideView view, ReactionOffer offer) => offer.Options.First(o => o.Action == ReactionAction.Hold);
    }
}
