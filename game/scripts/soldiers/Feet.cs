using System;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>
/// Two boots in the world. A boot on the ground stays exactly where it was put until it is lifted, so nothing slides:
/// he turns and shifts by stepping.
/// </summary>
public sealed class Feet
{
    public struct Boot
    {
        /// <summary>The sole under the ball of the foot, in the world.</summary>
        public Vector3 At;
        /// <summary>Radians about up, in the world.</summary>
        public float Yaw;
        /// <summary>Degrees, see <see cref="FootState.Pitch"/>.</summary>
        public float Pitch;
        /// <summary>1: the toes are flat on the ground while the heel is up; 0: they go with the boot.</summary>
        public float Flat;

        internal Vector3 From;
        internal float FromYaw, FromPitch, Time;
        internal bool Moving;
        /// <summary>It was in the air already when he stopped, and comes down from there.</summary>
        internal bool Falling;
    }

    private const float Far = 0.055f;
    private static readonly float FarTurn = Mathf.DegToRad(13);

    private readonly Boot[] _boots = new Boot[2];

    /// <summary>A boot has come down here (0 left, 1 right).</summary>
    public event Action<int, Vector3>? Landed;

    public ref Boot this[int side] => ref _boots[side];

    public bool Settled => !_boots[0].Moving && !_boots[1].Moving;

    public void Put(int side, Vector3 at, float yaw)
    {
        _boots[side] = new Boot { At = at, Yaw = yaw, Flat = 1 };
    }

    /// <summary>Those who lie there: a boot goes over them.</summary>
    public IUnderfoot? Fallen { get; set; }

    public void Land(int side) => Landed?.Invoke(side, _boots[side].At);

    /// <summary>Standing: a boot that is far from where it should be steps there, one at a time.</summary>
    public void Stand(float dt, Vector3 left, float leftYaw, float leftHeel, Vector3 right, float rightYaw, float rightHeel, float hurry)
    {
        Step(0, dt, left, leftYaw, leftHeel, hurry);
        Step(1, dt, right, rightYaw, rightHeel, hurry);
        if (_boots[0].Moving || _boots[1].Moving) return;
        float l = Error(0, left, leftYaw), r = Error(1, right, rightYaw);
        if (l < 1 && r < 1) return;
        ref Boot boot = ref _boots[l >= r ? 0 : 1];
        boot.Moving = true; boot.Falling = false; boot.Time = 0; boot.From = boot.At; boot.FromYaw = boot.Yaw; boot.FromPitch = boot.Pitch;
    }

    private float Error(int side, Vector3 to, float yaw)
    {
        Vector3 off = to - _boots[side].At;
        return Math.Max(off.Length() / Far, Math.Abs(Mathf.AngleDifference(_boots[side].Yaw, yaw)) / FarTurn);
    }

    private void Step(int side, float dt, Vector3 to, float yaw, float heel, float hurry)
    {
        ref Boot b = ref _boots[side];
        if (!b.Moving)
        {
            b.Pitch = Mathf.Lerp(b.Pitch, heel, 1 - Mathf.Exp(-dt / 0.08f));
            return;
        }

        float far = (to - b.From).Length();
        b.Time += dt * hurry / Mathf.Clamp(0.20f + far * 0.22f, 0.22f, 0.42f + Mathf.Max(0, far - 0.5f) * 0.5f);
        float t = Mathf.Min(b.Time, 1), e = t * t * (3 - 2 * t);
        if (b.Falling)
        {
            e = 1 - (1 - t) * (1 - t);
            b.At = b.From.Lerp(to, e); b.Yaw = Mathf.LerpAngle(b.FromYaw, yaw, e); b.Pitch = Mathf.Lerp(b.FromPitch, heel, e); b.Flat = Mathf.Lerp(b.Flat, 1, e);
            if (t >= 1) { b.Moving = b.Falling = false; Landed?.Invoke(side, b.At); }
            return;
        }

        // Off its ball behind him, or on to it, the heel is high already: the boot goes low over the ground and does not kick up.
        float ball = Mathf.Clamp(Mathf.Max(b.FromPitch, heel) / 45, 0, 1);
        b.At = b.From.Lerp(to, e) + Vector3.Up * (Mathf.Sin(t * Mathf.Pi) * Mathf.Clamp(0.035f + far * 0.12f, 0, 0.12f) * (1 - 0.6f * ball));
        if (Fallen is { Count: > 0 } lies && lies.Over(b.From, to) is > 0 and var over) b.At += Vector3.Up * (over * Mathf.Sqrt(Mathf.Max(0, Mathf.Sin(t * Mathf.Pi))));
        b.Yaw = Mathf.LerpAngle(b.FromYaw, yaw, e);
        // Heel first off the ground and the ball first down, as anybody steps who only shifts his feet.
        b.Pitch = Mathf.Lerp(b.FromPitch, heel, b.FromPitch > heel ? Mathf.Lerp(e, Mathf.SmoothStep(0, 0.6f, t), ball) : e) + Mathf.Sin(Mathf.Min(1, t * 1.5f) * Mathf.Pi) * 22 * (1 - ball);
        b.Flat = Mathf.Abs(2 * t - 1);
        if (t < 1) return;
        b.Moving = false; b.Flat = 1;
        Landed?.Invoke(side, b.At);
    }

    /// <summary>A boot in the air when he stops: it goes on to where he will stand, and quickly.</summary>
    public void PutDown(int side)
    {
        ref Boot b = ref _boots[side];
        b.Moving = b.Falling = true; b.Time = 0; b.From = b.At; b.FromYaw = b.Yaw; b.FromPitch = b.Pitch;
    }

    /// <summary>Which boot he is not standing on just now and how far through its step that is; -1 when he stands on both.</summary>
    public (int Side, float Share) Lifted => _boots[0].Moving ? (0, Mathf.Min(1, _boots[0].Time)) : _boots[1].Moving ? (1, Mathf.Min(1, _boots[1].Time)) : (-1, 0);

    /// <summary>Stops a step where it is, on the ground, when something else takes the feet over.</summary>
    public void Drop(float leftGround, float rightGround)
    {
        for (int i = 0; i < 2; i++)
        {
            _boots[i].Moving = _boots[i].Falling = false;
            _boots[i].At.Y = i == 0 ? leftGround : rightGround;
        }
    }
}
