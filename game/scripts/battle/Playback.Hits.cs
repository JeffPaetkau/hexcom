using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Game.Fx;
using Hexcom.Game.Interface;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

/// <summary>What being hit does to a man in the picture, and when: as the round reaches him, not as the news of it comes up in turn.</summary>
public sealed partial class Playback
{
    /// <summary>For a film: somebody in the picture is about to be shot down.</summary>
    public event System.Action<Actor>? Doomed;

    // Whose hit, and whose fall, is in the picture already when the event about it comes up.
    private readonly HashSet<int> _flinched = new(), _falling = new();

    /// <summary>What the events still to come say about a man, as far as they belong to what is just being played.</summary>
    private (int Damage, bool Down, bool Quietly) Fate(int id)
    {
        var (damage, down, quietly) = (0, false, false);
        foreach (var item in _waiting)
        {
            if (item is Snapshot or ShotFired or ShotGlimpsed or GrenadeBurst) break;
            if (item is Hurt h && h.Soldier == id) damage += h.Damage;
            if (item is WentDown { FoundSo: false } d && d.Soldier == id) (down, quietly) = (true, d.Quietly || d.OutCold);
        }
        return (damage, down, quietly);
    }

    /// <summary>The rounds of a burst reach whom they reach: he starts at the first, and if it is the end of him goes down with the last.</summary>
    private void Reach(Gun gun, Vector3 muzzle, IReadOnlyList<(Vector3 End, int? Struck)> rounds)
    {
        foreach (var id in rounds.Select(r => r.Struck).OfType<int>().Distinct().ToList())
        {
            if (Drawn(id) is not { Down: false } man) continue;
            var (damage, down, quietly) = Fate(id);
            if (damage == 0 && !down) continue;
            var his = Enumerable.Range(0, rounds.Count).Where(i => rounds[i].Struck == id).ToList();
            _flinched.Add(id);
            if (down) _falling.Add(id);
            foreach (var i in down ? new[] { his[0], his[^1] }.Distinct() : his.Take(1))
            {
                var (at, last) = (rounds[i].End, down && i == his[^1]);
                Later(Effects.Flight(gun, i, muzzle.DistanceTo(at)), () =>
                {
                    if (man.Down) return;
                    Action?.Lands(man);
                    if (last) Falls(man, muzzle, at, 0, quietly);
                    else Hurts(man, muzzle, at, damage);
                });
            }
        }
    }

    /// <summary>A grenade has gone off: whoever it hurts is hurt now, all of them.</summary>
    private void Blast(Vector3 at, float radius)
    {
        foreach (var man in _cast.All.ToList())
        {
            if (man.Down || Drawn(man.Id) is null) continue;
            var (damage, down, _) = Fate(man.Id);
            if (damage == 0 && !down) continue;
            _flinched.Add(man.Id);
            if (down) _falling.Add(man.Id);
            var far = man.Chest.DistanceTo(at);
            Later(far / 340, () =>
            {
                if (man.Down) return;
                Action?.Lands(man);
                var had = _stage.ArrivedOf(man.Id) is { } own ? (own.Hp, own.HpMax) : _stage.HealthOf(man.Id) is { } known ? (known.Left, known.Most) : ((int, int)?)null;
                _hud.CutHurt(new HudHurt(man.Figure.HeadTop, damage, down ? ExchangeResult.Down : ExchangeResult.Hit, _stage.IsOurs(man.Id)) { Before = had?.Item1, Most = had?.Item2, From = at });
                if (down) Falls(man, at, null, Mathf.Clamp(1.15f - far / Mathf.Max(radius, 1), 0.2f, 1));
                else Hurts(man, at, null, damage);
            });
        }
    }

    /// <summary>For a film: he falls here and now, in the picture only.</summary>
    internal void Stage(Actor man, Vector3 from, Vector3? at, float blast = 0) => Falls(man, from, at, blast);

    /// <summary>The same for a stroke with the knife.</summary>
    internal void Stage(Knifed stroke) { if (CutTo(stroke)) Hold(0.4, () => Knife(stroke)); else Knife(stroke); }

    /// <summary>Any event, played as if it came from the battle, cut and all.</summary>
    internal void Stage(BattleEvent e) => _waiting.Insert(0, e);

    private void Hurts(Actor man, Vector3 from, Vector3? at, int damage)
    {
        man.Figure.Hit(from, at, damage);
        _effects.HitStop(false);
        Ear?.PlayAt(Cue.Hurt, man.Chest);
    }

    /// <summary>He goes down before our eyes. What of him meets the ground is heard as it does; whoever is hit in the head says nothing any more.</summary>
    /// <param name="quietly">He makes no sound, and whoever does it lets him down.</param>
    /// <summary>Who was seen to go down and when, and whose body has met the ground.</summary>
    private readonly Dictionary<int, ulong> _fell = new();
    private readonly HashSet<int> _lies = new();

    /// <summary>He is down and the picture has shown it: the body lies, or nobody saw him fall.</summary>
    public bool Lies(int soldier) => !_fell.TryGetValue(soldier, out var since) || _lies.Contains(soldier) || Time.GetTicksMsec() - since > 1500;

    /// <summary>Somebody is on his way to the ground: what shows who is left has to look again.</summary>
    public bool Falling => _fell.Keys.Any(id => !Lies(id));

    private void Falls(Actor man, Vector3 from, Vector3? at, float blast, bool quietly = false)
    {
        _fell[man.Id] = Time.GetTicksMsec();
        _effects.HitStop(true);
        if (quietly)
        {
            Ear?.PlayAt(Cue.LaidDown, man.Chest);
            _cast.Drop(man, from, false, at, blast);
            return;
        }
        if (at is not { } place || place.Y - man.Feet.Y < (man.Crouched ? 0.98f : 1.5f)) Ear?.PlayAt(Cue.HurtLast, man.Chest);
        _cast.Drop(man, from, false, at, blast);
        if (man.Figure is SoldierFigure figure) figure.Lands = (part, where, speed) =>
        {
            if (part == Part.Trunk) _lies.Add(man.Id);
            Ear?.Land(part, Under(where), where, speed);
        };
        else Ear?.Fall(Part.Knees, Under(man.Feet), man.Feet);
    }
}
