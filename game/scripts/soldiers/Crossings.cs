using System;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>
/// How a man with a rifle and his kit gets over something, fitted to how high it is, how deep and what is above it. Up to the chest he puts a hand on it, steps
/// up low and drops off the far side; a wall that is higher and thin he rolls over with his chest along the top of it; through a window he goes folded up.
/// </summary>
/// <remarks>
/// Worked out as a jointed figure against the wall: trunk and legs clear of it, no thigh out to the side by more than 35 degrees. Places are metres along his way from
/// the middle of the wall, up from the ground, and to his right; turns are left, forward and about his own length. The order and the pauses are those of
/// somebody recorded climbing over a block (CMU 40_07).
/// </remarks>
internal sealed class Crossings
{
    private const float Thigh = 0.460f, Shin = 0.4607f, Ankle = 0.1117f, Reach = 0.915f, BootLength = 0.17f;

    private readonly bool _rolls;
    private readonly float _top, _half, _far;
    private readonly float[][] _body, _bootL, _bootR;
    private readonly float[][] _bodyGo, _bootLGo, _bootRGo;

    /// <summary>A boot on the ground in a roll: along, aside, down from, down by, up from, up by.</summary>
    private readonly float[][] _holdL, _holdR;

    private readonly Vector3 _hand;

    public bool Rolls => _rolls;

    /// <param name="top">Its height.</param>
    /// <param name="half">Half its depth.</param>
    /// <param name="clear">What is open above it.</param>
    /// <param name="start">Where he stands before it, below zero, and to the right of where he goes over it; and where he will stand.</param>
    /// <param name="stands">His boots there, along and aside, left and right; and at the end.</param>
    public Crossings(float top, float half, float clear, Vector2 start, Vector2 end, Vector2[] stands, Vector2[] will, bool climbs = false)
    {
        float H = top, W = Mathf.Clamp(half, 0.08f, 0.6f), A0 = Mathf.Min(start.X, -W - 0.45f), A1 = Mathf.Max(end.X, W + 0.55f), S = start.Y, E = end.Y, b = Mathf.Clamp((1.75f - clear) / 0.4f, 0, 1);
        (_top, _half, _far) = (H, W, A1);
        _rolls = !climbs && H > 1.04f && W < 0.37f && clear > 1.75f;
        // He comes to stand where he will by one more small step of each boot.
        float landL = Mathf.Min(will[0].X, W + 0.60f), landR = Mathf.Min(will[1].X, W + 0.46f), late = Mathf.Min(A1 - 0.12f, W + 0.60f);
        if (_rolls)
        {
            _body = new[]
            {
                new[] { 0.00f, A0, 0.90f, S, 0, 8, 0, 0, 16, 0, 20, 4, 24, 4, 4, 16 },
                new[] { 0.12f, -W - 0.47f, 0.80f, 0.35f * S, 12, 28, 0, 15, 42, 0, 60, 4, 62, 28, 4, 56 },
                new[] { 0.23f, -W - 0.33f, H - 0.17f, 0.08f * S + 0.04f, 40, 40, 0, 52, 58, 0, 30, 4, 18, -4, 20, 44 },
                new[] { 0.33f, -W - 0.09f, H + 0.19f, 0.10f, 66, 72, 0, 74, 82, 0, 32, 6, 50, -14, 30, 44 },
                new[] { 0.43f, 0.02f, H + 0.18f, 0.14f, 76, 84, 6, 80, 88, 6, 2, 12, 44, 14, 34, 54 },
                new[] { 0.53f, W + 0.13f, H + 0.15f, 0.14f, 80, 80, 10, 80, 84, 10, -8, 2, 40, 54, 28, 50 },
                new[] { 0.62f, W + 0.34f, H - 0.02f, 0.2f * E + 0.12f, 76, 64, 6, 70, 72, 6, 6, -2, 62, 58, 12, 36 },
                new[] { 0.70f, W + 0.47f, 0.92f, 0.65f * E + 0.06f, 56, 42, 0, 50, 54, 0, 48, 0, 92, 50, 8, 38 },
                new[] { 0.78f, W + 0.53f, 0.66f, E + 0.02f, 24, 34, 0, 22, 48, 0, 74, 4, 110, 60, 6, 90 },
                new[] { 0.86f, late, 0.60f, E, 8, 28, 0, 6, 42, 0, 84, 6, 106, 56, 6, 104 },
                new[] { 1.00f, A1, 0.84f, E, 0, 12, 0, 0, 24, 0, 44, 4, 52, 14, 4, 46 },
            };
            _bootL = _bootR = Array.Empty<float[]>();
            _holdL = new[] { new[] { stands[0].X, stands[0].Y, -2, -1, 0.02f, 0.10f }, new[] { -W - 0.34f, -0.12f, 0.06f, 0.12f, 0.22f, 0.30f }, new[] { Mathf.Max(landL, W + 0.62f), E - 0.13f, 0.75f, 0.82f, 0.88f, 0.94f }, new[] { will[0].X, will[0].Y, 0.88f, 0.94f, 3, 4 } };
            _holdR = new[] { new[] { stands[1].X, stands[1].Y, -2, -1, 0.10f, 0.18f }, new[] { landR, E + 0.14f, 0.68f, 0.745f, 0.92f, 0.98f }, new[] { will[1].X, will[1].Y, 0.92f, 0.98f, 3, 4 } };
            _hand = new Vector3(-0.64f, H + 0.035f, -0.02f);
        }
        else
        {
            float on = W > 0.2f ? W - 0.24f : 0;
            _body = new[]
            {
                new[] { 0.00f, A0, 0.90f, S, 0, 8, 0, 0, 16, 0 },
                new[] { 0.11f, -W - 0.52f, 0.80f, 0.35f * S, 4, 22, 0, 6, 40, 0 },
                new[] { 0.20f, -W - 0.50f, Mathf.Min(1.02f, H * 0.5f + 0.55f) - 0.03f * b, 0.08f * S - 0.02f, 6, 24 + 6 * b, 0, 10, 52 + 16 * b, 0 },
                new[] { 0.29f, -W - 0.34f, H + 0.40f - 0.03f * b, -0.02f, 6, 30 + 8 * b, 0, 10, 60 + 20 * b, 0 },
                new[] { 0.37f, on - 0.30f, H + 0.53f - 0.07f * b, -0.02f, 6, 38 + 10 * b, 0, 8, 64 + 20 * b, 0 },
                new[] { 0.48f, on + 0.04f, H + 0.52f - 0.10f * b, -0.02f, 4, 38 + 12 * b, 0, 6, 62 + 20 * b, 0 },
                new[] { 0.57f, W + 0.12f, H + 0.43f - 0.08f * b, 0, 0, 34 + 10 * b, 0, 0, 58 + 20 * b, 0 },
                new[] { 0.64f, W + 0.29f, H * 0.7f + 0.503f, 0.4f * E, -3, 30, 0, -2, 54 + 12 * b, 0 },
                new[] { 0.71f, W + 0.37f, Mathf.Min(0.96f, H * 0.5f + 0.62f), 0.75f * E, -4, 28, 0, -2, 50 + 4 * b, 0 },
                new[] { 0.79f, W + 0.44f, 0.68f, E, 0, 30, 0, 0, 48, 0 },
                new[] { 0.86f, late, 0.62f, E, 0, 28, 0, 0, 42, 0 },
                new[] { 1.00f, A1, 0.84f, E, 0, 12, 0, 0, 24, 0 },
            };
            // When, along, up, aside, and how far the toes point down: 18 is flat on the ground.
            _bootL = new[]
            {
                new[] { 0f, stands[0].X, Ankle, stands[0].Y, 18 }, new[] { 0.03f, stands[0].X, Ankle, stands[0].Y, 18 }, new[] { 0.07f, (stands[0].X - W - 0.40f) / 2, 0.20f, (stands[0].Y - 0.12f) / 2, 20 }, new[] { 0.11f, -W - 0.40f, Ankle, -0.12f, 18 },
                new[] { 0.21f, -W - 0.40f, Ankle, -0.12f, 18 }, new[] { 0.26f, -W - 0.40f, 0.28f, -0.12f, 62 }, new[] { 0.33f, -W - 0.46f, H * 0.72f + 0.12f, -0.13f, 85 }, new[] { 0.38f, -W - 0.26f, H + 0.20f, -0.13f, 75 },
                new[] { 0.44f, -W * 0.6f - 0.04f, H + 0.24f, -0.13f, 45 }, new[] { 0.50f, W * 0.3f, H + 0.20f, -0.13f, 25 }, new[] { 0.56f, W + 0.14f, H + 0.10f, -0.13f, 20 }, new[] { 0.63f, W + 0.38f, H * 0.5f + 0.15f, 0.6f * E - 0.13f, 30 },
                new[] { 0.71f, landL, Ankle, E - 0.13f, 18 }, new[] { 0.86f, landL, Ankle, E - 0.13f, 18 }, new[] { 0.905f, (landL + will[0].X) / 2, Ankle + 0.05f, (will[0].Y + E - 0.13f) / 2, 24 }, new[] { 0.95f, will[0].X, Ankle, will[0].Y, 18 }, new[] { 1f, will[0].X, Ankle, will[0].Y, 18 },
            };
            _bootR = new[]
            {
                new[] { 0f, stands[1].X, Ankle, stands[1].Y, 18 }, new[] { 0.09f, stands[1].X, Ankle, stands[1].Y, 30 }, new[] { 0.15f, -W - 0.66f, 0.36f, (stands[1].Y + 0.13f) / 2, 60 }, new[] { 0.21f, -W - 0.50f, H * 0.55f + 0.06f, 0.12f, 45 },
                new[] { 0.255f, -W - 0.36f, H * 0.9f + 0.02f, 0.12f, 32 }, new[] { 0.30f, -W - 0.10f, H + 0.17f, 0.11f, 20 }, new[] { 0.35f, on, H + Ankle, 0.10f, 18 }, new[] { 0.58f, on, H + Ankle, 0.10f, 18 },
                new[] { 0.64f, on + 0.10f, H + 0.20f, 0.11f, 60 }, new[] { 0.70f, W + 0.14f, H + 0.10f, 0.12f, 75 }, new[] { 0.765f, W + 0.34f, H * 0.5f + 0.02f, 0.6f * E + 0.13f, 60 }, new[] { 0.83f, landR, Ankle, E + 0.14f, 30 },
                new[] { 0.90f, landR, Ankle, E + 0.14f, 18 }, new[] { 0.94f, (landR + will[1].X) / 2, Ankle + 0.05f, (will[1].Y + E + 0.14f) / 2, 28 }, new[] { 0.98f, will[1].X, Ankle, will[1].Y, 18 }, new[] { 1f, will[1].X, Ankle, will[1].Y, 18 },
            };
            _holdL = _holdR = Array.Empty<float[]>();
            _hand = new Vector3(-0.36f, H + 0.035f, W - 0.14f);
        }

        (_bodyGo, _bootLGo, _bootRGo) = (Slopes(_body), Slopes(_bootL), Slopes(_bootR));
    }

    /// <summary>How much his left hand is on the top of it.</summary>
    public float HandOn(float t) => _rolls ? Mathf.SmoothStep(0.06f, 0.19f, t) * (1 - Mathf.SmoothStep(0.60f, 0.74f, t)) : Mathf.SmoothStep(0.06f, 0.18f, t) * (1 - Mathf.SmoothStep(0.36f, 0.50f, t));

    /// <summary>How much of the rifle's way out to his right side, along his trunk, it has gone: rolling he must not lie on it.</summary>
    public float Beside(float t) => _rolls ? Mathf.SmoothStep(0.05f, 0.17f, t) * (1 - Mathf.SmoothStep(0.70f, 0.84f, t)) : 0;

    /// <summary>His chest as a posture says it: forward, left, right.</summary>
    public Vector3 Chest(float t) { float[] v = At(_body, _bodyGo, t); return new(v[7], v[6], 0); }

    /// <summary>All of him at a moment, 0 to 1. <paramref name="z"/> and <paramref name="aside"/> are where the middle of the wall is, from where he is said to be: ahead is below zero.</summary>
    public WholeBody Shape(float t, float z, float aside, BodyShift own)
    {
        float[] v = At(_body, _bodyGo, t);
        var body = new WholeBody { Pelvis = new(v[2], v[1], z - v[0]) };
        Basis hip = Turned(v[3] + own.Hip.Y, v[4] + own.Hip.X, v[5]) * new Basis(Vector3.Back, -Mathf.DegToRad(own.Hip.Z)), chest = Turned(v[6] + own.Chest.Y, v[7] + own.Chest.X, v[8]) * new Basis(Vector3.Back, -Mathf.DegToRad(own.Chest.Z));
        body.Hip = hip.GetRotationQuaternion(); body.Chest = chest.GetRotationQuaternion();
        // He looks where he is going as far as his neck lets him.
        Quaternion easy = (chest * Rig.Turn(-26, 0, 0)).GetRotationQuaternion(), ahead = Rig.Turn(16, 0, 0).GetRotationQuaternion();
        body.Head = easy.Slerp(ahead, Mathf.Min(1, Mathf.DegToRad(42) / Mathf.Max(easy.AngleTo(ahead), 0.01f)));
        for (int s = 0; s < 2; s++)
        {
            float out_ = s == 0 ? -1 : 1;
            Vector3 socket = body.Pelvis + hip * (Rig.Rest[s == 0 ? Rig.ThighL : Rig.ThighR] - Rig.Rest[Rig.Pelvis]), pole, ankle, toe;
            if (_rolls)
            {
                (ankle, toe, pole) = Swung(hip, socket, out_, v[9 + s * 3], v[10 + s * 3], v[11 + s * 3]);
                foreach (float[] h in s == 0 ? _holdL : _holdR)
                {
                    float w = Mathf.SmoothStep(h[2], h[3], t) * (1 - Mathf.SmoothStep(h[4], h[5], t));
                    if (w <= 0) continue;
                    float lift = h[3] > 0.85f && h[3] < 1 || h[4] > 0.85f && h[4] < 1 ? 0.05f * 4 * w * (1 - w) : 0;
                    ankle = ankle.Lerp(new Vector3(h[1], Ankle + lift, z - h[0]), w); toe = toe.Lerp(new Vector3(h[1] + 0.02f * out_, 0.059f + lift, z - h[0] - 0.16f), w);
                }
            }
            else
            {
                float[] f = At(s == 0 ? _bootL : _bootR, s == 0 ? _bootLGo : _bootRGo, t);
                float down = Mathf.DegToRad(f[3]);
                ankle = new(f[2], f[1], z - f[0]);
                toe = ankle + BootLength * new Vector3(0.05f * out_, -Mathf.Sin(down), -Mathf.Cos(down));
                // The knee goes ahead and up, and down when the boot is left behind on the way over.
                float trails = s == 0 ? Mathf.SmoothStep(0.27f, 0.31f, t) * (1 - Mathf.SmoothStep(0.36f, 0.42f, t)) : 1.5f * Mathf.SmoothStep(0.57f, 0.65f, t) * (1 - Mathf.SmoothStep(0.74f, 0.82f, t));
                pole = new(0.12f * out_, 0.22f - trails, -1);
            }

            Vector3 far = ankle - socket;
            float length = far.Length();
            if (length > Reach) { Vector3 back = far / length * (Reach - length); ankle += back; toe += back; length = Reach; }
            Vector3 along = (ankle - socket).Normalized();
            pole = (pole - along * pole.Dot(along)).Normalized();
            float c = Mathf.Clamp((Thigh * Thigh + length * length - Shin * Shin) / (2 * Thigh * Mathf.Max(length, 0.05f)), -1, 1);
            body.Knee[s] = socket + (along * c + pole * Mathf.Sqrt(1 - c * c)) * Thigh;
            (body.Ankle[s], body.Toe[s]) = (ankle, toe);
        }

        // His left hand flat on the top, the forearm coming down to it; the elbow of the other out behind the rifle.
        Vector3 fingers = (_rolls ? new Vector3(-0.85f, -0.10f, -0.45f) : new Vector3(-0.30f, -0.35f, -1)).Normalized();
        body.Hand[0] = new Vector3(_hand.X, _hand.Y, z + _hand.Z) - fingers * 0.08f;
        body.Elbow[0] = body.Hand[0] - fingers * 0.26f + new Vector3(-0.06f, 0.04f, 0);
        Vector3 shoulders = body.Pelvis + chest * (Rig.Shoulders - Rig.Rest[Rig.Pelvis]);
        body.Elbow[1] = shoulders + chest * new Vector3(0.40f, -0.75f, 0.35f); body.Hand[1] = shoulders + chest * new Vector3(0.27f, -0.2f, -0.1f);
        // From where he goes over to where he is said to be just now.
        Vector3 by = new(aside, 0, 0);
        body.Pelvis += by;
        for (int i = 0; i < 2; i++) { body.Ankle[i] += by; body.Toe[i] += by; body.Knee[i] += by; body.Hand[i] += by; body.Elbow[i] += by; }
        return body;
    }

    /// <summary>A leg from its angles against the hip: forward, out to the side, and the bend of the knee.</summary>
    private static (Vector3 Ankle, Vector3 Toe, Vector3 Fore) Swung(Basis hip, Vector3 socket, float side, float forward, float aside, float bend)
    {
        float f = Mathf.DegToRad(forward), a = Mathf.DegToRad(aside);
        Vector3 thigh = new(side * Mathf.Sin(a), -Mathf.Cos(a) * Mathf.Cos(f), -Mathf.Cos(a) * Mathf.Sin(f)), hinge = (Vector3.Right - thigh * thigh.X).Normalized();
        Vector3 shin = thigh.Rotated(hinge, -Mathf.DegToRad(bend)), toe = shin.Rotated(hinge, Mathf.DegToRad(65)), ankle = socket + hip * (thigh * Thigh + shin * Shin);
        return (ankle, ankle + hip * toe * BootLength, hip * hinge.Cross(thigh));
    }

    private static Basis Turned(float left, float forward, float about) => new Basis(Vector3.Up, Mathf.DegToRad(left)) * new Basis(Vector3.Right, -Mathf.DegToRad(forward)) * new Basis(Vector3.Up, Mathf.DegToRad(about));

    /// <summary>How fast each value goes through each key so that none overshoots the next.</summary>
    private static float[][] Slopes(float[][] keys)
    {
        var go = new float[keys.Length][];
        for (int j = 0; j < keys.Length; j++)
        {
            go[j] = new float[keys[j].Length - 1];
            if (j == 0 || j == keys.Length - 1) continue;
            float before = keys[j][0] - keys[j - 1][0], after = keys[j + 1][0] - keys[j][0], w = 2 * after + before, u = after + 2 * before;
            for (int i = 0; i < go[j].Length; i++)
            {
                float a = (keys[j][i + 1] - keys[j - 1][i + 1]) / before, b = (keys[j + 1][i + 1] - keys[j][i + 1]) / after;
                go[j][i] = a * b > 0 ? (w + u) / (w / a + u / b) : 0;
            }
        }

        return go;
    }

    private static float[] At(float[][] keys, float[][] go, float t)
    {
        int j = 0;
        while (j < keys.Length - 2 && t > keys[j + 1][0]) j++;
        float h = keys[j + 1][0] - keys[j][0], u = Mathf.Clamp((t - keys[j][0]) / h, 0, 1), u2 = u * u, u3 = u2 * u;
        var v = new float[go[j].Length];
        for (int i = 0; i < v.Length; i++) v[i] = (2 * u3 - 3 * u2 + 1) * keys[j][i + 1] + (u3 - 2 * u2 + u) * h * go[j][i] + (3 * u2 - 2 * u3) * keys[j + 1][i + 1] + (u3 - u2) * h * go[j + 1][i];
        return v;
    }
}
