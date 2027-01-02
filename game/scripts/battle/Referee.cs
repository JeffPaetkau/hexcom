using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Stopwatch = System.Diagnostics.Stopwatch;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Minds;
using Side = Hexcom.Rules.Side;

namespace Hexcom.Game.Play;

/// <summary>One of ours as the picture may show them at a moment: copied, so the battle can go on ahead of what is being played.</summary>
public sealed record OwnState(int Id, string Name, Role Role, Firearm Weapon, Hex Hex, float Facing, Stance Stance, int Hp, int HpMax, int Ap, int Bank,
    int Loaded, int Heat, int Grenades, int Smokes, HeldArc? Held, bool CarriesCore, bool Down, bool Left, SoldierRecord Record, string? Title = null)
{
    /// <summary>What he shoots with when nothing is said, which need not be what he has in his hands: that is <see cref="Weapon"/>.</summary>
    public required Firearm Main { get; init; }
    public int MainLoaded { get; init; }

    /// <summary>His second weapon, what is in it and how many full magazines are left for it. Null when he has none.</summary>
    public Firearm? Sidearm { get; init; }
    public int SidearmLoaded { get; init; }
    public int SidearmMagazines { get; init; }
    public int Gases { get; init; }

    /// <summary>The spot he stands on when he was walked there by hand, and null on his hex's own place.</summary>
    public Rules.Grounds.Spot? Free { get; init; }

    public bool InPlay => !Down && !Left;

    public static OwnState Of(Soldier s) => new(s.Id, s.Name, s.Role, s.Weapon, s.Hex, (float)s.Facing, s.Stance, s.HitPoints, s.Stats.HitPoints, s.Ap, s.Bank,
        s.Loaded, s.Heat, s.Grenades, s.Smokes, s.Held, s.CarriesCore, s.Down, s.Left, s.Record, s.Title)
    {
        Main = s.Main, MainLoaded = s.LoadedIn(s.Main), Sidearm = s.Sidearm, SidearmLoaded = s.Sidearm is { } second ? s.LoadedIn(second) : 0, SidearmMagazines = s.SidearmMagazines, Gases = s.Gases, Free = s.Free,
    };
}

/// <summary>How a man of theirs looked when one of ours had him in view: what he had left, out of how much. Told when he comes into view; how things stand afterwards is in the <see cref="Snapshot"/>.</summary>
public sealed record HealthSeen(int Soldier, int Left, int Most) : BattleEvent;

/// <summary>Everything the squad knew when an order had been worked out. It follows that order's events in the queue.</summary>
/// <param name="Active">Ours whose turn it is, or null on anybody else's.</param>
/// <param name="Health">Of those of theirs in view now, and of nobody else.</param>
public sealed record Snapshot(int Round, int Clock, int? Active, IReadOnlyList<OwnState> Own, IReadOnlyList<Contact> Contacts,
    IReadOnlyDictionary<int, IReadOnlyList<Contact>> ByObserver, IReadOnlyList<StripEntry> Strip, MissionState Mission,
    IReadOnlyList<Contact> Remembered, IReadOnlyList<HealthSeen> Health)
{
    /// <summary>Where something was heard of late and one of ours is looking now.</summary>
    public IReadOnlyCollection<Hex> LookedAt { get; init; } = System.Array.Empty<Hex>();
}

/// <summary>One of theirs begins his turn, or is through with it. It says no more than the turn order does: not who, and not what he did.</summary>
public sealed record TurnOfTheirs(bool Over);

/// <summary>
/// Runs the battle on a thread of its own, so an enemy can think while the last one is still being watched. Everything it lets out is
/// what the player's side may know: events, and a <see cref="Snapshot"/> after each order. Touch <see cref="Battle"/> and
/// <see cref="View"/> only while <see cref="Busy"/> is false.
/// </summary>
public sealed class Referee
{
    private const int MostOrdersInATurn = 40;

    private HostileMind _hostile;
    private readonly ConcurrentQueue<object> _out = new();
    private Task? _work, _ready;
    private int _seen, _orders, _turnOf = -1;

    public Referee(Battle battle, HostileMind hostile)
    {
        Battle = battle;
        View = battle.View(Side.Player);
        _hostile = hostile;
    }

    public Battle Battle { get; }

    public SideView View { get; }

    public bool Busy => _work is { IsCompleted: false } || _ready is { IsCompleted: false };

    /// <summary>What the other side thought, for reading when it is over.</summary>
    public Trace Thoughts => _hostile.Trace;

    /// <summary>Let the other side learn the ground, while the briefing is being read. Before the first order it may be another mind than the last.</summary>
    public void Ready(HostileMind hostile)
    {
        if (_work is not null) return;
        _hostile = hostile;
        var before = _ready;
        _ready = Task.Run(() =>
        {
            before?.Wait();
            hostile.Prepare(Battle.View(Side.Hostile));
        });
    }

    /// <summary>Whether everything worked out so far has been handed over.</summary>
    public bool Drained => !Busy && _out.IsEmpty;

    /// <summary>How many times somebody's mind failed and was passed over; a match with any is a bug worth reporting.</summary>
    public int Faults { get; private set; }

    private readonly ConcurrentQueue<string> _faults = new();

    private void Note(string what)
    {
        GD.Print($"FAULT {what}");
        _faults.Enqueue($"round {Battle.Round}, event {Battle.Log.Count}: {what}");
    }

    /// <summary>Everything that went wrong and what had happened up to then, for whoever has to find out why.</summary>
    public string Report() => string.Join("\n\n", _faults) + "\n\n" + string.Join("\n", Battle.Log.TakeLast(400));

    /// <summary>Done on the referee's thread just before the player is asked for an order.</summary>
    public Action? Prepare { get; set; }

    public bool Take(out object item) => _out.TryDequeue(out item!);

    public void Begin() => Run(() => { });

    public void Submit(Order order) => Run(() => Battle.Commit(order));

    /// <summary>No order, and no time goes by: only all that can be asked about now is worked out.</summary>
    public void Rest() => Run(() => { });

    /// <summary>One more piece of a walk by hand. What comes of it stands in <see cref="Strode"/>; refused, nothing has happened.</summary>
    /// <param name="far">He may run so far that he has less in his next turn.</param>
    public void Stride(StrideOrder order, bool far) => Run(() =>
    {
        if (order.Gait == Gait.Run && !far && View.Plan(order) is { Allowed: true, TiresBy: > 0 } dear) Strode = dear with { Refusal = LongRun };
        else Strode = Battle.Commit(order);
    });

    public OrderPlan? Strode { get; private set; }

    /// <summary>Why a piece was not walked that could have been: he has to be asked first.</summary>
    public const string LongRun = "long run";

    public void Answer(int reactor, ReactionOption option) => Run(() => Battle.Answer(reactor, option));

    /// <summary>Play on without a picture, both sides by minds, until a condition holds: how a scenario is reached.</summary>
    public void Wind(IMind squad, Func<Battle, bool> enough, int roundLimit)
    {
        var guard = 0;
        while (Battle.Phase != Phase.Over && !enough(Battle) && Battle.Round <= roundLimit && guard++ < 20000)
        {
            if (Battle.Phase == Phase.Reaction) AnswerFor(Battle.Window!.Asked == Side.Player ? squad : _hostile);
            else OrderFor(Battle.Active!.Side == Side.Player ? squad : _hostile);
        }
        _seen = Battle.Log.Count;
    }

    private void Run(Action first)
    {
        if (_work is { IsCompleted: false }) throw new InvalidOperationException("The battle is already being worked on.");

        var asked = Stopwatch.GetTimestamp();
        _work = Task.Run(() =>
        {
            var began = Stopwatch.GetTimestamp();
            try
            {
                _ready?.Wait();
                first();
                Hand();
                while (Battle.Phase != Phase.Over)
                {
                    Turns();
                    if (Battle.Phase == Phase.Reaction)
                    {
                        if (Battle.Window!.Asked == Side.Player) return;
                        AnswerFor(_hostile);
                    }
                    else
                    {
                        if (Battle.Active!.Side == Side.Player)
                        {
                            Prepare?.Invoke();
                            return;
                        }
                        OrderFor(_hostile);
                    }
                    Hand();
                }
                if (_theirs is not null) _out.Enqueue(new TurnOfTheirs(true));
                _theirs = null;
            }
            catch (Exception e)
            {
                Faults++;
                GD.PushError($"The battle failed: {e}");
                Note($"{e}");
            }
            finally
            {
                Took = (Stopwatch.GetElapsedTime(asked, began).TotalMilliseconds, Stopwatch.GetElapsedTime(began).TotalMilliseconds);
                Works++;
            }
        });
    }

    /// <summary>The last piece of work: how long it waited for a thread and how long it took, milliseconds. For the tests: he who walks on waits for both.</summary>
    public (double Waited, double Worked) Took { get; private set; }

    /// <summary>How many pieces of work are done.</summary>
    public int Works { get; private set; }

    private (int Who, int Round)? _theirs;

    private void Turns()
    {
        if (Battle.Phase == Phase.Reaction) return;
        (int, int)? now = Battle.Active is { } a && a.Side == Side.Hostile ? (a.Id, Battle.Round) : null;
        if (now == _theirs) return;
        if (_theirs is not null) _out.Enqueue(new TurnOfTheirs(true));
        if (now is not null) _out.Enqueue(new TurnOfTheirs(false));
        _theirs = now;
    }

    /// <summary>One order from a mind. A mind that fails, is refused or dithers loses the rest of its turn rather than stopping the game.</summary>
    private void OrderFor(IMind mind)
    {
        var active = Battle.Active!;
        if (_turnOf != active.Id || active.Ap == Soldier.FullTurn) _orders = 0;
        _turnOf = active.Id;

        Order order;
        try
        {
            order = ++_orders > MostOrdersInATurn ? MatchRunner.Through(Battle) : MatchRunner.Next(Battle, mind);
        }
        catch (Exception e)
        {
            Faults++;
            Note($"{active.Name}'s mind: {e}");
            order = MatchRunner.Through(Battle);
        }

        var plan = Battle.Commit(order);
        if (plan.Allowed) return;

        GD.Print($"{active.Name} refused {order}: {plan.Refusal}");
        Battle.Commit(MatchRunner.Through(Battle));
    }

    private void AnswerFor(IMind mind)
    {
        var window = Battle.Window!;
        foreach (var offer in window.Open.ToList())
        {
            if (Battle.Window != window) return;
            ReactionOption answer;
            try
            {
                answer = mind.React(Battle.View(window.Asked), offer);
            }
            catch (Exception e)
            {
                Faults++;
                Note($"a mind's reaction: {e}");
                answer = offer.Suggested;
            }
            Battle.Answer(offer.Reactor, answer);
        }
    }

    /// <summary>Hand over what has happened since last time, and how things stand now.</summary>
    private void Hand()
    {
        // In one piece, so the picture never sees half of a burst.
        var batch = new List<object>();
        foreach (var e in View.EventsFrom(_seen))
        {
            // Before the event that brings him into view, so that his sign never stands there without it.
            if (e is ContactChanged { Contact.InView: true, WasInView: false } c) batch.Add(HealthAt(c.Subject, c));
            batch.Add(e);
        }
        _seen = View.LogLength;
        if (Battle.Phase != Phase.Reaction) batch.Add(Look());
        if (batch.Count > 0) _out.Enqueue(batch);
    }

    /// <summary>
    /// What he had left at that event, or has now. The battle is ahead of what is being told: whatever he lost since, seen or not, is put back, or a man
    /// seen for a moment and then hit out of sight would be shown as hurt.
    /// </summary>
    private HealthSeen HealthAt(int subject, BattleEvent? then)
    {
        var him = Battle.Everyone[subject];
        var since = then is null ? 0 : Battle.Log.Skip(then.Index + 1).OfType<Hurt>().Where(h => h.Soldier == subject && h.KnownTo.Includes(him.Side)).Sum(h => h.Damage);
        return new HealthSeen(subject, him.HitPoints + since, him.Stats.HitPoints) { At = then?.At ?? Battle.Clock };
    }

    /// <summary>For a battle taken up in the middle: what the picture would remember of it that no snapshot says.</summary>
    public IEnumerable<BattleEvent> SoFar()
        => View.EventsFrom(0).Select(e => e is ContactChanged c && (c.Contact.InView || c.WasInView) ? HealthAt(c.Subject, c) : e).Where(e => e is HealthSeen or TurnBegan or Reacted).ToList();

    public Snapshot Look()
    {
        var own = View.Own.ToList();
        return new Snapshot(View.Round, View.Clock, View.Active?.Id, own.Select(OwnState.Of).ToList(), View.Contacts.ToList(),
            own.ToDictionary(s => s.Id, s => (IReadOnlyList<Contact>)View.ContactsOf(s.Id).ToList()), StripEntry.Of(View), View.Mission, View.Remembered.ToList(),
            View.Contacts.Where(c => c.InView).Select(c => HealthAt(c.Subject, null)).ToList()) { LookedAt = LookedAt() };
    }

    private readonly List<(NoiseHeard Heard, int Round)> _heard = new();
    private int _listened;

    private IReadOnlyCollection<Hex> LookedAt()
    {
        foreach (var e in View.EventsFrom(_listened)) if (e is NoiseHeard { Friendly: false } n) _heard.Add((n, View.Round));
        _listened = View.LogLength;
        _heard.RemoveAll(h => View.Round - h.Round >= Stage.NoiseRounds);
        return _heard.Select(h => (h.Heard.Place, h.Heard.Blur)).Distinct().Where(h => View.HasBeforeThem(h.Place, h.Blur)).Select(h => h.Place).ToHashSet();
    }
}
