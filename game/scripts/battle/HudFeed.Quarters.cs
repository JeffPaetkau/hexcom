using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Game.Interface;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;

namespace Hexcom.Game.Play;

// What the frames round the soldiers' pictures say, and whoever is still falling while the rules have done with him.
public sealed partial class HudFeed
{
    /// <summary>Whether the picture has shown that he is down. Until it has, he keeps his place in the order.</summary>
    public Func<int, bool> Lies { get; init; } = _ => true;

    private List<TurnSlot> _slotted = new();

    /// <summary>
    /// The rules take a man out of the order the moment he is dead. Here he stays where he stood until his body lies, and is then marked as down once, which
    /// lets the strip take leave of him.
    /// </summary>
    private IReadOnlyList<TurnSlot> Mourned(List<TurnSlot> slots)
    {
        var down = _stage.LeftOrder.Select(Id).ToHashSet();
        var ours = _stage.Down.Where(_stage.IsOurs).Select(Id).ToHashSet();
        for (var i = 0; i < _slotted.Count; i++)
        {
            var was = _slotted[i];
            if (was.Down || !down.Contains(was.Key) && !ours.Contains(was.Id) || slots.Any(s => s.Key == was.Key)) continue;
            var before = i == 0 ? -1 : slots.FindIndex(s => s.Key == _slotted[i - 1].Key);
            slots.Insert(before + 1, was with { Acting = false, StartsRound = false, Down = Lies(int.Parse(was.Id)) });
        }
        _slotted = slots;
        return slots;
    }

    private IReadOnlyList<QuarterView> Quarters() => _stage.Own.OrderBy(o => o.Id).Select(o =>
    {
        var news = _stage.NewsOf(o.Id);
        var (words, grave) = StateOf(o);
        return new QuarterView
        {
            Id = Id(o.Id), Name = o.Name, Hp = o.Hp, HpMax = o.HpMax, State = words, Grave = grave, Signal = o.Down ? Signal.Down : o.Left ? Signal.Out : Signal.Live,
            Notices = news?.Words, ByEar = news?.ByEar == true,
            Sees = _stage.Contacts.Where(c => _stage.ContactOf(o.Id, c.Subject) is { InView: true }).Select(c => Id(c.Subject)).ToArray(),
        };
    }).ToArray();

    /// <summary>The one thing that matters most of how he is.</summary>
    private (string Words, bool Grave) StateOf(OwnState o)
        => _stage.UnderFire(o.Id) ? ("under fire", true)
            : o.Held is { } held ? ((held.Ambush ? "ambush" : "overwatch") + (WithPistol(o) ? ", pistol" : ""), false)
            : o.CarriesCore ? ("has the core", false)
            : (o.Stance == Stance.Crouching ? "crouching" : "standing", false);
}
