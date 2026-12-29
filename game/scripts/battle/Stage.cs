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

    /// <summary>Ours whose turn it is, or null.</summary>
    public int? Active { get; private set; }

    /// <summary>The last of ours to have had a turn: whose eyes the picture is drawn through on everybody else's.</summary>
    public int? Viewer { get; private set; }

    public IReadOnlyCollection<OwnState> Own => _own.Values;

    public MissionState? Mission { get; private set; }

    public IReadOnlyList<StripEntry> Strip { get; private set; } = new List<StripEntry>();

    public IReadOnlyList<HeardNoise> Noises => _noises;

    /// <summary>Opponents seen to go down.</summary>
    public IReadOnlySet<int> Fallen => _fallen;

    /// <summary>Everybody seen or known to be down, ours and theirs.</summary>
    public IEnumerable<int> Down => _fallen.Concat(_own.Values.Where(o => o.Down).Select(o => o.Id));

    /// <summary>Whoever of theirs is out of the order of play, by the key he has in it: also those whose fall nobody saw.</summary>
    public IReadOnlySet<int> LeftOrder => _leftOrder;

    private readonly HashSet<int> _leftOrder = new();

    /// <summary>The last each of ours saw or heard since he last had a turn.</summary>
    public (string Words, bool ByEar)? NewsOf(int own) => _news.TryGetValue(own, out var n) ? n : null;

    private readonly Dictionary<int, (string Words, bool ByEar)> _news = new();

    /// <summary>Shots have been fired this round or last.</summary>
    public bool Fighting => Round - _lastShot <= 1;

    private int _lastShot = -10;

    /// <summary>What an opponent had left when one of ours last had him in view. What befell him since is known to nobody and stands nowhere.</summary>
    public HealthSeen? HealthOf(int subject) => _health.GetValueOrDefault(subject);

    /// <summary>How often he has fired out of turn since his own last turn.</summary>
    public int ShotsOut(int own) => _shotsOut.GetValueOrDefault(own);

    /// <summary>Goes up whenever anything here changed, so the feed knows to look again.</summary>
    public int Version { get; private set; }

    public OwnState? OwnOf(int? id) => id is { } i && _own.TryGetValue(i, out var s) ? s : null;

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

    /// <summary>Men on fixed posts who have faded from every mind, where they last stood, until one of ours sees the place empty.</summary>
    public IReadOnlyList<Contact> Remembered { get; private set; } = Array.Empty<Contact>();

    /// <summary>
    /// Those the squad knows and nobody counts on any more, one each, where they were last known to be. Somebody who fades while events are
    /// played stays until the next snapshot says whether he is remembered, or his sign would go and come back.
    /// </summary>
    public IEnumerable<Contact> Faded
        => Remembered.Concat(_fading.Values.Where(f => Remembered.All(c => c.Subject != f.Subject)))
            .Where(c => !_fallen.Contains(c.Subject) && Best(c.Subject) is null or { Rung: Rung.Unaware });

    private readonly Dictionary<int, Contact> _fading = new();

    /// <summary>One of ours as he is now. If he is out of it, whoever he alone knew of keeps his sign until the next snapshot says what the others know.</summary>
    private void Without(int id, OwnState now)
    {
        var knew = now.InPlay ? new List<Contact>() : Contacts.Where(c => c.Rung != Rung.Unaware && RoleOf(c.Subject) is not null).ToList();
        _own[id] = now;
        foreach (var c in knew.Where(c => Best(c.Subject) is null or { Rung: Rung.Unaware })) _fading[c.Subject] = c with { InView = false };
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
        Active = snapshot.Active;
        if (Active is not null) Viewer = Active;
        Mission = snapshot.Mission;
        Strip = snapshot.Strip;
        Remembered = snapshot.Remembered;
        // What was heard there is no news to somebody who looks at the place, whoever it was [Jeff].
        _noises.RemoveAll(n => snapshot.LookedAt.Contains(n.Place));
        foreach (var seen in snapshot.Health) _health[seen.Soldier] = seen;
        _fading.Clear();
        _own.Clear();
        foreach (var s in snapshot.Own) _own[s.Id] = s;
        _contacts.Clear();
        foreach (var (observer, list) in snapshot.ByObserver)
            foreach (var c in list) _contacts[(observer, c.Subject)] = c;
        // Learned at one stroke, they are told apart by where they are, and never by the order the roster has them in.
        foreach (var c in _contacts.Values.Concat(Remembered).OrderBy(c => c.At).ThenBy(c => c.Place.Q).ThenBy(c => c.Place.R).ToList()) Meet(c);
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
            case TurnBegan t:
                _shotsOut.Remove(t.Soldier);
                Active = IsOurs(t.Soldier) ? t.Soldier : null;
                if (Active is not null) Viewer = Active;
                _news.Remove(t.Soldier);
                break;
            case ShotFired or ShotGlimpsed or GrenadeBurst:
                _lastShot = Round;
                break;
            case TurnEnded:
                Active = null;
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
                Without(h.Soldier, hurt with { Hp = h.HitPointsLeft, Down = h.HitPointsLeft <= 0 });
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
            case LeftTheOrder l:
                _leftOrder.Add(l.Key);
                break;
            case WentDown d:
                if (_own.TryGetValue(d.Soldier, out var lost)) Without(d.Soldier, lost with { Hp = 0, Down = true });
                else _fallen.Add(d.Soldier);
                break;
            case SoldierLeft l when _own.TryGetValue(l.Soldier, out var gone):
                Without(l.Soldier, gone with { Left = true });
                break;
            case CoreTaken c:
                foreach (var id in _own.Keys.ToList()) _own[id] = _own[id] with { CarriesCore = id == c.By };
                break;
            case CoreDropped:
                foreach (var id in _own.Keys.ToList()) _own[id] = _own[id] with { CarriesCore = false };
                break;
            case ContactChanged c when IsOurs(c.Observer):
                if (c.Contact is { Rung: Rung.Unaware, InView: false } && RoleOf(c.Subject) is not null) _fading[c.Subject] = Best(c.Subject) ?? c.Contact;
                else _fading.Remove(c.Subject);
                _contacts[(c.Observer, c.Subject)] = c.Contact;
                Meet(c.Contact);
                // Now it is seen who that was. A shot or a blast is not somebody's own noise, and tells of more than him.
                if (c.Contact is { InView: true, Rung: >= Rung.Alerted }) _noises.RemoveAll(n => Personal(n.Noise) && c.Contact.Place.DistanceTo(n.Place) <= n.Blur + 3);
                if (c.Contact.InView && !c.WasInView) _news[c.Observer] = ($"sees {NameOf(c.Subject)}", false);
                break;
            case NoiseHeard n when !Explained(n) && !OfOneWeKnow(n):
                foreach (var ear in n.Listeners.Where(_own.ContainsKey)) _news[ear] = ($"hears {Words.Of(n.Noise, n.Behind is not null)}", true);
                // One marker for one source: footsteps that go on move it rather than laying a trail.
                _noises.RemoveAll(o => o.Noise == n.Noise && o.Place.DistanceTo(n.Place) <= 6);
                _noises.Add(new HeardNoise(_nextNoise++, n.Noise, n.Place, n.Blur, Round));
                if (_noises.Count > MostNoises) _noises.RemoveAt(0);
                break;
        }
    }
}
