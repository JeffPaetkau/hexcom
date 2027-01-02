using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

/// <summary>Something heard and not seen, kept on the ground for a round or two.</summary>
public sealed record HeardNoise(int Key, NoiseKind Noise, Hex Place, double Blur, int Round);

/// <summary>
/// The battle as far as the picture has got. The referee is ahead of it; this follows as each event is played, and is set straight by
/// each snapshot. Everything drawn reads this and nothing else.
/// </summary>
public sealed class Stage
{
    internal const int NoiseRounds = 2;
    private const int MostNoises = 6;

    private readonly Dictionary<(int Observer, int Subject), Contact> _contacts = new();
    private readonly Dictionary<int, OwnState> _own = new();
    private readonly List<HeardNoise> _noises = new();
    private readonly HashSet<int> _fallen = new();
    private readonly Dictionary<int, HealthSeen> _health = new();
    private readonly Dictionary<int, int> _shotsOut = new();
    private int _nextNoise;

    public Snapshot? Last { get; private set; }

    public int Round { get; private set; } = 1;

    /// <summary>Whose turn it is, as far as the picture has got.</summary>
    public Side Turn { get; private set; } = Side.Player;

    /// <summary>The one of ours orders go to, or null in the guards' turn.</summary>
    public int? Active => _ahead is { } then ? then.Active : _active;

    private int? _active;

    /// <summary>The last of ours to have been chosen.</summary>
    public int? Viewer { get; private set; }

    /// <summary>What the squad has overheard them order in their last turn, once it has been played.</summary>
    public Hexcom.Game.Interface.OverheardView? Overheard { get; set; }

    /// <summary>Ours as they stand for the next order: while one is still walking, already as he will be when he is there.</summary>
    public IReadOnlyCollection<OwnState> Own => _ahead is { } then ? then.Own.Values : _own.Values;

    /// <summary>Ours as far as the picture has got.</summary>
    public IReadOnlyCollection<OwnState> Arrived => _own.Values;

    public OwnState? ArrivedOf(int? id) => id is { } i && _own.TryGetValue(i, out var s) ? s : null;

    private (Dictionary<int, OwnState> Own, int? Active)? _ahead;

    /// <summary>Nothing is left to show but ours walking where they were sent, and the next order may be given: what it is asked of is how they will stand then.</summary>
    public void GoAhead(IEnumerable<OwnState> own, int? active)
    {
        _ahead = (own.ToDictionary(o => o.Id), active);
        Version++;
    }

    /// <summary>The picture has caught up, or something else happens first.</summary>
    public void CatchUp()
    {
        if (_ahead is null) return;
        _ahead = null;
        Version++;
    }

    public MissionState? Mission { get; private set; }

    public IReadOnlyList<HeardNoise> Noises => _noises;

    /// <summary>Opponents seen to go down.</summary>
    public IReadOnlySet<int> Fallen => _fallen;

    /// <summary>Everybody seen or known to be down, ours and theirs.</summary>
    public IEnumerable<int> Down => _fallen.Concat(_own.Values.Where(o => o.Down).Select(o => o.Id));

    /// <summary>Shots have been fired this round or last.</summary>
    public bool Fighting => Round - _lastShot <= 1;

    private int _lastShot = -10;

    /// <summary>What an opponent had left when one of ours last had him in view. What befell him since is known to nobody and stands nowhere.</summary>
    public HealthSeen? HealthOf(int subject) => _health.GetValueOrDefault(subject);

    /// <summary>How often he has fired out of turn since our last turn.</summary>
    public int ShotsOut(int own) => _shotsOut.GetValueOrDefault(own);

    /// <summary>Goes up whenever anything here changed, so the feed knows to look again.</summary>
    public int Version { get; private set; }

    public OwnState? OwnOf(int? id) => id is { } i && (_ahead?.Own ?? _own).TryGetValue(i, out var s) ? s : null;

    public bool IsOurs(int id) => _own.ContainsKey(id);

    /// <summary>Whether somebody has been shot at in the last round, whoever did it: he is known of, seen or not.</summary>
    public bool UnderFire(int own) => _shotAt.TryGetValue(own, out var round) && Round - round <= 1 || _contacts.Any(c => c.Key.Item1 == own && c.Value is { How: LearnedBy.BeingShot, RoundsOld: <= 1 });

    /// <summary>In which round each of ours was last fired at, as far as we saw or felt it. How a contact was learnt does not tell: the next sight of him writes over it.</summary>
    private readonly Dictionary<int, int> _shotAt = new();

    /// <summary>Whether the last to fire at him was somebody we could see.</summary>
    public bool SawShooter(int own) => _sawShooter.Contains(own);

    private readonly HashSet<int> _sawShooter = new();

    private void ShotAt(int own, bool seen)
    {
        _shotAt[own] = Round;
        if (seen) _sawShooter.Add(own);
        else _sawShooter.Remove(own);
    }

    public Contact? ContactOf(int observer, int subject) => _contacts.TryGetValue((observer, subject), out var c) ? c : null;

    /// <summary>For each opponent known at all, what the best informed of ours holds; in view if any of them has him in view.</summary>
    public IEnumerable<Contact> Contacts
        => _contacts.Values.Where(c => !_fallen.Contains(c.Subject) && Counts(c)).GroupBy(c => c.Subject)
            .Select(Joined);

    /// <summary>What a man who is down or gone last saw is worth nothing any more.</summary>
    private bool Counts(Contact c) => _own.TryGetValue(c.Observer, out var o) && o.InPlay;

    /// <summary>As the rules join them: as certain as the surest of ours, but out of view he is where he was last known to be by anybody.</summary>
    private static Contact Joined(IEnumerable<Contact> held)
    {
        var all = held.ToList();
        var best = all.OrderByDescending(c => c.InView).ThenByDescending(c => c.Certainty).First();
        // Of the man who saw him and the one he told, the first has the plainer picture.
        if (best.InView || all.Where(c => c.Certainty >= 50).MaxBy(c => (c.At, c.Certainty)) is not { } last) return best;
        return best with { Place = last.Place, Blur = last.Blur, Stance = last.Stance, StanceKnown = last.StanceKnown, Heading = last.Heading, How = last.How, RoundsOld = last.RoundsOld, At = last.At };
    }

    private void Out(int id, OwnState now) => _own[id] = now;

    /// <summary>Nobody of theirs is alerted, as far as the squad knows.</summary>
    public bool Hidden { get; private set; } = true;

    /// <summary>What ended it: "Sentry 1 saw Reyes". Null when the squad cannot tell.</summary>
    public string? EndedBy { get; private set; }

    /// <summary>Somebody seen to be alerted ends it at once, and not when the order is over.</summary>
    private void Tell(Contact c)
    {
        if (c.Mind.Awareness != Awareness.Alerted || !Hidden) return;
        Hidden = false;
        EndedBy = c.Mind.ThinksOf is { } whom && IsOurs(whom) ? $"{NameOf(c.Subject)} saw {NameOf(whom)}" : $"{NameOf(c.Subject)} is alerted";
    }

    /// <summary>Something on the picture changed that no event tells of: whoever writes beside it has to look again.</summary>
    public void Touch() => Version++;

    // ---- names ----

    private readonly Dictionary<int, int> _numbers = new();
    private readonly Dictionary<Role, int> _met = new();

    /// <summary>
    /// The one place a name comes from. Opponents of a kind are numbered in the order the squad learned what they are, for the whole raid,
    /// and only from when it knows of a second: the number says nothing the squad has not found out.
    /// </summary>
    public string NameOf(int id)
        => _own.TryGetValue(id, out var own) ? own.Name : RoleOf(id) is not { } role ? "Hostile" : Numbered(id, role) ? $"{Words.Of(role)} {_numbers[id]}" : Words.Of(role);

    /// <summary>The same within a sentence: "Morgan", "the sentry", "sentry 2", "a hostile".</summary>
    public string Called(int id)
        => _own.TryGetValue(id, out var own) ? own.Name : RoleOf(id) is not { } role ? "a hostile" : Numbered(id, role) ? NameOf(id).ToLowerInvariant() : $"the {Words.Of(role).ToLowerInvariant()}";

    /// <summary>His kind and number in two or three characters, "S2", for where only a picture has room.</summary>
    public string? MarkOf(int id) => RoleOf(id) is { } role ? Words.Letter(role) + (Numbered(id, role) ? $"{_numbers[id]}" : "") : null;

    private bool Numbered(int id, Role role) => _met.GetValueOrDefault(role) > 1 && _numbers.ContainsKey(id);

    /// <summary>What each opponent was once recognised as. A man is not a stranger again because the one who knew him is down, or only heard him since.</summary>
    private readonly Dictionary<int, Role> _known = new();

    private void Meet(Contact c)
    {
        if (c.Mind.Role is { } known) _known[c.Subject] = known;
        if (c.Mind.Role is { } role && !_numbers.ContainsKey(c.Subject)) _numbers[c.Subject] = _met[role] = _met.GetValueOrDefault(role) + 1;
    }

    /// <summary>What he is, if he is known of, or once was.</summary>
    public Role? RoleOf(int subject) => _known.TryGetValue(subject, out var role) ? role : null;

    public Contact? Best(int subject)
        => _contacts.Values.Where(c => c.Subject == subject && Counts(c)).ToList() is { Count: > 0 } held ? Joined(held) : null;

    public void Set(Snapshot snapshot)
    {
        Last = snapshot;
        Round = snapshot.Round;
        Turn = snapshot.Turn;
        _active = snapshot.Active;
        if (_active is not null) Viewer = _active;
        Mission = snapshot.Mission;
        Hidden = snapshot.Hidden;
        if (Hidden) EndedBy = null;
        // What was heard there is no news to somebody who looks at the place, whoever it was [Jeff].
        _noises.RemoveAll(n => snapshot.LookedAt.Contains(n.Place));
        foreach (var seen in snapshot.Health) _health[seen.Soldier] = seen;
        _own.Clear();
        foreach (var s in snapshot.Own) _own[s.Id] = s;
        _contacts.Clear();
        foreach (var (observer, list) in snapshot.ByObserver)
            foreach (var c in list) _contacts[(observer, c.Subject)] = c;
        // Learned at one stroke, they are told apart by where they are, and never by the order the roster has them in.
        foreach (var c in _contacts.Values.OrderBy(c => c.At).ThenBy(c => c.Place.Q).ThenBy(c => c.Place.R).ToList()) Meet(c);
        Viewer ??= _own.Keys.Cast<int?>().FirstOrDefault();
        Version++;
    }

    /// <summary>Whether a noise comes from somebody already in view, so that it says nothing new. A cry never does: of somebody in view it is seen that he is hurt.</summary>
    public bool Explained(NoiseHeard n)
        => n.Friendly || n.Noise != NoiseKind.Cry && (_contacts.Values.Any(c => c.InView && c.Rung >= Rung.Alerted && c.Place.DistanceTo(n.Place) <= n.Blur + 2)
            || _own.Values.Any(o => o.InPlay && o.Hex.DistanceTo(n.Place) <= n.Blur + 1));

    /// <summary>
    /// Whether a noise only tells where somebody known is now. The rules have moved him there already, and his own sign says it: a second would be a
    /// second man. A move of less than two hexes is not told, so near is near enough.
    /// </summary>
    private bool OfOneWeKnow(NoiseHeard n)
        => _contacts.Values.Any(c => c is { InView: false, How: LearnedBy.Sound } && c.Observer == n.Listener && c.Place.DistanceTo(n.Place) < 2 && RoleOf(c.Subject) is not null);

    private static bool Personal(NoiseKind noise) => noise is NoiseKind.Footsteps or NoiseKind.Voice or NoiseKind.Door or NoiseKind.Reload or NoiseKind.Work or NoiseKind.Cough;

    /// <summary>Take in what an event changes. The picture of it is the playback's business.</summary>
    public void Apply(BattleEvent e)
    {
        if (e is ShotFired f && !IsOurs(f.Shooter))
            foreach (var own in new[] { f.Aimed, f.StruckSoldier ?? f.Aimed }.Distinct().Where(IsOurs)) ShotAt(own, true);
        if (e is ShotGlimpsed { StruckSoldier: { } struck } && IsOurs(struck)) ShotAt(struck, false);
        Version++;
        switch (e)
        {
            case RoundBegan r:
                Round = r.Round;
                _noises.RemoveAll(n => r.Round - n.Round >= NoiseRounds);
                break;
            case SideTurnBegan t:
                Turn = t.Side;
                if (t.Side == Side.Player) _shotsOut.Clear();
                else _active = null;
                break;
            case ShotFired or ShotGlimpsed or GrenadeBurst:
                _lastShot = Round;
                break;
            case SideTurnEnded:
                _active = null;
                break;
            case Stepped s when _own.TryGetValue(s.Soldier, out var mover):
                _own[s.Soldier] = mover with { Hex = s.To, Facing = (float)s.Facing, Stance = s.Stance };
                break;
            case Turned t when _own.TryGetValue(t.Soldier, out var turner):
                _own[t.Soldier] = turner with { Facing = (float)t.To };
                break;
            case StanceChanged c when _own.TryGetValue(c.Soldier, out var who):
                _own[c.Soldier] = who with { Stance = c.Stance };
                break;
            case ArcHeld a when _own.TryGetValue(a.Soldier, out var holder):
                _own[a.Soldier] = holder with { Held = a.Arc };
                break;
            case ArcDropped a when _own.TryGetValue(a.Soldier, out var dropper):
                _own[a.Soldier] = dropper with { Held = null };
                break;
            case Hurt h when _own.TryGetValue(h.Soldier, out var hurt):
                Out(h.Soldier, hurt with { Hp = h.HitPointsLeft, Down = h.HitPointsLeft <= 0 });
                break;
            case Hurt h when _health.TryGetValue(h.Soldier, out var was):
                _health[h.Soldier] = was with { Left = h.HitPointsLeft };
                break;
            case HealthSeen seen:
                _health[seen.Soldier] = seen;
                break;
            case Reacted { Action: ReactionAction.Fire } r2 when _own.ContainsKey(r2.Soldier):
                _shotsOut[r2.Soldier] = ShotsOut(r2.Soldier) + 1;
                break;
            case HeldFire held when _own.ContainsKey(held.Soldier):
                _shotsOut[held.Soldier] = Math.Max(0, ShotsOut(held.Soldier) - 1);
                break;
            case WentDown d:
                if (_own.TryGetValue(d.Soldier, out var lost)) Out(d.Soldier, lost with { Hp = 0, Down = true });
                else _fallen.Add(d.Soldier);
                break;
            case SoldierLeft l when _own.TryGetValue(l.Soldier, out var gone):
                Out(l.Soldier, gone with { Left = true });
                break;
            case CoreTaken c:
                foreach (var id in _own.Keys.ToList()) _own[id] = _own[id] with { CarriesCore = id == c.By };
                break;
            case CoreDropped:
                foreach (var id in _own.Keys.ToList()) _own[id] = _own[id] with { CarriesCore = false };
                break;
            case ContactChanged c when IsOurs(c.Observer):
                Tell(c.Contact);
                _contacts[(c.Observer, c.Subject)] = c.Contact;
                Meet(c.Contact);
                // Now it is seen who that was. A shot or a blast is not somebody's own noise, and tells of more than him.
                if (c.Contact is { InView: true, Rung: >= Rung.Alerted }) _noises.RemoveAll(n => Personal(n.Noise) && c.Contact.Place.DistanceTo(n.Place) <= n.Blur + 3);
                break;
            case NoiseHeard n when !Explained(n) && !OfOneWeKnow(n):
                // One marker for one source: footsteps that go on move it rather than laying a trail.
                _noises.RemoveAll(o => o.Noise == n.Noise && o.Place.DistanceTo(n.Place) <= 6);
                _noises.Add(new HeardNoise(_nextNoise++, n.Noise, n.Place, n.Blur, Round));
                if (_noises.Count > MostNoises) _noises.RemoveAt(0);
                break;
        }
    }
}
