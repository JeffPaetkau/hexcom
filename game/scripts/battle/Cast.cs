using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Side = Hexcom.Rules.Side;

namespace Hexcom.Game.Play;

/// <summary>Somebody on the picture: his figure and where the playback has him.</summary>
public sealed class Actor
{
    public required int Id { get; init; }
    public required Side Side { get; init; }
    public required IFigure Figure { get; set; }

    /// <summary>The role he is drawn as, or null for an enemy not yet made out.</summary>
    public Role? Role { get; set; }

    public Vector3 Feet { get; set; }

    /// <summary>The bearing he is turning to; <see cref="Bearing"/> follows it.</summary>
    public float Wanted { get; set; }

    public float Bearing { get; set; }

    /// <summary>Set while he is turned by a key: he goes round evenly over all the slices of it, and not each at once.</summary>
    public EvenTurn? Even { get; set; }

    /// <summary>The key is down and he can pay for more: he does not slow down between two slices.</summary>
    public bool TurnsOn { get; set; }
    public bool Crouched { get; set; }

    /// <summary>The friend he squeezes past on this step, as the rules have it, and on which side of him.</summary>
    public int? Passes { get; set; }
    public bool PassesRight { get; set; }

    /// <summary>Walked by hand toward a friend: whom he will come by, and whether on the right of him, as the rules will have it. Known a good metre before it begins.</summary>
    public (int Who, bool Right)? Meets { get; set; }

    /// <summary>Whether the rules have said on which side he gets by somebody, and which.</summary>
    public bool? Past(int other) => Passes == other ? PassesRight : Meets is { } m && m.Who == other ? m.Right : null;

    /// <summary>He makes room for a friend: so far off his place he stands meanwhile. Only his figure goes there; his marker, his cover and his watch stay.</summary>
    public Vector3 Yields { get; set; }
    public bool Down { get; set; }

    /// <summary>He has put his head out to look, by order: where his eyes are then, and the door whose gap they are at. Null while he only stands there.</summary>
    public Vector3? Out { get; set; }
    public string? OutAt { get; set; }

    /// <summary>Metres a second over the screen, as the last step had it.</summary>
    public float Pace { get; set; }

    /// <summary>The frame a step last moved him, so the legs stop when no step follows.</summary>
    public ulong MovedOn { get; set; }

    /// <summary>He is walked by hand, at an even pace and for as long as a key is down, aside and back too.</summary>
    public bool Led { get; set; }

    public bool Aiming { get; set; }

    /// <summary>How often he has taken aim: only the last shot of several lets him lower his weapon.</summary>
    public int Aims { get; set; }

    public Showing Showing { get; set; } = Showing.Hidden;

    /// <summary>He is getting over something with nothing above it: not through a window, where a lens that rises is in the lintel.</summary>
    public bool Climbs { get; set; }

    /// <summary>The window he is getting through, or null.</summary>
    public Crossing? Through { get; set; }

    /// <summary>He has somebody by the throat: seen with him, his own back would hide it.</summary>
    public bool Grips { get; set; }

    /// <summary>A step has him in the picture whatever the contacts say, until it ends.</summary>
    public bool Held { get; set; }

    public Vector3 Chest => Feet + Vector3.Up * (Crouched ? 0.8f : 1.2f);
}

/// <summary>Everybody who is drawn. Our own always; an enemy only once he has been seen, and only as the stage says he may be.</summary>
public sealed partial class Cast : Node3D
{
    private const float TurnRate = 540f, FadeSeconds = 0.35f;

    private readonly Dictionary<int, Actor> _actors = new();
    private readonly Stage _stage;
    private readonly Footing _footing;
    private readonly Func<int, Side, Role?, IFigure> _make;
    private int _lit = -1;
    private readonly Berths _berths;

    /// <summary>For checks.</summary>
    internal Berths Berths => _berths;

    /// <summary>Somebody goes down, or lies there already.</summary>
    public event Action<Actor, bool>? Fell;

    public Cast(Stage stage, Footing footing, Func<int, Side, Role?, IFigure> make, Solids? solids = null)
    {
        _berths = new Berths(solids);
        Name = "Cast";
        _stage = stage;
        _footing = footing;
        _make = make;
    }

    public float Speed { get; set; } = 1f;

    /// <summary>What is left of that in the moment after a hit, when everybody all but stands still. Who comes into sight then does so no slower.</summary>
    public float Still { get; set; } = 1f;

    public IEnumerable<Actor> All => _actors.Values;

    public Actor? Of(int id) => _actors.TryGetValue(id, out var a) ? a : null;

    /// <summary>Tells a figure about the others near him; also the new one of an enemy who has been made out.</summary>
    private void Acquaint(Actor actor)
    {
        actor.Figure.Beside = () => Near(actor);
        if (actor.Figure is SoldierFigure man) man.Among(at => _berths.Depth(actor, at), _berths);
    }

    /// <summary>The figure for somebody, made if he has none yet.</summary>
    public Actor Need(int id, Vector3 feet, float bearing)
    {
        if (_actors.TryGetValue(id, out var actor)) return actor;

        var own = _stage.OwnOf(id);
        var side = own is null ? Side.Hostile : Side.Player;
        var role = own?.Role ?? _stage.Best(id)?.Mind.Role;
        actor = new Actor { Id = id, Side = side, Role = role, Figure = _make(id, side, role), Feet = feet, Bearing = bearing, Wanted = bearing };
        _actors[id] = actor;
        Acquaint(actor);
        AddChild(actor.Figure.Node);
        actor.Figure.Show(Showing.Hidden, 0f);
        actor.Figure.Drive(feet, bearing, 0f, false, 0);
        return actor;
    }

    /// <summary>The nearest of his own side he would look round at: not down, in the picture, and no further than across a street.</summary>
    private Vector3? Near(Actor me)
    {
        (Actor? best, var least) = ((Actor?)null, 9f);
        foreach (var other in _actors.Values)
            if (other != me && other.Side == me.Side && !other.Down && other.Showing != Showing.Hidden && other.Feet.DistanceTo(me.Feet) is var far && far < least) (best, least) = (other, far);
        return best?.Feet;
    }

    /// <summary>Put everybody where the stage has them and show them as it allows: after a snapshot, when nothing is being played.</summary>
    public void Settle(bool atOnce = false)
    {
        using var part = Stalls.Of("cast.settle");
        foreach (var own in _stage.Own)
        {
            var at = _footing.At(own);
            var actor = Need(own.Id, at, own.Facing);
            if (!actor.Down)
            {
                actor.Feet = at;
                actor.Wanted = own.Facing;
                if (atOnce) actor.Bearing = own.Facing;
                actor.Crouched = own.Stance == Stance.Crouching;
            }
            actor.Figure.CarryCore(own.CarriesCore);
            if (own.Down && !actor.Down) Drop(actor, actor.Feet, true);
        }

        foreach (var contact in _stage.Contacts)
        {
            if (!Drawn(contact)) continue;
            var at = _footing.At(contact.Place);
            var actor = Need(contact.Subject, at, (float)(contact.Heading ?? 0));
            if (actor.Down) continue;
            actor.Feet = at;
            if (contact.Heading is { } heading) actor.Wanted = (float)heading;
            actor.Crouched = contact.Stance == Stance.Crouching;
        }
        Look();
    }

    /// <summary>Whether an enemy may be drawn as a figure.</summary>
    public static bool Drawn(Contact contact) => contact.InView && contact.Rung >= Rung.Alerted;

    /// <summary>How each should be drawn now. Cheap: called whenever the stage changed.</summary>
    public void Look(bool atOnce = false)
    {
        using var part = Stalls.Of("cast.look");
        foreach (var actor in _actors.Values.ToList())
        {
            if (actor.Side == Side.Hostile) Recast(actor);
            actor.Figure.Feel(actor.Side == Side.Player
                ? _stage.Fighting ? Alertness.Combat : Alertness.Alert
                : _stage.Best(actor.Id)?.Mind.Alertness ?? Alertness.Wary);
            actor.Figure.OnWatch = _stage.OwnOf(actor.Id) is { Held: not null };
            var how = How(actor);
            if (how == actor.Showing) continue;
            actor.Figure.Show(how, atOnce ? 0f : how == Showing.Hidden && actor.Side == Side.Player ? 0.8f : FadeSeconds / Speed);
            actor.Showing = how;
            // The sign of a man out of sight comes up as his figure goes, not with whatever happens next.
            _stage.Touch();
        }
    }

    /// <summary>With the camera behind one of ours: who sees what is in the picture. Whom he does not see himself is not in it. Null for the squad together.</summary>
    public int? Eyes
    {
        get => _eyes;
        set
        {
            if (_eyes == value) return;
            _eyes = value;
            Look(true);
            _stage.Touch();
        }
    }

    private int? _eyes;

    private Showing How(Actor actor)
    {
        if (_stage.OwnOf(actor.Id) is { } own) return own.Left ? Showing.Hidden : Showing.Solid;
        if (actor.Down) return Showing.Solid;
        var known = _stage.Best(actor.Id) is { } best && Drawn(best);
        if (Eyes is { } eyes) return (known || actor.Held) && _stage.ContactOf(eyes, actor.Id) is { InView: true } ? Showing.Solid : Showing.Hidden;
        if (actor.Held) return Showing.Solid;
        if (_views is not null) return known ? Showing.Solid : Showing.Hidden;
        if (!known) return Showing.Hidden;

        // On the enemy's turn the player sees whatever any of ours sees; on ours it matters who.
        if (_stage.Active is not { } active) return Showing.Solid;
        return _stage.ContactOf(active, actor.Id) is { InView: true } ? Showing.Solid : Showing.Outline;
    }

    /// <summary>Change a stranger's figure for the right one once we know what he is.</summary>
    private void Recast(Actor actor)
    {
        if (actor.Down || _stage.Best(actor.Id)?.Mind.Role is not { } role || role == actor.Role) return;

        actor.Figure.Node.QueueFree();
        actor.Role = role;
        actor.Figure = _make(actor.Id, actor.Side, role);
        Acquaint(actor);
        AddChild(actor.Figure.Node);
        actor.Figure.Drive(actor.Feet, actor.Bearing, 0f, actor.Crouched, 0);
        actor.Figure.Show(actor.Showing, 0f);
        actor.Aiming = false;
    }

    /// <param name="at">Where on him it hit, if that is known.</param>
    /// <param name="blast">How near it burst, 0 to 1; 0 for a round.</param>
    public void Drop(Actor actor, Vector3 from, bool atOnce, Vector3? at = null, float blast = 0)
    {
        if (actor.Down) return;
        actor.Down = true;
        actor.Figure.Fall(from, atOnce, at, blast);
        Fell?.Invoke(actor, atOnce);
    }

    /// <summary>He goes down in somebody's arms: the two figures see to it, and nobody tells him any more where to stand.</summary>
    public void Taken(Actor actor)
    {
        actor.Down = true;
        Fell?.Invoke(actor, false);
    }

    /// <summary>The two whom the shot in the player's hand has leaning: whoever would fire it, and the one whose head is all there is to hit.</summary>
    private readonly Dictionary<Actor, double> _posing = new();

    /// <summary>He is out there for as long as this is asked for, frame by frame, and a moment longer: the shot itself may be on its way.</summary>
    public void Pose(Actor actor, Vector3 at, Vector3 eye)
    {
        if (actor.Down || actor.Aiming || Engine.GetProcessFrames() - actor.MovedOn <= 1) return;
        _posing[actor] = 0.3;
        actor.Figure.Aim(at, eye);
    }

    /// <summary>The order is given and its shot not yet played: they stay as they are.</summary>
    public void KeepPoses()
    {
        foreach (var actor in _posing.Keys.ToList()) _posing[actor] = 0.3;
    }

    /// <summary>His head stays where the order has it, and he goes on facing his way. A shot in the player's hand, or his own, comes before it.</summary>
    private void LeansOut(Actor actor, Vector3 eyes, ulong frame)
    {
        if (actor.Down || actor.Aiming || _posing.ContainsKey(actor) || frame - actor.MovedOn <= 1) return;
        actor.Figure.Aim(eyes + Bearings.Ahead(actor.Wanted) * 8f, eyes, actor.OutAt is not null);
    }

    private void EndPoses(double delta)
    {
        foreach (var (actor, left) in _posing.ToList())
        {
            if (left > delta && !actor.Aiming) _posing[actor] = left - delta;
            else
            {
                // Once the playback has him it says when he comes back.
                _posing.Remove(actor);
                if (!actor.Aiming && !actor.Down) actor.Figure.Aim(null);
            }
        }
    }

    /// <summary>Light one figure under the cursor and put the last one out.</summary>
    public void Light(int? id)
    {
        var next = id ?? -1;
        if (next == _lit) return;
        Of(_lit)?.Figure.Highlight(false);
        Of(next)?.Figure.Highlight(true);
        _lit = next;
    }

    public override void _Process(double delta)
    {
        using var part = Stalls.Of("cast");
        var frame = Engine.GetProcessFrames();
        EndPoses(delta);
        foreach (var actor in _actors.Values) if (actor.Out is { } eyes) LeansOut(actor, eyes, frame);
        _berths.Look(_actors.Values, frame, (float)delta);
        foreach (var actor in _actors.Values)
        {
            actor.Figure.Speed = Speed * Still;
            var turn = Bearings.Difference(actor.Bearing, actor.Wanted);
            var most = TurnRate * Speed * (float)delta;
            var by = actor.Even?.Step(turn, actor.TurnsOn, (float)delta * Mathf.Max(1f, Speed / 2f)) ?? Mathf.Clamp(turn, -most, most);
            actor.Bearing = Mathf.PosMod(actor.Bearing + by, 360f);
            var moving = frame - actor.MovedOn <= 1;
            if (actor.Down) continue;
            actor.Figure.WillFace(actor.Wanted);
            actor.Figure.Drive(actor.Feet, actor.Bearing, moving ? actor.Pace : 0f, actor.Crouched, delta);
        }
    }

    /// <summary>Whoever is drawn standing at a place on the ground.</summary>
    public Actor? Near(Vector3 at) => _actors.Values.FirstOrDefault(a => !a.Down && a.Showing != Showing.Hidden && a.Feet.DistanceTo(at) < 0.4f);

    /// <summary>Whoever is drawn under a ray, nearest first: a man is taken as an upright cylinder a little wider than he is.</summary>
    /// <param name="limit">Something solid is in the way from there on.</param>
    public Actor? Under(Vector3 origin, Vector3 direction, bool standingOnly = true, float limit = float.MaxValue, float slack = 0f)
    {
        Actor? best = null;
        var nearest = limit;
        foreach (var actor in _actors.Values)
        {
            if (actor.Showing == Showing.Hidden || (standingOnly && actor.Down) || actor.Id == Eyes) continue;

            var top = actor.Crouched ? 1.25f : 1.85f;
            // Where he is drawn, which beside a wall or leaning is not quite where he belongs.
            var feet = actor.Down ? actor.Feet : actor.Figure.Node.GlobalPosition with { Y = actor.Feet.Y };
            var points = Geometry3D.GetClosestPointsBetweenSegments(origin, origin + direction * 600f, feet + Vector3.Up * 0.35f, feet + Vector3.Up * (top - 0.25f));
            var gap = points[0].DistanceTo(points[1]);
            var along = origin.DistanceTo(points[0]);
            // By the dot in the middle it is a hand's breadth easier far off, where a man is no wider than a finger.
            if (gap > Mathf.Max(0.42f, slack * along) || along >= nearest) continue;
            nearest = along;
            best = actor;
        }
        return best;
    }
}
