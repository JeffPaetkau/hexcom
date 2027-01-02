using System;
using Godot;
using Hexcom.Game.Soldiers;
using Hexcom.Rules.Battles;
using Side = Hexcom.Rules.Side;
using Soldier = Hexcom.Game.Soldiers.Soldier;

namespace Hexcom.Game.Play;

/// <summary>The soldiers' own figure, told what to do in the playback's terms.</summary>
public sealed class SoldierFigure : IFigure
{
    private readonly Soldier _soldier;
    private Showing _showing = Showing.Solid;
    private bool _placed;

    public SoldierFigure(SoldierLook look, Solids? solid = null, Solids? barrier = null)
    {
        _soldier = Soldier.Create(look);
        _ours = look.Faction == Faction.Squad;
        // The headset lets speech through and takes the edge off; theirs have none. Nobody has a helmet yet that shuts.
        Covered = look.Faction == Faction.Squad ? 0.5f : 0f;
        _soldier.Cue += (cue, at) =>
        {
            Threw |= cue == SoldierCue.Released;
            if (cue != SoldierCue.Step) return;
            Trod?.Invoke(at);
            // What nobody sees leaves no trace in the picture either.
            if (_showing == Showing.Solid) Treads?.Invoke(at, -Mathf.RadToDeg(_soldier.GlobalRotation.Y));
        };
        if (solid is not null) (_soldier.Solid, _soldier.Lie) = (solid.Depth, solid.Ground);
        if (barrier is null) return;
        _soldier.Barrier = barrier.Depth; _soldier.Shelter = barrier.Shelter;
        _soldier.Away = barrier.Away;
        _soldier.SeatNear = barrier.Seat; _soldier.Lift = barrier.Lift;
        _soldier.Things = barrier.Near;
    }

    public Node3D Node => _soldier;

    public float Speed { set => _soldier.Speed = value; }

    public void WillFace(float bearing) => _soldier.WillFace = bearing;

    public void Runs(bool? run) => _soldier.Runs = run;

    public void WillStop(Vector3? at) => _soldier.WillStop = at;

    public void Led(bool on) => _soldier.Led = on;

    public void Drive(Vector3 feet, float bearing, float metresPerSecond, bool crouched, double delta)
    {
        if (!_placed)
        {
            _placed = true;
            _soldier.PlaceAt(feet, bearing);
        }
        _soldier.Move(feet, bearing, metresPerSecond / Mathf.Max(0.01f, _soldier.Speed), crouched);
    }

    public void Cross(Crossing crossing, float share)
    {
        CrossedOn = Engine.GetProcessFrames();
        if (crossing.Height is { } height) _soldier.MoveOver(crossing.From, crossing.To, height, crossing.Middle, crossing.Thick, crossing.Clear, share, crossing.Square, crossing.Slide, crossing.Climbs);
        else _soldier.MoveUp(crossing.To, share);
    }

    private Vector3? _eye, _at;
    private bool _refused;

    public void Aim(Vector3? at, Vector3? eye = null, bool upright = false)
    {
        // Asked for every frame while the player has the shot in hand.
        if (eye is { } same && (_soldier.Leaning || _refused) && _eye is { } was && was.DistanceTo(same) < 0.02f && _at is { } on && on.DistanceTo(at!.Value) < 0.05f) return;
        (_at, _eye, _refused) = (at, eye, false);
        if (at is not { } target) _soldier.LowerWeapon();
        else if (eye is not { } place) _soldier.AimAt(target);
        else if (!_soldier.LeanAt(target, place, upright))
        {
            _refused = true;
            _soldier.AimAt(target);
        }
    }

    public bool LeanedOut => _soldier.LeanedOut;

    public void Covers(Cover? cover) => _soldier.TakeCover(cover);

    public bool Suppressed { set => _soldier.Suppressed = value; }

    /// <summary>How far he stands off the middle of his hex to be beside what covers him.</summary>
    public Vector3 Off => (_soldier.Aside with { Y = 0f }).Snapped(0.01f);

    public float? ShootsIn { set => _soldier.ShootsIn = value * _soldier.Speed; }

    public bool OnTarget => _soldier.OnTarget;

    public bool Threw { get; private set; }

    /// <summary>How well his ears are covered: 0 for bare, 1 for a helmet that is shut.</summary>
    public float Covered { get; }

    /// <summary>One of his boots has come down, and where.</summary>
    public Action<Vector3>? Trod { get; set; }

    /// <summary>A boot of somebody in sight has come down there, pointing that way.</summary>
    public Action<Vector3, float>? Treads { get; set; }

    /// <summary>For checks: whether he sits, idles or stands ready.</summary>
    public string Doing => _soldier.Doing;

    /// <summary>For checks: the frame he was last on his way over something, and where his joints and his weapon are.</summary>
    public ulong CrossedOn { get; private set; }

    /// <summary>For checks: the undersides of the boots he stands on.</summary>
    internal System.Collections.Generic.IEnumerable<Vector3> Soles() => _soldier.Soles();

    public System.Collections.Generic.IEnumerable<(string Part, Vector3 At)> Outline() => _soldier.Outline();

    /// <summary>He is about to shoot, whoever stands close before him. Whether he has his weapon raised.</summary>
    public bool WillShoot(double seconds) => _soldier.WillShoot((float)seconds);

    public Vector3 Fire(Vector3 at)
    {
        _soldier.Fire();
        return _soldier.MuzzlePosition;
    }

    public void Shy(Vector3 from, float strength)
    {
        _soldier.Shy(from, strength);
        ShiedOn = Engine.GetProcessFrames();
    }

    /// <summary>The frame in which something last made him duck.</summary>
    public ulong ShiedOn { get; private set; }

    public Func<Vector3?>? Beside { set => _soldier.Beside = value; }

    public bool OnWatch { set => _soldier.OnWatch = value; }

    public bool Takes(IFigure him, Action? stroke = null, Action? laid = null)
    {
        if (him is not SoldierFigure other || !_soldier.CanTake(other._soldier)) return false;
        _ = _soldier.Knife(other._soldier, stroke, laid);
        return true;
    }

    public bool Grapples(IFigure him, bool wins, Action? stroke = null, Action? laid = null)
    {
        if (him is not SoldierFigure other || !_soldier.CanReach(other._soldier)) return false;
        _ = _soldier.Struggle(other._soldier, wins, stroke, laid);
        return true;
    }

    public bool TakesOne => _soldier.TakesOne;

    public bool Fallen => _soldier.Dead;

    /// <summary>How far a hand is from where it should be, metres.</summary>
    public float HandsOff => _soldier.HoldsOff is var (left, right) ? Mathf.Max(left, right) : _soldier.Errors().Hand;

    public string Sizes(SoldierFigure him) => _soldier.Sizes(him._soldier);

    public string TakesHow => _soldier.TakesHow;

    /// <summary>The same, each hand, while he has somebody with the knife.</summary>
    public (float Left, float Right)? HoldsOff => _soldier.HoldsOff;

    /// <summary>How he is, in words, for the tests.</summary>
    public string Tells => $"at {_soldier.GlobalPosition.X:0.00},{_soldier.GlobalPosition.Z:0.00} head {HeadTop.Y - _soldier.GlobalPosition.Y:0.00} up, turned {Mathf.RadToDeg(_soldier.Yaw):0}, dead {_soldier.Dead}, lies {Lies}";

    /// <summary>The way he is drawn facing, degrees of the compass, whatever he has beside him.</summary>
    public float? Turned => _soldier.Bearing;

    public bool Hears() => _soldier.Hears();

    public float? Looks { set => _soldier.Looks = value; }

    /// <summary>Another man is close by: so far to the side, his shoulders turned so much (1: to his left), his boots lifted so high.</summary>
    public void Berth(Vector3 off, float edge, float crowded, float high) => (_soldier.Berth, _soldier.Edge, _soldier.Crowded, _soldier.StepsHigh) = (off, edge, crowded, high);

    /// <summary>Where a wall has him off his place, what he gives way not counted; and his weapon from end to end, in the world.</summary>
    public Vector3 OffPlace => _soldier.OffPlace;
    public (Vector3 Butt, Vector3 Muzzle) Barrel => _soldier.Barrel;

    /// <summary>He holds his weapon on something.</summary>
    public bool Levels => _soldier.Levels;

    /// <summary>Where his hips, his neck and his eyes are, in the world.</summary>
    public (Vector3 Hips, Vector3 Neck, Vector3 Eye) Trunk => _soldier.Trunk;

    /// <summary>For checks: what he gives way and which shoulder he turns.</summary>
    public string Boots() => _soldier.Boots();

    public string Given() => $"(off {_soldier.Aside.Length() * 100:0} of {_soldier.Berth.Length() * 100:0} cm, edge {_soldier.Edge:0.0}{_soldier.Room}, drawn {Node.GlobalPosition.X:0.00},{Node.GlobalPosition.Z:0.00} neck {Trunk.Neck.X:0.00},{Trunk.Neck.Y:0.00},{Trunk.Neck.Z:0.00})";

    /// <summary>What other men there are for his weapon, and for his boots.</summary>
    public void Among(Func<Vector3, float> others, IUnderfoot fallen) => (_soldier.Others, _soldier.Fallen) = (others, fallen);

    private int _hits;

    public void Hit(Vector3 from, Vector3? at, int damage)
    {
        _soldier.Flinch(from - _soldier.GlobalPosition, Mathf.Clamp(0.65f + damage / 60f, 0.65f, 1), at);
        _soldier.Bleed(from, at, 0.075f, 3);
        // One hit he can walk off, nearly; after the second he limps badly.
        _soldier.Wounded(++_hits == 1 ? 0.55f : 1);
    }

    public void Fall(Vector3 from, bool atOnce, Vector3? at = null, float blast = 0)
    {
        _fallen = true;
        See();
        _soldier.Instant = atOnce;
        _soldier.Bleed(from, at, 0.13f, atOnce ? 0 : 14);
        _soldier.Die(new Wound(from, at, blast), _hits);
        _soldier.Instant = false;
    }

    public Vector3? Bleeds => _soldier.Bleeds;

    /// <summary>A part of him comes down, there, at so many metres a second.</summary>
    public Action<Fx.Part, Vector3, float>? Lands { set => _soldier.Lands = value is null ? null : (part, at, speed) => value((Fx.Part)part, at, speed); }

    /// <summary>For checks: he has come to rest.</summary>
    public bool Lies => _soldier.LiesStill;

    public void Throw(Vector3 at, Color shell, float peak)
    {
        Threw = false;
        _soldier.Throw(at, shell, peak);
    }

    public Vector3? Hand => _soldier.GrenadeAt;

    public void Do(Deed deed, float seconds)
    {
        switch (deed)
        {
            case Deed.Reload or Deed.Cool:
                _soldier.Reload(seconds);
                break;
            case Deed.Use:
                _soldier.Use();
                break;
            case Deed.Call:
                _soldier.Radio();
                break;
            case Deed.Throw:
                Threw = false;
                _soldier.Throw(_soldier.GlobalPosition - _soldier.GlobalBasis.Z * 10f);
                break;
        }
    }

    public void Show(Showing how, float seconds)
    {
        if (how != Showing.Hidden)
        {
            _soldier.Visible = true;
            _soldier.SetHighlight(how switch { Showing.Outline => SoldierHighlight.Outline, _ => SoldierHighlight.None }, seconds);
        }
        if (how == Showing.Hidden || _showing == Showing.Hidden) _soldier.Fade(how == Showing.Hidden ? 0f : 1f, seconds);
        _showing = how;
        See();
    }

    private readonly bool _ours;
    private bool _fallen, _filmed, _lit;

    /// <summary>In a picture from near by he is a man and no mark: what hides him hides him.</summary>
    public bool Filmed
    {
        set
        {
            if (_filmed == value) return;
            _filmed = value;
            See();
            Line();
        }
    }

    /// <summary>Whoever is drawn as he is, is seen, and then a container between him and the camera does not hide him: his outline shows through it.</summary>
    private void See() => _soldier.SetThrough(_showing != Showing.Solid || _fallen || _filmed ? null : _ours ? new Color(0.70f, 0.86f, 0.94f, 0.55f) : new Color(0.95f, 0.40f, 0.30f, 0.60f));

    public void Highlight(bool on)
    {
        _lit = on;
        Line();
    }

    /// <summary>The pointer is still over somebody while the camera is away, and there it means nobody.</summary>
    private void Line() => _soldier.SetHover(_lit && !_filmed ? Colors.White : null);

    /// <summary>For the checks: whether anything is drawn over him that may not be: a mark of any kind in a picture from near by, or the line round him while he fades.</summary>
    public bool Daubed => _soldier.Over is var over && (_filmed && over.Any || over.Line && over.Fades);

    public void CarryCore(bool on) => _soldier.SetCarrying(on);

    public bool BreaksPane(Vector3 pane, Vector3 into, float sill, Action breaks, Action<Vector3> sweeps) { _ = _soldier.BreakPane(pane, into, sill, breaks, sweeps); return true; }

    public bool Reloads => _soldier.Reloads;

    public bool OpensDoor(Func<Vector3> at, Vector3 into, Action moves) { _ = _soldier.HandToDoor(at, into, moves); return true; }

    public bool LiftsCore(Vector3 core, Action off) { _ = _soldier.LiftCore(core, off); return true; }

    public bool Handles => _soldier.Handles;

    public void Feel(Alertness alertness) => _soldier.SetMood(alertness switch
    {
        Alertness.Relaxed => SoldierMood.Relaxed, Alertness.Wary => SoldierMood.Wary, Alertness.Alert => SoldierMood.Alert, _ => SoldierMood.Combat,
    });

    public Vector3 HeadTop => _soldier.HeadTop;
}
