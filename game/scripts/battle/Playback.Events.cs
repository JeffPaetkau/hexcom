using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Game.Fx;
using Hexcom.Game.Interface;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Family = Hexcom.Rules.Battles.WeaponFamily;
using Awareness = Hexcom.Rules.Battles.Awareness;
using Side = Hexcom.Rules.Side;
using Surface = Hexcom.Game.Fx.Surface;

namespace Hexcom.Game.Play;

/// <summary>What each kind of event looks and sounds like.</summary>
public sealed partial class Playback
{
    private readonly Dictionary<int, Awareness> _knewUs = new();
    private readonly HashSet<int> _announced = new();
    private bool _grenadeShown;
    private double _bannered = -1000;

    private Sound? Ear => Sound.Instance;

    // ---- who and where ----

    /// <summary>A name the squad may use for somebody.</summary>
    public string NameOf(int id) => _stage.Called(id);

    internal static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    private Vector3 At(Hex hex) => _footing.At(hex);
    private Vector3 At(OwnState own) => _footing.At(own);

    private bool Seen(int id) => _cast.Of(id) is { } a && (a.Showing != Showing.Hidden || a.Held);

    private Actor? Drawn(int id) => Seen(id) ? _cast.Of(id) : null;

    private static string Seconds(int ticks) => Math.Max(1, (int)Math.Round(ticks / 10.0)) switch { 1 => "one second", 2 => "two seconds", 3 => "three seconds", var n => $"{n} seconds" };

    /// <summary>Whether what he keeps his rifle on is a door close by.</summary>
    private bool OnADoor(Vector3 feet, HeldArc arc)
    {
        const float close = 6f;
        foreach (var door in _site.Site.Doors)
        {
            var middle = (door.A.ToVector() + door.B.ToVector()) / 2f;
            var off = middle - new Vector2(feet.X, feet.Z);
            if (off.Length() < close && Bearing.Of(new Point(feet.X, feet.Z), new Point(middle.X, middle.Y)) is { } way && Bearing.Apart(way, arc.Bearing) <= 20) return true;
        }
        return false;
    }

    /// <summary>Open the building something was seen to happen in for a moment.</summary>
    private void Reveal(Vector3 at)
    {
        foreach (var building in _site.Site.Buildings)
            if (Plan.Inside(building.Outline, new Rules.Sites.Point(at.X, at.Z))) Shown[building.Id] = 3f;
    }

    /// <summary>Send the camera where an event is about to happen, if it needs to go. True when the event should wait for it.</summary>
    private bool Attend(BattleEvent e)
    {
        if (CutTo(e)) return true;
        switch (e)
        {
            case NoiseHeard n when _stage.Turn == Side.Hostile && n.Noise != NoiseKind.Siren && !_stage.Explained(n) && _heardAt.All(h => h.DistanceTo(n.Place) > 8):
                // What the squad hears in their turn is gone to look at once, and not at every step of it.
                _heardAt.Add(n.Place);
                _eye.Look(At(n.Place));
                break;
            case Stepped s when _stage.IsOurs(s.Soldier):
                if (TurnedTo is null || TurnedTo == s.Soldier) _eye.Keep(s.ToSpot.ToVector());
                return false;
            case Stepped s when Drawn(s.Soldier) is null:
                return false;
            case Stepped s:
                _eye.Look(s.FromSpot.ToVector());
                break;
            case ShotFired { Round: <= 1 } s:
                // Where a miss ends up is no place to look.
                // And nobody is gone to whom the squad does not see: then it is where it strikes.
                if (Drawn(s.Shooter)?.Feet is { } from) _eye.LookAtBoth(from, Drawn(s.Aimed)?.Feet ?? (s.Struck == Struck.Nothing ? from : s.End.ToVector()));
                else if (s.Struck != Struck.Nothing) _eye.Look(s.End.ToVector());
                break;
            case ShotGlimpsed s:
                if (s.Struck == Struck.Nothing) return false;
                _eye.Look(s.End.ToVector());
                break;
            case GrenadeThrown g:
                if (Drawn(g.Soldier) is { } throws) _eye.LookAtBoth(g.To.ToVector(), throws.Feet); else _eye.Look(g.To.ToVector());
                break;
            case WentDown d when Drawn(d.Soldier) is { } lost:
                _eye.Look(lost.Feet);
                break;
            case ContactChanged c when Cast.Drawn(c.Contact) && !_announced.Contains(c.Subject) && Worth(c) && !WillMeet(c):
                _eye.Look(At(c.Contact.Place));
                break;
            default:
                return false;
        }
        if (!_eye.OnItsWay) return false;
        HoldUntil(() => !_eye.OnItsWay, 1.6 * Rate);
        return true;
    }

    /// <summary>Whether a man just seen is worth going to look at: always while it is quiet, and in a fight only when he is close.</summary>
    private bool Worth(ContactChanged c)
        => _stage.Mission is not { AlarmRaised: true } && !_stage.Fighting
            || _stage.ArrivedOf(c.Observer) is { } observer && At(observer).DistanceTo(At(c.Contact.Place)) < 22f;

    /// <summary>How long the siren is heard at full strength, and how long it takes to die away: real seconds, whatever the speed of play.</summary>
    private const float SirenSeconds = 3.5f, SirenFades = 3.5f;

    /// <summary>The horns are on the command block's roof, or over the middle of the place if there is none.</summary>
    private Vector3 SirenAt()
    {
        var main = _site.Site.Buildings.FirstOrDefault(b => b.Id == "main") ?? _site.Site.Buildings.FirstOrDefault();
        if (main is null) return Vector3.Up * 4f;
        var corner = main.Outline[0].ToVector();
        return new Vector3(corner.X, _site.GroundAt(corner.X, corner.Y) + (float)main.RoofHeight + 1f, corner.Y);
    }

    // ---- one by one ----

    private void Play(BattleEvent e)
    {
        var knew = e is ContactChanged change ? _stage.Best(change.Subject) : null;
        _stage.Apply(e);
        // Whoever stands there scratching himself has left it off when any of this is seen or heard.
        if (e is ShotFired or ShotGlimpsed or GrenadeThrown or GrenadeBurst or Hurt or WentDown or Knifed or Reacted or Stared or Coughing || e is Stepped step && !_stage.IsOurs(step.Soldier)) Hexcom.Game.Soldiers.Soldier.Stir();

        switch (e)
        {
            case RoundBegan r:
                _hud.AddLog(new LogLine($"Round {r.Round}"));
                break;

            case SideTurnBegan t:
                if (t.Side == Side.Hostile) { _theirs = Time.GetTicksMsec(); _spentOn.Clear(); _stage.Overheard = null; }
                else if (_theirs > 0)
                {
                    TheirsTook = (Time.GetTicksMsec() - _theirs) / 1000.0;
                    if (Accounts) GD.Print($"their turn before round {_stage.Round}: {TheirsTook:0.0} s ({string.Join(", ", _spentOn.OrderByDescending(p => p.Value).Where(p => p.Value >= 0.05).Select(p => $"{p.Key} {p.Value:0.0}"))})");
                }
                _spare = Longest;
                // Who was kept down is so until his own turn.
                foreach (var up in _pinned.Where(a => a.Side == t.Side).ToList()) { up.Figure.Suppressed = false; _pinned.Remove(up); }
                _heardAt.Clear();
                _hud.AddLog(new LogLine(t.Side == Side.Player ? "Our turn." : "Their turn."));
                // The words for it go over the screen, and there is nothing else to see if nobody of ours notices anything.
                if (t.Side == Side.Hostile) Hold(0.6 * Rate);
                break;

            case Stepped s:
                Step(s);
                break;

            case SideTurnEnded { Side: Side.Hostile }:
                // Long enough to see that they walk, and where to.
                if (_strolls.Any(s => _eye.Sees(s.Man.Feet))) HoldUntil(() => _strolls.Count == 0, 1.2 * Rate);
                break;

            case Turned t:
                if (_cast.Of(t.Soldier) is { } turner) turner.Wanted = (float)t.To;
                Along(t.At, t.Ticks, _ => { });
                break;

            case Leaned l:
                Lean(l);
                break;

            case StanceChanged c:
                if (_cast.Of(c.Soldier) is { } bender) bender.Crouched = c.Stance == Stance.Crouching;
                Along(c.At, c.Ticks, _ => { });
                break;

            case ShotFired s:
                Shoot(s);
                break;

            case ShotGlimpsed s:
                Glimpse(s);
                break;

            case Hurt h:
                Wound(h);
                break;

            case WentDown d:
                GoDown(d);
                break;

            case Suppressed s when Drawn(s.Soldier) is { } pinned:
                pinned.Figure.Suppressed = true;
                _pinned.Add(pinned);
                _hud.Pop(pinned.Figure.HeadTop, "Suppressed", PopKind.Note);
                break;

            case WeaponReadied w when Drawn(w.Soldier) is { } loader:
                loader.Figure.Do(w.Family == Family.Kinetic ? Deed.Reload : Deed.Cool, w.Ticks / 10f);
                Ear?.PlayAt(w.Family == Family.Kinetic ? Cue.Reload : Cue.Cooling, loader.Chest);
                Hold(0.9);
                break;

            case GrenadeThrown g:
                Throw(g);
                break;

            case GrenadeBurst b:
                Reveal(b.Centre.ToVector());
                _blast = (b.Centre.ToVector(), _clock);
                if (!_grenadeShown) HoldFor(_effects.Explode(b.Centre.ToVector(), (float)b.Radius), 3);
                _grenadeShown = false;
                Blast(b.Centre.ToVector(), (float)b.Radius);
                break;

            case SmokeGrew s:
                if (!s.FoundSo) Reveal(s.Cloud.Centre.ToVector());
                Smoke(s.Cloud, s.FoundSo);
                if (!s.FoundSo)
                {
                    _hud.AddLog(new LogLine($"Smoke: thick until round {s.ThinsRound}, gone in round {s.GoneRound}.", LogKind.Plain));
                    Hold(0.9);
                }
                break;

            case GasGrew s:
                if (!s.FoundSo) Reveal(s.Cloud.Centre.ToVector());
                // Told again when a door lets it spread: then it only reaches further.
                var spreads = !_gases.Add(s.Cloud.Id);
                Smoke(s.Cloud, s.FoundSo || spreads, true);
                if (!s.FoundSo && !spreads)
                {
                    _hud.AddLog(new LogLine(s.Thin ? "Gas in the open: gone next round." : "Gas fills the room.", LogKind.Plain));
                    Hold(0.9);
                }
                break;

            case GasGone s:
                _effects.ClearSmoke($"{s.Cloud}");
                break;

            case Knifed k:
                Knife(k);
                break;

            case Coughing c when Drawn(c.Soldier) is { } choking:
                Ear?.PlayAt(Cue.Cough, choking.Chest + Vector3.Up * 0.3f);
                _hud.Pop(choking.Figure.HeadTop, "Coughs", PopKind.Note);
                break;

            case Stared s when Drawn(s.Soldier) is { } startled:
                _hud.Pop(startled.Figure.HeadTop, "Startled", PopKind.Note);
                Ear?.PlayAt(Cue.Gasp, startled.Chest + Vector3.Up * 0.4f);
                Ear?.Still(s.Ticks / 10f / Mathf.Max(ClockRate, 0.5f) + 0.6f);
                _hud.AddLog(new LogLine($"{Capital(NameOf(s.Soldier))} has just seen {NameOf(s.Whom)} and is startled: {Seconds(s.Ticks)}.", LogKind.Theirs));
                Hold(0.4);
                break;

            case ArcHeld a when !_stage.IsOurs(a.Soldier) && Drawn(a.Soldier) is { } waiting:
                _hud.Pop(waiting.Figure.HeadTop, OnADoor(waiting.Feet, a.Arc) ? "Holds the door" : "Holds his fire, waiting", PopKind.Note);
                break;

            case StoppedBefore b when _stage.OwnOf(b.Soldier) is { } stopped && Drawn(b.Soldier) is { } halted:
                _hud.Pop(halted.Figure.HeadTop, b.Saw is { } seen ? $"Stops: {NameOf(seen)}" : "Stops", PopKind.Note);
                _hud.AddLog(new LogLine($"{stopped.Name} is there and has not {b.Then switch { DoorOrder => "touched the door", LeaveOrder => "left", UseOrder => "put his hand to it", _ => "done it" }}{(b.Saw is { } who ? $": {NameOf(who)} is in sight" : "")}.", LogKind.Warning));
                break;

            case RadioTalk t:
                Overhear(t);
                break;

            case CallCutShort c when Drawn(c.Caller) is { } cut:
                _hud.Pop(cut.Figure.HeadTop, "Cut short", PopKind.Note);
                Ear?.PlayAt(c.Channel == Channel.Siren ? Cue.Lever : Cue.CallCut, cut.Chest);
                _hud.AddLog(new LogLine($"{Capital(NameOf(c.Caller))} did not get it out: nobody has heard.", LogKind.Ours));
                break;

            case WeaponDrawn w when Drawn(w.Soldier) is { } drawer:
                Ear?.PlayAt(Cue.Holster, drawer.Chest);
                break;

            case SmokeThinned s:
                _effects.ThinSmoke($"{s.Cloud}");
                break;

            case SmokeGone s:
                _effects.ClearSmoke($"{s.Cloud}");
                break;

            case GlassBroken g:
                if (g.FoundSo) _site.BreakGlass(g.WallId);
                else if (!ByButt(g.WallId)) Shatter(g.WallId);
                break;

            case NoiseHeard n:
                Hear(n);
                break;

            case ContactChanged c:
                Notice(c, knew);
                break;

            case WordPassed { Channel: Channel.Radio or Channel.Shout } w when Drawn(w.Caller) is { } caller:
                Call(caller, w.Channel, true);
                break;

            case SeenCalling c when Drawn(c.Caller) is { } caller:
                Call(caller, c.Channel, false, c.Takes > 0, c.Calmly && Talks(c.At) ? null : c.Calmly ? -5f : 0f);
                _hud.AddLog(new LogLine($"{Capital(NameOf(c.Caller))} {(c.Channel == Channel.Shout ? "shouts a warning" : c.Calmly ? "talks on the radio, quite calmly" : c.Takes > 0 ? "begins to call it in" : "reports in")}.", LogKind.Theirs));
                break;

            case Reacted { Kind: not ReactionKind.Surprise } r when Drawn(r.Soldier) is null:
                _reaction = (r.Soldier, r.Kind);
                break;

            case Reacted r when Drawn(r.Soldier) is { } reactor:
                _reaction = (r.Soldier, r.Kind);
                if (r.Action != ReactionAction.Hold)
                    _hud.Pop(reactor.Figure.HeadTop, r.Kind == ReactionKind.Surprise ? "Reacts" : r.Kind.ToString(), PopKind.Note);
                break;

            case HeldFire h when Drawn(h.Soldier) is { } holder:
                _hud.Pop(holder.Figure.HeadTop, "Holds fire", PopKind.Note);
                if (_stage.IsOurs(h.Soldier)) _hud.AddLog(new LogLine($"{_stage.NameOf(h.Soldier)} holds fire: no line any more. Points kept."));
                break;

            case DoorMoved d:
                Door(d);
                break;

            case AlarmRaised a:
                _site.SetAlarm(true);
                Ear?.Start("siren", Loop.AlarmSiren, SirenAt());
                // It has said what it has to say. The red lamps and the line at the top go on saying it, without the noise.
                GetTree().CreateTimer(SirenSeconds).Timeout += () => Ear?.Stop("siren", SirenFades);
                if (_site.Site.Places.FirstOrDefault(p => p.Id == a.PanelId) is { } panel)
                    Ear?.PlayAt(Cue.AlarmPanel, new Vector3((float)panel.At.X, _site.GroundAt((float)panel.At.X, (float)panel.At.Z) + 1.2f, (float)panel.At.Z));
                _hud.Announce(new Banner("ALARM RAISED", $"Relief team in round {a.ReliefRound}{By(a.From)}", BannerKind.Grave));
                _hud.AddLog(new LogLine($"The alarm is up. Relief is due in round {a.ReliefRound}{By(a.From)}.", LogKind.Warning));
                Hold(0.8);
                break;

            case PowerCut cut:
                _site.SetPower(false);
                foreach (var id in new[] { "generator-a", "generator-b", "fence", "siren" }) Ear?.Stop(id, 0.6f);
                _hud.Announce(new Banner("POWER CUT", "The energy fence is down and the lamps are out"));
                _hud.AddLog(new LogLine("The power is out.", LogKind.Ours));
                if (cut.ReliefRound is { } comes) _hud.AddLog(new LogLine($"Somebody will come to see to it: relief in round {comes}{By(cut.From)}.", LogKind.Warning));
                Hold(0.8);
                break;

            case AlarmCut:
                _site.SetAlarm(false);
                Ear?.Stop("siren");
                _hud.Announce(new Banner("ALARM CUT"));
                break;

            case ReliefArrived here:
                _hud.Announce(new Banner("RELIEF TEAM", $"More of them{By(here.From)}", BannerKind.Grave));
                _hud.AddLog(new LogLine("The relief team is here.", LogKind.Warning));
                Hold(0.8);
                break;

            case CoreLoosened c:
                if (_cast.Of(c.By) is { } worker)
                {
                    WorksAtCore(worker);
                    Ear?.PlayAt(Cue.DataCore, worker.Chest, -6f);
                }
                if (c.Left > 0) _hud.AddLog(new LogLine($"{NameOf(c.By)} works at the core: {c.Left} points of work left.", LogKind.Ours));
                Hold(0.7);
                break;

            case CoreTaken c:
                void Said()
                {
                    _hud.Announce(new Banner("CORE TAKEN", "Now get it out"));
                    _hud.AddLog(new LogLine($"{NameOf(c.By)} has the core.", LogKind.Ours));
                }

                // Both hands, and onto his back: the lamps feel it as it leaves the stand.
                if (!Instant && !Hurrying && Drawn(c.By) is { Down: false } takes && _site.CoreAt is { } stands && stands.DistanceTo(takes.Chest) < 2.2f)
                {
                    takes.Works = true;
                    takes.Wanted = Bearings.From(takes.Feet, stands, takes.Bearing);
                    takes.Figure.Covers(null);
                    if (takes.Figure.LiftsCore(stands + Vector3.Up * SiteView.CoreMiddle, () => { _site.SetCoreTaken(true); _site.Falter(); Ear?.PlayAt(Cue.DataCore, takes.Chest); }))
                    {
                        HoldUntil(() => !takes.Figure.Handles, 6 * Rate, () => { takes.Works = false; _site.SetCoreTaken(true); takes.Figure.CarryCore(true); Lifted(c, Said, felt: true); });
                        break;
                    }

                    takes.Works = false;
                }

                _site.SetCoreTaken(true);
                if (_cast.Of(c.By) is { } taker) Ear?.PlayAt(Cue.DataCore, taker.Chest);
                _cast.Of(c.By)?.Figure.CarryCore(true);
                Lifted(c, Said);
                break;

            case RelaySilent:
                // The lamps have dipped as it came out of its stand. Who notices is theirs to know; ours know only that somebody will.
                _hud.Announce(new Banner("THE RELAY IS SILENT", "They will know by now", BannerKind.Grave));
                _hud.AddLog(new LogLine("The relay falls silent. Whoever is near it will notice.", LogKind.Warning));
                Hold(0.8);
                break;

            case OrdersHeard { Orders.Count: > 0 } o:
                // A voice out of somebody's radio, at the end of their turn: it stands there all through ours.
                _stage.Overheard = Words.Overheard(o);
                if (Accounts) GD.Print($"overheard in round {o.Round}: {Words.Order(o)}");
                _hud.AddLog(new LogLine($"{NameOf(o.Listener)} overhears{(o.Channel == Channel.Radio ? " on their radio" : "")}: “{Words.Order(o)}”", LogKind.Warning) { Listed = true });
                Ear?.Play(o.Channel == Channel.Radio ? Cue.RadioTheirs : Cue.Shout);
                Hold(0.8);
                break;

            case CoreDropped c:
                foreach (var a in _cast.All) a.Figure.CarryCore(false);
                _hud.Announce(new Banner("CORE DROPPED", "Pick it up", BannerKind.Alert));
                break;

            case SoldierLeft l:
                _hud.AddLog(new LogLine($"{NameOf(l.Soldier)} is out{(l.WithCore ? " with the core" : "")}.", LogKind.Ours));
                Hold(0.3);
                break;
        }
        _cast.Look();
    }

    /// <summary>The last thing worth a picture that happened, for <c>--shot-when</c>.</summary>
    public string Sign { get; private set; } = "";

    private void Call(Actor caller, Channel channel, bool ours, bool begins = false, float? gain = 0f)
    {
        caller.Figure.Do(Deed.Call, 1f);
        // One of the others puts a hand to his ear, another one every time.
        if (ours && channel == Channel.Radio)
        {
            var others = _stage.Arrived.Select(o => _cast.Of(o.Id)).Where(a => a is { Down: false } && a != caller).ToList();
            for (var i = 0; i < others.Count; i++)
                if (others[(i + _heard) % others.Count]!.Figure.Hears()) break;
            _heard++;
        }
        if (!ours) Sign = "enemy calls";
        if (gain is { } loud) Ear?.PlayAt(channel == Channel.Shout ? Cue.Shout : begins ? Cue.CallBegun : ours ? Cue.RadioOurs : Cue.RadioTheirs, caller.Chest, loud);
        _hud.Pop(caller.Figure.HeadTop, channel == Channel.Shout ? "Shouts" : "On the radio", PopKind.Note);
    }

    private int _heard;
    private double _talked = -1;

    /// <summary>Whether what is said on their radio at that moment is played by itself, so that a voice besides would be one too many.</summary>
    private bool Talks(double at) => _talked == at || _waiting.TakeWhile(i => i is not Snapshot).OfType<RadioTalk>().Any(t => t.At == at);

    /// <summary>What the garrison says to one another on the radio, where one of ours can hear it: by it the squad knows how long the silent stay unmissed.</summary>
    private void Overhear(RadioTalk t)
    {
        if (_stage.ArrivedOf(t.Listener) is not { } own) return;
        var met = t.Silent.Select(NameOf).ToList();
        // Those the squad has met by name, the others only as so many.
        var others = t.Unanswered - met.Count;
        if (t.Topic == Topic.RollCall && others > 0) met.Add(met.Count == 0 ? $"{others}" : $"{others} more");
        var silent = string.Join(" and ", new[] { string.Join(", ", met.SkipLast(1)), met.LastOrDefault() ?? "" }.Where(w => w != ""));
        var said = t.Topic == Topic.GoAndSee
            ? $"somebody is sent {(silent == "" ? "to look" : $"to see after {silent}")}"
            : $"they call round: {(t.Answers == 0 ? "nobody answers" : $"{t.Answers} answer{(t.Answers == 1 ? "s" : "")}")}{(silent == "" || t.Answers == 0 ? "" : $", {silent} {(t.Unanswered == 1 ? "does" : "do")} not")}";
        if (t.Where is { } there)
        {
            _marks.Ripple(At(there), 3f, MarkSide.Theirs);
            _hud.Pop(At(there) + Vector3.Up * 0.4f, "Sent here", PopKind.Note);
        }
        _hud.AddLog(new LogLine($"{own.Name} hears the radio: {said}.", t.Unanswered > 0 || t.Topic == Topic.GoAndSee ? LogKind.Warning : LogKind.Theirs));
        _talked = t.At;
        var cue = t.Topic == Topic.GoAndSee ? Cue.GoAndSee : t.Unanswered > 0 ? Cue.RollCallMissed : Cue.RollCall;
        // Out of a handset near by, or out of our own.
        if (t.Place is { } near) Ear?.Heard(cue, At(near) + Vector3.Up, (float)t.Blur, 0f, id => id == t.Listener);
        else if (_cast.Of(Ear?.With ?? t.Listener) is { } set) Ear?.PlayAt(cue, set.Chest, -6f);
        Hold(0.5);
    }

    private ulong _theirs;

    /// <summary>How long their last turn took on the screen, in seconds by the wall: for the tests.</summary>
    public double TheirsTook { get; private set; }

    /// <summary>Whether it is printed after each of their turns what it took and for what.</summary>
    public bool Accounts { get; set; }

    private readonly Dictionary<string, double> _spentOn = new();

    private void Spent(bool holding, double delta)
    {
        var on = holding ? $"after {LastPlayed}" : _afoot.Count > 0 ? $"walk of {string.Join("+", _afoot.Keys.Select(NameOf))}" : _acts.Count > 0 ? $"during {LastPlayed}" : _waiting.Count > 0 ? "gaps" : "thinking";
        _spentOn[on] = _spentOn.GetValueOrDefault(on) + delta;
    }

    private readonly HashSet<Actor> _pinned = new();

    /// <summary>Where something was heard in this turn of theirs.</summary>
    private readonly List<Hex> _heardAt = new();

    private void Step(Stepped s)
    {
        using var part = Stalls.Of("play.step");
        var from = s.FromSpot.ToVector();
        var to = s.ToSpot.ToVector();
        var ours = _stage.IsOurs(s.Soldier);
        var actor = _cast.Need(s.Soldier, from, (float)s.Facing);
        if (actor.Down) return;
        var crossing = s.Kind switch { StepKind.Vault => Over(from, to), StepKind.Ladder => new Crossing(from, to, null), _ => null };
        var way = crossing is null ? WayOf(s) : null;
        var (off, out_) = (from, to);
        (from, to, crossing) = Beside(s, from, to, crossing);
        (off, out_) = (from - off, to - out_);

        var metres = from.DistanceTo(to);
        actor.Crouched = s.Stance == Stance.Crouching;
        // One step back or aside with his face where it was; whoever has to turn for the way he ends up facing goes there first and turns then.
        var keeps = crossing is null && Mathf.Abs(Bearings.Difference(actor.Bearing, (float)s.Facing)) < 25f && Mathf.Abs(Bearings.Difference(actor.Wanted, (float)s.Facing)) < 25f;
        actor.Wanted = keeps ? (float)s.Facing : Bearings.From(from, to, (float)s.Facing);
        actor.Aiming = false;
        actor.Figure.Runs(s.Gait == Gait.Run);
        // Asked again as he goes: a key may be let go, or held, when he is half way.
        void Stops()
        {
            var last = crossing is null && !_waiting.Take(16).TakeWhile(e => e is not (TurnBegan or SideTurnBegan)).Any(e => e is Stepped more && more.Soldier == s.Soldier);
            actor.Figure.WillStop(last ? to : null);
            // He brakes into it.
            if (last) actor.Figure.Covers(_cast.CoverFor(actor, s.To, (float)s.Facing));
        }
        Stops();
        (actor.Passes, actor.PassesRight) = (s.Squeezes, s.Room == Hand.Right);
        actor.Held = !ours;
        if (!ours) Reveal(to);
        var pace = metres / Math.Max(1, s.Ticks) * (float)TicksPerSecond;
        if (crossing is not null) _crossings++;
        // Nobody puts his hands on what still stands in the frame of a window that was broken before.
        if (s.Kind == StepKind.Vault)
            foreach (var w in _site.Site.Walls)
                if (w.Matter == Matter.Glass && _site.IsSmashed(w.Id) && from.Lerp(to, 0.5f) is var mid && Plan.DistanceTo(w.A, w.B, new(mid.X, mid.Z)) < 0.5) _site.SweepSill(w.Id, mid, 0.45f);
        actor.Climbs = crossing is { Clear: > 1.2f };
        actor.Through = crossing is { Height: not null, Clear: <= 1.2f } ? crossing : null;
        _afoot[s.Soldier] = (pace, Fastest(s.Soldier, actor.Crouched, s.Gait), s.At, s.At + s.Ticks);
        Along(s.At, s.Ticks, share =>
        {
            if (way is { } run)
            {
                var (at, bearing) = run.Line.At(run.Piece + share);
                actor.Feet = at + off.Lerp(out_, share);
                if (!keeps) actor.Wanted = bearing;
            }
            else actor.Feet = from.Lerp(to, share);
            if (ours) Stops();
            if (crossing is not null) actor.Figure.Cross(crossing, share);
            actor.Pace = pace * ClockRate;
            actor.MovedOn = Engine.GetProcessFrames();
        }, () =>
        {
            if (crossing is not null) _crossings--;
            actor.Climbs = false;
            actor.Through = null;
            _strode = s.Soldier;
            // His next step may have begun before this one is put away.
            if (_afoot.TryGetValue(s.Soldier, out var last) && last.Since == s.At) _afoot.Remove(s.Soldier);
            if (!_afoot.ContainsKey(s.Soldier)) actor.Passes = null;
            Home(s, actor);
            if (ours) return;
            // Still held if his next step is on its way; otherwise the contacts decide whether he stays in the picture.
            if (s.ToView && _waiting.Count > 0 && _waiting[0] is Stepped next && next.Soldier == s.Soldier) return;
            actor.Held = false;
            _cast.Look();
        });

        if (s.Kind == StepKind.Vault) Ear?.PlayAt(Cue.Vault, to);
        // He with whom one hears has his own boots to be heard, each as it comes down.
        else if (Ear?.With != s.Soldier || actor.Figure is not SoldierFigure) Ear?.Step(s.Kind == StepKind.Ladder ? Surface.Metal : Under(to), to + Vector3.Up * 0.1f, s.Stance == Stance.Crouching, ours ? 0f : 3f);
    }

    /// <summary>How far each of them is from the middle of his place, on his way to a wall or away from one.</summary>
    private readonly Dictionary<int, Vector3> _beside = new();

    /// <summary>
    /// Whoever will go over a wall near the end of it makes for the place where there is enough of it already on the way there, a little with every step, and
    /// comes back to the middle of his way after it. What he has not got room or time for he does without: he climbs over instead of lying down on it.
    /// </summary>
    private (Vector3 From, Vector3 To, Crossing? Crossing) Beside(Stepped s, Vector3 from, Vector3 to, Crossing? crossing)
    {
        // Sideways along a wall nobody goes faster than a walk, on the screen: 1.6 m/s at the most, in the fifth of the time there is for it.
        var most = Mathf.Clamp(1.07f * 0.22f * s.Ticks / (float)TicksPerSecond / Mathf.Max(ClockRate, 0.1f), 0.05f, 0.45f);
        var before = _beside.GetValueOrDefault(s.Soldier);
        var ahead = _waiting.OfType<Stepped>().Where(n => n.Soldier == s.Soldier).Take(3).ToList();
        var after = Vector3.Zero;
        if (crossing is { Square: { } square })
        {
            var right = square.Cross(Vector3.Up);
            float wanted = crossing.Slide, has = before.Dot(right), left = wanted - has;
            // The rest in one go at a walk, no more.
            float gets = has + Mathf.Clamp(left, -most, most);
            crossing = crossing with { From = from + before, Slide = gets - has, Climbs = Mathf.Abs(wanted - gets) > 0.35f };
            // Down on the other side he stands before the place he went over.
            after = right * (gets - Mathf.Clamp(gets, -most, most));
            for (var i = 0; i < 4 && !Free(to + after, to); i++) after *= Mathf.Max(0, 1 - most / 4 / Mathf.Max(after.Length(), 0.01f));
            crossing = crossing with { To = to + after };
        }
        else if (crossing is null && ahead.FindIndex(n => n.Kind == StepKind.Vault) is >= 0 and var steps && Over(ahead[steps].FromSpot.ToVector(), ahead[steps].ToSpot.ToVector()) is { Square: { } face } next)
            after = before + (face.Cross(Vector3.Up) * next.Slide - before) / (steps + 1);
        else if (crossing is null && ahead.Count > 0) after = before / 2;

        // Never into anything: the ground beside his place has to be as free as his place is.
        // Or as much of it as there is room for.
        if (crossing is null)
            for (var i = 0; i < 6 && after.Length() > 0.05f && !(Free(to + after, to) && Free((from + before + to + after) / 2, (from + to) / 2)); i++) after = i < 5 ? after * 0.75f : Vector3.Zero;
        var gone = after - before;
        if (crossing is null && gone.Length() > 0.75f * from.DistanceTo(to)) after = before + gone.Normalized() * 0.75f * from.DistanceTo(to);
        if (after == Vector3.Zero) _beside.Remove(s.Soldier); else _beside[s.Soldier] = after;
        return (from + before, to + after, crossing);

        bool Free(Vector3 at, Vector3 place)
        {
            Rules.Sites.Point p = new(at.X, at.Z), own = new(place.X, place.Z);
            foreach (var w in _site.Site.Walls) if (w.Top > 0.3 && w.Foot < 1.6 && Plan.DistanceTo(w.A, w.B, p) is var far && far < w.Thickness / 2 + 0.38 && far < Plan.DistanceTo(w.A, w.B, own) - 0.02) return false;
            foreach (var o in _site.Site.Props) if (o.Height > 0.25 && Plan.ToLocal(o.Centre, o.TurnDegrees, p) is var (along, across) && Math.Abs(along) < o.Width / 2 + 0.38 && Math.Abs(across) < o.Depth / 2 + 0.38) return false;
            return true;
        }
    }

    /// <summary>He has come to the end of his way out of place: a step or two to the side at his ease, unless he is off again before that.</summary>
    private void Home(Stepped s, Actor man)
    {
        if (!_beside.TryGetValue(s.Soldier, out var off) || _waiting.OfType<Stepped>().Any(n => n.Soldier == s.Soldier)) return;
        var there = s.ToSpot.ToVector();
        Along(s.At + s.Ticks, off.Length() / 0.9 * TicksPerSecond, share =>
        {
            if (man.Down || _afoot.ContainsKey(s.Soldier) || !_beside.ContainsKey(s.Soldier)) return;
            var left = _beside[s.Soldier] = off * (1 - share);
            if (share >= 1) _beside.Remove(s.Soldier);
            (man.Feet, man.Pace, man.MovedOn) = (there + left, 0.9f * ClockRate, Engine.GetProcessFrames());
        });
    }

    /// <summary>What he vaults between two places: the tallest thing in the way, how high it stands above his feet, where it is and what is open above it.</summary>
    internal Crossing Over(Vector3 from, Vector3 to)
    {
        const int Parts = 24;
        // His way may only graze the end of it, and his shoulder still has to go over.
        foreach (var wide in new[] { 0f, 0.15f, 0.3f })
        {
            float top = 0f, first = 1f, last = 0f, under = float.MaxValue;
            var face = Vector3.Zero;
            for (var i = 0; i <= Parts; i++)
            {
                var share = i / (float)Parts;
                var at = from.Lerp(to, share);
                var p = new Rules.Sites.Point(at.X, at.Z);
                var here = 0f;
                foreach (var w in _site.Site.Walls)
                {
                    // A pane there would have to be broken before anybody could get through.
                    if (w.Matter == Matter.Glass || Plan.DistanceTo(w.A, w.B, p) > w.Thickness / 2 + wide) continue;
                    if (w.Foot < 0.5 && w.Top < 1.5) (here, face) = (Mathf.Max(here, _site.GroundAt(at.X, at.Z) + (float)w.Top - at.Y), new Vector3((float)(w.B.Z - w.A.Z), 0, (float)(w.A.X - w.B.X)).Normalized());
                    else if (w.Foot >= 0.5) under = Mathf.Min(under, _site.GroundAt(at.X, at.Z) + (float)w.Foot - at.Y);
                }
                foreach (var o in _site.Site.Props)
                    if (o.Height < 1.5 && Plan.ToLocal(o.Centre, o.TurnDegrees, p) is var (along, across) && Math.Abs(along) <= o.Width / 2 + wide && Math.Abs(across) <= o.Depth / 2 + wide)
                    {
                        here = Mathf.Max(here, _site.GroundAt((float)o.Centre.X, (float)o.Centre.Z) + (float)o.Height - at.Y);
                        // Across the shorter way of it.
                        var (sin, cos) = Mathf.SinCos(Mathf.DegToRad((float)o.TurnDegrees));
                        face = o.Depth <= o.Width ? new Vector3(-sin, 0, cos) : new Vector3(cos, 0, sin);
                    }

                if (here <= 0f) continue;
                top = Mathf.Max(top, here);
                (first, last) = (Mathf.Min(first, share), Mathf.Max(last, share));
            }
            if (top > 0f && last - first > 0.05f)
            {
                // He goes at it squarely, whichever way he came, and where there is enough of it on both sides of him to lie on.
                var way = (to - from) with { Y = 0 };
                way = way.Normalized();
                if (face.Dot(way) < 0) face = -face;
                float square = face.Dot(way), thick = (last - first) * from.DistanceTo(to), middle = (first + last) / 2f;
                if (square < 0.6f) return new Crossing(from, to, Mathf.Clamp(top, 0.4f, 1.5f), middle, thick, Mathf.Min(under - top, 9f));
                Vector3 at = from.Lerp(to, middle), right = face.Cross(Vector3.Up);
                float left = Goes(at, -right, top + from.Y), more = Goes(at, right, top + from.Y), needs = top > 1.04f ? 0.95f : 0.45f, legs = top > 1.04f ? 1.25f : 0.45f;
                float slide = left < needs ? Mathf.Clamp(more - legs, 0, needs - left) : more < legs ? -Mathf.Clamp(left - needs, 0, legs - more) : 0;
                return new Crossing(from, to, Mathf.Clamp(top, 0.4f, 1.5f), middle, thick * square, Mathf.Min(under - top, 9f), face, Mathf.Clamp(slide, -1.1f, 1.1f));
            }
        }
        // Onto or off a kerb there is nothing between the two: he only climbs it.
        return new Crossing(from, to, 0.5f);
    }

    /// <summary>How far the top of what he goes over runs on from there at about that height, 2.4 m at most.</summary>
    private float Goes(Vector3 at, Vector3 along, float height)
    {
        for (var far = 0.1f; far < 2.4f; far += 0.1f)
        {
            var p = new Rules.Sites.Point(at.X + along.X * far, at.Z + along.Z * far);
            var here = 0f;
            foreach (var w in _site.Site.Walls)
                if (Plan.DistanceTo(w.A, w.B, p) <= w.Thickness / 2 && (w.Foot < 0.5 || w.Foot < height + 0.9)) here = Mathf.Max(here, _site.GroundAt((float)p.X, (float)p.Z) + (float)w.Top);
            foreach (var o in _site.Site.Props)
                if (Plan.ToLocal(o.Centre, o.TurnDegrees, p) is var (u, v) && Math.Abs(u) <= o.Width / 2 && Math.Abs(v) <= o.Depth / 2) here = Mathf.Max(here, _site.GroundAt((float)o.Centre.X, (float)o.Centre.Z) + (float)o.Height);
            if (Mathf.Abs(here - height) > 0.2f) return far - 0.1f;
        }

        return 2.4f;
    }

    /// <summary>What a boot lands on there.</summary>
    public Surface Under(Vector3 at)
    {
        if (_site.HeightAt(at.X, at.Z) > _site.GroundAt(at.X, at.Z) + 1f) return Surface.Metal;
        return _site.Site.Buildings.Any(b => Plan.Inside(b.Outline, new Rules.Sites.Point(at.X, at.Z)))
            || _site.Site.Ground.SurfaceAt(at.X, at.Z) == Rules.Surface.Paved ? Surface.Concrete : Surface.Dirt;
    }

    // ---- shooting ----

    private static Gun GunOf(string weapon, Family family) => weapon switch
    {
        "Energy carbine" => Gun.EnergyCarbine, "Beam rifle" => Gun.EnergyRifle, "Submachine gun" or "Pistol" => Gun.Smg,
        "Long rifle" => Gun.Marksman, "Guard rifle" or "Squad gun" => Gun.GuardRifle, "Silenced pistol" => Gun.QuietPistol, _ => family == Family.Energy ? Gun.EnergyRifle : Gun.Rifle,
    };

    /// <summary>One round's end as the effects want it: what it is there on the side it came from, a steel skin over a wall or a painted room, and in what colour. One that found somebody
    /// out of sight is told by the rules as gone on past him.</summary>
    private Landing LandingOf(Vector3 from, Vector3 end, Struck struck, string? id, int? soldier)
    {
        var landing = new Landing(end, SurfaceOf(struck, id, soldier)) { Lost = struck == Struck.Nothing };
        if (struck == Struck.Ground) return landing with { At = end with { Y = Mathf.Max(end.Y, _site.FloorOrGround(end.X, end.Z)) }, Surface = Under(end), Normal = Vector3.Up };
        if (struck == Struck.Wall && id is not null && Square(id, from) is { } square) landing = landing with { Normal = square };
        if (struck != Struck.Wall || landing.Surface is Surface.Glass or Surface.Field || id is null || _site.Skin(id, end, from) is not { } skin) return landing;
        return landing with { Surface = skin.Sheet ? Surface.Metal : Surface.Concrete, Paint = skin.Paint };
    }

    /// <summary>Straight out of a wall or a shut door, on the side of a place.</summary>
    private Vector3? Square(string id, Vector3 side)
    {
        var (a, b) = _site.Site.Walls.FirstOrDefault(w => w.Id == id) is { } wall ? (wall.A, wall.B) : _site.Site.Doors.FirstOrDefault(d => d.Id == id) is { } door ? (door.A, door.B) : default;
        var out_ = new Vector3((float)(b.Z - a.Z), 0f, (float)(a.X - b.X));
        if (out_.LengthSquared() < 1e-6f) return null;
        return out_.Normalized() * (out_.Dot(side - new Vector3((float)a.X, side.Y, (float)a.Z)) >= 0f ? 1f : -1f);
    }

    private Surface SurfaceOf(Struck struck, string? id, int? soldier) => struck switch
    {
        // A round that hit somebody the squad cannot see must not sound or look as if it did.
        Struck.Soldier => soldier is null ? Surface.Dirt : Surface.Body,
        Struck.Glass => Surface.Glass,
        Struck.Ground => Surface.Dirt,
        Struck.Prop => _site.Site.Props.FirstOrDefault(p => p.Id == id)?.Look is "rock" or "barrier" or "block" ? Surface.Concrete : Surface.Metal,
        Struck.Wall => _site.Site.Walls.FirstOrDefault(w => w.Id == id)?.Matter switch
        {
            Matter.Mesh or Matter.Light => Surface.Metal, Matter.Field => Surface.Field, Matter.Glass => Surface.Glass, _ => Surface.Concrete,
        },
        _ => Surface.Dirt,
    };

    private void Shoot(ShotFired first)
    {
        // A burst is one pull of the trigger: its later rounds are taken out of the line now, and what they did stays in it.
        var rounds = new List<ShotFired> { first };
        for (var i = 0; i < _waiting.Count && rounds.Count < first.Rounds; i++)
        {
            if (_waiting[i] is Snapshot) break;
            if (_waiting[i] is not ShotFired more || more.Shooter != first.Shooter || more.Round != rounds[^1].Round + 1) continue;
            rounds.Add(more);
            _waiting.RemoveAt(i--);
        }

        var target = first.End.ToVector();
        var shooter = Drawn(first.Shooter);
        foreach (var id in rounds.Select(r => r.StruckSoldier).OfType<int>().Distinct()) if (Fate(id).Down && Drawn(id) is { } doomed) Doomed?.Invoke(doomed);
        Reveal(first.Muzzle.ToVector());
        Reveal(target);

        if (shooter is null)
        {
            Loose(first, rounds, first.Muzzle.ToVector(), null);
            return;
        }

        var aimAt = Drawn(first.Aimed)?.Chest ?? target;
        shooter.Wanted = Bearings.From(shooter.Feet, aimAt, shooter.Bearing);
        var victim = Expose(rounds, shooter);
        if (first.Leaning)
        {
            shooter.Figure.Aim(aimAt, LeanEye(first, shooter));
            (shooter.Aiming, shooter.Aims) = (true, shooter.Aims + 1);
            HoldUntil(() => shooter.Figure.LeanedOut, 2.6, () => Pull(first.Muzzle.ToVector()));
            return;
        }

        var ready = victim ? 0.6 : shooter.Aiming ? 0.12 : 0.45;
        shooter.Figure.ShootsIn = (float)ready;
        shooter.Figure.Aim(aimAt);
        // Whoever had it raised for want of room brings it down now.
        if (shooter.Figure is SoldierFigure figure && figure.WillShoot(ready + 1.5)) ready = Math.Max(ready, 0.3);
        (shooter.Aiming, shooter.Aims) = (true, shooter.Aims + 1);
        // Out of cover he takes as long as it takes him.
        Hold(ready, () => HoldUntil(() => shooter.Figure is not SoldierFigure || shooter.Figure.OnTarget, 1.5, () => Pull(null)));

        void Pull(Vector3? leaned)
        {
            var muzzle = shooter.Figure.Fire(aimAt);
            // Leaning out it leaves from where he has his weapon, if that is where the rules had it: past the corner, on the line to what it hits.
            if (leaned is { } from && Aside(muzzle, from, target) > 0.25f) muzzle = from;
            Loose(first, rounds, muzzle, shooter);
        }
    }

    /// <summary>How far a place is off the line between two others.</summary>
    private static float Aside(Vector3 place, Vector3 from, Vector3 to)
    {
        var way = (to - from).Normalized();
        var off = place - from;
        return (off - way * off.Dot(way)).Length();
    }

    /// <summary>Where his eye is for a leaned shot. The event has only the muzzle, half a metre ahead of it.</summary>
    private Vector3 LeanEye(ShotFired shot, Actor shooter)
    {
        var muzzle = shot.Muzzle.ToVector();
        var to = _cast.Of(shot.Aimed) is { } aimed && Seen(shot.Aimed) ? aimed.Feet : shot.End.ToVector();
        var stance = shooter.Crouched ? Stance.Crouching : Stance.Standing;
        var ahead = ((to - muzzle) with { Y = 0f }).Normalized() * 0.5f;
        return muzzle - ahead + Vector3.Up * (float)(Body.EyeHeight(stance) - Body.MuzzleHeight(stance));
    }

    /// <summary>Somebody about to be hit well away from where he stands is hit in the head he has put out: it has to be out by then.</summary>
    private bool Expose(List<ShotFired> rounds, Actor shooter)
    {
        foreach (var round in rounds)
        {
            if (round.StruckSoldier is not { } id || Drawn(id) is not { Down: false } struck) continue;
            var end = round.End.ToVector();
            var usual = Body.EyeHeight(struck.Crouched ? Stance.Crouching : Stance.Standing);
            if (((end - struck.Feet) with { Y = 0f }).Length() < 0.3f && end.Y - struck.Feet.Y < usual + 0.06) continue;
            struck.Figure.Aim(shooter.Chest, end);
            (struck.Aiming, struck.Aims) = (true, struck.Aims + 1);
            LowerLater(1.4, struck);
            return true;
        }
        return false;
    }

    private void LowerLater(double seconds, Actor actor)
    {
        var aim = actor.Aims;
        Later(seconds, () =>
        {
            if (actor.Aims != aim) return;
            actor.Aiming = false;
            if (!actor.Down) actor.Figure.Aim(null);
        });
    }

    private (int Soldier, ReactionKind Kind)? _reaction;

    /// <summary>Whoever is in view already when the picture opens is no news.</summary>
    public void KnowThem()
    {
        _announced.UnionWith(_stage.Contacts.Where(Cast.Drawn).Select(c => c.Subject));
        foreach (var c in _stage.Contacts) if (c.Mind.Awareness is { } noticed) _knewUs[c.Subject] = noticed;
    }

    /// <summary>What one pull of the trigger comes to in words, once the rounds have landed. What they did is next in the line of events.</summary>
    private Exchange Tell(ShotFired first, List<ShotFired> rounds, bool landed)
    {
        var hits = rounds.Where(r => r.StruckSoldier is not null).ToList();
        // A stray round is told as what it was: somebody else was hit.
        var target = landed && hits.Count > 0 && hits.All(r => r.StruckSoldier != first.Aimed) ? hits[0].StruckSoldier!.Value : first.Aimed;
        var how = first.Rounds > 1 ? $"{first.Weapon}, burst of {first.Rounds}" : first.Weapon;
        if (_reaction is { } reaction && reaction.Soldier == first.Shooter) how = $"{reaction.Kind}: {char.ToLowerInvariant(how[0])}{how[1..]}";

        var (outcome, result) = (ExchangeResult.Pending, "");
        var lost = 0;
        // Of somebody out of sight nobody knows whether he was hit, and the words are the same for both.
        if (landed && hits.Count == 0) (outcome, result) = (ExchangeResult.Miss, Drawn(first.Aimed) is null ? "No hit seen" : "Missed");
        else if (landed)
        {
            var damage = 0;
            var down = false;
            foreach (var item in _waiting)
            {
                if (item is Snapshot or ShotFired or ShotGlimpsed) break;
                if (item is Hurt h && h.Soldier == target) damage += h.Damage;
                if (item is WentDown d && d.Soldier == target) down = true;
            }
            lost = damage;
            var count = first.Rounds > 1 ? $"{hits.Count} of {first.Rounds} hit" : "Hit";
            outcome = down ? ExchangeResult.Down : ExchangeResult.Hit;
            result = down ? _stage.IsOurs(target) ? $"{NameOf(target)} is down" : "Down" : damage > 0 ? $"{count}, {damage} damage" : count;
        }
        var ours = _stage.IsOurs(first.Shooter);
        var mode = first.Mode.ToLowerInvariant();
        if (_stage.ArrivedOf(first.Shooter) is { } own && own.Main.Name != first.Weapon) mode = $"{first.Weapon.ToLowerInvariant()}, {mode}";
        if (_reaction is { } inTurn && inTurn.Soldier == first.Shooter) mode = $"{inTurn.Kind.ToString().ToLowerInvariant()}, {mode}";
        var had = _stage.ArrivedOf(target) is { } his ? (his.Hp, his.HpMax) : _stage.HealthOf(target) is { } known ? (known.Left, known.Most) : ((int, int)?)null;
        return new Exchange(Capital(NameOf(first.Shooter)), Face?.Invoke(first.Shooter), ours, Capital(NameOf(target)), Face?.Invoke(target), how, result, outcome, _stage.IsOurs(target))
        {
            // Whoever is not drawn is not marked either; the round went where everybody saw it go.
            ShooterAt = Drawn(first.Shooter)?.Chest, TargetAt = Drawn(target)?.Chest ?? first.End.ToVector(),
            TargetHead = Drawn(target)?.Figure.HeadTop, Mode = ours ? mode : null, Chance = ours ? _referee.OddsOf(first) : null, Damage = lost, HpBefore = had?.Item1, HpMax = had?.Item2,
        };
    }

    private void Loose(ShotFired first, List<ShotFired> rounds, Vector3 muzzle, Actor? shooter)
    {
        using var part = Stalls.Of("play.loose");
        _blast = null;
        _hud.ShowExchange(Tell(first, rounds, false));
        var landings = rounds.Select(r => LandingOf(muzzle, r.End.ToVector(), r.Struck, r.StruckId, r.StruckSoldier)).ToList();
        var flight = _effects.Fire(GunOf(first.Weapon, first.Family), muzzle, landings, _stage.IsOurs(first.Shooter) ? MarkSide.Ours : MarkSide.Theirs);
        PastThem(GunOf(first.Weapon, first.Family), muzzle, rounds.Select((r, i) => (landings[i].At, r.StruckSoldier, !landings[i].Lost)), shooter);
        Reach(GunOf(first.Weapon, first.Family), muzzle, rounds.Select(r => (r.End.ToVector(), r.StruckSoldier)).ToList());
        var hit = rounds.Any(r => r.StruckSoldier is not null);
        var ours = _stage.IsOurs(first.Shooter);
        HoldFor(flight, 4, () =>
        {
            _hud.UpdateExchange(Tell(first, rounds, true));
            _reaction = null;
            if (!hit && Drawn(first.Aimed) is { } missed) _hud.Pop(missed.Figure.HeadTop, "Miss", PopKind.Miss);
            if (!hit) _hud.AddLog(new LogLine($"{Capital(NameOf(first.Shooter))} fires at {NameOf(first.Aimed)}{(Drawn(first.Aimed) is null ? "" : " and misses")}.", ours ? LogKind.Ours : LogKind.Theirs));
            SawIt(rounds.Select(r => r.StruckSoldier).OfType<int>().Distinct().Where(i => Fate(i).Down || _cast.Of(i) is { Down: true }).Select(Drawn).OfType<Actor>().ToList());
            Hold(hit ? 0.1 : 0.35);
            if (shooter is not null) LowerLater(first.Leaning ? 0.7 : 1.6, shooter);
        });
    }

    private void Glimpse(ShotGlimpsed s)
    {
        var from = s.From.ToVector();
        var to = s.End.ToVector();
        Reveal(to);
        // To the nearest of eight, in words and on the picture alike, and seen from where it went: no more is known of it than that.
        var wind = Mathf.PosMod(Mathf.Round(Bearings.From(to, from) / 45f) * 45f, 360f);
        _hud.AddLog(new LogLine($"A shot from the {Bearings.Words(wind)}.", LogKind.Warning));
        HoldFor(Arrival(s, wind), 4, () =>
        {
            var hurt = s.StruckSoldier is { } struck && _stage.IsOurs(struck) ? struck : (int?)null;
            var damage = _waiting.TakeWhile(i => i is not (Snapshot or ShotFired or ShotGlimpsed)).OfType<Hurt>().Where(h => h.Soldier == hurt).Sum(h => h.Damage);
            var lost = _waiting.TakeWhile(i => i is not (Snapshot or ShotFired or ShotGlimpsed)).OfType<WentDown>().Any(d => d.Soldier == hurt);
            _hud.ShowExchange(new Exchange("Somebody unseen", null, false, hurt is { } h2 ? NameOf(h2) : "The squad", hurt is { } h3 ? Face?.Invoke(h3) : null,
                s.Family == Family.Energy ? "Energy weapon" : "Gunfire", lost ? $"{NameOf(hurt!.Value)} is down" : hurt is null ? "Missed" : $"Hit, {damage} damage",
                lost ? ExchangeResult.Down : hurt is null ? ExchangeResult.Miss : ExchangeResult.Hit, true)
                {
                    // Only what everybody can see: the man hit, or the hole. A round that hit nothing ends in the air behind whoever it was meant for, on the true line.
                    CameFrom = wind, TargetAt = s.StruckSoldier is { } h4 ? Drawn(h4)?.Chest : s.Struck == Struck.Nothing ? null : to,
                });
            Hold(0.25);
        });
    }

    /// <summary>The last shot from somebody unseen: its wind, the way it was drawn, and when.</summary>
    private (float Wind, float Bearing, double At)? _blind;

    /// <summary>The last thing that went off, if nobody has fired since.</summary>
    private (Vector3 Centre, double At)? _blast;

    /// <summary>
    /// The end of a round nobody saw fired, with what it does there. The bang is where the squad's ears put it, or at the flash if somebody saw that; if neither
    /// is told, somewhere the way it seems to have come.
    /// </summary>
    internal Task Arrival(ShotGlimpsed s, float wind, bool afresh = false)
    {
        var to = s.End.ToVector();
        var gun = s.Family == Family.Energy ? Gun.EnergyRifle : Gun.GuardRifle;
        var now = _waiting.TakeWhile(i => i is not Snapshot).ToList();
        var flash = now.OfType<ContactChanged>().Select(c => c.Contact).FirstOrDefault(c => _stage.IsOurs(c.Observer) && c is { How: LearnedBy.Flash, Blur: 0 });
        var bang = now.OfType<NoiseHeard>().FirstOrDefault(n => !n.Friendly && n.Noise is NoiseKind.Shot or NoiseKind.Beam);

        var same = !afresh && _blind is { } b && b.Wind == wind && _clock - b.At < TicksPerSecond ? b.Bearing : (float?)null;
        var seems = Unseen.Of(wind, to, (float?)s.Face, same, _dice, _solids.Wall);
        _blind = (wind, seems.Bearing, _clock);
        _blast = null;

        var heard = (flash is not null ? At(flash.Place) : bang is not null ? At(bang.Place) : to + Bearings.Ahead(seems.Bearing) * 30f) + Vector3.Up * 1.4f;
        var landing = ArrivalOf(s, seems);
        PastThem(gun, seems.From, new[] { (to, s.StruckSoldier, !landing.Lost) }, null);
        Reach(gun, seems.From, new[] { (to, s.StruckSoldier) });
        return _effects.Arrive(gun, seems.From, landing, heard, flash is not null, MarkSide.Theirs);
    }

    /// <summary>Holes are true, and the dust comes square off a wall; off anything else, back along the way it seemed to come.</summary>
    private Landing ArrivalOf(ShotGlimpsed s, Unseen seems)
    {
        var end = s.End.ToVector();
        if (s.Face is not { } face) return LandingOf(seems.To + seems.Way, end, s.Struck, null, s.StruckSoldier) is var plain && plain.Normal == Vector3.Zero ? plain with { Normal = seems.Way } : plain;
        var here = new Rules.Sites.Point(end.X, end.Z);
        var wall = _site.Site.Walls.Where(w => w.Foot + _site.GroundAt(end.X, end.Z) <= end.Y + 0.1).Select(w => (w.Id, Off: Plan.DistanceTo(w.A, w.B, here)))
            .Concat(_site.Site.Doors.Select(d => (d.Id, Off: Plan.DistanceTo(d.A, d.B, here)))).Where(w => w.Off < 0.35).OrderBy(w => w.Off).Select(w => w.Id).FirstOrDefault();
        return LandingOf(end + Bearings.Ahead((float)face), end, s.Struck, wall, s.StruckSoldier) with { Normal = Bearings.Ahead((float)face) };
    }

    /// <summary>Where a blow seemed to come from. A grenade strikes from where it burst; and somebody unseen, whom the rules do not name, is not to be found by how the man he hit goes down.</summary>
    private Vector3 Blow(int? by, Actor hurt)
        => _blast is { } burst && _clock - burst.At < TicksPerSecond ? burst.Centre
            : by is { } id && _cast.Of(id) is { } known ? known.Feet
            : hurt.Feet + Bearings.Ahead(_blind is { } b && _clock - b.At < 4 * TicksPerSecond ? b.Bearing : hurt.Bearing) * 5f;

    /// <summary>Whoever is in the picture and has a round go close by him, or into the wall beside him, ducks from it. It changes nothing but how he looks.</summary>
    private void PastThem(Gun gun, Vector3 muzzle, IEnumerable<(Vector3 End, int? Struck, bool Lands)> rounds, Actor? shooter)
    {
        var all = rounds.ToList();
        foreach (var man in _cast.All)
        {
            if (man == shooter || man.Down || Drawn(man.Id) is null || all.Any(r => r.Struck == man.Id)) continue;
            var (strength, when, where) = (0f, 0f, muzzle);
            for (var i = 0; i < all.Count; i++)
            {
                var way = all[i].End - muzzle;
                float far = way.Length(), along = Mathf.Clamp((man.Chest - muzzle).Dot(way) / Mathf.Max(way.LengthSquared(), 0.01f), 0, 1);
                var near = muzzle + way * along;
                float wide = new Vector2(near.X - man.Feet.X, near.Z - man.Feet.Z).Length(), over = Mathf.Max(0, near.Y - man.Chest.Y - 0.6f);
                // One of his own men firing past him from beside him is nothing new to him.
                var passes = along * far < 1.5f ? 0 : Mathf.Clamp(1.15f - 0.55f * (wide + over), 0, 1);
                var strikes = all[i].Lands ? Mathf.Clamp(1.1f - 0.45f * all[i].End.DistanceTo(man.Chest), 0, 1) : 0;
                var much = Mathf.Max(passes, strikes) * (shooter is not null && shooter.Side == man.Side ? 0.6f : 1);
                if (much <= strength) continue;
                (strength, when, where) = (much, Effects.Flight(gun, i, strikes > passes ? far : along * far), strikes > passes ? all[i].End : muzzle);
            }
            if (strength > 0.15f) Later(when + 0.05 + 0.09 * _dice.NextDouble(), () => { if (!man.Down) man.Figure.Shy(where, strength); });
        }
    }

    /// <summary>Something has gone off: whoever is near by and in the picture goes down before it, the nearer the lower.</summary>
    private void Shake(Vector3 at)
    {
        foreach (var man in _cast.All)
        {
            if (man.Down || Drawn(man.Id) is null) continue;
            var far = man.Chest.DistanceTo(at);
            var strength = Mathf.Clamp(1.25f - far / 15f, 0, 1);
            if (strength > 0.1f) Later(0.03 + far / 340 + 0.12 * _dice.NextDouble(), () => { if (!man.Down) man.Figure.Shy(at, strength); });
        }
    }

    // For looks alone, and nothing to do with the battle's own.
    private readonly Random _dice = new();

    private void Wound(Hurt h)
    {
        if (Drawn(h.Soldier) is not { } hurt) return;
        var from = Blow(h.By, hurt);
        // The round has mostly had its say already; this is for what nobody saw coming.
        if (!_flinched.Remove(h.Soldier) && h.HitPointsLeft > 0) Hurts(hurt, from, null, h.Damage);
        // Who goes down has one line, and it is that he is down.
        if (h.HitPointsLeft <= 0 && _waiting.TakeWhile(i => i is not (Snapshot or ShotFired or ShotGlimpsed)).OfType<WentDown>().Any(d => d.Soldier == h.Soldier)) return;
        var ours = _stage.IsOurs(h.Soldier);
        var who = h.By is { } shooter ? $"{Capital(NameOf(shooter))} hits {NameOf(h.Soldier)} for {h.Damage}." : $"{Capital(NameOf(h.Soldier))} is hit for {h.Damage}.";
        _hud.AddLog(new LogLine(who, ours ? LogKind.Theirs : LogKind.Ours));
        Hold(0.2);
    }

    /// <summary>Those who were let down by whoever killed them: they need not fall as well.</summary>
    private readonly HashSet<int> _laid = new();

    private void Knife(Knifed k)
    {
        if (Drawn(k.By) is { } hand && _cast.Of(k.Soldier) is { } other)
        {
            // As they stand: beside a wall both have made room and are not where their hexes are.
            hand.Wanted = Bearings.From(hand.Figure.Node.GlobalPosition, other.Figure.Node.GlobalPosition, hand.Bearing);
            // Whoever is awake to it turns on him, and the two have each other by the arms; he may still lose.
            if (!other.Down && Drawn(k.Soldier) is not null && !Instant && (k.Struggled || !k.Down) && hand.Figure.Grapples(other.Figure, k.Down, Stroke, () => Ear?.PlayAt(Cue.LaidDown, other.Feet)))
            {
                other.Wanted = Bearings.From(other.Figure.Node.GlobalPosition, hand.Figure.Node.GlobalPosition, other.Bearing);
                if (k.Down) { _laid.Add(k.Soldier); _fell[k.Soldier] = Time.GetTicksMsec(); }
                else _hud.AddLog(new LogLine($"{Capital(NameOf(k.By))} goes for {NameOf(k.Soldier)} with a knife and fails.", _stage.IsOurs(k.By) ? LogKind.Warning : LogKind.Theirs));
                hand.Grips = true;
                var held = other.Held;
                other.Held = true;
                HoldUntil(() => !hand.Figure.TakesOne, 5 * Rate, () =>
                {
                    (hand.Grips, other.Held) = (false, held);
                    Laid();
                    if (!k.Down) return;
                    _cast.Taken(other);
                    if (!other.Figure.Fallen) other.Figure.Fall(hand.Feet + Vector3.Up, false, null, 0);
                });
                return;
            }
            if (k.Down && !other.Down && Drawn(k.Soldier) is not null && !Instant && hand.Figure.Takes(other.Figure, Stroke, () => Ear?.PlayAt(Cue.LaidDown, other.Feet)))
            {
                // Seen from beginning to end, and nothing else meanwhile.
                _laid.Add(k.Soldier);
                _fell[k.Soldier] = Time.GetTicksMsec();
                _cast.Taken(other);
                hand.Grips = true;
                HoldUntil(() => !hand.Figure.TakesOne, 6 * Rate, () => { hand.Grips = false; Laid(); if (!other.Figure.Fallen) other.Figure.Fall(hand.Feet + Vector3.Up, false, null, 0); });
                return;
            }
            hand.Figure.Do(Deed.Use, 0.6f);

            void Stroke()
            {
                Ear?.PlayAt(Cue.Knife, other.Chest);
                if (k.Struggled) Ear?.PlayAt(Cue.Struggle, other.Chest);
            }
        }
        if (Drawn(k.Soldier) is { } struck)
        {
            Ear?.PlayAt(Cue.Knife, struck.Chest);
            if (k.Struggled) Ear?.PlayAt(Cue.Struggle, struck.Chest);
        }
        var ours = _stage.IsOurs(k.By);
        if (!k.Down) _hud.AddLog(new LogLine($"{Capital(NameOf(k.By))} goes for {NameOf(k.Soldier)} with a knife and fails.", ours ? LogKind.Warning : LogKind.Theirs));
        Hold(0.6);
    }

    private void GoDown(WentDown d)
    {
        if (d.FoundSo)
        {
            // He has lain there for who knows how long: no fall and no sound, and nothing that says when it was.
            var known = _stage.Best(d.Soldier);
            if (known is null && _cast.Of(d.Soldier) is null) return;
            var body = known is null ? _cast.Of(d.Soldier)! : _cast.Need(d.Soldier, At(known.Place), (float)(known.Heading ?? 0));
            if (known is not null) body.Feet = At(known.Place);
            _cast.Drop(body, body.Feet + Vector3.Forward, true);
            _hud.AddLog(new LogLine($"{Capital(NameOf(d.Soldier))} is found {(d.OutCold ? "out cold" : "dead")}.", LogKind.Ours));
            return;
        }
        var told = _falling.Remove(d.Soldier);
        if (_cast.Of(d.Soldier) is not { } lost) return;
        var ours = _stage.IsOurs(d.Soldier);
        var laid = _laid.Remove(d.Soldier);
        // Out of the picture nothing is seen or heard of it.
        if (!laid && !ours && !told && Drawn(d.Soldier) is null)
        {
            _cast.Drop(lost, lost.Feet + Bearings.Ahead(lost.Bearing), true);
            return;
        }
        var from = Blow(d.By, lost);
        if (!lost.Down) Falls(lost, from, null, 0, d.Quietly || d.OutCold);
        var gone = d.OutCold ? "out cold" : "down";
        _hud.AddLog(new LogLine(d.By is { } felled ? $"{Capital(NameOf(d.Soldier))} is {gone}, hit by {NameOf(felled)}." : $"{Capital(NameOf(d.Soldier))} is {gone}.", ours ? LogKind.Warning : LogKind.Ours));
        // Long enough to see him go; he comes to rest while the turn goes on.
        Hold(ours ? 0.8 : 0.45);
    }

    /// <summary>"The south road" at the end of a sentence.</summary>
    internal static string By(string? road) => string.IsNullOrEmpty(road) ? "" : $", by {char.ToLowerInvariant(road[0])}{road[1..]}";

    private readonly HashSet<int> _gases = new();

    private void Smoke(Rules.Grounds.Cloud cloud, bool grown, bool gas = false)
        => _effects.SetSmoke($"{cloud.Id}", cloud.Centre.ToVector(), (float)cloud.Radius, (float)cloud.Height, (x, z) => cloud.Over(new Rules.Sites.Point(x, z)), cloud.Density < 1, grown, gas);

    /// <summary>The smoke that stands already, as the squad knows it.</summary>
    /// <param name="asGas">For a picture: they are gas.</param>
    public void SetSmoke(IEnumerable<Rules.Grounds.Cloud> clouds, bool asGas = false)
    {
        _effects.ClearAllSmoke();
        foreach (var cloud in clouds) Smoke(cloud, true, asGas);
        foreach (var gas in _referee.View.Gas) { _gases.Add(gas.Cloud.Id); Smoke(gas.Cloud, true, true); }
    }

    private void Throw(GrenadeThrown g)
    {
        var smoke = g.Kind is GrenadeKind.Smoke or GrenadeKind.Gas;
        _grenadeShown = !smoke;
        var from = g.From.ToVector();
        var to = g.To.ToVector();
        Reveal(to);
        var peak = (float)g.Peak;
        // From his hand, where that is, and not from where the rules had it: the arc comes to theirs by and by.
        Task Fly() => smoke ? _effects.SmokeGrenade(from, to, peak) : _effects.Grenade(from, to, 4f, peak);
        if (Drawn(g.Soldier) is not { } thrower)
        {
            HoldFor(Fly(), 6);
            return;
        }
        thrower.Wanted = Bearings.From(thrower.Feet, to, thrower.Bearing);
        if (!g.Leaning)
        {
            Toss();
            return;
        }

        // Out first, as for a shot, and back in once it has burst.
        thrower.Figure.Aim(LookOut(to), from);
        (thrower.Aiming, thrower.Aims) = (true, thrower.Aims + 1);
        HoldUntil(() => thrower.Figure.LeanedOut, 2.6, Toss);

        void Toss()
        {
            thrower.Figure.Throw(to, smoke ? Fx.Effects.SmokeShell : Fx.Effects.FragShell, peak);
            HoldUntil(() => thrower.Figure.Threw, 4, () =>
            {
                if (thrower.Figure.Hand is { } hand && hand.DistanceTo(from) < 1.5f) from = hand;
                if (!smoke) SeesItBurst(from, to);
                HoldFor(Fly(), 6, () =>
                {
                    // After that there is nothing to be seen but its dust.
                    Action?.Done(0.55f);
                    Hold(smoke ? 0 : 0.3);
                    if (g.Leaning) LowerLater(0.4, thrower);
                });
            });
        }
    }

    /// <summary>About where it leaves his hand, for the line that is drawn before.</summary>
    /// <param name="rules">Where the rules have it begin: at his eyes.</param>
    public static Vector3 LetsGo(Vector3 rules, Vector3 to, bool kneels)
    {
        var ahead = ((to - rules) with { Y = 0 }).Normalized();
        // As measured at the moment he lets go.
        var (fore, right, up) = kneels ? (0.03f, 0.52f, -0.12f) : (0.29f, 0.47f, 0.20f);
        return rules + ahead * fore + new Vector3(-ahead.Z, 0, ahead.X) * right + Vector3.Up * up;
    }

    /// <summary>What he looks at who leans out to throw something somewhere.</summary>
    public static Vector3 LookOut(Vector3 to) => to + Vector3.Up * 1.2f;

    /// <summary>Broken by somebody who means to climb in there: with the butt, and only then is he off. False if it was a shot or nobody is seen to do it.</summary>
    private bool ByButt(string wallId)
    {
        if (Instant || Hurrying || _site.Site.Walls.FirstOrDefault(w => w.Id == wallId) is not { } pane) return false;
        var next = _waiting.TakeWhile(e => e is not (ShotFired or GrenadeBurst or TurnBegan)).OfType<Stepped>().FirstOrDefault(s => s.Kind == StepKind.Vault);
        if (next is null || Drawn(next.Soldier) is not { Down: false } man || man.Feet.DistanceTo(next.FromSpot.ToVector()) > 1.2f) return false;
        Vector2 a = pane.A.ToVector(), b = pane.B.ToVector(), way = (b - a).Normalized(), at = new(man.Feet.X, man.Feet.Z);
        var along = Mathf.Clamp((at - a).Dot(way), 0.25f, a.DistanceTo(b) - 0.25f);
        var on = a + way * along;
        var into = new Vector3(-way.Y, 0, way.X);
        if (into.Dot(next.ToSpot.ToVector() - next.FromSpot.ToVector()) < 0) into = -into;
        if (at.DistanceTo(on) > 1.7f) return false;
        var ground = _site.GroundAt(on.X, on.Y);
        var high = Mathf.Clamp(man.Feet.Y + (man.Crouched ? 1.15f : 1.32f), ground + (float)pane.Foot + 0.18f, ground + (float)pane.Top - 0.15f);
        man.Wanted = Bearings.From(Vector3.Zero, into, man.Bearing);
        man.Works = true;
        man.Figure.Covers(null);
        if (!man.Figure.BreaksPane(new Vector3(on.X, high, on.Y), into, ground + (float)pane.Foot, () => Shatter(wallId), edge => Sweeps(wallId, edge, into))) { man.Works = false; return false; }
        HoldUntil(() => !man.Figure.Handles, 4 * Rate, () => man.Works = false);
        return true;
    }

    internal void Sweeps(string wallId, Vector3 edge, Vector3 into)
    {
        _site.SweepSill(wallId, edge, 0.16f);
        _effects.SweepGlass(edge, into + Vector3.Up * 0.3f);
    }

    internal void Shatter(string wallId)
    {
        _site.BreakGlass(wallId);
        if (_site.Site.Walls.FirstOrDefault(w => w.Id == wallId) is not { } pane) return;
        var a = pane.A.ToVector();
        var b = pane.B.ToVector();
        var middle = (a + b) / 2f;
        var normal = new Vector3(-(b - a).Y, 0f, (b - a).X).Normalized();
        var height = (float)pane.Height;
        var centre = new Vector3(middle.X, _site.GroundAt(middle.X, middle.Y) + (float)pane.Foot + height / 2f, middle.Y);
        _effects.BreakGlass(centre, normal, a.DistanceTo(b), height, normal);
    }

    // ---- knowing ----

    private (string, int) _told;

    private void Hear(NoiseHeard n)
    {
        if (_stage.Explained(n)) return;
        var at = At(n.Place);
        _marks.Ripple(at, Mathf.Max(3f, (float)n.Blur), MarkSide.Theirs);
        var cue = n.Noise switch
        {
            NoiseKind.Voice => Cue.RadioTheirs, NoiseKind.Door => Cue.DoorOpen, NoiseKind.Glass => Cue.GlassBreak, NoiseKind.Reload => Cue.Reload, NoiseKind.Pop => Cue.SmokePop,
            NoiseKind.Footsteps => Cue.StepConcrete, NoiseKind.Work => Cue.DataCore, NoiseKind.Struggle => Cue.Struggle,
            NoiseKind.Fall => Cue.LaidDown, NoiseKind.Canister => Cue.GasPop, NoiseKind.Cough => Cue.Cough, _ => (Cue?)null,
        };
        if (cue is { } heard && !(n.Noise == NoiseKind.Voice && Talks(n.At))) Ear?.Heard(heard, at + Vector3.Up, (float)n.Blur, n.Noise == NoiseKind.Footsteps ? 6f : 0f, n.Listeners.Contains, n.Behind is not null);
        if (_stage.ArrivedOf(n.Listener) is { } listener)
        {
            // Somebody walking on is one thing heard, not one for each of his strides.
            var line = $"{listener.Name} hears {Words.Of(n.Noise, n.Behind is not null)} to the {Bearings.Words(Bearings.From(At(listener), at))}.";
            if (_told != (line, _stage.Round)) _hud.AddLog(new LogLine(line, LogKind.Warning));
            _told = (line, _stage.Round);
        }
        if (n.Noise is not NoiseKind.Siren && !Quiet) Hold(0.2);
    }

    private void Notice(ContactChanged c, Contact? knew)
    {
        var contact = c.Contact;
        if (!_stage.IsOurs(c.Observer)) return;

        // A figure that has just come into view has to be put where he is before he is shown.
        if (Cast.Drawn(contact) && _cast.Of(c.Subject) is not { Held: true })
        {
            var actor = _cast.Need(c.Subject, At(contact.Place), (float)(contact.Heading ?? 0));
            if (!actor.Down && actor.Showing == Showing.Hidden)
            {
                actor.Feet = At(contact.Place);
                if (contact.Heading is { } heading) actor.Wanted = actor.Bearing = (float)heading;
                actor.Crouched = contact.Stance == Stance.Crouching;
            }
        }

        if (Cast.Drawn(contact) && _announced.Add(c.Subject))
        {
            var observer = _stage.ArrivedOf(c.Observer);
            var at = At(contact.Place);
            var line = observer is null ? null : $"{Capital(NameOf(c.Subject))}, {At(observer).DistanceTo(at):0} m {Bearings.Words(Bearings.From(At(observer), at))}";
            Reveal(at);
            // One banner for a group: the rest of them are in the log.
            var (worth, meets) = (Worth(c), WillMeet(c));
            if (worth && _clock - _bannered > 60) _hud.Announce(new Banner("CONTACT", line, BannerKind.Alert));
            _bannered = _clock;
            _hud.AddLog(new LogLine($"{observer?.Name ?? "Somebody"} sees {NameOf(c.Subject)}.", LogKind.Ours));

            // Long enough to find him, whatever the speed of play: the camera goes back to the walk straight after.
            // Seen with him who has just put his head out he is before the player's eyes already, and to draw back must not have to wait.
            if (meets || _meeting.Count > 0)
            {
                _meeting.Add((c.Subject, c.Observer));
                if (!MoreToMeet()) Hold(0.1, Meet);
                Thinks(contact);
                return;
            }
            // Without a picture of it the two are joined where the player looks anyway.
            if (worth && Action is null && !Instant && _cast.Of(c.Subject) is { } met) Join.Of(met, _cast.Of(c.Observer), System.Array.Empty<Vector3>(), alone: true);
            Hold(worth && _cast.Of(c.Observer) is not { Out: not null } ? 0.8 * Rate : 0.1);
        }

        Thinks(contact);
    }

    /// <summary>What he makes of us has gone up: the one change in him the player must not miss.</summary>
    private void Thinks(Contact contact)
    {
        if (contact.Mind.Awareness is not { } noticed) return;
        var before = _knewUs.GetValueOrDefault(contact.Subject, Awareness.Unaware);
        _knewUs[contact.Subject] = noticed;
        if (noticed <= before || Drawn(contact.Subject) is not { } him) return;
        Noticed++;
        _hud.Pop(him.Figure.HeadTop, noticed == Awareness.Suspicious ? "Suspicious" : "Alerted", PopKind.Note);
        _hud.AddLog(new LogLine($"{Capital(NameOf(contact.Subject))} {(noticed == Awareness.Suspicious ? "is suspicious" : "is alerted")}.", LogKind.Theirs));
        Hold(0.3);
    }

    /// <summary>
    /// The same by how things stand after an order. What ours know of a man brings an event only when they see him better or worse, and none when it is he who
    /// comes to notice them: so it stood on his tag, and nobody said it. Whoever is not drawn yet waits for the event that brings him.
    /// </summary>
    private void Minds()
    {
        foreach (var contact in _stage.Contacts.ToList())
            if (contact.InView && _announced.Contains(contact.Subject) && Drawn(contact.Subject) is not null) Thinks(contact);
    }

    /// <summary>How often it was said that one of theirs had noticed more, for the tests.</summary>
    public int Noticed { get; private set; }

    /// <summary>A crack is heard three metres off and a door eight: so much less, decibels.</summary>
    private const float Softly = -8.5f;

    private void Door(DoorMoved d)
    {
        if (d.FoundSo)
        {
            _site.SetDoor(d.DoorId, d.Open, false, crack: d.Crack);
            return;
        }
        // By hand: his is on it before it goes. Whoever comes through at a run has no time for that, and a door kicked in has no hand on it.
        if (!Instant && !Hurrying && !d.Forced && d.By is { } at && Drawn(at) is { Down: false } man && !man.Figure.Handles && _site.LeafFor(d.DoorId, man.Feet, man.Crouched ? 0.95f : 1.10f) is { } leaf)
        {
            var touched = false;
            man.Works = true;
            man.Figure.Covers(null);
            man.Wanted = Bearings.From(man.Feet, leaf.At(), man.Bearing);
            if (man.Figure.OpensDoor(leaf.At, leaf.Into, () => touched = true))
            {
                HoldUntil(() => touched, 1.6 * Rate, () => Moves(d, null));
                Later(1.5, () => man.Works = false);
                return;
            }

            man.Works = false;
        }

        Moves(d, d.By);
    }

    private void Moves(DoorMoved d, int? hand)
    {
        var quiet = d.Crack || !d.Open && _site.DoorCracked(d.DoorId);
        _site.SetDoor(d.DoorId, d.Open, true, Rate, d.Crack);
        if (_site.Site.Doors.FirstOrDefault(x => x.Id == d.DoorId) is not { } door) return;
        var middle = (door.A.ToVector() + door.B.ToVector()) / 2f;
        var at = new Vector3(middle.X, _site.GroundAt(middle.X, middle.Y) + 1f, middle.Y);
        Ear?.PlayAt(d.Open || d.Crack ? Cue.DoorOpen : Cue.DoorShut, at, d.Forced ? 6f : quiet ? Softly : 0f);
        if (hand is { } by && Drawn(by) is { } opener) opener.Figure.Do(Deed.Use, 0.5f);
        if (d.Forced) _hud.AddLog(new LogLine("A door is kicked in.", LogKind.Plain));
        // His eyes go to the gap while the leaves are still parting.
        if (!d.Crack) Hold(0.25);
    }
}
