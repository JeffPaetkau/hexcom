using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

// Where opponents were last known to be, after they have dropped out of everybody's reckoning. A sentry seen on his tower seven rounds ago is
// very likely still there, and a plan that forgets him is worse than one that says so. The memory goes when somebody looks and he is not there.
// Those who walk about are not remembered: where they were is no guide to where they are.
public sealed partial class Battle
{
    private static bool KeepsAPost(Soldier soldier) => soldier.Role is Role.Sentry or Role.Watchman or Role.Officer;

    /// <summary>How well a side has looked over the place somebody was last known at, since then.</summary>
    private readonly Dictionary<(Side Side, int Subject), (int Since, Hex Place, double Worth)> _lookedOver = new();

    /// <summary>The freshest any of a side ever held of somebody it recognised.</summary>
    private Track? LastKnown(Side side, Soldier subject)
    {
        Track? last = null;
        foreach (var o in _everyone)
            if (o.Side == side && _tracks[o.Id, subject.Id] is { Identified: true } t && (last is null || (t.At, t.Certainty).CompareTo((last.At, last.Certainty)) > 0)) last = t;
        return last;
    }

    /// <summary>Those a side no longer counts as contacts, where it last knew them to be, unless it has seen that place empty since.</summary>
    internal IReadOnlyList<Contact> Remembered(Side side)
        => _everyone.Where(s => s.Side != side && KeepsAPost(s) && Known(side, s) && ContactOf(side, s) is null)
            .Select(s => LastKnown(side, s)).OfType<Track>().Where(t => !LookedOver(side, t)).Select(t => Contact(t) with { Rung = Rung.Unaware }).ToList();

    /// <summary>
    /// Whether one of a side has a place plainly before his eyes now, and most of what is about it: near, not out of the corner of his eye, and so that a crouched man
    /// there would show. What a noise from there is worth on a map ends with that. It is not asked whether anybody is there: whoever is has been made a contact by the same look.
    /// </summary>
    internal bool HasBeforeHim(Side side, Hex place, double blur)
    {
        var field = FieldOf(side);
        var about = Enumerable.Range(0, 6).Select(place.Neighbour).Where(h => blur > 1 && field.CanStand(h)).ToList();
        return _everyone.Any(o => o.Side == side && o.InPlay && Plain(o, place) && about.Count(h => Plain(o, h)) * 3 >= about.Count * 2);

        bool Plain(Soldier o, Hex h) => o.Hex == h || (Metres(o.Where, h) is var far && (far <= 1.8 || far <= Rules.Noticing.PlainlyEmpty && Attention(o, h) >= 1)) && Sees(field, o, h, Stance.Crouching) >= 0.5;
    }

    private bool LookedOver(Side side, Track last)
        => _lookedOver.TryGetValue((side, last.Subject), out var looked) && looked.Since == last.Confirmed && looked.Place == last.Place && looked.Worth >= Rules.Noticing.Suspicious;

    /// <summary>
    /// Somebody looks about, and one place he sees is where an opponent was last known to be. Once he has looked hard enough to have noticed a
    /// man standing there as that one stood, the place counts as empty. It is never asked whether the man is really there: if he is, the same
    /// looking has made him a contact.
    /// </summary>
    private void LookOver(Soldier observer, Soldier subject, double ticks)
    {
        if (!KeepsAPost(subject) || !Known(observer.Side, subject) || ContactOf(observer.Side, subject) is not null || LastKnown(observer.Side, subject) is not { } last || LookedOver(observer.Side, last)) return;

        if (Rules.Noticing.OnlyStirs(Attention(observer, last.Place), observer.Alertness)) return;
        var worth = Rules.Noticing.Worth(ticks, Sees(FieldOf(observer.Side), observer, last.Place, last.Stance), Metres(observer.Where, last.Place),
            Attention(observer, last.Place), Rules.Noticing.Of(last.Stance, moving: false), observer.Alertness, observer.Stats.Perception);
        if (LooksOutOfLight(observer.Where, last.Place, Metres(observer.Where, last.Place))) worth *= Rules.Noticing.LitRoom;
        if (worth <= 0) return;

        var key = (observer.Side, subject.Id);
        var before = _lookedOver.TryGetValue(key, out var looked) && looked.Since == last.Confirmed && looked.Place == last.Place ? looked.Worth : 0;
        _lookedOver[key] = (last.Confirmed, last.Place, before + worth);
    }
}
