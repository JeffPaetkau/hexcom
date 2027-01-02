using System;
using Godot;

namespace Hexcom.Game.Soldiers;

// Time on his hands: what an unsuspecting man does with himself, and how anybody can see that it is over.
public partial class Soldier
{
    /// <summary>What there is near a place on the ground to sit on or lean against, if anything.</summary>
    public Func<Vector3, float, Seat?>? SeatNear { get; set; }

    /// <summary>How much higher a hand must be at a place to be on top of the table there and not in it.</summary>
    public Func<Vector3, float, float>? Lift { get; set; }

    private Func<Vector3, float, float>? _lifted;
    private float Lifted(Vector3 own, float steep) => Lift!(ToGlobal(own), steep) / Scale.Y;

    private Idling? _idling;
    private Seat? _seat;
    private Vector3 _seatFor = Vector3.Inf;
    private float _idles;

    private bool Idles => Mood == SoldierMood.Relaxed && Stance == SoldierStance.Standing && !_taken && _target == null && _fallen == null && _lean == null;

    /// <summary>He sits, or leans on something: what is near him is not in his way then.</summary>
    private bool Seated => _seat != null && _idles > 0.01f;

    /// <summary>For checks.</summary>
    public string Doing => _motion is VaultMotion v ? $"over:{v.Time / v.Whole:0.00}" : _blow != Vector3.Zero || Mathf.Abs(_spin) > 4 || _reeling < 1.4f ? "hit" : Leaning ? "leaning" : _motion != null ? _motion.GetType().Name : Seated ? "seated" : _idles > 0.01f ? "idle" : "ready";

    private void Idle(float life)
    {
        bool now = Idles && !_gait.Active && _motion?.Share == null;
        _idles = Mathf.MoveToward(_idles, now ? 1 : 0, life / (now ? 1.4f : 0.30f));
        if (!now)
        {
            if (_idles <= 0) { _seat = null; _seatFor = Vector3.Inf; }
            return;
        }

        (_idling ??= new Idling(_luck)).Go(life);
        if (SeatNear == null || _idles < 0.4f || _seatFor.DistanceTo(Post) < 0.05f) return;
        _seatFor = Post;
        _seat = SeatNear(Post, WantsYaw);
    }

    /// <summary>How he would like to stand, sit or walk about just now.</summary>
    private Pose Idly(in Pose still)
    {
        if (_idles <= 0 || _idling is not { } idling) return still;
        Pose p;
        if (_seat is { } seat)
        {
            Transform3D into = GlobalTransform.AffineInverse();
            Vector3 outward = (GlobalBasis.Inverse() * seat.Out) with { Y = 0 };
            p = idling.At(into * seat.Edge, outward.Normalized(), _weapon);
        }
        else p = idling.Now(_weapon, 1 - _close);
        // Out of it he is all at once, and into it by and by.
        return Mood == SoldierMood.Relaxed ? Pose.Lerp(still, p, Ease(_idles)) : still;
    }

    /// <summary>The one beside him, where he is just now, if anybody is: asked when he feels like looking round.</summary>
    public Func<Vector3?>? Beside { get; set; }

    private Watching? _watching;
    private float _watches;

    /// <summary>On his guard and nothing to do: see <see cref="Watching"/>.</summary>
    private void Watch(ref Pose p, float life)
    {
        bool now = Mood != SoldierMood.Relaxed && _target == null && !_gait.Active && _motion == null && _lean == null && _walking < 0.05f;
        _watches = Mathf.MoveToward(_watches, now ? 1 : 0, life / (now ? 0.8f : 0.25f));
        if (_watches <= 0) return;
        _watching ??= new Watching(_luck);
        _watching.Go(life, Stance == SoldierStance.Crouched, () => Beside?.Invoke() is { } at ? Mathf.RadToDeg(Mathf.AngleDifference(Yaw, YawTo(at))) : null);
        _watching.AddTo(ref p, _weapon, Ease(_watches), 1 - 0.8f * _close);
    }

    /// <summary>What he stands like. Ours go about with the weapon low until there is shooting; a guard who is looking for somebody has it up, and that can be seen from afar.</summary>
    private SoldierMood Carriage => Mood == SoldierMood.Alert && Look.Faction == Faction.Enemy ? SoldierMood.Combat : Mood;

    /// <summary>Which of the <see cref="Ways"/> of standing or being down he has taken here; he keeps it while he stays.</summary>
    internal int Way { get; private set; }

    private Vector3 _wayAt = Vector3.Inf;
    private SoldierStance _wayStance;
    private float _here;

    public override void _EnterTree() => Ways.Comes(this);

    public override void _ExitTree() { Ways.Goes(this); LeaveOff(); }

    /// <summary>For checks and pictures: that one, wherever he is.</summary>
    internal void Stay(int way) => (Way, _wayAt, _wayStance) = (way, Ground0, Stance);

    /// <summary>His own way of being down.</summary>
    internal int? LowWay { get; set; }

    private void TakeAWay()
    {
        if (_fallen != null || _gait.Active || _motion?.Share != null || _wayStance == Stance && Ground0.DistanceTo(_wayAt) < 0.6f) return;
        (_wayAt, _wayStance) = (Ground0, Stance);
        uint chance = unchecked((uint)((int)(_seed * 1000) * 7919 + Mathf.RoundToInt(_wayAt.X * 2) * 104729 + Mathf.RoundToInt(_wayAt.Z * 2) * 1299709 + (int)Stance * 31) * 2654435761u) >> 8;
        _here = chance % 1000 * 0.1f;
        bool down = Stance == SoldierStance.Crouched;
        // How he goes down is his own and stays so; how he stands he changes from place to place.
        Way = down && LowWay is { } his ? his : Ways.Choose(this, Ways.For(Look.Role == SoldierRole.Leader, down), chance);
        if (down) LowWay = Way;
    }

    /// <summary>No two men take the same stance: how far he turns his hip in, how wide he stands, how high he carries it.</summary>
    private void Own(ref Pose p, bool down)
    {
        float a = Mathf.Sin(_seed * 7.1f + _here), b = Mathf.Sin(_seed * 13.7f + 1 + 2 * _here), c = Mathf.Sin(_seed * 23.3f + 2 + 3 * _here);
        p.Hip.Y += 7 * a; p.Chest.Y += 6 * a; p.Chest.X += 3 * b; p.Hip.Z += 1.5f * c;
        // In his shoulder it stays there and turns about the butt; else he has it a little higher or lower.
        Vector3 butt = p.Gun + p.GunTurn * _weapon.Butt;
        p.Gun += new Vector3(0.012f * c, 0.02f * b, 0);
        p.GunTurn = (Rig.Turn(-6 * c, 6 * b, 0).GetRotationQuaternion() * p.GunTurn).Normalized();
        p.Gun = p.Gun.Lerp(butt - p.GunTurn * _weapon.Butt, p.Butted);
        if (down) return;
        p.Pelvis += new Vector3(0.014f * a, -0.012f + 0.012f * c, 0);
        p.FootL += new Vector3(-0.015f - 0.015f * b, 5 * c, 0.05f * a); p.FootR += new Vector3(0.015f + 0.02f * c, -6 * b, -0.04f * a);
    }

    /// <summary>Somebody who thought nothing of the night stops short: it goes through all of him before he has the weapon up.</summary>
    private void Startle(SoldierMood was)
    {
        if (Dead || Mood <= was || was > SoldierMood.Wary || !IsInsideTree()) return;
        float much = was == SoldierMood.Relaxed ? 1 : 0.6f;
        _joltSpeed += new Vector3(0, -0.55f, 0.30f) * 5f * much;
    }
}
