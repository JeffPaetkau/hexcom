using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Game.Interface;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Sites;
using Soldier = Hexcom.Rules.Battles.Soldier;

namespace Hexcom.Game.Play;

/// <summary>
/// What the screen says of the knife, the silenced pistol and gas before they are used. All of it is the rules' own plan, which goes by what the squad knows:
/// nothing here asks who is really there. Whether the alarm goes nobody could know, so it is only said who of those known would notice.
/// </summary>
public sealed partial class HudFeed
{
    /// <summary>The knife goes by what is so when he gets there, which nobody can plan: for a walk first it is only said what it hangs on.</summary>
    private KnifeView? Knifing()
    {
        if (_intent is not { Mode: Mode.Knife, Target: { } id } || _survey.Active is not { } me || _stage.Best(id) is not { } contact) return null;
        var all = _intent.KnifeTargets();
        var stab = _survey.Plan(new KnifeOrder(id));
        var places = _survey.Beside(id, contact.Place);
        var view = new KnifeView
        {
            Id = Id(id), Name = _stage.NameOf(id), Cost = stab.Cost, Heard = (float)_survey.Quiet.Fall, Index = all.ToList().IndexOf(id) + 1, Count = all.Count,
        };
        if (stab is { Allowed: true, Knife: { } knife })
        {
            var at = knife.StepsTo ?? me.Hex;
            var heard = knife.From == KnifeFrom.Unawares ? $"his fall is heard {_survey.Quiet.Fall:0} m" : $"the struggle is heard {_survey.Quiet.Struggle:0.#} m, his fall {_survey.Quiet.Fall:0} m";
            return view with
            {
                Back = Back(stab), Chance = (float)knife.Chance, StepsIn = knife.StepsTo is not null, InTime = stab.InTime, Stir = StirOf(stab, id, heard, At(me.Hex), _survey.Quiet.Fall),
                Why = knife.From switch
                {
                    KnifeFrom.Unawares => "He has no idea of you", KnifeFrom.Behind => "From behind, but he is awake", KnifeFrom.TheSide => "From the side, and he is awake",
                    _ => "He looks at you and still stares",
                },
                Spots = new[] { new KnifeSpot(At(at), stab.Cost, knife.From != KnifeFrom.InFront, true) },
            };
        }
        // Beside him already: then the reason is the rules', and no walk mends it that is not shown.
        if (places.Count == 0) return view with { Refusal = stab.Refusal ?? "No way to get beside him" };
        var best = places[0];
        return view with
        {
            Cost = _survey.KnifeCost(me), Walk = best.Walk.Cost, ThisTurn = best.Walk.ApAfter >= _survey.KnifeCost(me),
            Why = !best.Unseen ? "He would notice you coming: a struggle at best" : contact.Mind.Awareness == Rules.Battles.Awareness.Unaware ? "Sure, if he still has no idea of you then"
                : contact.Mind.Awareness is null ? "Sure only if he has no idea of you" : "He is on his guard: a struggle",
            WalkRisk = !best.Unseen ? null : best.Walk.Witnesses.Any(w => w.After > w.Before) ? "Somebody might notice you on the way" : null,
            Spots = places.Select((p, i) => new KnifeSpot(At(p.At), p.Walk.Cost, p.Unseen, i == 0)).ToArray(),
        };
    }

    /// <summary>Who of those known would notice, beside the man it is done to. By name only if he has been made out.</summary>
    /// <param name="at">Where it is heard from, and <paramref name="far"/> how far.</param>
    private StirView? StirOf(OrderPlan plan, int? but, string rest, Vector3 at, double far)
    {
        var all = plan.Witnesses.Where(w => w.Enemy != but && w.After > w.Before).OrderByDescending(w => w.Sees).ThenByDescending(Certain).ToList();
        if (all.Count == 0)
        {
            // Green is a promise, and none can be made for a room nobody has looked into, nor for a man who was near a moment ago and is out of sight.
            if (plan.Door is { Unseen: true }) return new StirView(Stir.Unsure, "Who would notice is not known", rest);
            var lost = _stage.Contacts.Where(c => c.Subject != but && !c.InView && c.RoundsOld < LostLong && At(c.Place).DistanceTo(at) <= far + c.Blur + Strolls * (c.RoundsOld + 1))
                .OrderBy(c => How(c) == Known.Stranger).ThenBy(c => c.RoundsOld).ToList();
            if (lost.Count == 0) return new StirView(Stir.None, "Nobody we know of would notice", rest);
            var near = How(lost[0]) == Known.Stranger ? "Somebody" : Capital(_stage.Called(lost[0].Subject));
            return new StirView(Stir.Unsure, $"{near} may be near enough to notice", rest) { Who = Ids(lost.Where(c => How(c) != Known.Stranger).Select(c => c.Subject)) };
        }
        var first = all[0];
        var who = How(first.Enemy) == Known.Stranger ? "Somebody" : _stage.NameOf(first.Enemy);
        if (all.Count > 1) who += $" and {all.Count - 1} more";
        return new StirView(first.Sees ? Stir.Known : Stir.Look, $"{Capital(who)} {(Certain(first) ? "would" : "might")} {(first.Sees ? "see" : "hear")} it", rest) { Who = Ids(all.Select(w => w.Enemy)) };
    }

    /// <summary>After so many rounds he may be anywhere, and then it would be said of everybody always.</summary>
    private const int LostLong = 3;

    /// <summary>How far he may have got in a round, metres, when nobody knows that he went anywhere.</summary>
    private const double Strolls = 4;

    private static string Capital(string words) => words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words[1..];

    /// <summary>Gas at the cursor: who is believed to be where it goes, ours too, and which doors it goes through.</summary>
    private GasView? Gassing()
    {
        if (Tossed() is not { } plan) return null;
        var walk = Walk() is { Allowed: true } way ? way.Cost : (int?)null;
        var elsewhere = _intent.ThrowsFrom is not null;
        if (plan.Gas is not { } gas) return new GasView { In = AtDoor(plan), Cost = plan.Cost, Elsewhere = elsewhere, Refusal = plan.Far is { } far ? $"Too far to go by {(far.Short == 1 ? "1 point" : $"{far.Short} points")}" : plan.Refusal ?? "He cannot throw there" };
        var covers = gas.Cloud.Covers;
        var heart = covers.Count == 0 ? gas.Cloud.Centre.ToVector() : covers.Aggregate(Vector3.Zero, (sum, h) => sum + At(h)) / covers.Count;
        return new GasView
        {
            In = AtDoor(plan), Cost = plan.Cost, Elsewhere = elsewhere, Walk = walk, Refusal = plan.Refusal, Leaning = plan.Throw is { Leans: true }, Thin = gas.Thin, Closed = gas.Closed, GoneRound = gas.GoneRound,
            FallsShort = (float)gas.Landings.Where(l => l.FallsShort).Sum(l => l.Chance), Heart = heart, Doors = gas.Thin ? Array.Empty<GasDoor>() : DoorsOf(gas.Cloud),
            Inside = gas.Inside.Select(v => new GasRow(_stage.NameOf(v.Soldier), _stage.IsOurs(v.Soldier), (float)v.Chance, (float)v.OutCold, _stage.IsOurs(v.Soldier) ? 0 : v.RoundsOld)).ToArray(),
            Stir = StirOf(plan, null, $"canister and coughing are heard {_survey.Quiet.CanisterHeard:0} m", gas.Cloud.Centre.ToVector(), _survey.Quiet.CanisterHeard),
            Back = Back(plan), Warning = plan.Order is ThrowInOrder ? null : plan.Warning,
        };
    }

    /// <summary>What there is to say of the door, when it goes in at one. Whom he does not know of he cannot be warned of, so it is said that nobody has looked.</summary>
    private static string More(int all) => all > 1 ? $" and {all - 1} more" : "";

    private DoorThrow? AtDoor(OrderPlan plan)
    {
        if (plan.Order is not ThrowInOrder toss) return null;
        var lines = plan.Door?.Lines ?? Array.Empty<Threat>();
        var first = lines.Count == 0 ? null : _stage.Best(lines[0].Enemy) is { } c && How(c) != Known.Stranger ? _stage.NameOf(lines[0].Enemy) : "Somebody";
        return new DoorThrow
        {
            Heard = plan.In is { Opens: true } way ? (float)way.DoorHeard : null, Warning = plan.Warning, Unseen = plan.Door?.Unseen == true,
            Danger = first is null ? null : $"{Capital(first)}{More(lines.Count)} could shoot through it", Key = toss.Kind switch { GrenadeKind.Gas => "N", GrenadeKind.Smoke => "7", _ => "6" },
        };
    }

    /// <summary>The doors at its edge or in it, open or shut as the squad knows them.</summary>
    private List<GasDoor> DoorsOf(Rules.Grounds.Cloud cloud)
    {
        var doors = new List<GasDoor>();
        foreach (var door in _field.Site.Doors)
        {
            var (a, b) = (door.A.ToVector(), door.B.ToVector());
            var middle = (a + b) / 2;
            if (!cloud.Covers.Any(h => new Vector2((float)h.Centre.X, (float)h.Centre.Z).DistanceTo(middle) < 1.1f)) continue;
            var ground = At(Hex.At(middle.X, middle.Y)).Y;
            doors.Add(new GasDoor(new Vector3(a.X, ground, a.Y), new Vector3(b.X, ground, b.Y), _field.IsOpen(door.Id)));
        }
        return doors;
    }


    /// <summary>Whoever in view is in the middle of something that can be stopped. The clock stands while the player thinks, so the figure does too.</summary>
    private IReadOnlyList<MomentView> Moments()
        => _survey.Pressing.Where(p => !_stage.IsOurs(p.Soldier)).Select(p =>
        {
            var (words, whole, grave) = p.Kind switch
            {
                PressingKind.Staring => ("Staring", _survey.Quiet.Stares, false), PressingKind.Calling => ("Calling it in", _survey.Quiet.CallTakes, true),
                PressingKind.AtTheAlarm => ("At the alarm", _survey.Quiet.AlarmTakes, true), _ => ("About to act", _survey.Quiet.Stares, true),
            };
            return new MomentView(Id(p.Soldier), words, p.Ticks / 10f, Mathf.Clamp(p.Ticks / (float)Math.Max(1, whole), 0, 1), grave);
        }).ToArray();
}
