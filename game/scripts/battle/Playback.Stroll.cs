using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// Whoever is walked by hand comes from the rules in pieces of a hand's breadth, about fifteen a second. In the picture that is one walk: pieces are put to the
// end of the line he goes along, his speed is his own and not that of each piece, and the battle's clock goes by how far he has got.
public sealed partial class Playback
{
    private sealed class Stroll : Act
    {
        /// <summary>How soon he is at his speed, and the least he brakes with, m/s².</summary>
        private const float Gathers = 14f, Brakes = 6f;

        private readonly record struct Piece(Vector3 To, float Long, double At, double Ticks);

        private readonly Queue<Piece> _pieces = new();
        private Vector3 _from, _end;
        private float _on;
        private int _dry;

        public Stroll(int who, Vector3 from) => (Who, _from, _end, At) = (who, from, from, from);

        public int Who { get; }
        public Vector3 At { get; private set; }
        public Vector3 End => _end;
        public float Left { get; private set; }
        public float Speed { get; private set; }
        public double Clock { get; private set; }

        /// <summary>The most he goes at, metres a second on the screen, and how many times real time everything goes at.</summary>
        public required Func<float> Most { get; init; }
        public required Func<float> Rate { get; init; }

        /// <summary>The key is still down: more will come.</summary>
        public required Func<bool> GoesOn { get; init; }

        public required Action<Stroll> Moved { get; init; }

        /// <summary>He gets by somebody: he goes aside with his face where it was, and need not brake for that as for a corner.</summary>
        public Func<bool>? Sidles { get; init; }

        public void Add(Vector3 to, double at, double ticks)
        {
            var far = Level(to - _end);
            if (_pieces.Count == 0) Clock = Math.Max(Clock, at);
            _pieces.Enqueue(new(to, far, at, ticks));
            _end = to;
            Left += far;
        }

        public override void Advance(double clock, double seconds)
        {
            var dt = (float)(seconds / Math.Max(0.01, Rate()));
            var on = GoesOn();
            // Let go he comes to a stand where the rules have him, with no more force than that takes.
            // Before a corner he slows down: from ahead to back he went at full speed and had to be drawn turned about in one frame.
            var most = Soldiers.Lead.Allows(Ways(), Most());
            if (Sidles?.Invoke() == true) most = Mathf.Max(most, 0.7f * Most());
            var want = on ? most : Mathf.Min(most, Mathf.Sqrt(2 * Brakes * Left) + 0.1f);
            var force = want > Speed ? Gathers : Mathf.Max(most < Most() ? 14.5f : Brakes, Speed * Speed / Mathf.Max(0.02f, 2 * Left)) * 1.1f;
            Speed = Mathf.MoveToward(Speed, want, force * dt);
            var by = Mathf.Min(Speed * dt, Left);
            if (dt > 0 && by < Speed * dt - 1e-4f) Speed = Mathf.Max(by / dt, 0);
            Left -= by;
            _on += by;
            while (_pieces.TryPeek(out var piece))
            {
                if (_on < piece.Long - 1e-5f)
                {
                    At = _from.Lerp(piece.To, _on / piece.Long);
                    Clock = Math.Max(Clock, piece.At + piece.Ticks * _on / piece.Long);
                    break;
                }

                _on = Mathf.Max(0, _on - piece.Long);
                (_from, At, Clock) = (piece.To, piece.To, Math.Max(Clock, piece.At + piece.Ticks));
                _pieces.Dequeue();
            }

            // Two frames without anything to go on: something is waited for that has to be seen first, or something is in his way.
            _dry = _pieces.Count == 0 ? _dry + 1 : 0;
            Done = _pieces.Count == 0 && (!on || _dry > 2);
            if (_pieces.Count == 0) (Left, _on) = (0, 0);
            Moved(this);
        }

        private IEnumerable<(Vector3 Way, float Metres)> Ways()
        {
            var (from, metres) = (_from, -_on);
            foreach (var piece in _pieces)
            {
                yield return (piece.To - from, metres);
                (from, metres) = (piece.To, metres + piece.Long);
            }
        }

        private static float Level(Vector3 by) => new Vector2(by.X, by.Z).Length();
    }

    private Stroll? _stroll;

    /// <summary>Something waits to be seen, and he goes no further than to there.</summary>
    private bool _held;
    private readonly List<Actor> _raised = new();
    private Snapshot? _later;
    private double _sinceSet;

    /// <summary>
    /// Metres he has still to go of what the rules have him walk by hand. What waits behind something else counts too: he will go that far all the same, and
    /// ordered on meanwhile he went half a metre after the key was let go.
    /// </summary>
    public float StrollLeft(int soldier)
        => (_stroll?.Who == soldier ? _stroll.Left : 0) + _waiting.OfType<Stepped>().Where(s => s.Free && s.Soldier == soldier).Sum(s => Flat(s.ToSpot.ToVector() - s.FromSpot.ToVector()));

    private static float Flat(Vector3 by) => new Vector2(by.X, by.Z).Length();

    private void Stride(Stepped s)
    {
        var actor = _cast.Need(s.Soldier, _footing.Sunk(s.FromSpot.ToVector()), (float)s.Facing);
        if (actor.Down) return;
        if (_stroll?.Who != s.Soldier)
        {
            var (gait, ground) = (s.Gait, 0f);
            _stroll = new Stroll(s.Soldier, actor.Feet)
            {
                Rate = () => Rate, GoesOn = () => !_held && GoesOn(s.Soldier),
                Most = () => Fastest(s.Soldier, actor.Crouched, _gaits.GetValueOrDefault(s.Soldier, gait)) * (Hurrying ? InHaste : 1f),
                Sidles = () => actor.Passes is not null || actor.Meets is not null,
                Moved = walk =>
                {
                    ground += actor.Feet.DistanceTo(walk.At);
                    (actor.Feet, actor.Pace, actor.MovedOn) = (walk.At, walk.Speed, Engine.GetProcessFrames());
                    actor.Figure.WillStop(GoesOn(s.Soldier) ? null : walk.End);
                    _clock = Math.Max(_clock, walk.Clock);
                    foreach (var other in _raised) if (!other.Down) other.Figure.Aim(actor.Chest);
                    if (_stage.Active == s.Soldier) _marks.ShowActive(actor.Figure.Node.GlobalPosition with { Y = actor.Feet.Y });
                    if (ground < 0.75f) return;
                    ground = 0;
                    if (Ear?.With != s.Soldier || actor.Figure is not SoldierFigure) Ear?.Step(Under(walk.At), walk.At + Vector3.Up * 0.1f, actor.Crouched, 0f);
                },
                Finish = () =>
                {
                    actor.Figure.Led(actor.Led = false);
                    (actor.Passes, actor.Meets) = (null, null);
                    actor.Pace = 0;
                    _strode = s.Soldier;
                    _afoot.Remove(s.Soldier);
                    _stroll = null;
                    Catch(true);
                },
            };
            actor.Aiming = false;
            actor.Passes = null;
            _begun.Add(_stroll);
        }
        (actor.Passes, actor.PassesRight) = (s.Squeezes, s.Room == Rules.Grounds.Hand.Right);
        actor.Crouched = s.Stance == Stance.Crouching;
        actor.Wanted = (float)s.Facing;
        actor.Figure.Runs(s.Gait == Gait.Run);
        actor.Figure.Led(actor.Led = true);
        _gaits[s.Soldier] = s.Gait;
        var most = Fastest(s.Soldier, actor.Crouched, s.Gait);
        _afoot[s.Soldier] = (most, most, s.At, s.At + s.Ticks);
        _stroll.Add(_footing.Sunk(s.ToSpot.ToVector()), s.At, s.Ticks);
    }

    private readonly Dictionary<int, Gait> _gaits = new();

    /// <summary>
    /// Somebody has begun to shoot at him while he walks: he brings his weapon up and keeps it on him until the shot, which may be some metres on. Of a man sent
    /// a whole way the shot follows at once, and brings the weapon up itself.
    /// </summary>
    private void Raise(Actor reactor)
    {
        // Also when the game has just stopped him for it: the shot is still to come.
        if (_stage.Active is not { } who || !ByKeys(who) || _cast.Of(who) is not { } walker || _stage.IsOurs(reactor.Id)) return;
        reactor.Wanted = Bearings.From(reactor.Feet, walker.Feet, reactor.Bearing);
        reactor.Figure.Aim(walker.Chest);
        (reactor.Aiming, reactor.Aims) = (true, reactor.Aims + 1);
        if (!_raised.Contains(reactor)) _raised.Add(reactor);
    }

    /// <summary>
    /// The next pieces of his walk, taken out of what waits as soon as they are there; and how things stand after each, which the panel shows while he goes. It
    /// ends at whatever has to be seen first: that is for its own time, and he goes no further than to there.
    /// </summary>
    private void Strides(double delta)
    {
        _sinceSet += delta;
        // Told to walk from his knee he gets up as he sets off: on the clock it is one after the other, and he would stand there for half a second after the key.
        if (_stroll is null && _acts.Count == 0 && _waiting is [StanceChanged up, Stepped { Free: true } first, ..] && up.Soldier == first.Soldier)
        {
            _waiting.RemoveRange(0, 2);
            foreach (var e in new BattleEvent[] { up, first })
            {
                Play(e);
                LastPlayed = e.GetType().Name;
                Played?.Invoke(e);
            }
        }
        _held = false;
        if (_stroll is not { } walk) return;
        for (var i = 0; i < _waiting.Count;)
        {
            var item = _waiting[i];
            if (item is Stepped { Free: true } s && s.Soldier == walk.Who)
            {
                _waiting.RemoveAt(i);
                _stage.Apply(s);
                Stride(s);
                Played?.Invoke(s);
            }
            else if (item is MadeRoom made && made.For == walk.Who)
            {
                _waiting.RemoveAt(i);
                Yield(made);
                Played?.Invoke(made);
            }
            else if (item is Snapshot shot)
            {
                _waiting.RemoveAt(i);
                _later = shot;
            }
            else if (NothingNew(item)) i++;
            else
            {
                _held = true;
                break;
            }
        }
        // The whole interface is made anew for it: often enough to see the points run, and no oftener.
        if (_sinceSet > 0.1) Catch(false);
    }

    private void Catch(bool over)
    {
        if (_later is not { } shot) return;
        (_later, _sinceSet) = (null, 0);
        using (Stalls.Of("stage")) _stage.Set(shot);
        Minds();
        if (over && _waiting.Count == 0) _cast.Settle();
    }
}
