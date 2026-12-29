using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

// Who knows what about whom: looking, listening, telling and forgetting.
public sealed partial class Battle
{
    /// <summary>What one soldier holds about one opponent, as it changes.</summary>
    private sealed class Track
    {
        public Track(int observer, int subject) => (Observer, Subject) = (observer, subject);

        public readonly int Observer, Subject;
        public double Certainty;
        public Hex Place;
        public double Blur;
        public Stance Stance;
        public bool StanceKnown;
        public double? Heading;

        /// <summary>He was awake when last seen: the kind who puts his head round a corner. It counts only with a heading.</summary>
        public bool Leans;
        public LearnedBy How;

        /// <summary>What came between when he was lost.</summary>
        public string? Lost;
        public int Confirmed;

        /// <summary>The same by the clock, to tell which of two sightings in one round is the later.</summary>
        public int At;
        public bool InView;
        public bool Identified;

        /// <summary>He has been startled by this one, and will not be again until he has half forgotten him.</summary>
        public bool Startled;

        /// <summary>He had no idea of this one when the turn began.</summary>
        public bool New = true;

        /// <summary>He has passed this one on.</summary>
        public bool Reported;

        /// <summary>Something confirmed it since the observer's last turn ended.</summary>
        public bool Fresh;

        // What was last said about it in the log.
        public Rung ShownRung;
        public Hex ShownPlace;
        public bool ShownInView;
    }

    private readonly Track[,] _tracks;
    private readonly HashSet<(int Observer, int Body)> _bodiesFound = new();
    private readonly Dictionary<int, int?> _downedBy = new();

    /// <summary>What each side last read of each opponent's mind, and in which round.</summary>
    private readonly Dictionary<(Side Reader, int Subject), (MindReading Mind, int Round)> _lastRead = new();

    /// <summary>Those who have just been startled, and by whom: the running action turns them into offers.</summary>
    private readonly List<(int Observer, int Subject)> _startled = new();

    private Track Of(Soldier observer, Soldier subject) => _tracks[observer.Id, subject.Id];

    private bool InViewOf(Side side, Soldier subject)
    {
        foreach (var o in _everyone)
            if (o.Side == side && o.InPlay && _tracks[o.Id, subject.Id].InView) return true;
        return false;
    }

    private double Metres(Where a, Where b) => Field.Stand(a).DistanceTo(Field.Stand(b));

    private double Attention(Soldier observer, Where place) => Attention(observer.Where, observer.Facing, place, observer.Alertness);

    private double Attention(Where from, double facing, Where place, Alertness awake)
        => Bearing.Of(from, place) is { } bearing ? Rules.Noticing.Attention(Bearing.Apart(facing, bearing), Metres(from, place), awake) : 1;

    // ---- looking ----

    /// <summary>One soldier looks at one opponent for a while.</summary>
    private void Look(Soldier observer, Soldier subject, double ticks, bool moving, bool runs = false, Gait? pace = null)
    {
        var track = Of(observer, subject);
        var exposure = LookBetween(observer, subject).Eyes;
        if (exposure >= Rules.Noticing.LeastExposure)
        {
            var attention = Attention(observer, subject.Where);
            var gain = Rules.Noticing.Worth(ticks, exposure, Metres(observer.Where, subject.Where), attention,
                pace is { } goes ? Rules.Noticing.Of(goes) : Rules.Noticing.Of(subject.Stance, moving), observer.Alertness, observer.Stats.Perception);
            if (observer.Held is { } arc && arc.Covers(Bearing.Of(observer.Where, subject.Where) ?? arc.Bearing)) gain *= Rules.Noticing.HeldArc;
            if (observer.Coughs) gain *= Rules.Quiet.CoughingEyes;
            if (runs && attention < 1) gain *= Rules.Paces.SidesWhileRunning;
            if (LooksOutOfLight(observer.Where, subject.Where, Metres(observer.Where, subject.Where))) gain *= Rules.Noticing.LitRoom;
            if (gain > 0.01)
            {
                var to = observer.Dozing && track.New ? Believed(track.Certainty, gain, Metres(observer.Where, subject.Where), attention) : Rules.Noticing.Sum(track.Certainty, gain, attention, observer.Alertness);

                var stirs = Rules.Noticing.OnlyStirs(attention, observer.Alertness);
                if (!stirs && Math.Max(to, track.Certainty) >= Rules.Noticing.Searching)
                {
                    Raise(track, to, LearnedBy.Sight, subject.Hex, 0);
                    MakeOut(track, subject);
                }

                // That something moves behind him is no news of a man he knows to be about.
                else if (!stirs || track.Certainty < Rules.Noticing.Searching)
                {
                    var (place, blur) = Glimpse(observer, subject);
                    Raise(track, to, LearnedBy.Sight, place, blur);
                    (track.Stance, track.StanceKnown, track.Heading, track.Leans) = (Stance.Standing, false, null, false);
                }
            }
        }

        Settle(track);
        LookOver(observer, subject, ticks);
    }

    /// <summary>He is seen well enough to tell who he is, how he holds himself and which way he looks.</summary>
    private static void MakeOut(Track track, Soldier subject)
    {
        (track.Stance, track.StanceKnown, track.Heading) = (subject.Stance, true, subject.Facing);
        track.Leans = subject.Alertness >= Alertness.Alert;
        track.Identified = true;
    }

    /// <summary>Dice of their own for where a glimpse seemed to be.</summary>
    private readonly Random _glimpses;

    /// <summary>Where each side has the thing that moved, and how far out that may be.</summary>
    private readonly Dictionary<(Side Side, int Subject), (Hex Place, double Blur)> _glimpsed = new();

    /// <summary>
    /// Something moved, about there. The place is drawn once for the whole side and stands for as long as it is still true, whoever looks again and
    /// however often: many looks at a man who has not moved tell no more than one. Only when he is no longer as near it as was said is another drawn.
    /// </summary>
    private (Hex Place, double Blur) Glimpse(Soldier observer, Soldier subject)
    {
        var key = (observer.Side, subject.Id);
        if (_glimpsed.TryGetValue(key, out var held) && MayBe(held.Place, held.Blur)) return held;

        var blur = Rules.Noticing.GlimpseBlur(Metres(observer.Where, subject.Where));
        var places = new List<Hex>();
        for (var q = -3; q <= 3; q++)
        for (var r = -3; r <= 3; r++)
            if (new Hex(subject.Hex.Q + q, subject.Hex.R + r) is var hex && Field.CanStand(hex) && MayBe(hex, blur)) places.Add(hex);
        return _glimpsed[key] = (places.Count > 0 ? places[_glimpses.Next(places.Count)] : subject.Hex, blur);

        // Whether it was at a window or up on a tower is plain even so.
        bool MayBe(Hex hex, double within) => Metres(hex, subject.Where) <= within && Field.BuildingAt(hex) == Field.BuildingAt(subject.Hex) && Field.OnDeck(hex) == Field.OnDeck(subject.Hex);
    }

    /// <summary>How sure a look makes somebody relaxed of a man he had no idea of: not sure enough to act on this turn, unless it is right in front of him.</summary>
    private double Believed(double before, double gain, double metres, double attention)
        => metres < Rules.Noticing.UnmissableMetres && attention >= 1 ? before + gain : Math.Max(before, Math.Min(before + gain, Rules.Noticing.Alerted - 1));

    /// <summary>Whether somebody would be looking from a lit room into the night, where he sees little beyond his own window.</summary>
    private bool LooksOutOfLight(Where from, Where to, double metres)
        => metres > Rules.Noticing.LitRoomMetres && !_powerCut && Field.BuildingAt(from.Hex) is { } room && Field.BuildingAt(to.Hex) != room && Field.LitIndoors(from.Hex);

    /// <summary>
    /// "By the shed, left of the lamp." On his own turn, at its start and after each thing he does, he makes out at once whoever a mate has in view at
    /// that moment, if he is awake to it, has the place before him or to his side, and has a fair view of the man. It is his own eyes that find him: without a
    /// line, or with his back turned, he has no more than he was told, and nobody is made out from old news or a guess.
    /// </summary>
    private void PickOut(Soldier s)
    {
        foreach (var o in Opponents(s).ToList())
        {
            var track = Of(s, o);
            var attention = Attention(s, o.Where);
            if (track.InView || attention <= Rules.Noticing.RearShare || attention < 1 && LookBetween(s, o).Eyes < Rules.Noticing.PointedOutExposure || !PointedOut(s, o, Field, s.Where, s.Stance, o.Where, o.Stance, Leans(o, s.Where), s.Alertness)) continue;
            Raise(track, Rules.Noticing.Alerted, LearnedBy.Sight, o.Hex, 0);
            Settle(track);
        }
    }

    /// <summary>Whether he would make somebody out at once from there, once he faced him, because a mate can tell him where to look.</summary>
    private bool PointedOut(Soldier s, Soldier o, Field field, Where from, Stance stance, Where at, Stance his, bool leans, Alertness awake)
        => awake >= Alertness.Alert && Metres(from, at) <= Rules.Noticing.PointedOutMetres && !LooksOutOfLight(from, at, Metres(from, at))
           && field.Exposure(from, stance, at, his, eyeLeans: true, leans) >= Rules.Noticing.PointedOutExposure && Friends(s).Any(f => Of(f, o).InView && !KeepsSilent(f));

    /// <summary>At the start of every turn: who is half asleep, and of whom nobody has any idea.</summary>
    private void MarkTheUnaware()
    {
        foreach (var s in _everyone) (s.Dozing, s.Unready) = (s.Alertness == Alertness.Relaxed, s.Alertness < Alertness.Alert);
        foreach (var track in _tracks)
            if (track is not null) track.New = track.Certainty < Rules.Noticing.Suspicious;
    }

    /// <summary>Everybody who could see a soldier takes a look at what he is doing, for as long as it takes, and he at them.</summary>
    private void Watch(Soldier doer, int ticks, bool moving, Gait? pace = null)
    {
        foreach (var other in Opponents(doer))
        {
            Look(other, doer, ticks, moving, pace: pace);
            Look(doer, other, ticks, moving: false, pace == Gait.Run);
        }

        // A place is looked over as well for somebody who has fallen there unseen as for somebody who has walked away.
        foreach (var fallen in FallenUnseen)
            if (fallen.Side != doer.Side) LookOver(doer, fallen, ticks);
        FindBodies(doer);
    }

    private void LookRound(Soldier soldier)
    {
        var ticks = Math.Max(Rules.Noticing.LeastLook, soldier.Ap);
        foreach (var other in _everyone)
        {
            // Those who have fallen or gone unseen fade like anybody else he has lost.
            if (other.Side == soldier.Side || other.Waiting) continue;
            var track = Of(soldier, other);
            if (other.InPlay) Look(soldier, other, ticks, moving: false);
            else LookOver(soldier, other, ticks);
            if (!track.Fresh && track.Certainty > 0)
            {
                track.Certainty = Math.Max(0, track.Certainty - Rules.Noticing.Fades);
                if (track.Certainty < Rules.Noticing.Searching) track.Startled = track.Reported = false;
            }

            track.Fresh = track.InView;
            Settle(track);
        }

        FindBodies(soldier);
    }

    private void FindBodies(Soldier observer)
    {
        SeeOpenings(observer);
        LookIntoRooms(observer);
        MissTheCore(observer);
        SeeSmoke(observer);
        SeeGas(observer);
        foreach (var (body, by) in _downedBy)
        {
            var friend = _everyone[body];
            if (friend.Side != observer.Side)
            {
                if (!_fallKnown.Contains((observer.Side, body)) && SeesBody(observer, friend))
                {
                    _fallKnown.Add((observer.Side, body));
                    Note(new WentDown(body, null, FoundSo: true) { OutCold = friend.OutCold }, observer.Side.Flag());
                }

                continue;
            }

            if (_bodiesFound.Contains((observer.Id, body))) continue;
            if (!SeesBody(observer, friend)) continue;

            _bodiesFound.Add((observer.Id, body));
            LearnNews(observer, Topic.ManDown);
            Rouse(observer, Alertness.Alert);
            if (by is { } killer && _everyone[killer].InPlay && _everyone[killer].Side != observer.Side) Suspect(observer, _everyone[killer], Rules.Noticing.Searching, friend.Hex, 15, LearnedBy.Body);
        }
    }

    private bool SeesBody(Soldier observer, Soldier body)
        => Metres(observer.Where, body.Where) <= Rules.Noticing.BodyMetres && Attention(observer, body.Where) > Rules.Noticing.RearShare
           && Sees(Field, observer, body.Where, Stance.Crouching) >= Rules.Noticing.LeastExposure;

    /// <summary>He is surer now, and knows it from this.</summary>
    private void Raise(Track track, double to, LearnedBy how, Hex place, double blur)
    {
        var observer = _everyone[track.Observer];
        var before = track.Certainty;
        var n = Rules.Noticing;
        track.Certainty = Math.Max(before, Math.Min(to, n.Ceiling));
        track.How = how;
        track.Place = place;
        track.Blur = blur;
        (track.Confirmed, track.At) = (Round, Clock);
        track.Fresh = true;
        track.Lost = null;
        if (how != LearnedBy.Sight) (track.Heading, track.StanceKnown) = (null, false);

        // What wakes him is more than his own eyes and ears if he is shot at, or told, or finds a friend dead: then he believes it at once.
        if (how is LearnedBy.BeingShot or LearnedBy.Flash or LearnedBy.Told or LearnedBy.Body) observer.Dozing = observer.Unready = false;
        if (track.Certainty >= n.Alerted) Stir(observer, Alertness.Combat);
        else if (track.Certainty >= n.Searching) Stir(observer, Alertness.Alert);
        else if (track.Certainty >= n.Suspicious) Stir(observer, Alertness.Wary);

        if (track.Certainty >= n.Alerted && !track.Startled)
        {
            track.Startled = true;
            _startles[track.Observer] = _startles.GetValueOrDefault(track.Observer) + 1;
            _everyone[track.Subject].Record.TimesSpotted++;
            if (observer.Side == Side.Hostile) _firstSpotted ??= Round;
            _startled.Add((track.Observer, track.Subject));
        }
    }

    /// <summary>Work out whether he has him in view, keep the place up to date while he has, and say what changed.</summary>
    private void Settle(Track track)
    {
        Soldier observer = _everyone[track.Observer], subject = _everyone[track.Subject];
        var had = track.InView;
        track.InView = observer.InPlay && subject.InPlay && track.Certainty >= Rules.Noticing.Alerted
            && LookBetween(observer, subject).Eyes >= Rules.Noticing.LeastExposure
            && Metres(observer.Where, subject.Where) <= Rules.Noticing.FarthestMetres
            && (Attention(observer, subject.Where) > Rules.Noticing.RearShare || had && Rules.Noticing.TurnsHead && observer.Alertness >= Alertness.Alert);

        if (track.InView)
        {
            track.Lost = null;
            track.Place = subject.Hex;
            track.Blur = 0;
            MakeOut(track, subject);
            track.How = LearnedBy.Sight;
            (track.Confirmed, track.At) = (Round, Clock);
            track.Fresh = true;
            SeeThrough(observer, subject);
            SeeHowHurt(subject);
            if (Read(track, Rules.Noticing.RungOf(track.Certainty)) is { Alertness: not null } mind) _lastRead[(observer.Side, subject.Id)] = (mind, Round);
        }
        else if (had)
        {
            // Up to this moment he was watching, and saw where the man went.
            (track.Confirmed, track.At) = (Round, Clock);
            if (observer.InPlay && subject.InPlay) track.Lost = CameBetween(observer, subject);
        }

        var rung = Rules.Noticing.RungOf(track.Certainty);
        var moved = rung != Rung.Unaware && !track.InView && track.Place.DistanceTo(track.ShownPlace) >= 2;
        if (rung == track.ShownRung && track.InView == track.ShownInView && !moved) return;

        var rose = rung > track.ShownRung;
        var before = (track.ShownRung, track.ShownInView);
        (track.ShownRung, track.ShownInView, track.ShownPlace) = (rung, track.InView, track.Place);
        if (rung >= Rung.Searching) _met.Add((observer.Side, track.Subject));
        Note(new ContactChanged(Contact(track), before.ShownRung, before.ShownInView), observer.Side.Flag());

        // A pointed finger costs nothing, but only his own eyes are worth pointing with.
        // Somebody who stares has not got as far as that.
        if (!rose || track.How is not (LearnedBy.Sight or LearnedBy.Flash)) return;
        if (Dumbstruck(observer, subject)) _unpointed.Add(track);
        else Tell(observer, Channel.Hand, new[] { track });
    }

    private string? CameBetween(Soldier observer, Soldier subject)
    {
        var least = Rules.Noticing.LeastExposure;
        if (LookBetween(observer, subject).Eyes >= least) return Metres(observer.Where, subject.Where) > Rules.Noticing.FarthestMetres ? "too far off" : "he looked away";
        if (Field.InClearAir(observer.Where, observer.Stance, subject.Where, subject.Stance, Leans(observer, subject.Where), Leans(subject, observer.Where)).Eyes >= least) return "in the smoke";
        var hit = Field.Fly(Body.Eye(Field.Stand(observer.Where), observer.Stance), Body.Chest(Field.Stand(subject.Where), subject.Stance), null, stopsOnGlass: false);
        return hit.Struck == Struck.Nothing ? null : Landmarks.Behind(Field, hit);
    }

    private void SettleAll(Soldier about)
    {
        foreach (var other in Opponents(about))
        {
            Settle(Of(other, about));
            Settle(Of(about, other));
        }
    }

    // ---- listening ----

    /// <summary>What somebody's ears are worth: a share of how far a small sound carries.</summary>
    private double Ears(Soldier s) => (s.Alertness == Alertness.Relaxed ? Rules.Noise.RelaxedEars : Rules.Noise.WaryEars) * s.Stats.Perception / 10.0;

    private double Earshot(Soldier listener, Where place)
    {
        var metres = Metres(listener.Where, place);
        return Field.BuildingAt(listener.Hex) == Field.BuildingAt(place.Hex) ? metres : metres * Rules.Noise.ThroughWalls;
    }

    /// <summary>A sound is made. Opponents learn from it where somebody is; friends hear a fight or a siren and wake up.</summary>
    private void Sound(Soldier source, Where place, NoiseKind kind, double radius, double gain, bool shot = false)
    {
        var heard = new List<(Soldier Who, double Far)>();
        var friendly = new List<(Soldier Who, double Far)>();
        // A clap is not news of a fight.
        var fight = shot && kind != NoiseKind.Muffled;
        if (fight) LearnNews(source, Topic.Shooting);

        // A grenade bursts where it was thrown to, and that says nothing about where the thrower is.
        var elsewhere = kind == NoiseKind.Blast;
        foreach (var listener in InPlay)
        {
            if (listener == source) continue;
            var ears = listener.Alertness == Alertness.Relaxed ? Rules.Noise.RelaxedEars : Rules.Noise.WaryEars;
            var reach = shot ? radius : radius * ears * listener.Stats.Perception / 10.0;
            var far = Earshot(listener, place);
            if (far >= reach) continue;
            if (fight) LearnNews(listener, Topic.Shooting);
            var bang = Rules.Noise.OfShot(far);

            if (listener.Side == source.Side)
            {
                if (!shot) continue;
                Rouse(listener, bang.Rouses);
                if (!Friends(source).Contains(listener) || Metres(listener.Where, place) > 6) friendly.Add((listener, far));
                continue;
            }

            var track = Of(listener, source);
            if (shot) Rouse(listener, bang.Rouses);
            if (track.InView) continue;
            if (elsewhere)
            {
                heard.Add((listener, far));
                continue;
            }

            // Far shooting tells nothing to a man who already has a fair idea where somebody is.
            if (shot && far > Rules.Noise.ShotNear && track.Certainty >= Rules.Noticing.Searching) continue;

            var blur = shot ? bang.Blur : Rules.Noise.BlurPerMetre * far;
            var to = shot
                ? Math.Max(track.Certainty, bang.Certainty)
                : Math.Max(track.Certainty, Math.Min(track.Certainty + gain * (1 - far / reach), Rules.Noise.SmallCeiling));
            if (kind == NoiseKind.Voice) to = Math.Max(to, TakenForHim(listener, source));
            if (to <= track.Certainty && track.Certainty < Rules.Noticing.Searching) continue;

            Raise(track, to, LearnedBy.Sound, Smear(place.Hex, blur), blur);
            Settle(track);
            heard.Add((listener, far));
        }

        Tell(heard, source.Side.Other(), false);
        Tell(friendly, source.Side, true);

        void Tell(List<(Soldier Who, double Far)> who, Side side, bool ours)
        {
            if (who.Count == 0) return;
            var best = who.OrderBy(h => h.Far).ThenBy(h => h.Who.Id).First();
            var blur = shot ? Rules.Noise.OfShot(best.Far).Blur : Rules.Noise.BlurPerMetre * best.Far;
            Note(new NoiseHeard(kind, ours ? place.Hex : elsewhere ? Smear(place.Hex, blur) : Of(best.Who, source).Place, blur, best.Who.Id, who.Select(h => h.Who.Id).ToArray(), ours), side.Flag());
        }
    }

    /// <summary>
    /// Somebody hurt cries out, for an ear on the other side that has no eye on him: otherwise a grenade that did its work looks like a miss. If they
    /// know already that he is about, that is where they now think he is. It makes nobody known who was not, since a cry does not say whose it is.
    /// </summary>
    private void CryOut(Soldier victim, int at)
    {
        var side = victim.Side.Other();
        if (InViewOf(side, victim) || _cried.Contains(victim.Id)) return;

        // As far for a man killed as for one hurt: who hears it does not hear which.
        var radius = Rules.Noise.Cry;
        var heard = Opponents(victim).Select(o => (Who: o, Far: Earshot(o, victim.Where)))
            .Where(h => h.Far < radius * (h.Who.Alertness == Alertness.Relaxed ? Rules.Noise.RelaxedEars : Rules.Noise.WaryEars) * h.Who.Stats.Perception / 10.0)
            .OrderBy(h => h.Far).ThenBy(h => h.Who.Id).ToList();
        if (heard.Count == 0) return;

        _cried.Add(victim.Id);
        var blur = Rules.Noise.BlurPerMetre * heard[0].Far;
        var place = Smear(victim.Hex, blur, _echoes);
        foreach (var (who, _) in heard)
        {
            var track = Of(who, victim);
            var sure = Math.Max(track.Certainty, TakenForHim(who, victim));
            if (sure < Rules.Noticing.Suspicious) continue;
            Raise(track, sure, LearnedBy.Sound, place, blur);
            Settle(track);
        }

        Note(new NoiseHeard(NoiseKind.Cry, place, blur, heard[0].Who.Id, heard.Select(h => h.Who.Id).ToArray(), false), side.Flag(), at);
    }

    /// <summary>
    /// How sure somebody is at the least that a voice is a certain man's: if his side is searching for that man already he takes it to be him,
    /// though he may have heard nothing of him himself.
    /// </summary>
    private double TakenForHim(Soldier listener, Soldier heard)
        => ContactOf(listener.Side, heard) is { Rung: >= Rung.Searching } ? Rules.Noticing.Searching : 0;

    /// <summary>Those who have cried out since the log was last written up: one burst, one cry.</summary>
    private readonly HashSet<int> _cried = new();

    /// <summary>Dice of their own, so that what is only told changes nothing that happens.</summary>
    private readonly Random _echoes;

    /// <summary>Less than this is within the hex.</summary>
    private const double LeastBlur = 0.6;

    /// <summary>A place misjudged by up to a blur.</summary>
    private Hex Smear(Hex place, double blur) => Smear(place, blur, _dice);

    private static Hex Smear(Hex place, double blur, Random dice)
    {
        if (blur < LeastBlur) return place;
        var a = dice.NextDouble() * 2 * Math.PI;
        var r = blur * Math.Sqrt(dice.NextDouble());
        var (x, z) = place.Centre;
        return Hex.At(x + r * Math.Cos(a), z + r * Math.Sin(a));
    }

    // ---- telling ----

    /// <summary>Pass on what he holds. What arrives is a rough place at a share of his certainty.</summary>
    private void Tell(Soldier caller, Channel channel, IReadOnlyList<Track> about)
    {
        Seen(caller, channel);
        foreach (var track in about)
        {
            var worth = Math.Min(track.Certainty * Rules.Talk.Share, Rules.Talk.Ceiling);
            if (worth < Rules.Noticing.Suspicious * 0.7) continue;

            var reached = new List<int>();
            foreach (var friend in Friends(caller))
            {
                if (!Reaches(caller, friend, channel)) continue;

                var theirs = _tracks[friend.Id, track.Subject];
                if (theirs.InView) continue;
                var newer = theirs.Certainty >= Rules.Noticing.Searching && theirs.Confirmed < track.Confirmed;
                if (worth <= theirs.Certainty && !newer) continue;
                if (theirs.Certainty >= Rules.Noticing.Searching && theirs.Confirmed > track.Confirmed) continue;

                // Old news is old news at the other end too.
                Raise(theirs, worth, LearnedBy.Told, track.Place, track.Blur + (channel == Channel.Hand ? 1 : Rules.Talk.Blur));
                (theirs.Confirmed, theirs.At) = (track.Confirmed, track.At);
                theirs.Fresh = track.Confirmed >= Round - 1;
                theirs.Stance = track.Stance;
                theirs.Identified |= track.Identified;
                reached.Add(friend.Id);
                Settle(theirs);
            }

            if (channel != Channel.Hand) track.Reported = true;
            if (reached.Count > 0) Note(new WordPassed(caller.Id, channel, track.Subject, track.Place, reached), caller.Side.Flag());
        }

        Overheard(caller, channel);
    }

    /// <summary>Anybody watching him sees that he calls, and no more than that.</summary>
    private void Seen(Soldier caller, Channel channel)
    {
        if (!_announced && channel is Channel.Radio or Channel.Shout && InViewOf(caller.Side.Other(), caller)) Note(new SeenCalling(caller.Id, channel), caller.Side.Other().Flag());
    }

    private void Overheard(Soldier caller, Channel channel)
    {
        if (channel == Channel.Shout) Sound(caller, caller.Where, NoiseKind.Voice, Rules.Talk.ShoutMetres, Rules.Noise.SmallGain);
        if (channel == Channel.Radio) Sound(caller, caller.Where, NoiseKind.Voice, Rules.Talk.RadioOverheard, Rules.Noise.SmallGain);
    }

    private bool Reaches(Soldier caller, Soldier friend, Channel channel) => channel switch
    {
        Channel.Radio or Channel.Siren => true,
        Channel.Shout => Metres(caller.Where, friend.Where) <= Rules.Talk.ShoutMetres,
        _ => Metres(caller.Where, friend.Where) <= 40 && Attention(friend, caller.Where) > Rules.Noticing.RearShare
             && LookBetween(friend, caller).Eyes >= Rules.Noticing.LeastExposure,
    };

    /// <summary>What he has seen for himself, lately, and the others have not heard.</summary>
    private List<Track> Unreported(Soldier soldier)
        => _everyone.Where(o => o.Side != soldier.Side && Known(soldier.Side, o)).Select(o => Of(soldier, o))
            .Where(t => !t.Reported && t.Confirmed >= Round - 1 && t.Certainty >= Rules.Noticing.Alerted && Friends(soldier).Any(f => _tracks[f.Id, t.Subject].Certainty < Rules.Noticing.Searching))
            .ToList();

    /// <summary>
    /// On his own turn he puts a new contact on the radio by himself, if he has the points and nobody hostile is near enough to hear. Out
    /// of turn it is a choice, so somebody who is dealt with before his turn comes never makes the call. A man who has settled down to watch
    /// an arc leaves it for his next turn.
    /// </summary>
    private void Report(Soldier soldier)
    {
        if (soldier.Held is not null || soldier.Coughs) return;
        var news = NewsFor(soldier, soldier.Ap);
        if (news.Count == 0) return;

        var cost = RadioCost(soldier);
        soldier.Ap -= cost;
        if (TakesTime(soldier)) BeginCall(soldier, Channel.Radio, Clock, news, () => Tell(soldier, Channel.Radio, news));
        else Tell(soldier, Channel.Radio, news);
        Clock += cost;
    }

    private int RadioCost(Soldier soldier) => soldier.Stats.Costs.Handle(Rules.Prices.Radio);

    /// <summary>What he would put on the radio by himself with so many points left.</summary>
    private List<Track> NewsFor(Soldier soldier, int points)
    {
        if (points < RadioCost(soldier)) return new List<Track>();
        return KeepsSilent(soldier) ? new List<Track>() : Unreported(soldier);
    }

    /// <summary>One of the squad with somebody close by who has not noticed him does not speak unless told to.</summary>
    private bool KeepsSilent(Soldier soldier)
        => soldier.Side == Side.Player && ContactsOf(soldier).Any(c => c.InView && Metres(soldier.Where, c.Place) <= Rules.Talk.RadioSilence && c.Mind.Noticed is null or < Rung.Alerted);

    // ---- as a contact ----

    private Contact Contact(Track track)
    {
        var rung = Rules.Noticing.RungOf(track.Certainty);
        return new Contact(track.Observer, track.Subject, track.Certainty, rung, track.Place, track.Blur, track.Stance, track.Heading, track.How,
            track.InView ? 0 : Round - track.Confirmed, track.InView, Read(track, rung)) { At = track.At, Leans = track.Leans, StanceKnown = track.StanceKnown, Lost = track.Lost };
    }

    /// <summary>What can be told of his mind: the surer the observer and the plainer the view, the more.</summary>
    private MindReading Read(Track track, Rung rung)
    {
        if (!track.Identified) return MindReading.Nothing;

        var subject = _everyone[track.Subject];
        var reading = new MindReading(subject.Role, subject.Name);
        if (rung < Rung.Alerted || !track.InView) return reading;
        reading = reading with { Activity = subject.Activity };
        if (rung < Rung.Engaged) return reading;

        Track? surest = null;
        foreach (var o in _everyone)
            if (o.Side != subject.Side && o.InPlay && _tracks[subject.Id, o.Id] is { } t && (surest is null || t.Certainty > surest.Certainty)) surest = t;
        var noticed = Rules.Noticing.RungOf(surest?.Certainty ?? 0);
        return reading with
        {
            Alertness = subject.Alertness,
            Noticed = noticed,
            ThinksOf = noticed == Rung.Unaware ? null : surest!.Subject,
            ThinksAt = noticed == Rung.Unaware ? null : surest!.Place,
        };
    }

    internal IReadOnlyList<Contact> ContactsOf(Soldier observer)
        => _everyone.Where(s => s.Side != observer.Side && Known(observer.Side, s)).Select(s => Of(observer, s))
            .Where(t => t.Certainty >= Rules.Noticing.Suspicious).Select(Contact).ToList();

    /// <summary>What a side holds of somebody: as sure as its surest, and where the one who knew last had him.</summary>
    internal Contact? ContactOf(Side side, Soldier subject)
    {
        if (!Known(side, subject)) return null;
        Track? best = null, last = null;
        foreach (var o in _everyone)
        {
            if (o.Side != side || !o.InPlay) continue;
            var t = _tracks[o.Id, subject.Id];
            if (best is null || (t.InView, t.Certainty).CompareTo((best.InView, best.Certainty)) > 0) best = t;
            if (t.Certainty >= Rules.Noticing.Searching && (last is null || (t.At, t.Certainty).CompareTo((last.At, last.Certainty)) > 0)) last = t;
        }

        if (best is null || best.Certainty < Rules.Noticing.Suspicious) return null;
        var contact = Contact(best);
        return best.InView || last is null || last.At <= best.At ? contact : contact with
        {
            Place = last.Place, Blur = last.Blur, Stance = last.Stance, Heading = last.Heading, How = last.How, RoundsOld = Round - last.Confirmed, At = last.At,
            StanceKnown = last.StanceKnown, Leans = last.Leans, Lost = last.Lost,
        };
    }

    /// <summary>Whether a side still counts somebody: not once it has seen him fall.</summary>
    private bool Known(Side side, Soldier subject) => !subject.Waiting && !_fallKnown.Contains((side, subject.Id));

    private readonly HashSet<(Side, int)> _fallKnown = new();
}
