using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Awareness = Hexcom.Rules.Battles.Awareness;
using Side = Hexcom.Rules.Side;

namespace Hexcom.Game.Play;

// A guard the squad knows and who suspects nothing walks his beat: nothing comes of it, so nobody waits for it. He walks in a time of his own while the next one's turn
// goes by, and ours begins.
public sealed partial class Playback
{
    private sealed class Stroll(int who, Actor man, List<object> steps)
    {
        public int Who => who;
        public Actor Man => man;
        public List<object> Waiting = steps;
        public List<Act> Acts = new(), Begun = new();
        public Dictionary<int, (float Pace, float Most, double Since, double Until)> Afoot = new();
        public double Clock = ((BattleEvent)steps[0]).At;
        public int Crossings;
        public int? Strode;
        public double Ends = steps.OfType<Stepped>().Max(s => (double)s.At + s.Ticks);
    }

    private readonly List<Stroll> _strolls = new();

    private bool _sauntering;

    /// <summary>In how many seconds all of them have to be where they are going; null while nobody waits for it.</summary>
    private double? _soon;

    /// <summary>Somebody of theirs is still on his beat, though it is our turn already.</summary>
    public bool Strolling => _strolls.Count > 0;

    /// <summary>One of them is aimed at: he comes to where he stands by now rather sooner.</summary>
    public void AimedAt(int? enemy) { if (_strolls.Any(s => s.Who == enemy)) _soon ??= 1.5; }

    /// <summary>
    /// A guard's turn begins, or he takes a step that is next to be shown. If from here on he only walks his beat in plain sight he is sent on his way. Null while the
    /// rules have not got to the end of his turn yet.
    /// </summary>
    private bool? SendsOff(int who)
    {
        if (_stage.Turn != Side.Hostile || _stage.Fighting || _stage.Mission is { AlarmRaised: true } || !_announced.Contains(who) || _strolls.Any(s => s.Who == who)) return false;
        if (_stage.Best(who) is not { } known || !Cast.Drawn(known) || known.Mind.Awareness is not (null or Awareness.Unaware) || Drawn(who) is not { Down: false } man) return false;
        var end = _waiting.FindIndex(1, w => w is TurnBegan or SideTurnEnded or WindowOpened or MissionEnded);
        if (end < 0) return _referee.Drained ? false : null;
        var first = _waiting[0] is TurnBegan ? 1 : 0;
        var turnOf = _waiting.GetRange(first, end - first);
        if (!turnOf.Any(w => w is Stepped) || !turnOf.All(w => OfABeat(w, who))) return false;
        var steps = turnOf.Where(w => w is Stepped or Turned or StanceChanged).ToList();
        _waiting.RemoveAll(w => steps.Contains(w) || w is MoveEnded m && m.Soldier == who && turnOf.Contains(w));
        man.Strolls = true;
        _strolls.Add(new Stroll(who, man, steps));
        if (Accounts) GD.Print($"{NameOf(who)} walks his beat, {(_strolls[^1].Ends - _strolls[^1].Clock) / TicksPerSecond:0.0} s by the rules");
        return true;
    }

    private static bool OfABeat(object item, int who) => item switch
    {
        Snapshot s => s.Mission is not { AlarmRaised: true } && s.Contacts.All(c => c.Subject != who || c.Mind.Awareness is null or Awareness.Unaware),
        Stepped s => s.Soldier == who && s.Kind is StepKind.Walk or StepKind.Stairs,
        Turned t => t.Soldier == who,
        StanceChanged c => c.Soldier == who,
        MoveEnded m => m.Soldier == who,
        ContactChanged c => c.Subject == who && c.Contact.Mind.Awareness is null or Awareness.Unaware,
        NoiseHeard or RadioTalk or HealthSeen => true,
        SeenCalling s => s.Calmly,
        _ => false,
    };

    /// <summary>What may be shown while somebody is still on his beat. For all else he has to be where the rules have him.</summary>
    private bool Meanwhile(BattleEvent next) => OfAWalk(next) || next switch
    {
        RoundBegan or SideTurnEnded or TurnBegan or TurnEnded or NoiseHeard or RadioTalk or SeenCalling => true,
        SideTurnBegan t => t.Side == Side.Player,
        // On his way he goes behind something and comes out again, and that is all of it.
        ContactChanged c => _strolls.Any(o => o.Who == c.Subject) && c.Contact.Mind.Awareness is null or Awareness.Unaware,
        HealthSeen h => _strolls.Any(o => o.Who == h.Soldier),
        // Another of them, and not one who is on his beat himself.
        Stepped s => _strolls.All(o => o.Who != s.Soldier),
        Turned t => _strolls.All(o => o.Who != t.Soldier),
        _ => false,
    };

    private void Saunter(double left)
    {
        foreach (var stroll in _strolls.ToList())
        {
            Swap(stroll);
            try
            {
                var haste = 1.0;
                if (_soon is { } soon) haste = Math.Max(1, (stroll.Ends - _clock) / (TicksPerSecond * ClockRate) / Math.Max(soon, 0.02));
                var by = left * haste;
                if (_acts.Count > 0) _clock += by * TicksPerSecond * ClockRate / Rate;
                Strides();
                for (var i = _acts.Count - 1; i >= 0; i--)
                {
                    _acts[i].Advance(_clock, by);
                    if (!_acts[i].Done) continue;
                    var done = _acts[i];
                    _acts.RemoveAt(i);
                    done.Finish?.Invoke();
                }
                _acts.AddRange(_begun);
                _begun.Clear();
                Strides();
                foreach (var act in _begun) act.Advance(_clock, 0);
                _acts.AddRange(_begun);
                _begun.Clear();
            }
            finally { Swap(stroll); }
            if (stroll.Waiting.Count > 0 || stroll.Acts.Count > 0) continue;
            _strolls.Remove(stroll);
            stroll.Man.Strolls = stroll.Man.Held = false;
            if (_stage.Best(stroll.Who) is { InView: true, Heading: { } heading }) stroll.Man.Wanted = (float)heading;
            _cast.Look();
            _stage.Touch();
        }
        if (_soon is { } then) _soon = _strolls.Count == 0 ? null : Math.Max(0, then - left / Rate);
    }

    /// <summary>His next step, when its time has come; what lies between two of them nobody waits for.</summary>
    private void Strides()
    {
        while (_waiting.Count > 0)
        {
            var next = (BattleEvent)_waiting[0];
            if (next.At > _clock && (_acts.Count > 0 || _begun.Count > 0)) return;
            _clock = Math.Max(_clock, next.At);
            _waiting.RemoveAt(0);
            Play(next);
        }
    }

    /// <summary>Everything a step is played by is his own meanwhile.</summary>
    private void Swap(Stroll s)
    {
        _sauntering = !_sauntering;
        (_waiting, s.Waiting) = (s.Waiting, _waiting);
        (_acts, s.Acts) = (s.Acts, _acts);
        (_begun, s.Begun) = (s.Begun, _begun);
        (_afoot, s.Afoot) = (s.Afoot, _afoot);
        (_clock, s.Clock) = (s.Clock, _clock);
        (_crossings, s.Crossings) = (s.Crossings, _crossings);
        (_strode, s.Strode) = (s.Strode, _strode);
    }
}
