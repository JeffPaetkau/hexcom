using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Game.Fx;
using Hexcom.Game.Interface;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.Play;

/// <summary>
/// Plays what happened, in order, on the battle's own clock: a tick is a tenth of a second, so two things that overlapped are seen to.
/// A stretch in which nothing the squad knows of happens goes by quickly, in a time that depends on its length alone (<see cref="Elapse"/>), so a hidden
/// enemy's turn is felt as time and as nothing else.
/// </summary>
/// <remarks>
/// An event begins when the clock reaches it. Most run on the clock (a step). Some hold it (a shot in flight, the camera on its way), since
/// the eye needs longer for them than the rules do.
/// </remarks>
public sealed partial class Playback : Node
{
    private const double TicksPerSecond = 10;

    /// <summary>How much faster while the player holds the key for it.</summary>
    private const float Hurry = 5f;

    private readonly List<object> _waiting = new();
    private readonly List<Act> _acts = new();
    private readonly List<Act> _begun = new();
    private readonly Referee _referee;
    private readonly Stage _stage;
    private readonly Cast _cast;
    private readonly CameraWork _eye;
    private readonly Footing _footing;
    private readonly SiteView _site;
    private readonly Effects _effects;
    private readonly Marks _marks;
    private readonly BattleHud _hud;
    private readonly Elapse _elapse = new();
    private double _clock, _frame;
    private int _attended = -1;

    private readonly Solids _solids;

    public Playback(Referee referee, Stage stage, Cast cast, CameraWork eye, SiteView site, Effects effects, Marks marks, BattleHud hud, Footing footing)
    {
        Name = "Playback";
        _referee = referee;
        _stage = stage;
        _cast = cast;
        _eye = eye;
        _footing = footing;
        _site = site;
        _solids = new Solids(site);
        _effects = effects;
        _marks = marks;
        _hud = hud;
        effects.Burst += Shake;
        cast.Fell += (man, atOnce) =>
        {
            // Played at once nothing waits for anything, and what waited would never be done.
            if (Instant) return;
            var waited = 0;
            Under();

            // Where he came to lie is not known before he does.
            void Under() => Later(atOnce ? 0.05 : 1, () =>
            {
                if (man.Figure.Bleeds is { } at) _effects.Seep(at, atOnce);
                else if (++waited < 8) Under();
            });
        };
        // A battle may be taken up in the middle.
        _clock = hud.Clock = referee.View.Clock;
    }

    /// <summary>Times real time.</summary>
    public float Speed { get; set; } = 2f;

    public bool Hurrying { get; set; }

    /// <summary>Nothing is drawn moving and nothing waited for: a match with nobody watching.</summary>
    public bool Instant { get; set; }

    public bool Paused { get; set; }

    /// <summary>Everything handed over has been played.</summary>
    /// <summary>Nobody of theirs is in view and none of them knows of the squad: a walk through the dark, which should not take long to watch.</summary>
    public bool Quiet => _stage.Mission is not { AlarmRaised: true } && !_stage.Fighting && _knewUs.Values.All(r => r == Rung.Unaware) && !_stage.Contacts.Any(Cast.Drawn);

    /// <summary>All that is left to show is one of ours finishing his walk, so his next order can be asked for already.</summary>
    /// <param name="on">He is walking on by a key held down: then also with somebody about, for whatever is new is waited for all the same.</param>
    public bool OnlyWalking(int soldier, bool on = false)
    {
        if (!(on || Quiet) || !_referee.Drained) return false;
        foreach (var act in _acts) if (act.Holds) return false;
        foreach (var item in _waiting)
            if (item is not (Snapshot or MoveEnded) && !(item is Stepped s && s.Soldier == soldier) && !(item is Turned t && t.Soldier == soldier)
                && !(item is StanceChanged c && c.Soldier == soldier)) return false;
        return true;
    }

    public bool Idle => _waiting.Count == 0 && _acts.Count == 0 && _begun.Count == 0 && _referee.Drained;

    /// <summary>The buildings something seen just happened in, with the seconds left to keep them open to view.</summary>
    public Dictionary<string, float> Shown { get; } = new();

    /// <summary>The picture of somebody the squad can put a face to.</summary>
    public Func<int, Texture2D?>? Face { get; set; }

    /// <summary>What bursts and thunders outlives the battle.</summary>
    public override void _ExitTree() => _effects.Burst -= Shake;

    public string LastPlayed { get; private set; } = "";

    /// <summary>Called for each event as it is played, for whoever keeps count.</summary>
    public event Action<BattleEvent>? Played;

    /// <summary>Times real time that things go at now.</summary>
    public float Rate => Mathf.Min(Speed * (Hurrying ? Hurry : 1f), _crossings > 0 ? Hurrying ? 3.5f : 1.4f : float.MaxValue);

    /// <summary>How many are on their way over something: it has to be seen that they go over it, however fast the rest is played.</summary>
    private int _crossings;

    /// <summary>
    /// Times real time that the clock goes at. Nobody is ever drawn going faster over the ground than people go, whatever the speed of play: while
    /// somebody walks, the ticks simply take longer on the screen, for everything that happens meanwhile too.
    /// </summary>
    private float ClockRate
    {
        get
        {
            var rate = Rate;
            foreach (var (pace, most, _, _) in _afoot.Values) rate = Mathf.Min(rate, most * (Hurrying ? InHaste : 1f) / Mathf.Max(pace, 0.1f));
            return rate;
        }
    }

    /// <summary>Who is on his way: metres a second as the rules have it, and the most he may be drawn at.</summary>
    private readonly Dictionary<int, (float Pace, float Most, double Since, double Until)> _afoot = new();

    /// <summary>
    /// Seconds until the picture has him where his steps so far take him. Whoever walks him by a key held down is not to be steps ahead of what he sees:
    /// letting go has to stop him.
    /// </summary>
    public double WalkLeft(int soldier)
    {
        if (_waiting.Any(w => w is Stepped s && s.Soldier == soldier)) return double.MaxValue;
        return _afoot.TryGetValue(soldier, out var on) ? Math.Max(0, on.Until - _clock) / TicksPerSecond / Math.Max(ClockRate, 0.1f) : 0;
    }

    /// <summary>He is walked by a key held down, so that another step will follow the last one that is known.</summary>
    public Func<int, bool> GoesOn { get; set; } = _ => false;

    /// <summary>He is walked by keys, a hex at a time: at a pace that can be steered.</summary>
    public Func<int, bool> ByKeys { get; set; } = _ => false;

    public bool Walks(int soldier) => _afoot.ContainsKey(soldier);

    /// <summary>With Space held a walk becomes a run of 6 m/s, and no more.</summary>
    private const float InHaste = 6f / 3.2f;

    /// <summary>The most metres a second somebody is drawn at: a brisk walk for ours (by keys half a second a hex, and 0.3 running), a stroll for a guard who suspects nothing.</summary>
    private float Fastest(int soldier, bool crouched, Gait gait = Gait.Walk)
        => crouched ? 1.8f : ByKeys(soldier) ? gait == Gait.Run ? 3.3f : 2f : gait == Gait.Run ? 4.4f : _stage.IsOurs(soldier) ? 2.8f : _knewUs.GetValueOrDefault(soldier, Rung.Unaware) == Rung.Unaware ? 1.6f : 3.5f;

    public override void _Process(double delta)
    {
        using var part = Stalls.Of("play");
        while (_referee.Take(out var item))
        {
            if (item is IEnumerable<object> many) _waiting.AddRange(many);
            else _waiting.Add(item);
        }

        _hud.Clock = _clock;
        if (Paused) return;
        if (_gone is { } gone) _gone = gone + delta * (Hurrying ? Hurry : 1f);
        _frame = delta;
        if (Instant)
        {
            PlayAtOnce();
            return;
        }

        foreach (var id in new List<string>(Shown.Keys))
            if ((Shown[id] -= (float)delta) <= 0f) Shown.Remove(id);

        _effects.Speed = Rate;
        _cast.Speed = Rate;
        var seconds = delta * Rate * _effects.TimeScale;

        // A long frame must not swallow a whole walk; and several short things may end and begin within one frame.
        var left = Math.Min(seconds, 0.5);
        var holding = false;
        foreach (var act in _acts) holding |= act.Holds;
        // It stands still while the player thinks. Let it run on, and his next order is long overdue by the time it is given: the man is there at once.
        if (!holding && _acts.Count > 0) _clock += left * TicksPerSecond * ClockRate / Rate;

        Begin();
        for (var i = _acts.Count - 1; i >= 0; i--)
        {
            _acts[i].Advance(_clock, left);
            if (!_acts[i].Done) continue;
            var done = _acts[i];
            _acts.RemoveAt(i);
            using (Stalls.Of("play.finish")) done.Finish?.Invoke();
        }
        _acts.AddRange(_begun);
        _begun.Clear();
        Begin();
        // What begins as another thing ends goes on from there in the same frame.
        foreach (var act in _begun) if (act is Span) act.Advance(_clock, 0);
        _acts.AddRange(_begun);
        _begun.Clear();
    }

    /// <summary>Who took the last step that was shown to its end, until something else begins.</summary>
    private int? _strode;

    /// <summary>Bring the clock on to a moment ahead while nothing is going on. False while it is still on its way there.</summary>
    private bool Reach(double at)
    {
        if (_gone is not null && _known) return PassTo(at);
        if (at > _clock && _frame > 0) (_clock, _frame) = (_elapse.Step(_clock, at, _frame, Hurrying, _stage.Active is not null), 0);
        return at <= _clock;
    }

    /// <summary>Begin everything the clock has reached, and move it on when nothing is going on.</summary>
    private void Begin()
    {
        while (_waiting.Count > 0)
        {
            foreach (var act in _acts) if (act.Holds) return;
            foreach (var act in _begun) if (act.Holds) return;
            if (Four is { Changing: true }) return;
            if (_waiting[0] is TurnOfTheirs)
            {
                if (_acts.Count > 0 || _begun.Count > 0 || !Pass()) return;
                continue;
            }

            if (_waiting[0] is Snapshot snapshot)
            {
                // A snapshot sets everybody where the rules have them, so what is still moving must arrive first.
                if (_acts.Count > 0 || _begun.Count > 0 || !Reach(snapshot.Clock)) return;
                _waiting.RemoveAt(0);
                // What the last frame of a step went past its end belongs to the next one: put back to the full tick he would lose a piece of a frame on every hex.
                if (!(_clock > snapshot.Clock && _stage.Active is { } him && _strode == him && _clock - snapshot.Clock < 0.05 * TicksPerSecond * Math.Max(1, ClockRate))) _clock = snapshot.Clock;
                using (Stalls.Of("stage")) _stage.Set(snapshot);
                _cast.Settle();
                continue;
            }

            var next = (BattleEvent)_waiting[0];
            if (_gone is not null && next is TurnBegan && !(Reach(next.At) && Spent())) return;
            if (next.At > _clock && (_acts.Count > 0 || _begun.Count > 0 || !Reach(next.At))) return;

            if (_attended != next.Index)
            {
                _attended = next.Index;
                if (Attend(next)) return;
            }

            _waiting.RemoveAt(0);
            if (next is not (Stepped or MoveEnded)) _strode = null;
            Stalls.Doing = next.GetType().Name;
            using (Stalls.Of("play:" + Stalls.Doing)) Play(next);
            LastPlayed = next.GetType().Name;
            Played?.Invoke(next);
        }
    }

    private void PlayAtOnce()
    {
        foreach (var item in _waiting)
        {
            if (item is Snapshot snapshot)
            {
                _clock = snapshot.Clock;
                _stage.Set(snapshot);
                _cast.Settle(true);
            }
            else if (item is BattleEvent e)
            {
                _stage.Apply(e);
                if (e is DoorMoved door) _site.SetDoor(door.DoorId, door.Open, false);
                if (e is PowerCut) _site.SetPower(false);
                Played?.Invoke(e);
            }
        }
        _waiting.Clear();
    }

    // ---- things that take time ----

    private abstract class Act
    {
        public bool Holds { get; init; }
        public bool Done { get; protected set; }
        public Action? Finish { get; init; }
        public abstract void Advance(double clock, double seconds);
    }

    /// <summary>Something that lasts a stretch of the battle's clock.</summary>
    private sealed class Span : Act
    {
        private readonly double _start, _ticks;
        private readonly Action<float> _at;

        public Span(double start, double ticks, Action<float> at)
        {
            _start = start;
            _ticks = Math.Max(0.01, ticks);
            _at = at;
        }

        public override void Advance(double clock, double seconds)
        {
            var share = Math.Clamp((clock - _start) / _ticks, 0, 1);
            _at((float)share);
            Done = share >= 1;
        }
    }

    /// <summary>A pause, in seconds at the speed of play.</summary>
    private sealed class Pause : Act
    {
        private double _left;
        public Pause(double seconds) => _left = seconds;
        public override void Advance(double clock, double seconds) => Done = (_left -= seconds) <= 0;
    }

    /// <summary>Until something else says it is over, or too long has gone by for it to be believed.</summary>
    private sealed class Until : Act
    {
        private readonly Func<bool> _over;
        private double _patience;

        public Until(Func<bool> over, double patience)
        {
            _over = over;
            _patience = patience;
        }

        public override void Advance(double clock, double seconds) => Done = _over() || (_patience -= seconds) <= 0;
    }

    private void Along(double start, double ticks, Action<float> at, Action? then = null)
        => _begun.Add(new Span(start, ticks, at) { Finish = then });

    private void Hold(double seconds, Action? then = null) => _begun.Add(new Pause(seconds) { Holds = true, Finish = then });

    private void Later(double seconds, Action then) => _begun.Add(new Pause(seconds) { Finish = then });

    private void HoldUntil(Func<bool> over, double patience, Action? then = null)
        => _begun.Add(new Until(over, patience) { Holds = true, Finish = then });

    private void HoldFor(Task task, double patience, Action? then = null) => HoldUntil(() => task.IsCompleted, patience, then);
}
