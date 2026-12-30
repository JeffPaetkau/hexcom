using System;
using System.Linq;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

// Looking out by order: past a corner, or through a door opened a crack. As long as he holds his head there he sees and shoots from there and shows it there;
// where his feet are nothing changes.
public sealed partial class Battle
{
    private OrderPlan PlanLean(Soldier s, LeanOrder lean)
    {
        var far = Quarter(lean.Far);
        if (far <= 0) return s.Lean is null ? No(lean, "He is not leaning") : Priced(s, lean, 0, Nobody);

        var field = FieldOf(s.Side);
        var same = s.Lean is not null && s.Leans == (lean.Side, far);
        if (s.PeeksAt is { } door && field.IsCracked(door))
        {
            if (same) return No(lean, "He is there already");
            return field.EyesAtTheGap(door, s.Where, s.Stance, lean.Side == Hand.Right ? far : -far) is { } beside
                ? Priced(s, lean, 0, Nobody) with { Peek = new PeekPlan(beside, true, door) }
                : No(lean, "There is no room to lean");
        }

        if (same) return No(lean, "He is there already");
        if (field.LeanTo(s.Where, s.Stance, s.Facing, lean.Side, far, out var round) is not { } eyes) return No(lean, "There is no room to lean");
        var further = s.Lean is not null && s.PeeksAt is null && s.Leans.Side == lean.Side;
        return Priced(s, lean, further ? 0 : s.Stats.Costs.Turn(Rules.Prices.Lean), Nobody) with { Peek = new PeekPlan(eyes, round) };
    }

    private static double Quarter(double far) => Math.Clamp(Math.Round(far * 4, MidpointRounding.AwayFromZero) / 4, 0, 1);

    private void LeanOut(Soldier s, LeanOrder lean, OrderPlan plan)
    {
        if (plan.Peek is { } peek) PutOut(s, peek, lean.Side, Quarter(lean.Far), plan.Cost);
        else LeanBack(s);
    }

    private void PutOut(Soldier s, PeekPlan peek, Hand side, double far, int ticks)
    {
        (s.Lean, s.Leans, s.PeeksAt) = (peek.Eyes, (side, far), peek.DoorId);
        Note(new Leaned(s.Id, peek.Eyes, side, far, ticks, peek.DoorId), Audience(s));
        LooksAnew(s);
    }

    private void LeanBack(Soldier s)
    {
        if (s.Lean is null) return;
        (s.Lean, s.PeeksAt) = (null, null);
        Note(new Leaned(s.Id, null, s.Leans.Side, 0, 0), Audience(s));
        if (s.InPlay) LooksAnew(s);
    }

    private void LooksAnew(Soldier s)
    {
        SeeOpenings(s);
        SeeSmoke(s);
        SettleAll(s);
    }

    /// <summary>He has put his head out to look, and looks properly: as long as anybody does at the start of his turn. The others have only the moment it took.</summary>
    private void LookHard(Soldier s, int looked)
    {
        foreach (var other in Opponents(s)) Look(s, other, Math.Max(0, Rules.Noticing.LeastLook - looked), moving: false);
    }

    /// <summary>The order <see cref="SideView.Peek"/> plans.</summary>
    internal Order PeekBy(Hand side)
    {
        var lean = new LeanOrder(side);
        if (Active is not { } s || s.PeeksAt is not null) return lean;
        var feet = Field.Stand(s.Where).Plan;
        var door = Site.Doors.Where(d => !FieldOf(s.Side).IsOpen(d.Id) && Field.ToDoor(d.Id, feet) <= Rules.Mission.Reach && Bearing.Apart(Field.Into(d.Id, feet), s.Facing) <= 60)
            .OrderBy(d => Field.ToDoor(d.Id, feet)).FirstOrDefault();
        if (door is null) return lean;
        var through = new DoorOrder(door.Id, DoorState.Crack);
        return Plan(through).Peek is null && Plan(lean) is { Allowed: true, Peek.Round: true } ? lean : through;
    }

    // ---- doors ----

    /// <summary>How a door is to stand after an order, by what his side takes it to be now.</summary>
    private DoorState Wanted(Soldier s, DoorOrder door) => door.To ?? (FieldOf(s.Side).IsOpen(door.DoorId) ? DoorState.Shut : DoorState.Open);

    private OrderPlan PlanDoor(Soldier s, DoorOrder order)
    {
        var (id, field, costs, prices) = (order.DoorId, FieldOf(s.Side), s.Stats.Costs, Rules.Prices);
        var (stands, to) = (field.StateOf(id), Wanted(s, order));
        var locked = field.IsLocked(id) && s.Side == Side.Player;
        if (to == DoorState.Crack) return PlanCrack(s, order, stands, locked);
        if (to == stands) return No(order, to == DoorState.Open ? "It stands open" : "It is shut");
        if (stands == DoorState.Open && _everyone.Any(o => o.InPlay && o.Free is { } feet && Field.ToDoor(id, feet.Plan) < InTheDoorway)) return No(order, "Somebody stands in the doorway");

        var kick = locked && to == DoorState.Open;
        var opens = to == DoorState.Open;
        var price = kick ? prices.KickDoor : stands == DoorState.Crack ? prices.Door - prices.Crack : prices.Door;
        var heard = kick ? Rules.Noise.Kick : stands == DoorState.Crack && !opens ? Rules.Noise.Crack : Rules.Noise.Door;
        var through = Priced(s, order, costs.Handle(price), Hearers(s, s.Where, heard));
        var bare = opens ? NothingLeft(s, through) : null;
        return through with
        {
            Warning = kick ? $"Locked: he will kick it in{(bare is null ? "" : $". {bare}")}" : bare,
            Door = opens ? DoorFrom(s, id, s.Where, s.Stance) : null,
            TurnsTo = Field.IntoOpening(id, Field.Stand(s.Where).Plan),
            Heard = heard,
        };
    }

    private OrderPlan PlanCrack(Soldier s, DoorOrder order, DoorState stands, bool locked)
    {
        var id = order.DoorId;
        if (stands == DoorState.Open) return No(order, "It stands open");
        if (locked) return No(order, "Locked");
        if (Field.WidthOf(id) > Field.WidestCracked) return No(order, "Too big to open a crack");
        if (s.PeeksAt == id && stands == DoorState.Crack && s.Leans.Far == 0) return No(order, "He is looking through it already");
        if (FieldOf(s.Side).EyesAtTheGap(id, s.Where, s.Stance, 0) is not { } eyes) return No(order, "He has to stand closer, before the middle of it");

        // It stands so already: he only puts his head to it, and that is free if it is there and a little aside.
        var heard = stands == DoorState.Shut ? Rules.Noise.Crack : 0;
        var cost = stands == DoorState.Shut ? s.Stats.Costs.Handle(Rules.Prices.Crack) : s.PeeksAt == id ? 0 : s.Stats.Costs.Turn(Rules.Prices.Lean);
        return Priced(s, order, cost, heard > 0 ? Hearers(s, s.Where, heard) : Nobody) with
        {
            Peek = new PeekPlan(eyes, true, id), Heard = heard, TurnsTo = s.PeeksAt == id ? null : Field.Into(id, Field.Stand(s.Where).Plan),
        };
    }

    private void MoveDoor(Soldier s, string id, DoorState to, int at)
    {
        var stands = Field.StateOf(id);

        // Somebody has been before him, or it is not as he thought: he cannot open one a crack that is locked, or that stands open.
        if (stands == to || to == DoorState.Crack && (stands == DoorState.Open || Field.IsLocked(id) && s.Side == Side.Player))
        {
            if (_mistaken[(int)s.Side].Contains(id)) Learn(s, id, at, asItHappened: false, forced: false);
            return;
        }

        var forced = to == DoorState.Open && Field.IsLocked(id) && s.Side == Side.Player;
        var quiet = to == DoorState.Crack || to == DoorState.Shut && stands == DoorState.Crack;
        Alter(s, id, to == DoorState.Open, forced, at, to == DoorState.Crack);
        Sound(s, s.Where, NoiseKind.Door, forced ? Rules.Noise.Kick : quiet ? Rules.Noise.Crack : Rules.Noise.Door, Rules.Noise.SmallGain);
    }
}
