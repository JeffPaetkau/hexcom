using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Game.Fx;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Soldier = Hexcom.Rules.Battles.Soldier;

namespace Hexcom.Game.Play;

// What the grid on the ground says: where he can go, the way there, cover, and where a shot or a throw goes.
public sealed partial class HudFeed
{
    private GridView _view = new();
    private (Reach? Reach, GridReach? Shown) _gridReach;
    private (Hex? Hex, int Field, Stance Stance, int Log, IReadOnlyList<CoverSide> Sides) _covers = (null, -1, Stance.Standing, -1, []);

    private GridHex On(Hex hex) => new(hex, At(hex).Y);

    private void Grid(Soldier? me)
    {
        using var part = Stalls.Of("feed.grid");
        if (me is null)
        {
            _marks.ShowGrid(_view = new GridView { Units = _view.Units });
            return;
        }
        var going = _intent.Mode == Mode.Move || _intent.Pinned is not null;
        var plan = Pointed();
        var way = _intent.Mode == Mode.Grenade ? Walk() : plan;
        _view = new GridView
        {
            Reach = going || _intent.Mode == Mode.Knife ? ReachOf(me) : null,
            Pointer = Pointer(me, plan),
            Path = way is { Allowed: true, Move: { } move } ? move.Steps.Select(StepOf).ToList() : [],
            Cover = CoverAround(me),
            Leaves = going ? LeavesOf(me) : [],
            Zones = going || _intent.Mode == Mode.Knife ? Zones() : [],
            Aim = Aimed(me, plan),
            Blast = Bursts(plan), Units = _view.Units,
        };
        _marks.ShowGrid(_view);
    }

    private static Vector3 Under(Actor man) => man.Feet + (man.Figure is SoldierFigure figure ? figure.Off : Vector3.Zero);

    /// <summary>A ring under everybody who is drawn, wherever he is on his way: asked every frame, and put up again only when somebody has moved.</summary>
    private void Rings()
    {
        var chosen = _stage.Turn == Hexcom.Rules.Side.Player ? _intent.Chosen ?? _stage.Active : null;
        var units = new List<GridUnit>();
        foreach (var own in _stage.Own.Where(o => o.InPlay))
            if (_cast.Of(own.Id) is { Down: false, Through: null, Climbs: false } one) units.Add(new GridUnit(new GridHex(own.Hex, one.Feet.Y), own.Id == chosen ? UnitKind.Chosen : UnitKind.Ours, At: Under(one)));
        foreach (var contact in _stage.Contacts.Where(Cast.Drawn))
            if (_cast.Of(contact.Subject) is { Down: false, Through: null, Climbs: false, Showing: not Showing.Hidden } one)
                units.Add(new GridUnit(new GridHex(contact.Place, one.Feet.Y), UnitKind.Theirs, contact.Mind.Awareness switch { Rules.Battles.Awareness.Alerted => Fx.NoticeLevel.Alerted, Rules.Battles.Awareness.Suspicious => Fx.NoticeLevel.Suspicious, _ => null }, Under(one), contact.Heading is { } way ? Mathf.Round((float)way) : null, contact.Heading is not null && _looksNext.TryGetValue(contact.Subject, out var next) ? next : null));
        if (units.SequenceEqual(_view.Units)) return;
        _marks.ShowGrid(_view = _view with { Units = units });
    }

    private (object? Of, IReadOnlyList<NoticedHex> Shown) _zones = (null, []);

    /// <summary>Where he would be noticed at the pace he is set to, by those the squad has found. Those who know already mark nothing.</summary>
    private IReadOnlyList<NoticedHex> Zones()
    {
        var marks = _survey.Noticed;
        if (!ReferenceEquals(_zones.Of, marks))
            _zones = (marks, marks.Where(m => m.Value != Rules.Battles.NoticeLevel.Nothing).Select(m => new NoticedHex(On(m.Key), m.Value == Rules.Battles.NoticeLevel.Alerted ? Fx.NoticeLevel.Alerted : Fx.NoticeLevel.Suspicious)).ToList());
        return _zones.Shown;
    }

    private (Reach? Reach, bool Asked, int Cost, IReadOnlyList<GridHex> Shown) _leaves = (null, false, 0, []);

    private bool Leaving => _stage.Mission is { } m && m.Exits.Any(e => Shown(e, m));

    private IReadOnlyList<GridHex> LeavesOf(Soldier me)
    {
        if (_survey.Reach is not { } reach) return [];
        var (asked, cost) = (Leaving, _survey.ToLeave(me.Id));
        if (ReferenceEquals(reach, _leaves.Reach) && _leaves.Asked == asked && _leaves.Cost == cost) return _leaves.Shown;
        IReadOnlyList<GridHex> hexes = !asked ? [] : reach.All.Where(r => r.ApAfter >= cost && _survey.WayOut(r.Hex) is not null).Select(r => r.Hex)
            .Concat(me.Ap >= cost && _survey.WayOut(me.Hex) is not null ? [me.Hex] : []).Distinct().Select(On).ToList();
        _leaves = (reach, asked, cost, hexes);
        return hexes;
    }

    private GridReach? ReachOf(Soldier me)
    {
        if (_survey.Reach is not { } reach) return null;
        if (ReferenceEquals(reach, _gridReach.Reach)) return _gridReach.Shown;
        var shot = me.Stats.Costs.Shot(Intent.Usual(me).Ap);
        var hexes = reach.All.Select(r => new ReachHex(On(r.Hex), r.ApAfter >= shot ? ReachClass.Fires : ReachClass.Arrives)).ToList();
        if (!reach.Contains(me.Hex)) hexes.Add(new ReachHex(On(me.Hex), me.Ap >= shot ? ReachClass.Fires : ReachClass.Arrives));

        // Ring by ring outward, over ground one can stand on.
        var known = hexes.Select(h => h.Place.Hex).ToHashSet();
        var edge = known.ToList();
        var beyond = new List<GridHex>();
        for (var ring = 0; ring < 4; ring++)
        {
            var next = new List<Hex>();
            foreach (var hex in edge)
                for (var side = 0; side < 6; side++)
                    if (hex.Neighbour(side) is var out_ && known.Add(out_) && _field.CanStand(out_)) next.Add(out_);
            beyond.AddRange(next.Select(On));
            edge = next;
        }
        var shown = new GridReach(hexes, beyond);
        _gridReach = (reach, shown);
        return shown;
    }

    private GridStep StepOf(PathStep step) => new(On(step.Hex), step.Kind switch
    {
        StepKind.Vault => StepBy.Vault, StepKind.Ladder => StepBy.Ladder, StepKind.Doorway => StepBy.Door, _ => StepBy.Walk,
    });

    private GridPointer? Pointer(Soldier me, OrderPlan? plan)
    {
        if (_intent.HoverUnit is { } unit && _stage.Best(unit) is { } enemy && !_stage.IsOurs(unit)) return new GridPointer(On(enemy.Place), PointerKind.Attack);
        if (_intent.Mode is Mode.Aim or Mode.Knife) return _intent.Target is { } aimed && _stage.Best(aimed) is { } him ? new GridPointer(On(him.Place), PointerKind.Attack) : null;
        if (_intent.Mode is Mode.Overwatch or Mode.Ambush) return null;
        if (_intent.Mode == Mode.Grenade) return _intent.Landing is { } at ? new GridPointer(On(Hex.At(at.X, at.Z)), plan is { Allowed: true } ? PointerKind.Attack : PointerKind.Refused) : null;
        if (_intent.Hover is not { } hex) return null;
        var useful = _intent.Direct is not null || hex == me.Hex;
        return new GridPointer(On(hex), useful ? PointerKind.Look : MovePlanned() is { Allowed: true } ? PointerKind.Move : PointerKind.Refused);
    }

    /// <summary>The sides with cover of the hex he would stand in and of those round it. Yellow where somebody in sight has him without any.</summary>
    private IReadOnlyList<CoverSide> CoverAround(Soldier me)
    {
        Hex? about = _intent.Mode switch { Mode.Move => _intent.HoverUnit is null ? _intent.Hover : null, Mode.Grenade => _intent.ThrowsFrom, _ => null };
        if (about is not { } hex || hex != me.Hex && _survey.Reach?.Contains(hex) != true) return [];
        if (_covers.Hex == hex && _covers.Field == _field.Version && _covers.Stance == _survey.Stands && _covers.Log == _stage.Version) return _covers.Sides;
        var sides = new List<CoverSide>();
        // Round it only where he can get to, and from there in one step: nothing of the next room.
        foreach (var near in _field.StepsFrom(hex).Where(s => s.Kind == StepKind.Walk && _survey.Reach?.Contains(s.To) == true).Select(s => s.To).Distinct().Prepend(hex))
        {
            var cover = _field.CoverOf(near);
            // A shield that stands there and is no help: somebody in sight has him without any, round it or along the wall. What does count against another stays as it is.
            var (flanked, counts) = near == hex ? Against(near, _survey.Stands) : (false, new HashSet<int>());
            for (var side = 0; side < 6; side++)
                if (cover[side] != Rules.Grounds.Cover.None || flanked)
                    sides.Add(new CoverSide(On(near), side, (int)cover[side], flanked && !counts.Contains(side)));
        }
        _covers = (hex, _field.Version, _survey.Stands, _stage.Version, sides);
        return sides;
    }

    /// <summary>Whether somebody in sight would have him there without cover, and by which sides he has some against the others: the same as counts in the chance to hit him.</summary>
    private (bool Flanked, HashSet<int> Counts) Against(Hex hex, Stance stance)
    {
        // While nobody is alerted it is not cover that matters but who would notice him, and that is marked by itself.
        if (_stage.Hidden) return (false, new());
        var lines = _survey.Report(hex, stance).Lines.Where(l => l.ToRounds > 0.02 && Cast.Drawn(l.Enemy)).ToList();
        return (lines.Any(l => l.Behind == Rules.Grounds.Cover.None), lines.Where(l => l.Behind != Rules.Grounds.Cover.None).Select(l => l.BehindSide).ToHashSet());
    }

    private static IEnumerable<Hex> Within(Hex hex, int far)
    {
        for (var q = -far; q <= far; q++)
            for (var r = Math.Max(-far, -q - far); r <= Math.Min(far, -q + far); r++) yield return new Hex(hex.Q + q, hex.R + r);
    }

    private AimLine? Aimed(Soldier me, OrderPlan? plan)
    {
        if (_intent.Mode != Mode.Aim || _intent.Target is not { } id || _cast.Of(id) is not { } target) return null;
        var shot = plan?.Shot;
        return new AimLine(shot?.LeansTo?.ToVector() ?? Eye(me), target.Chest, shot is { Chance: > 0.005 });
    }

    private BlastArea? Bursts(OrderPlan? plan)
    {
        if (_intent is not { Mode: Mode.Grenade, Selected: not ("smoke" or "gas") } || plan is not { Blast: { } blast }) return null;
        var centre = On(blast.At);
        // Not behind what stops it: what the burst sees at knee height or over it.
        var hexes = Within(blast.At, (int)Math.Ceiling(blast.Radius)).Where(h => _field.CanStand(h) && At(h).DistanceTo(centre.At) <= blast.Radius && _field.LookAt(blast.At, Stance.Crouching, h, Stance.Standing).Eyes > 0.02).Select(On).ToList();
        return new BlastArea(centre.At, (float)blast.Radius, hexes, blast.Victims.Any(v => _stage.IsOurs(v.Soldier) && v.Chance > 0.05));
    }
}
