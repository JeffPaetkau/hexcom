using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

/// <summary>What a soldier could shoot at and see from a place, for a man standing up in every hex there is. Two alike have the same answer.</summary>
/// <param name="Fired">How many shots he has loosed off this turn already: each makes the next one worse.</param>
/// <param name="Winded">He is out of breath from running.</param>
public sealed record RangeQuestion(Hex From, Stance Stance, Firearm Weapon, FireMode Mode, int Skill, int Fired, bool Winded = false)
{
    /// <summary>How the ground stood. The same one is given out until something on it changes, so questions of two battles are never alike.</summary>
    internal FieldState? Ground { get; init; }

    public bool Equals(RangeQuestion? o)
        => o is not null && (From, Stance, Skill, Fired, Winded) == (o.From, o.Stance, o.Skill, o.Fired, o.Winded) && ReferenceEquals(Ground, o.Ground) && Weapon == o.Weapon && Mode == o.Mode;

    public override int GetHashCode() => HashCode.Combine(From, Stance, Skill, Fired, Mode, Winded);
}

/// <summary>The answer, in the order of <see cref="RangeFinder.Places"/>.</summary>
/// <param name="Chance">The chance of hitting a man who stands there, 0 where no round reaches him.</param>
/// <param name="Seen">Whether enough of him would show to be noticed at all.</param>
public sealed record RangeAnswer(RangeQuestion Question, float[] Chance, bool[] Seen)
{
    /// <summary>Where he would have to lean for it, past a corner or over something. He leans wherever that is the better look.</summary>
    public bool[] Leaning { get; init; } = Array.Empty<bool>();
}

/// <summary>
/// Works out how far a soldier can shoot and see from anywhere, over the ground as his side knows it. The whole site takes many frames, so
/// it is asked in two steps: <see cref="SideView.AskRange"/> while the battle is idle, then <see cref="Answer"/> on any thread, whatever the battle does
/// meanwhile. It has a field of its own for that.
/// </summary>
public sealed class RangeFinder
{
    private readonly Battle _battle;
    private readonly Field _field;
    private readonly object _busy = new();
    private FieldState? _stands;

    internal RangeFinder(Battle battle)
    {
        _battle = battle;
        _field = new Field(battle.Site, battle.Rules.Moving) { SmokeHides = battle.Rules.Smoke.Hides };
        Places = _field.Standable().Select(h => (h, _field.Stand(h))).ToArray();
    }

    /// <summary>Every hex somebody can stand in, and where his feet would be.</summary>
    public IReadOnlyList<(Hex Hex, Spot Spot)> Places { get; }

    public RangeAnswer Answer(RangeQuestion question)
    {
        lock (_busy)
        {
            if (question.Ground is not { } ground) throw new ArgumentException("Only a question from AskRange can be answered", nameof(question));
            if (!ReferenceEquals(ground, _stands)) _field.Take(_stands = ground);

            var (weapon, mode) = (question.Weapon, question.Mode);
            var (chances, seen, leaning) = (new float[Places.Count], new bool[Places.Count], new bool[Places.Count]);
            var from = _field.Stand(question.From);
            var farthest = Math.Max(weapon.Range, _battle.Rules.Noticing.FarthestMetres);
            for (var i = 0; i < chances.Length; i++)
            {
                var (hex, spot) = Places[i];
                var metres = from.DistanceTo(spot);
                if (metres > farthest) continue;
                var look = _field.LookAt(question.From, question.Stance, hex, Stance.Standing, eyeLeans: true);
                chances[i] = (float)_battle.FirstRound(_field, weapon, mode, question.Skill, question.From, hex, Stance.Standing, look, metres, question.Fired, question.Winded);
                seen[i] = chances[i] > 0 || metres <= _battle.Rules.Noticing.FarthestMetres && look.Eyes >= _battle.Rules.Noticing.LeastExposure;
                leaning[i] = seen[i] && look.Leaning;
            }
            _field.ForgetLooks();
            return new RangeAnswer(question, chances, seen) { Leaning = leaning };
        }
    }
}

public sealed partial class SideView
{
    private RangeFinder? _ranges;
    private FieldState? _ground;
    private int _groundOf = -1;

    /// <summary>Made the first time it is asked for, which takes some tens of milliseconds.</summary>
    public RangeFinder Ranges => _ranges ??= new RangeFinder(_battle);

    /// <summary>
    /// How far one of ours could shoot and see from a hex. Asking costs next to nothing; <see cref="RangeFinder.Answer"/> does the work.
    /// </summary>
    /// <param name="mode">How he fires, an ordinary shot if not said.</param>
    /// <param name="nextTurn">For shots he would only take after this turn, when those he has fired in it no longer count.</param>
    /// <param name="sidearm">With the second weapon, or not with it; null for the one in his hands.</param>
    public RangeQuestion AskRange(Soldier soldier, Hex from, Stance stance, FireMode? mode = null, bool nextTurn = false, bool? sidearm = null)
    {
        if (_groundOf != Field.Version || _ground is null) (_ground, _groundOf) = (Field.State(), Field.Version);
        var weapon = Battle.Chosen(soldier, sidearm);
        return new RangeQuestion(from, stance, weapon, mode ?? weapon.Mode("Standard") ?? weapon.Modes[0], soldier.Stats.Aim, nextTurn ? 0 : _battle.FiredBy(soldier), !nextTurn && soldier.Winded) { Ground = _ground };
    }
}
