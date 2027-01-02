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

        /// <summary>The last round in which he had this one in view himself.</summary>
        public int Own = -99;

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
    private readonly Dictionary<int, (int? By, int At)> _downedBy = new();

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

    private double Attention(Soldier observer, Where place) => Attention(observer.Where, observer.Facing, place, SeesAllRound(observer));

    /// <summary>Whether somebody would see anything in a place: 1, or 0.</summary>
    private double Attention(Where from, double facing, Where place, bool allRound)
        => !allRound && Bearing.Of(from, place) is { } bearing ? Rules.Noticing.Attention(Bearing.Apart(facing, bearing)) : 1;

    /// <summary>Ours, and guards who are alerted. Everybody else sees what is before him.</summary>
    private static bool SeesAllRound(Soldier soldier) => soldier.Side == Side.Player || soldier.Alertness == Alertness.Combat;

    // ---- looking ----

    /// <summary>What one soldier sees of one opponent, and makes of it, as both of them are at this moment.</summary>
    private void Look(Soldier observer, Soldier subject)
    {
        var track = Of(observer, subject);
        if (!SeesAllRound(observer) && observer.InPlay && subject.InPlay)
        {
            switch (Notices(Field, WatcherOf(observer), subject.Where, subject.Stance))
            {
                case NoticeLevel.Alerted:
                    Raise(track, Rules.Noticing.Engaged, LearnedBy.Sight, subject.Hex, 0);
                    break;
                case NoticeLevel.Suspicious:
                    Raise(track, Rules.Noticing.Glimpsed, LearnedBy.Sight, subject.Hex, 0);
                    (track.Stance, track.StanceKnown, track.Heading, track.Leans) = (Stance.Standing, false, null, false);
                    break;
            }
        }

        Settle(track);
        if (observer.Side == Side.Player) LookOver(observer, subject);
    }

    /// <summary>He is seen well enough to tell who he is, how he holds himself and which way he looks.</summary>
    private static void MakeOut(Track track, Soldier subject)
    {
        (track.Stance, track.StanceKnown, track.Heading) = (subject.Stance, true, subject.Facing);
        track.Leans = SeesAllRound(subject);
        track.Identified = true;
    }

    /// <summary>Whether somebody would be looking from a lit room into the night, where he sees little beyond his own window.</summary>
    private bool LooksOutOfLight(Where from, Where to, double metres)
        => metres > Rules.Noticing.LitRoomMetres && !_powerCut && Field.BuildingAt(from.Hex) is { } room && Field.BuildingAt(to.Hex) != room && Field.LitIndoors(from.Hex);

    /// <summary>At the start of every turn: who expects nobody, and of whom nobody has any idea.</summary>
    private void MarkTheUnaware()
    {
        foreach (var s in _everyone) (s.Unready, s.Startled) = (s.Alertness < Alertness.Alert, null);
        foreach (var track in _tracks)
            if (track is not null) track.New = track.Certainty < Rules.Noticing.Suspicious;
    }

    /// <summary>Everybody takes a look at a soldier and what he is doing, and he at them.</summary>
    private void Watch(Soldier doer)
    {
        foreach (var other in Opponents(doer))
        {
            Look(other, doer);
            Look(doer, other);
        }

        // A place is looked over as well for somebody who has fallen there unseen as for somebody who has walked away.
        if (doer.Side == Side.Player)
            foreach (var fallen in FallenUnseen)
                if (fallen.Side != doer.Side) LookOver(doer, fallen);
        FindBodies(doer);
    }

    private void LookRound(Soldier soldier)
    {
        foreach (var other in _everyone)
        {
            if (other.Side == soldier.Side || other.Waiting) continue;
            var track = Of(soldier, other);
            Look(soldier, other);

            // A guard forgets, those who have fallen or gone unseen like anybody else he has lost. The squad keeps in mind where it saw somebody until it has
            // seen the place empty.
            if (soldier.Side == Side.Hostile && !track.Fresh && track.Certainty > 0)
            {
                track.Certainty = Math.Max(0, track.Certainty - Rules.Noticing.Fades);
                if (track.Certainty < Rules.Noticing.Searching) track.Startled = track.Reported = false;
            }

            // Somebody he has not set eyes on himself for a while may take him by surprise again.
            if (soldier.Side == Side.Player && Round - track.Own >= 2) track.Startled = false;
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
        foreach (var (body, (by, fell)) in _downedBy)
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
            Shake(observer);
            Rouse(observer, Alertness.Combat);
            if (by is { } killer && _everyone[killer].InPlay && _everyone[killer].Side != observer.Side && !KnewHimSince(observer, killer, fell)) Suspect(observer, _everyone[killer], Rules.Noticing.Searching, friend.Hex, 15, LearnedBy.Body);
        }
    }

    /// <summary>
    /// He, or for ours any of them, has had word of the one who did it since the man fell. Then the body tells nothing new of where he is, also when the last place they knew has
    /// just been found empty: he was there after this, and not here.
    /// </summary>
    private bool KnewHimSince(Soldier observer, int whom, int fell)
        => (observer.Side == Side.Player ? _everyone.Where(o => o.Side == Side.Player) : new[] { observer }).Any(o => _tracks[o.Id, whom].At is > 0 and var heard && heard >= fell);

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

        // What wakes him is more than his own eyes and ears if he is shot at, or finds a friend dead: then he believes it at once. What he is told is another matter: Word.
        var news = how is LearnedBy.BeingShot or LearnedBy.Flash or LearnedBy.Body;
        if (news || how == LearnedBy.Told) observer.Unready = false;
        if (track.Certainty >= n.Alerted || news && track.Certainty >= n.Searching) Stir(observer, Alertness.Combat);
        else if (track.Certainty >= n.Suspicious) Stir(observer, Alertness.Alert);

        if (track.Certainty >= n.Alerted && !track.Startled)
        {
            track.Startled = true;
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
        track.InView = observer.InPlay && subject.InPlay && SeesAllRound(observer) && Metres(observer.Where, subject.Where) <= Rules.Noticing.FarthestMetres
            && LookBetween(observer, subject).Eyes >= Rules.Noticing.LeastExposure;

        if (track.InView)
        {
            if (!had && Turn == Side.Hostile && observer == Active && observer.Unready && track.New) observer.Startled ??= subject.Id;
            if (!had || track.Certainty < Rules.Noticing.Engaged) Raise(track, Rules.Noticing.Engaged, LearnedBy.Sight, subject.Hex, 0);
            track.Lost = null;
            track.Place = subject.Hex;
            track.Blur = 0;
            MakeOut(track, subject);
            track.How = LearnedBy.Sight;
            (track.Confirmed, track.At, track.Own) = (Round, Clock, Round);
            track.Fresh = true;
            SeeThrough(observer, subject);
            SeeHowHurt(subject);
            if (Read(track, Rules.Noticing.RungOf(track.Certainty), seen: true) is { Alertness: not null } mind) _lastRead[(observer.Side, subject.Id)] = (mind, Round);
        }
        else if (had)
        {
            // Up to this moment he was watching, and saw where the man went.
            (track.Confirmed, track.At) = (Round, Clock);
            if (observer.InPlay && subject.InPlay) (track.Place, track.Lost) = (subject.Hex, CameBetween(observer, subject));
        }

        var rung = Rules.Noticing.RungOf(track.Certainty);
        var moved = rung != Rung.Unaware && !track.InView && track.Place.DistanceTo(track.ShownPlace) >= 2;
        if (rung != track.ShownRung || track.InView != track.ShownInView || moved)
        {
            var before = (track.ShownRung, track.ShownInView);
            (track.ShownRung, track.ShownInView, track.ShownPlace) = (rung, track.InView, track.Place);
            Note(new ContactChanged(Contact(track), before.ShownRung, before.ShownInView), observer.Side.Flag());
        }

        if (observer.Side == Side.Player) Share(track);
    }

    /// <summary>Whoever one of the squad sees, all see: what he has of somebody is at once what every one of them has. Only whether it is in his own sight is each one's own.</summary>
    private void Share(Track from)
    {
        foreach (var mate in _everyone)
        {
            if (mate.Side != Side.Player || mate.Id == from.Observer) continue;
            var to = _tracks[mate.Id, from.Subject];
            if (to.InView && !from.InView) continue;
            (to.Certainty, to.Place, to.Blur, to.Stance, to.StanceKnown, to.Heading, to.Leans) = (from.Certainty, from.Place, from.Blur, from.Stance, from.StanceKnown, from.Heading, from.Leans);
            (to.How, to.Lost, to.Confirmed, to.At, to.Identified, to.Fresh) = (from.How, from.Lost, from.Confirmed, from.At, from.Identified, from.Fresh);
            (to.ShownRung, to.ShownPlace) = (from.ShownRung, from.ShownPlace);
        }
    }

    /// <summary>
    /// One of the squad has the place before his eyes where somebody was last known to be, and there is nobody: the squad does not count him as being there any more.
    /// It is never asked whether the man is really there. If he were, he would be in view.
    /// </summary>
    private void LookOver(Soldier observer, Soldier subject)
    {
        var track = Of(observer, subject);
        if (track.Certainty <= 0 || !observer.InPlay || !Known(observer.Side, subject) || InViewOf(observer.Side, subject)) return;
        if (track.Blur <= 1 ? !SeesEmpty(observer, track.Place) : !HasBeforeHim(observer.Side, track.Place, track.Blur)) return;
        Forget(track);
    }

    /// <summary>What was only heard, and nobody has made anything of since.</summary>
    private void ForgetOldSounds()
    {
        foreach (var subject in _everyone.Where(o => o.Side == Side.Hostile))
            if (_tracks[Squad.First().Id, subject.Id] is { Certainty: > 0, How: LearnedBy.Sound } track && Round - track.Confirmed >= Rules.Noticing.SoundsLast) Forget(track);
    }

    private void Forget(Track track)
    {
        track.Certainty = 0;
        Settle(track);
    }

    private string? CameBetween(Soldier observer, Soldier subject)
    {
        var least = Rules.Noticing.LeastExposure;
        if (LookBetween(observer, subject).Eyes >= least) return "too far off";
        if (Field.InClearAir(observer.Where, observer.Stance, subject.Where, subject.Stance, Leans(observer), Leans(subject)).Eyes >= least) return "in the smoke";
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
    private double Ears(Soldier s) => (s.Alertness < Alertness.Alert ? Rules.Noise.RelaxedEars : Rules.Noise.WaryEars) * s.Stats.Perception / 10.0;

    private double Earshot(Soldier listener, Where place) => Earshot(listener.Where, place);

    private double Earshot(Where ear, Where place)
    {
        var metres = Metres(ear, place);
        return Field.BuildingAt(ear.Hex) == Field.BuildingAt(place.Hex) ? metres : metres * Rules.Noise.ThroughWalls;
    }

    /// <summary>A sound is made. Opponents learn from it where somebody is; friends hear a fight or a siren and wake up.</summary>
    private void Sound(Soldier source, Where place, NoiseKind kind, double radius, bool shot = false)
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
            var ears = listener.Alertness < Alertness.Alert ? Rules.Noise.RelaxedEars : Rules.Noise.WaryEars;
            var reach = shot ? radius : radius * ears * listener.Stats.Perception / 10.0;
            var far = Earshot(listener, place);
            if (far >= reach) continue;
            if (fight) LearnNews(listener, Topic.Shooting);
            if (shot) listener.Unready = false;
            if (fight && listener.Side != source.Side) Shake(listener);
            var bang = Rules.Noise.OfShot(far);

            // Whoever has a grenade go off beside him needs nobody to tell him.
            if (kind == NoiseKind.Blast && Metres(listener.Where, place) <= Rules.Noise.BlastAlerts) bang.Rouses = Alertness.Combat;

            if (listener.Side == source.Side)
            {
                if (!shot) continue;
                Rouse(listener, bang.Rouses);
                if (!Friends(source).Contains(listener) || Metres(listener.Where, place) > 6) friendly.Add((listener, far));
                continue;
            }

            var track = Of(listener, source);
            if (shot) Rouse(listener, bang.Rouses);
            if (track.InView || listener.Side == Side.Player && InViewOf(Side.Player, source)) continue;
            if (elsewhere)
            {
                heard.Add((listener, far));
                continue;
            }

            // Far shooting tells nothing to a man who already has a fair idea where somebody is.
            if (shot && far > Rules.Noise.ShotNear && track.Certainty >= Rules.Noticing.Searching) continue;

            var blur = shot ? bang.Blur : Rules.Noise.BlurPerMetre * far;
            // The squad does not take its eyes off where somebody was last seen for a footstep that may be anybody's.
            if (!shot && kind != NoiseKind.Voice && listener.Side == Side.Player && track.Certainty >= Rules.Noticing.Searching) continue;
            var to = Math.Max(track.Certainty, shot ? fight ? bang.Certainty : Math.Min(bang.Certainty, Rules.Noise.Heard) : Rules.Noise.Heard);
            if (kind == NoiseKind.Voice) to = Math.Max(to, TakenForHim(listener, source));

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
            .Where(h => h.Far < radius * (h.Who.Alertness < Alertness.Alert ? Rules.Noise.RelaxedEars : Rules.Noise.WaryEars) * h.Who.Stats.Perception / 10.0)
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

                Word(caller, friend, channel);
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

    /// <summary>
    /// What a word makes of whoever hears it. Somebody who has seen them and shouts it alerts those he shouts to. A voice on the radio alerts nobody: the man knows that
    /// there is something, and where, and looks that way.
    /// </summary>
    private void Word(Soldier caller, Soldier friend, Channel channel)
        => Rouse(friend, caller.Side == Side.Player || channel == Channel.Siren || channel == Channel.Shout && caller.Alertness == Alertness.Combat ? Alertness.Combat : Alertness.Alert);

    /// <summary>Anybody watching him sees that he calls, and no more than that.</summary>
    private void Seen(Soldier caller, Channel channel)
    {
        if (!_announced && channel is Channel.Radio or Channel.Shout && InViewOf(caller.Side.Other(), caller)) Note(new SeenCalling(caller.Id, channel), caller.Side.Other().Flag());
    }

    private void Overheard(Soldier caller, Channel channel)
    {
        if (channel == Channel.Shout) Sound(caller, caller.Where, NoiseKind.Voice, Rules.Talk.ShoutMetres);
        if (channel == Channel.Radio) Sound(caller, caller.Where, NoiseKind.Voice, Rules.Talk.RadioOverheard);
    }

    private bool Reaches(Soldier caller, Soldier friend, Channel channel) => channel switch
    {
        Channel.Radio or Channel.Siren => true,
        Channel.Shout => Metres(caller.Where, friend.Where) <= Rules.Talk.ShoutMetres,
        _ => Metres(caller.Where, friend.Where) <= Rules.Noticing.FarthestMetres && Attention(friend, caller.Where) > Rules.Noticing.RearShare
             && LookBetween(friend, caller).Eyes >= Rules.Noticing.LeastExposure,
    };

    /// <summary>What he has seen for himself, lately, and the others have not heard.</summary>
    private List<Track> Unreported(Soldier soldier)
        => soldier.Side == Side.Player ? new List<Track>() : _everyone.Where(o => o.Side != soldier.Side && Known(soldier.Side, o)).Select(o => Of(soldier, o))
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
        return Unreported(soldier);
    }

    // ---- as a contact ----

    private Contact Contact(Track track)
    {
        // Whoever one of the squad sees, all of them see.
        var seen = track.InView || _everyone[track.Observer].Side == Side.Player && InViewOf(Side.Player, _everyone[track.Subject]);
        var rung = Rules.Noticing.RungOf(track.Certainty);
        return new Contact(track.Observer, track.Subject, track.Certainty, rung, track.Place, track.Blur, track.Stance, track.Heading, track.How,
            seen ? 0 : Round - track.Confirmed, track.InView, Read(track, rung, seen)) { At = track.At, Leans = track.Leans, StanceKnown = track.StanceKnown, Lost = track.Lost };
    }

    /// <summary>What can be told of his mind: the surer the observer and the plainer the view, the more.</summary>
    private MindReading Read(Track track, Rung rung, bool seen)
    {
        if (!track.Identified) return MindReading.Nothing;

        var subject = _everyone[track.Subject];
        var reading = new MindReading(subject.Role, subject.Name);
        if (rung < Rung.Alerted || !seen) return reading;
        reading = reading with { Activity = subject.Activity };
        if (rung < Rung.Engaged) return reading;

        Track? surest = null;
        foreach (var o in _everyone)
            if (o.Side != subject.Side && o.InPlay && _tracks[subject.Id, o.Id] is { } t && (surest is null || t.Certainty > surest.Certainty)) surest = t;
        var noticed = Rules.Noticing.RungOf(surest?.Certainty ?? 0);
        return reading with
        {
            Alertness = subject.Alertness,
            Warier = subject.Warier || subject.Alertness == Alertness.Wary,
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
