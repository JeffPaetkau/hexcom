using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

// Shots and grenades: how they stand, and what comes of them.
public sealed partial class Battle
{
    /// <summary>How hurt each was when the other side last had him in view, for reckoning what is left of him.</summary>
    private readonly int[] _damageSeen;

    /// <summary>Somebody of the other side has him in view, and sees what state he is in, whoever did it and whenever.</summary>
    private void SeeHowHurt(Soldier soldier) => _damageSeen[soldier.Id] = soldier.Stats.HitPoints - soldier.HitPoints;

    /// <summary>What is left of him as far as the other side knows: a fresh man until he has been seen to be hurt.</summary>
    internal int HealthSeen(Soldier soldier) => Math.Max(1, soldier.Stats.HitPoints - _damageSeen[soldier.Id]);

    // ---- how a shot stands ----

    /// <summary>
    /// A shot from anywhere at anywhere over the ground as it is, or as a side knows it: the sums alone, with no question of whether he may. Whoever
    /// takes aim is awake and turns to his man, so he leans if that is any use to him.
    /// </summary>
    /// <param name="goes">How the other goes, if he is on the move.</param>
    /// <param name="targetLeans">The other would put his head out to look back.</param>
    /// <param name="with">The weapon, if not the one in his hands.</param>
    /// <param name="off">How far off his guard the other is, as far as whoever asks can tell.</param>
    internal ShotPlan Shot(Field field, Soldier shooter, Where from, Stance stance, Soldier target, Where at, Stance targetStance, FireMode mode, double aim = 1, Gait? goes = null, bool targetLeans = false, Firearm? with = null, OffGuard off = OffGuard.No)
    {
        var look = field.LookAt(from, stance, at, targetStance, eyeLeans: true, targetLeans);
        var weapon = with ?? shooter.Weapon;
        var metres = Metres(from, at);
        var exposure = look.For(weapon.Family);
        var cover = CoverOf(field, from, at, look, off, out var side);
        var aiming = new Aiming(weapon, mode, metres, shooter.Stats.Aim)
        {
            Cover = cover, Crouching = targetStance == Stance.Crouching, FromAbove = FromAbove(field, from, at), Goes = goes, Smoke = look.Haze, Held = aim - 1,
            Fired = FiredBy(shooter),
        };
        var line = exposure > 0 && metres <= weapon.Range;

        // What is hidden and can still be hit is behind something light: a round comes through that with half its damage.
        var rounds = weapon.Magazine > 0 ? Math.Min(mode.Rounds, shooter.LoadedIn(weapon)) : mode.Rounds;
        if (look.Glass) rounds--;
        var eye = field.EyeOf(from, stance, look);
        var bodies = KnownBodies(shooter, target);
        var head = field.HeadOf(at, targetStance, look);
        var covering = exposure > 0 ? Covering(field, eye, field.Stand(at), targetStance, head, weapon.Family, bodies) : new();
        // The round for the glass has to get to the glass first.
        var before = look.Glass ? BeforeTheGlass(field, eye, head ?? Body.Chest(field.Stand(at), targetStance), weapon.Family, bodies)?.Who : null;
        var clear = before is not null ? 0 : Math.Max(0, 1 - covering.Values.Sum());
        var left = HealthSeen(target);
        var hits = AsItHits(weapon, mode, metres, off);
        var aim0 = head ?? Body.Chest(field.Stand(at), targetStance);
        var through = WhollyBehind(weapon, look) ? Landmarks.Behind(field, new Impact(Struck.Wall, aim0, field.Fly(eye, aim0, weapon.Family, stopsOnGlass: false).Through, false))[7..] : null;
        if (through is not null) hits = hits with { Damage = Math.Max(1, (int)Math.Round(hits.Damage * Rules.Shooting.ThroughLight)) };

        var glass = look.Glass ? 1 : 0;
        double Of(int round) => line ? Chance(aiming, round) : 0;
        var bare = Enumerable.Range(glass, Math.Max(0, rounds)).Select(Of).ToArray();
        var chances = clear >= 1 ? bare : bare.Select(c => c * clear).ToArray();
        // With nothing after the round for the pane it hits nobody, whatever it would have been worth.
        var wasted = look.Glass && chances.Length == 0;
        var first = wasted ? mode.Rounds : glass;
        var worse = line && !wasted ? Chance(aiming with { Fired = 0 }, first) - Of(first) : 0;
        var most = covering.Count > 0 ? covering.MaxBy(c => c.Value).Key : before;
        return new ShotPlan(shooter.Id, target.Id, mode, metres, exposure, chances.Length > 0 ? chances[0] : wasted ? 0 : Of(0) * clear, chances.Sum() * hits.Damage,
            Downs(hits, left, chances), look.Glass, chances, look.StoppedBy(weapon.Family)) 
        {
            How = line ? aiming : null, Terms = line ? Terms(aiming, first, most?.Name, 1 - clear) : Array.Empty<ChanceTerm>(), Behind = cover, BehindSide = side, Flanked = cover == Cover.None && off != OffGuard.Unsuspecting,
            Covered = 1 - clear, Risks = Risks(field, shooter, eye, head ?? Body.Chest(field.Stand(at), targetStance), metres, weapon.Family, bare, covering, bodies, before),
            LeansTo = look.Leaning ? eye : null, AtLeaning = look.AtLeaning,
            Weapon = weapon, Damage = hits.Damage, Through = through is null ? null : "through " + through, Unsuspecting = Deadly(weapon, mode, metres, off),
            Earlier = FiredBy(shooter), WorseBy = worse, Worse = WorseFor(FiredBy(shooter), worse),
        };
    }

    /// <summary>
    /// Nothing of him shows, and a round gets at him only through what hides him. That takes half its force. Of somebody who shows at all the round strikes what shows, and his
    /// cover has had its points already: to halve it as well was a second price for the same crate, and one nobody was told of.
    /// </summary>
    private static bool WhollyBehind(Firearm weapon, Look look) => weapon.Family == WeaponFamily.Kinetic && look.Rounds > 0 && look.Eyes <= 0.02 * look.Rounds;

    /// <summary>How many times each has fired, or thrown something that hurts, since the turn began, his own or anybody's.</summary>
    private readonly Dictionary<int, int> _fired = new();

    internal int FiredBy(Soldier soldier) => _fired.GetValueOrDefault(soldier.Id);

    /// <summary>The chance that a burst takes a man's last points, with the luck of each hit's damage counted.</summary>
    private static double Downs(Firearm weapon, int left, IReadOnlyList<double> chances)
    {
        double least = weapon.Damage * (1 - weapon.Spread), most = weapon.Damage * (1 + weapon.Spread);
        if (chances.Count * Math.Round(most) < left) return 0;

        // The chance of having done each amount so far, all that is enough counted together at the end.
        var done = new double[left + 1];
        done[0] = 1;
        foreach (var chance in chances)
        {
            var next = new double[left + 1];
            for (var had = 0; had <= left; had++)
            {
                if (done[had] == 0) continue;
                next[had] += done[had] * (1 - chance);
                for (var dealt = (int)Math.Round(least); dealt <= (int)Math.Round(most); dealt++)
                    next[Math.Min(left, had + dealt)] += done[had] * chance * Share(dealt);
            }

            done = next;
        }

        return done[left];

        double Share(int dealt)
            => most - least < 1e-9 ? 1 : Math.Max(0, Math.Min(most, dealt + 0.5) - Math.Max(least, dealt - 0.5)) / (most - least);
    }

    /// <summary>Why the weapon itself will not fire, in the player's words.</summary>
    private static string? WeaponRefusal(Soldier shooter, FireMode mode, Firearm? with = null)
    {
        var weapon = with ?? shooter.Weapon;
        if (weapon.Magazine > 0 && shooter.LoadedIn(weapon) <= 0) return "Magazine empty";
        if (weapon.HeatLimit > 0 && shooter.Heat + weapon.HeatPerRound * mode.Rounds > weapon.HeatLimit) return "Too hot, let it cool";
        if (shooter.Ran && mode.Careful) return "No aimed shot after a run";
        return null;
    }

    internal bool CanPayFor(Soldier s, Firearm weapon, FireMode mode)
        => WeaponRefusal(s, mode, weapon) is null && s.Stats.Costs.Shot(mode.Ap) + Drawing(s, weapon == s.Sidearm) <= s.Ap;

    /// <summary>The share of the way along a line at which it passes within a distance of somebody, or null.</summary>
    private double? Passes(Spot a, Spot b, Soldier soldier, double within)
    {
        var feet = Field.Stand(soldier.Where);
        double dx = b.X - a.X, dz = b.Z - a.Z, length2 = dx * dx + dz * dz;
        if (length2 < 1e-9) return null;
        var t = ((feet.X - a.X) * dx + (feet.Z - a.Z) * dz) / length2;
        if (t <= 0 || t > 1) return null;
        var on = a.Towards(b, t);
        return on.Plan.DistanceTo(feet.Plan) <= within && on.Y > feet.Y && on.Y < feet.Y + Body.Height(soldier.Stance) + within ? t : null;
    }

    // ---- firing ----

    /// <summary>How each shot stands as it leaves the barrel, for tests of what was promised.</summary>
    internal event Action<Soldier, ShotPlan>? Fires;

    /// <summary>Fire: every round of the mode is rolled, flies somewhere and is told of; then everybody who saw or heard it knows.</summary>
    private void Shoot(Soldier shooter, Soldier target, FireMode mode, int at, double aim = 1, Gait? goes = null)
    {
        var weapon = shooter.Weapon;
        var feet = Field.Stand(shooter.Where);
        var facing = Bearing.Of(shooter.Where, target.Where) ?? shooter.Facing;
        if (Bearing.Apart(facing, shooter.Facing) > 1) Note(new Turned(shooter.Id, shooter.Facing, facing, 2), Audience(shooter), at);
        shooter.Facing = facing;
        var (fx, fz) = Bearing.Vector(facing);

        // Everything starts from where his head and his weapon are, and that may be round the corner.
        var targetLeans = Leans(target);
        var aimed = Field.LookAt(shooter.Where, shooter.Stance, target.Where, target.Stance, eyeLeans: true, targetLeans);
        var eye = Field.EyeOf(shooter.Where, shooter.Stance, aimed);
        var head = Field.HeadOf(target.Where, target.Stance, aimed);
        var muzzle = new Spot(eye.X + 0.5 * fx, eye.Y - Body.EyeHeight(shooter.Stance) + Body.MuzzleHeight(shooter.Stance), eye.Z + 0.5 * fz);

        if (!weapon.Silenced) _firstShot ??= Round;
        if (Turn != shooter.Side && shooter.Side == Side.Hostile && InViewOf(Side.Player, shooter)) _seenToFireBack.Add(shooter.Id);
        var off = OffHisGuard(target, shooter);
        var suppressed = 0;
        for (var round = 1; round <= mode.Rounds; round++)
        {
            if (weapon.Magazine > 0 && shooter.Loaded <= 0) break;
            if (!target.InPlay) break;
            if (weapon.Magazine > 0) shooter.Loaded--;
            shooter.Heat += weapon.HeatPerRound;
            shooter.Record.Shots++;

            var stands = Field.Stand(target.Where);
            var parts = Field.OpenParts(eye, stands, target.Stance, weapon.Family, head);
            if (parts.Any(p => p.Force >= 1)) parts.RemoveAll(p => p.Force < 1);
            var plan = Shot(Field, shooter, shooter.Where, shooter.Stance, target, target.Where, target.Stance, mode, aim, goes, targetLeans, off: off);
            var chest = head ?? Body.Chest(stands, target.Stance);

            if (round == 1) Fires?.Invoke(shooter, plan);
            if (plan.BreaksGlass && Field.Fly(eye, parts.Count > 0 ? parts[0].At : chest, weapon.Family, stopsOnGlass: true) is { Struck: Struck.Glass } pane)
            {
                if (BeforeTheGlass(Field, eye, parts.Count > 0 ? parts[0].At : chest, weapon.Family, InPlay.Where(o => o != shooter && o != target)) is { } stopper)
                {
                    Land(stopper.At, Struck.Soldier, stopper.Who, null, Math.Max(1, (int)Math.Round((double)weapon.Damage)));
                    continue;
                }

                Land(pane.At, Struck.Glass, null, pane.Id, 0);
                continue;
            }

            if (parts.Count > 0 && _dice.NextDouble() < (plan.How is { } how ? Chance(how, round - 1) : 0))
            {
                var part = Pick(parts);
                var luck = 1 + weapon.Spread * (2 * _dice.NextDouble() - 1);
                if (Between(eye, part.At, InPlay.Where(o => o != shooter && o != target)) is { } first)
                {
                    // It was well aimed, but somebody stands there.
                    Land(eye.Towards(part.At, first.At), Struck.Soldier, first.Who, null, Math.Max(1, (int)Math.Round(weapon.Damage * luck)));
                    suppressed += Rules.Shooting.Suppression;
                    continue;
                }

                Land(part.At, Struck.Soldier, target, null, plan.Of(luck));
                continue;
            }

            // It goes past him by a little more than he is wide, and on until something stops it.
            var side = (_dice.NextDouble() < 0.5 ? -1 : 1) * (0.4 + _dice.NextDouble() * (0.6 + plan.Range / 40));
            var up = -0.5 + _dice.NextDouble() * 1.4;
            var past = eye.Towards(new Spot(chest.X - side * fz, chest.Y + up, chest.Z + side * fx), 1 + 60 / Math.Max(1, plan.Range));
            var impact = Field.Fly(eye, past, weapon.Family, stopsOnGlass: true);
            var reach = eye.DistanceTo(impact.At) / Math.Max(1e-6, eye.DistanceTo(past));

            Soldier? unlucky = null;
            var nearest = reach;
            foreach (var other in InPlay)
            {
                if (other == shooter || other == target) continue;
                if (Endangers(eye, past, shooter, other, out var surely) is { } t && t < nearest && (surely || _dice.NextDouble() < Rules.Shooting.Stray)) (unlucky, nearest) = (other, t);
            }

            if (unlucky is not null)
                Land(eye.Towards(past, nearest), Struck.Soldier, unlucky, null, Math.Max(1, (int)Math.Round(weapon.Damage * (impact.Weakened ? Rules.Shooting.ThroughLight : 1))));
            else Land(impact.At, impact.Struck, null, impact.Id, 0);
            suppressed += Rules.Shooting.Suppression;

            void Land(Spot end, Struck struck, Soldier? hit, string? id, int damage)
            {
                // Each side is told who was struck only if it can see him: a stray may find somebody nobody knew was there.
                Side own = shooter.Side, blind = own.Other();
                var seers = Audience(shooter);

                // To those who do not know there was anybody there it goes on as if there had not been: a round that ended in the air would say so.
                var on = hit is null ? default : Field.Fly(eye, eye.Towards(end, 1 + 60 / Math.Max(1, eye.DistanceTo(end))), weapon.Family, stopsOnGlass: true);
                var shot = Told(own);
                if (Seen(own) == Seen(blind)) Note(shot, seers, at);
                else
                {
                    Note(shot, own.Flag(), at);
                    if (seers.Includes(blind)) Note(Told(blind), blind.Flag(), at);
                }

                ShotFired Told(Side side)
                    => new(shooter.Id, target.Id, weapon.Family, weapon.Name, mode.Name, round, mode.Rounds, muzzle, EndFor(side), As(side), Seen(side), Unseen(side) ? null : id) { Leaning = aimed.Leaning };

                bool Unseen(Side side) => hit is not null && Seen(side) is null;

                Spot EndFor(Side side) => Unseen(side) ? on.At : end;

                int? Seen(Side side) => hit is not null && Audience(hit).Includes(side) ? hit.Id : null;

                // The pane it would have come to is whole, so of that nothing is said.
                Struck As(Side side) => !Unseen(side) ? struck : on.Struck == Struck.Glass ? Struck.Nothing : on.Struck;

                // Only by what this side knows itself: told whenever somebody was hit, a far one would say that somebody was.
                var stopped = EndFor(blind);
                if (!seers.Includes(blind) && (Seen(blind) is not null || Opponents(shooter).Any(o => Metres(o.Where, Hex.At(stopped.X, stopped.Z)) < (weapon.Silenced ? 4 : 12))))
                {
                    Note(new ShotGlimpsed(weapon.Family, ShotGlimpsed.Somewhere(muzzle, stopped), stopped, As(blind), Seen(blind))
                        { Face = As(blind) == Struck.Wall ? Faces(Unseen(blind) ? on.Id : id, muzzle.Plan) : null }, blind.Flag(), at);
                }

                if (struck == Struck.Glass && id is not null) Alter(shooter, id, true, forced: false, at);
                if (hit is not null)
                {
                    shooter.Record.Hits += hit.Side == shooter.Side ? 0 : 1;
                    var quietly = weapon.Silenced && hit == target && off != OffGuard.No && damage >= hit.HitPoints;
                    var seen = quietly ? Audience(hit) : Sides.None;
                    Injure(hit, damage, shooter, at, quietly);
                    if (quietly)
                    {
                        Thud(hit, shooter, hit.Hex, NoiseKind.Fall, Rules.Quiet.Fall);
                        HearHimFall(hit, shooter, seen, at);
                    }
                }
            }
        }

        if (suppressed > 0 && target.InPlay && target.Bank > 0)
        {
            var lost = Math.Min(target.Bank, suppressed);
            target.Bank -= lost;
            Note(new Suppressed(target.Id, lost), Audience(target), at);
        }

        _fired[shooter.Id] = _fired.GetValueOrDefault(shooter.Id) + 1;
        _firedAt[(shooter.Id, target.Id)] = Round;
        GiveAway(shooter, target, weapon);
    }

    /// <summary>The way a wall or a shut door faces, on the side of a point.</summary>
    private double? Faces(string? id, Sites.Point side)
    {
        if (id is null) return null;
        var (a, b) = Field.Site.Walls.FirstOrDefault(w => w.Id == id) is { } wall ? (wall.A, wall.B) : Field.Site.Doors.FirstOrDefault(d => d.Id == id) is { } door ? (door.A, door.B) : default;
        if (Bearing.Of(a, b) is not { } along) return null;
        var (x, z) = Bearing.Vector(along + 90);
        return Bearing.Wrap(along + ((side.X - a.X) * x + (side.Z - a.Z) * z >= 0 ? 90 : -90));
    }

    private (Spot At, double Share, double Force) Pick(List<(Spot At, double Share, double Force)> parts)
    {
        var roll = _dice.NextDouble() * parts.Sum(p => p.Share);
        foreach (var part in parts)
            if ((roll -= part.Share) <= 0) return part;
        return parts[^1];
    }

    /// <summary>Somebody is hurt with no shot and no sound, for the tests: what do the others know of it?</summary>
    internal void Strike(Soldier victim, int damage) => Injure(victim, damage, null, Clock);

    /// <param name="quietly">He makes no sound: only for somebody whom it puts down.</param>
    private void Injure(Soldier victim, int damage, Soldier? by, int at, bool quietly = false)
    {
        // Asked before it does him any harm: he may be the only one who sees who it is.
        var knows = by is null ? Sides.Both : Audience(by);
        var dealt = Math.Min(damage, victim.HitPoints);
        victim.HitPoints -= dealt;
        victim.Record.DamageTaken += dealt;
        var audience = Audience(victim);
        if (audience == Sides.Both) SeeHowHurt(victim);
        Tell(who => new Hurt(victim.Id, dealt, victim.HitPoints, who) { Quietly = quietly }, by, audience, knows, at);
        CutShort(victim, at);
        if (!quietly) CryOut(victim, at);
        if (by is not null && by.Side != victim.Side) by.Record.DamageDone += dealt;
        if (victim.Down) GoDown(victim, by, audience, at, quietly, knows);
    }

    /// <summary>Whoever does not see who did it is not told: then it is two events, one for each side.</summary>
    private void Tell(Func<int?, BattleEvent> said, Soldier? by, Sides audience, Sides knows, int at)
    {
        if ((audience & knows) != Sides.None) Note(said(by?.Id), audience & knows, at);
        if ((audience & ~knows) != Sides.None) Note(said(null), audience & ~knows, at);
    }

    /// <param name="knows">Who saw whoever did it, before it was done; asked now if nobody says.</param>
    private void GoDown(Soldier victim, Soldier? by, Sides audience, int at, bool quietly = false, Sides? knows = null)
    {
        knows ??= by is null ? Sides.Both : Audience(by);
        CutShort(victim, at);
        if (quietly) _fellQuietly.Add(victim.Id);
        if (by is not null && by.Side != victim.Side) by.Record.Downed++;
        victim.Bank = victim.Ap = 0;
        victim.Held = null;
        Tell(who => new WentDown(victim.Id, who) { OutCold = victim.OutCold, Quietly = quietly }, by, audience, knows.Value, at);
        _downedBy[victim.Id] = (by?.Id, at);
        MissAFriend(victim);
        foreach (var side in new[] { Side.Player, Side.Hostile })
            if (audience.Includes(side)) _fallKnown.Add((side, victim.Id));

        foreach (var other in _everyone)
            if (other.Side != victim.Side) _tracks[victim.Id, other.Id].InView = _tracks[other.Id, victim.Id].InView = false;
        DropCore(victim, at);
    }

    /// <summary>What a shot tells everybody: the bang, the flash or the beam, and being on the wrong end of it.</summary>
    private void GiveAway(Soldier shooter, Soldier target, Firearm weapon)
    {
        Sound(shooter, shooter.Where, weapon.Silenced ? NoiseKind.Muffled : weapon.Family == WeaponFamily.Kinetic ? NoiseKind.Shot : NoiseKind.Beam, weapon.Loudness, shot: true);

        Spot from = Field.EyeOf(shooter.Where, shooter.Stance, LookBetween(shooter, target)), to = Body.Chest(Field.Stand(target.Where), target.Stance);
        foreach (var watcher in Opponents(shooter))
        {
            var track = Of(watcher, shooter);
            var attention = Attention(watcher, shooter.Where);
            var seen = LookBetween(watcher, shooter).Eyes >= Rules.Noticing.LeastExposure;
            if (seen && weapon.Flash > 0 && attention > Rules.Noticing.RearShare)
                Raise(track, track.Certainty + 100 * weapon.Flash * attention, LearnedBy.Flash, shooter.Hex, 0);
            else if (weapon.Family == WeaponFamily.Energy && track.Certainty < Rules.Noticing.Alerted && SeesBeam(watcher, from, to))
                Raise(track, Math.Max(track.Certainty, Rules.Noise.ShotCertainty), LearnedBy.Flash, Smear(shooter.Hex, 2), 2);

            if (watcher == target)
            {
                _shotAtNow.Add(target.Id);
                Shake(target);
                var blur = weapon.Family == WeaponFamily.Energy || seen ? 0 : 3;
                Raise(track, Math.Max(track.Certainty, Rules.Noticing.Alerted), LearnedBy.BeingShot, Smear(shooter.Hex, blur), blur);
            }

            Settle(track);
        }

        foreach (var own in new[] { shooter, target }) Rouse(own, Alertness.Combat);
        SettleAll(shooter);
    }

    private bool SeesBeam(Soldier watcher, Spot from, Spot to)
    {
        var eye = Body.Eye(Field.Stand(watcher.Where), watcher.Stance);
        for (var share = 0.15; share < 1; share += 0.2)
        {
            var on = from.Towards(to, share);
            if (Bearing.Of(eye.Plan, on.Plan) is { } bearing && Bearing.Apart(bearing, watcher.Facing) > Rules.Noticing.SideArc / 2) continue;
            if (EyesToward(watcher, on.Plan.Hex()).Any(at => Field.Sees(at, on))) return true;
        }

        return false;
    }

    // ---- grenades ----

    internal double BlastDamage(Field field, Where centre, Soldier victim, Where at, Stance stance)
    {
        var g = Rules.Grenades;
        var metres = Metres(centre, at);
        if (metres > g.Radius) return 0;
        var burst = field.Stand(centre);
        var open = 1.0;
        if (metres >= 0.7)
        {
            // By the side of his hex towards it, as with a shot, if the splinters get at anything of him. A thin door that is shut only takes the edge off them.
            if (!field.Splinters(burst with { Y = burst.Y + 0.4 }, field.Stand(at), stance, out var door)) return 0;
            open = door ? Rules.Shooting.ThroughLight : field.CoverAgainst(at.Hex, burst.Plan, out _) switch { Cover.Full => Rules.Shooting.BlastBehindFull, Cover.Half => Rules.Shooting.BlastBehindHalf, _ => 1 };
        }

        return open * (g.Damage + (g.EdgeDamage - g.Damage) * metres / g.Radius);
    }

    /// <summary>Where a grenade that would come down in a hex ends up. Scattered behind a wall, or thrown at a door he thought was open, it falls short of what it hit.</summary>
    private static (Hex At, bool FallsShort) Lands(Field field, ThrowPlan arc, Hex aimed, Hex at)
    {
        if (!field.CanStand(at)) at = aimed;
        var from = arc.From;
        if (Stops(field, from, at, arc.Peak) is not { } wall) return (at, false);
        return (field.Nearest(wall.Towards(from, Math.Min(1, 0.5 / Math.Max(0.5, wall.DistanceTo(from)))).Plan) ?? aimed, true);
    }

    /// <summary>Everywhere a throw may burst, on the ground as a side knows it, and how likely each is.</summary>
    private List<BlastLanding> Landings(Field field, double metres, ThrowPlan arc, Hex aimed)
    {
        // The scatter is even over a disc, so points spread evenly over the same disc stand for it.
        const int points = 60;
        var scatter = metres * Rules.Grenades.Scatter;
        var (x, z) = aimed.Centre;
        var hexes = scatter < LeastBlur ? new[] { aimed } : Enumerable.Range(0, points).Select(i =>
        {
            double r = scatter * Math.Sqrt((i + 0.5) / points), a = i * Math.PI * (3 - Math.Sqrt(5));
            return Hex.At(x + r * Math.Cos(a), z + r * Math.Sin(a));
        });
        var all = hexes.ToList();
        return all.GroupBy(h => h).Select(g => (Lands: Lands(field, arc, aimed, g.Key), Share: (double)g.Count() / all.Count))
            .GroupBy(l => l.Lands).Select(g => new BlastLanding(g.Key.At, g.Sum(l => l.Share), g.Key.FallsShort)).OrderByDescending(l => l.Chance).ToList();
    }

    /// <summary>What he has in his hand leaves it, by the throw he planned over the ground as he knows it, and comes down on the ground as it is.</summary>
    private Hex Fling(Soldier thrower, Hex aimed, GrenadeKind kind, int at, double? peak = null)
    {
        var arc = ThrowAt(FieldOf(thrower.Side), thrower.Where, thrower.Stance, aimed, peak) ?? new ThrowPlan(Body.Eye(Field.Stand(thrower.Where), Stance.Standing), Rules.Grenades.Peaks[0], false);
        var landed = Lands(Field, arc, aimed, Smear(aimed, Metres(thrower.Where, aimed) * Rules.Grenades.Scatter)).At;
        // Where he meant it to go, and not where it bounced to: that may be behind him.
        thrower.Facing = Bearing.Of(thrower.Where, aimed) ?? thrower.Facing;
        // It is in the air for the last of the time, and no longer than there is since the last thing that is told already.
        var leaves = Math.Min(at, Math.Max(at - 10, _log.Count > 0 ? _log[^1].At : 0));
        Note(new GrenadeThrown(thrower.Id, arc.From, Field.Stand(landed), arc.Peak, Math.Max(1, at - leaves), kind) { Leaning = arc.Leans }, Audience(thrower), leaves);
        return landed;
    }

    private void Burst(Soldier thrower, Hex landed, int at)
    {
        _fired[thrower.Id] = _fired.GetValueOrDefault(thrower.Id) + 1;
        var to = Field.Stand(landed);
        Note(new GrenadeBurst(to, Rules.Grenades.Radius), Sides.Both, at);
        _firstShot ??= Round;

        foreach (var victim in InPlay.ToList())
        {
            var damage = (int)Math.Round(BlastDamage(Field, landed, victim, victim.Where, victim.Stance));
            if (damage > 0) Injure(victim, damage, thrower, at);
        }

        Sound(thrower, landed, NoiseKind.Blast, Rules.Noise.Blast, shot: true);

        // Guards who had no idea of anybody go and look where it burst, as at a door found open.
        if (thrower.Side == Side.Player && ContactOf(Side.Hostile, thrower) is null)
            foreach (var guard in Opponents(thrower).Where(o => Earshot(o, landed) <= Rules.Noise.ShotNear).ToList()) Think(guard, thrower, Rules.Noticing.SignWorth, landed, 3, LearnedBy.Sign);
        SettleAll(thrower);
    }
}
