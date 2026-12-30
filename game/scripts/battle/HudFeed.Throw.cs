using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Game.Interface;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// A throw seen with him: what the panel says of it, in the card below the middle of the picture.
public sealed partial class HudFeed
{
    /// <summary>Of a smaller chance than this nothing is said.</summary>
    private const double WorthALine = 0.02;

    private StepView? TossOf()
    {
        if (!_intent.InTheHand || Tossed() is not { } plan || _stage.OwnOf(_stage.Active) is not { } own || _survey.Active is not { } me) return null;
        var door = AtDoor(plan);
        var says = new List<string>();
        string? Named(IEnumerable<(int Who, double Chance)> those, bool ours)
        {
            var some = those.Where(t => _stage.IsOurs(t.Who) == ours && t.Chance >= WorthALine).OrderByDescending(t => t.Chance).ToList();
            return some.Count == 0 ? null : string.Join(", ", some.Take(3).Select(t => $"{_stage.NameOf(t.Who)} {t.Chance * 100:0}%")) + More(some.Count - 2);
        }

        string? mates = null, theirs = null;
        if (plan.Blast is { } blast)
        {
            var those = blast.Victims.Select(v => (v.Soldier, (double)v.Chance)).ToList();
            (mates, theirs) = (Named(those, true) is { } m ? $"May hit {m}" : null, Named(those, false) is { } t ? $"Hits {t}" : "Nobody known in it");
        }
        else if (plan.Gas is { } gas)
        {
            var those = gas.Inside.Select(v => (v.Soldier, (double)v.Chance)).ToList();
            (mates, theirs) = (Named(those, true) is { } m ? $"May reach {m}" : null, Named(those, false) is { } t ? $"Reaches {t}" : "Nobody known in it");
        }
        else if (plan.Smoke is { } smoke && smoke.Cuts.Where(c => c.Hidden).Select(c => _stage.NameOf(c.Enemy)).Distinct().ToList() is { Count: > 0 } blind)
            theirs = $"Hides us from {string.Join(", ", blind.Take(3))}";
        if (plan.Allowed && _intent.WaysToThrow > 1) says.Add("Wheel: flat or high");
        if (door is not null) says.Add($"{door.Key} again: an ordinary throw");

        var shortBy = (plan.Blast?.Landings ?? plan.Smoke?.Landings ?? plan.Gas?.Landings)?.Where(l => l.FallsShort).Sum(l => l.Chance) ?? 0;
        var falls = plan.Allowed && shortBy > 0.1 ? $"May fall short, {shortBy * 100:0}%" : null;
        if (plan.Allowed && theirs is not null) says.Insert(0, theirs);
        if (falls is not null && (mates ?? door?.Danger) is not null) says.Insert(0, falls);
        var where = plan.Order is ThrowInOrder { At: var inside } ? At(inside) : _intent.Landing ?? At(own);
        var metres = new Vector2(where.X - At(own).X, where.Z - At(own).Z).Length();
        return new StepView
        {
            At = At(own), Middle = true, Key = "", Paces = Array.Empty<(string, string)>(), Pace = "",
            Cost = plan.Allowed ? plan.Cost : null, Refusal = plan.Allowed ? null : plan.Refusal ?? "No throw there",
            Why = door is not null ? "in at the door, and shut" : $"{metres:0} m{(plan.Throw is { Leans: true } ? ", leaning out" : "")}", Heard = door?.Heard,
            Danger = !plan.Allowed ? null : mates ?? door?.Danger ?? (falls ?? (door is { Unseen: true } ? "Nobody has looked in there" : null)), Sure = mates is not null,
            Asks = _intent.AsksToThrow ? "Click again: throw it" : null, Armed = true, Looks = says,
        };
    }

    /// <summary>Where it comes down, for the picture from above, which is wanted when he cannot see that himself.</summary>
    private LandView? Lands()
        => !_intent.InTheHand || Tossed() is not { } plan || _survey.Active is not { } me || (plan.Order is ThrowInOrder { At: var inside } ? At(inside) : _intent.Landing) is not { } at ? null
            : new LandView(At(me), at, (float)(plan.Blast?.Radius ?? plan.Smoke?.Cloud.Radius ?? plan.Gas?.Cloud.Radius ?? 4), plan.Allowed, _intent.LandsUnseen);

    /// <summary>From where it leaves his hand to where it comes down, or to what stops it.</summary>
    private void ArcOf(OrderPlan plan, Vector3 rules, Vector3 to, float blast, float peak)
    {
        var from = plan.Allowed && _survey.Active is { } me ? Playback.LetsGo(rules, to, me.Stance == Stance.Crouching) : rules;
        _marks.ShowThrow(from, to, blast, plan.Allowed, peak, plan.Stopped?.At.ToVector(), _intent.InTheHand);
    }
}
