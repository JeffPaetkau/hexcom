using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Game.Interface;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// For --look-test --door with the scenarios door-gas, door-frag, door-smoke and door-locked: something thrown in at a real door, and the reason at a locked one.
public partial class HandTest
{
    private async Task AtADoor()
    {
        await Frames(90);
        var battle = _referee.Battle;
        var args = OS.GetCmdlineUserArgs();
        var locked = args.Contains("door-locked");
        var (kind, key, id) = args.Contains("door-frag") ? (GrenadeKind.Frag, Key.Key6, "grenade") : args.Contains("door-smoke") ? (GrenadeKind.Smoke, Key.Key7, "smoke") : (GrenadeKind.Gas, Key.N, "gas");
        var me = _referee.View.Active!;
        if (Scenarios.AtDoor(battle, locked ? null : kind) is not { } door) { Check("a door to throw it in at", false); return; }
        var middle = new Vector3((float)(door.A.X + door.B.X) / 2, _cast.Of(me.Id)!.Feet.Y + 1.1f, (float)(door.A.Z + door.B.Z) / 2);
        await Facing(middle);
        await LookAt(middle);
        me = _referee.View.Active!;
        int Left() => kind == GrenadeKind.Frag ? me.Grenades : kind == GrenadeKind.Smoke ? me.Smokes : me.Gases;
        DoorThrow? Card() => kind == GrenadeKind.Frag ? _hud.State.Blast?.In : kind == GrenadeKind.Smoke ? _hud.State.Smoke?.In : _hud.State.Gas?.In;
        int? Price() => kind == GrenadeKind.Frag ? _hud.State.Blast?.Cost : kind == GrenadeKind.Smoke ? _hud.State.Smoke?.Cost : _hud.State.Gas?.Cost;
        string? No() => kind == GrenadeKind.Frag ? _hud.State.Blast?.Refusal : kind == GrenadeKind.Smoke ? _hud.State.Smoke?.Refusal : _hud.State.Gas?.Refusal;

        await Press(key);
        await Frames(60);
        Check($"with {id} in his hand the door is meant first", _intent.ThrowsIn?.Order is ThrowInOrder o && o.DoorId == door.Id && o.Kind == kind, $"{_intent.ThrowsIn?.Order}, under the dot {_intent.HoverDoor}, wanted {door.Id}");
        await Film($"{(locked ? "door-locked" : "door-" + id)}-before");
        if (locked)
        {
            var had = Left();
            Check("at a locked one the card says so", No() == "Locked" && Card() is not null, $"{No()}");
            await Press1();
            await Frames(30);
            Check("and a click throws nothing", Left() == had && !battle.Field.IsOpen(door.Id), $"{Left()} of {had}");
            await Press(key);
            await Frames(5);
            Check("the same key makes it an ordinary throw", _intent is { Mode: Mode.Grenade, ThrowsIn: null } && Card() is null);
            await Press(key);
            await Frames(5);
            Check("and puts it away", _intent.Mode == Mode.Move);
            return;
        }

        var plan = _intent.ThrowsIn!;
        Check("the card has the price and how far the door is heard", Price() == plan.Cost && _hud.State.Actions.First(a => a.Id == id).Cost == plan.Cost && Card()?.Heard == (float)plan.In!.DoorHeard && Card()?.Warning == plan.Warning, $"{Price()} of {plan.Cost}, {Card()}");
        await Press(key);
        await Frames(5);
        Check("the same key makes it an ordinary throw", _intent is { Mode: Mode.Grenade, ThrowsIn: null } && Card() is null, $"{_intent.Mode} {_intent.ThrowsIn?.Order}");
        await Press(key);
        await Frames(5);
        Check("a third time puts it away", _intent.Mode == Mode.Move, $"{_intent.Mode}");
        await Press(key);
        await Frames(10);
        Check("and it is the door again", _intent.ThrowsIn is not null);

        var (from, left, ap) = (battle.Log.Count, Left(), me.Ap);
        await Press1();
        await Told();
        await Frames(60);
        var log = battle.Log.Skip(from).ToList();
        var moved = log.OfType<DoorMoved>().Where(d => d.DoorId == door.Id).Select(d => d.Open).ToList();
        // Each side is told of it, so the log has it twice.
        moved = moved.Where((open, i) => i == 0 || moved[i - 1] != open).ToList();
        Check("a click opens it, throws and shuts it", log.OfType<GrenadeThrown>().Count(g => g.Soldier == me.Id && g.Kind == kind) == 1 && moved is [true, false] && !battle.Field.IsOpen(door.Id), $"{string.Join(", ", log.Select(e => e.GetType().Name))}");
        Check("for the price told", Left() == left - 1 && (me.Ap == ap - plan.Cost || _referee.View.Active != me), $"{ap} - {plan.Cost} = {me.Ap}, {Left()} of {left}; {plan.Order} from {me.Hex} {me.Hex.Centre} faces {me.Facing:0} looks {_intent.Heading:0}, door {door.A} {door.B}, aimed {((ThrowInOrder)plan.Order).At.Centre}; {string.Join("; ", log)}");
        await Film($"door-{id}-after");
    }
}
