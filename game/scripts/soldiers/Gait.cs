using System;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>What a walk is made of.</summary>
public readonly record struct GaitStyle(float Step, float Land, float Lift, float Rise, float Bob, float Sway, float Twist, float Heel, float Width)
{
    public static GaitStyle Of(bool crouched, SoldierPace pace) => (crouched, pace) switch
    {
        (true, _) => new(0.62f, 0.50f, 0.60f, 0.075f, 0.012f, 0.026f, 6, 38, 0.135f),
        (_, SoldierPace.Patrol) => new(0.74f, 0.47f, 0.62f, 0.055f, 0.020f, 0.030f, 6, 46, 0.105f),
        (_, SoldierPace.Run) => new(1.25f, 0.30f, 0.42f, 0.160f, 0.040f, 0.012f, 10, 66, 0.085f),
        _ => new(0.86f, 0.48f, 0.60f, 0.075f, 0.022f, 0.022f, 7, 50, 0.095f),
    };
}

/// <summary>
/// The legs' rhythm, driven by the ground he covers and not by a clock: a boot is put down ahead, stays there while he
/// passes over it, and is lifted. At any speed of playback nothing slides.
/// </summary>
public sealed class Gait
{
    /// <summary>Where he will be a given distance further on, and his heading there (radians).</summary>
    public delegate (Vector3 At, float Heading) Ahead(float distance);

    private readonly Feet _feet;
    private float _gone;
    private int _next, _first;
    private bool _swinging;
    private Vector3 _from;
    private float _fromYaw, _fromPitch, _liftedAt;

    public Gait(Feet feet) => _feet = feet;

    /// <summary>Walking, from the first ground covered until <see cref="Stop"/>.</summary>
    public bool Active { get; private set; }

    /// <summary>Counts steps: whole numbers are the moments he stands over a boot.</summary>
    public float Phase { get; private set; }

    /// <summary>+1 when odd-numbered steps are the right boot's.</summary>
    public int Side => _first == 1 ? 1 : -1;

    public void Start(int first)
    {
        Active = true; _gone = 0; _next = 1; _first = first; _swinging = false; Phase = 0;
    }

    public void Stop() => Active = false;

    /// <param name="end">Metres left to the end if known, so the last steps can be spread to finish on it; else infinity.</param>
    public void Advance(float covered, GaitStyle style, Ahead ahead, Func<Vector3, float> ground)
    {
        _gone += covered;
        float step = style.Step;
        Phase = _gone / step;
        for (int guard = 0; guard < 6; guard++)
        {
            int side = _next % 2 == 1 ? _first : 1 - _first;
            float site = _next * step, land = site - style.Land * step;
            float lift = Math.Max(site - 2 * step + style.Lift * step, _next == 1 ? 0 : 0.05f);
            if (_gone < lift) break;
            ref Feet.Boot boot = ref _feet[side];
            if (!_swinging)
            {
                _swinging = true; _from = boot.At; _fromYaw = boot.Yaw; _fromPitch = boot.Pitch; _liftedAt = lift;
            }

            float t = Mathf.Clamp((_gone - _liftedAt) / Math.Max(land - _liftedAt, 0.05f), 0, 1);
            (Vector3 at, float heading) = ahead(Math.Max(site - _gone, 0));
            float out_ = side == 0 ? -style.Width : style.Width;
            var right = new Vector3(Mathf.Cos(heading), 0, -Mathf.Sin(heading));
            Vector3 to = at + right * out_;
            to.Y = ground(to);
            float yaw = heading + Mathf.DegToRad(side == 0 ? 5 : -7);

            // Slow off the ground, quick past the other leg, quick to the ground: the shape of a measured walk.
            float e = Mathf.Lerp(t * t * (3 - 2 * t), 1 - Mathf.Pow(1 - t, 1.6f), 0.25f);
            Vector3 now = _from.Lerp(to, e);
            now.Y = Mathf.Lerp(_from.Y, to.Y, Mathf.Clamp(t * 1.4f, 0, 1)) + style.Rise * Mathf.Pow(Mathf.Max(0, Mathf.Sin(Mathf.Pi * Mathf.Pow(t, 0.75f))), 1.2f) + Math.Max(0, to.Y - _from.Y) * 0.3f * Mathf.Sin(t * Mathf.Pi);
            boot.At = now;
            boot.Yaw = Mathf.LerpAngle(_fromYaw, yaw, e);
            float top = Math.Max(style.Heel, _fromPitch);
            boot.Pitch = t < 0.22f ? Mathf.Lerp(_fromPitch, top, t / 0.22f) : Mathf.Lerp(top, -17, Mathf.SmoothStep(0.22f, 0.92f, t));
            boot.Moving = false;
            if (_gone < land) break;
            boot.At = to; boot.Yaw = yaw; boot.Pitch = -15;
            _swinging = false; _next++;
            _feet.Land(side);
        }

        // The boot on the ground rolls: heel to flat to the ball.
        for (int side = 0; side < 2; side++)
        {
            int n = (_next % 2 == 1 ? _first : 1 - _first) == side ? (_swinging ? 0 : _next - 2) : _next - 1;
            if (n < 1 && _swinging && side == ((_next % 2 == 1) ? _first : 1 - _first)) continue;
            ref Feet.Boot boot = ref _feet[side];
            float past = (_gone - Math.Max(n, 0) * step) / step;
            float landed = Mathf.Clamp((past + style.Land) / 0.16f, 0, 1);
            float roll = Mathf.SmoothStep(0.14f, style.Lift, past) * style.Heel * 0.86f;
            boot.Pitch = n < 1 ? Math.Max(boot.Pitch, roll) : Mathf.Lerp(-15, 0, landed) + roll;
        }
    }

    /// <summary>What the hips and chest do with the legs: sideways, up, and turning, in metres and degrees.</summary>
    public (Vector3 Shift, Vector3 Hip, Vector3 Chest) Body(GaitStyle style, float amount)
    {
        float a = Phase * Mathf.Pi, s = Side;
        float over = -Mathf.Cos(a) * s, swing = Mathf.Sin(a) * s;
        var shift = new Vector3(over * style.Sway, Mathf.Cos(2 * a - 0.35f) * style.Bob - style.Bob * 0.4f, 0) * amount;
        var hip = new Vector3(0, swing * style.Twist, -over * 2.6f) * amount;
        var chest = new Vector3(Mathf.Cos(2 * a) * 0.8f, -swing * style.Twist * 0.45f, over * 1.4f) * amount;
        return (shift, hip, chest);
    }
}
