using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>Something that stands in the world, for a body to fall against: seen from above a rectangle, from <c>Low</c> to <c>High</c>.</summary>
public readonly record struct Block(Vector2 Middle, Vector2 Way, float Along, float Across, float Low, float High)
{
    /// <summary>How much higher a hand there must be for the top of this, if it has one he can reach over: beside it the less the further off, so that it is up before it gets there.</summary>
    /// <param name="steep">How steeply that falls off beside it.</param>
    public float Lift(Vector3 at, float steep = 2.5f)
    {
        float up = High - at.Y;
        if (up is <= 0 or > 0.5f || Low - (Low > 1.3f ? 0 : 0.3f) > at.Y || Mathf.Min(Along, Across) < 0.15f) return 0;
        Vector2 off = new Vector2(at.X, at.Z) - Middle;
        float x = Mathf.Max(0, Mathf.Abs(off.Dot(Way)) - Along), z = Mathf.Max(0, Mathf.Abs(off.Cross(Way)) - Across);
        return Mathf.Max(0, up - steep * Mathf.Sqrt(x * x + z * z));
    }
}

/// <summary>How somebody was hit: from where, about where on him, and whether it was a blast.</summary>
/// <param name="From">The place it came from, in the world.</param>
/// <param name="At">Where it hit him, in the world, if anybody knows.</param>
/// <param name="Blast">0 for a round; otherwise how near it burst, up to 1.</param>
/// <param name="Faints">Nothing hit him: his senses leave him, and he goes down on the spot.</param>
public readonly record struct Wound(Vector3 From, Vector3? At = null, float Blast = 0, bool Faints = false);

/// <summary>
/// What is left of a man when he no longer holds himself up: seventeen parts with the weight of a man in his kit, joints that bend as far as joints do, and
/// muscles that let go one after the other. It begins in the pose and at the speed he had, and ends asleep on the ground.
/// </summary>
/// <remarks>Rigid bodies by positions (Müller and others, 2020): short steps, one pass over the joints and contacts in each. Everything is in the world, in metres, kilograms and seconds.</remarks>
internal sealed class Collapse
{
    public const float Tick = 1 / 300f;
    private const int Pelvis = 0, Spine = 1, Chest = 2, Neck = 3, Head = 4, ArmL = 5, ForeL = 6, HandL = 7, ArmR = 8, ForeR = 9, HandR = 10, ThighL = 11, ShinL = 12, FootL = 13, ThighR = 14, ShinR = 15, FootR = 16, Gun = 17, Parts = 18;

    /// <summary>One that nobody sees, so that the first man to fall does not wait for the machine to learn how.</summary>
    public static void Prepare()
    {
        var joints = new Vector3[Rig.Count]; var turns = new Quaternion[Rig.Count];
        for (int i = 0; i < Rig.Count; i++) (joints[i], turns[i]) = (Rig.Rest[i], Quaternion.Identity);
        WeaponSpec weapon = WeaponSpec.Of(WeaponKind.SquadRifle);
        var gun = new Transform3D(Basis.Identity, new Vector3(0.1f, 1.2f, -0.3f));
        new Collapse(joints, turns, joints, turns, 0.016f, gun, gun, weapon, true, true, 1, Kit.Squad | Kit.Helmet, new Wound(new Vector3(0, 1, -9)), _ => 0, new[] { new Block(new Vector2(0, 1), Vector2.Right, 2, 0.1f, 0, 2) }, 0, 1).Go(3);
    }

    /// <summary>Which bone each part is.</summary>
    public static readonly int[] Bones = { Rig.Pelvis, Rig.Spine, Rig.Chest, Rig.Neck, Rig.Head, Rig.UpperArmL, Rig.LowerArmL, Rig.HandL, Rig.UpperArmR, Rig.LowerArmR, Rig.HandR, Rig.ThighL, Rig.ShinL, Rig.FootL, Rig.ThighR, Rig.ShinR, Rig.FootR };

    private static readonly float[] Mass = { 15, 11, 34, 1.6f, 6.4f, 2.6f, 1.6f, 0.7f, 2.6f, 1.6f, 0.7f, 10, 4.6f, 1.7f, 10, 4.6f, 1.7f, 3.8f };

    private struct Body
    {
        public V3 X, V, W, Before;
        public Q4 Q, QBefore;
        /// <summary>Its long axis in its own frame; how hard it is to push, to turn across that axis and about it (all inverse).</summary>
        public V3 Axis;
        public float Light, Across, About;
        /// <summary>The long axis in the world now.</summary>
        public V3 D;

        public readonly V3 Eased(V3 t) => t * Across + D * (D.Dot(t) * (About - Across));
        public readonly V3 At(V3 own) => X + Q * own;
        public readonly V3 Speed(V3 at) => V + W.Cross(at - X);
    }

    private readonly Body[] _b = new Body[Parts];

    /// <summary>Between two of his axes an angle has to stay above or below something.</summary>
    private readonly record struct Limit(V3 InA, V3 InB, float Least, float Most, float Top = 2, float Bottom = -2);

    private sealed class Joint
    {
        public int A, B;
        public V3 InA, InB, WasA;
        public Limit[] Limits = Array.Empty<Limit>();
        public Q4 Holds;
        /// <summary>Newton metres he can put into it; how stiff he is in it; how much it brakes when he is slack.</summary>
        public float Strong, Stiff, Slack;
        /// <summary>When it lets go and how long it takes.</summary>
        public float Goes = 0.05f, Takes = 0.1f, Left = 0.02f;
        public V3 Bends;
        public float Bent;
        public bool Lies;
    }

    private readonly List<Joint> _joints = new();
    /// <summary>What he wears that is hard.</summary>
    [Flags] public enum Kit { None = 0, Squad = 1, Helmet = 2 }

    private readonly record struct Touch(int Body, V3 In, float Round, float Grips);
    private readonly Touch[] _touches;
    private readonly float[] _spare, _floor;
    private readonly V3[] _normal;
    private readonly float[] _pressed;
    private readonly V3[] _against;
    private readonly record struct Pair(int A, V3 A0, V3 A1, float RA, int B, V3 B0, V3 B1, float RB);
    private readonly Pair[] _pairs;
    private readonly float[] _pairSpare;
    private readonly int[] _close, _low;
    private int _closes, _lows;

    private readonly List<Block> _near = new();
    private readonly IReadOnlyList<Block> _blocks;
    private readonly Func<Vector3, float> _ground;
    private readonly float _size;
    private readonly RandomNumberGenerator _luck = new();
    private readonly V3 _start;
    private readonly float _level;
    private Joint? _gripL, _gripR;
    private float _dropsL, _dropsR, _lain, _tips;
    private readonly V3[] _still = new V3[Parts * 2];
    private int _ticks, _quiet;
    private readonly (V3 Way, float Far)[] _edges;

    /// <summary>Somebody holds him by the chest and lets him down: where to, for as long as he does. Null: he has let go.</summary>
    public Func<Vector3?>? Held;

    /// <summary>And how his chest is turned meanwhile, in the world.</summary>
    public Func<Quaternion>? Turned;

    /// <summary>Where he comes to sit before he is laid back, and where his boots slide out to.</summary>
    public Func<(Vector3 Seat, Vector3 Boots)>? Seated;

    public float Time { get; private set; }

    /// <summary>Nothing of him moves any more.</summary>
    public bool Asleep { get; private set; }

    /// <summary>His body has come down.</summary>
    public float Down { get; private set; } = -1;

    /// <summary>What becomes of him, in a word, for checks.</summary>
    public string Story { get; private set; } = "";

    /// <summary>The part that was hit.</summary>
    public int Struck { get; private set; } = Chest;

    private static V3 Middle(int part) => part switch
    {
        Pelvis => new(0, 1.00f, 0.02f), Spine => new(0, 1.19f, 0.02f), Chest => new(0, 1.40f, 0.045f), Neck => new(0, 1.67f, -0.015f), Head => new(0, 1.81f, -0.02f),
        ArmL or ArmR or ForeL or ForeR => ((V3)Rig.Rest[Bones[part]]).Lerp(Rig.Rest[Bones[part] + 1], 0.45f),
        HandL or HandR => ((V3)Rig.Rest[Bones[part]]).Lerp(Rig.Rest[Bones[part] + 1], 0.6f),
        ThighL or ThighR or ShinL or ShinR => ((V3)Rig.Rest[Bones[part]]).Lerp(Rig.Rest[Bones[part] + 1], 0.43f),
        _ => Rig.Rest[Bones[part]] + new V3(0, -0.055f, -0.045f),
    };

    private static (V3 Axis, float Long, float Thick) Shape(int part) => part switch
    {
        Pelvis => (V3.Up, 0.24f, 0.15f), Spine => (V3.Up, 0.22f, 0.14f), Chest => (V3.Up, 0.46f, 0.18f), Neck => (V3.Up, 0.12f, 0.06f), Head => (V3.Up, 0.26f, 0.11f),
        FootL or FootR => (V3.Forward, 0.28f, 0.05f),
        HandL or HandR => ((Rig.Rest[Bones[part] + 1] - Rig.Rest[Bones[part]]).Normalized(), 0.18f, 0.04f),
        _ => ((Rig.Rest[Bones[part] + 1] - Rig.Rest[Bones[part]]).Normalized(), (Rig.Rest[Bones[part] + 1] - Rig.Rest[Bones[part]]).Length(), part >= ThighL ? 0.075f : 0.05f),
    };

    /// <param name="turns">Where and how his bones were a moment ago and are now, in the world.</param>
    /// <param name="speed">Metres a second his whole body had, if the two are the same.</param>
    public Collapse(Vector3[] joints, Quaternion[] turns, Vector3[] jointsBefore, Quaternion[] turnsBefore, float between, Transform3D gun, Transform3D gunBefore, WeaponSpec weapon, bool holdsLeft, bool holdsRight,
        float size, Kit kit, Wound wound, Func<Vector3, float> ground, IReadOnlyList<Block> blocks, float level, ulong seed)
    {
        _luck.Seed = seed;
        (_ground, _blocks, _size, _level) = (ground, blocks, size, level);
        for (int i = 0; i < Parts; i++)
        {
            ref Body b = ref _b[i];
            (V3 axis, float far, float thick) = i == Gun ? (V3.Forward, 0.8f, 0.05f) : Shape(i);
            far *= size; thick *= size;
            float across = Mass[i] * (far * far / 12 + thick * thick / 4), about = M.Max(Mass[i] * thick * thick / 2, 0.35f * across);
            (b.Light, b.Across, b.About, b.Axis) = (1 / Mass[i], 1 / across, 1 / about, axis);
            if (i == Gun)
            {
                V3 mid = weapon.Butt.Lerp(weapon.Muzzle, 0.45f);
                b.Q = gun.Basis.Orthonormalized().GetRotationQuaternion(); b.X = gun.Origin + b.Q * mid * size;
                Q4 old = gunBefore.Basis.Orthonormalized().GetRotationQuaternion();
                Move(ref b, gunBefore.Origin + old * mid * size, old, between);
                _middle[i] = mid;
                continue;
            }

            int bone = Bones[i];
            _middle[i] = Middle(i) - Rig.Rest[bone];
            b.Q = turns[bone]; b.X = joints[bone] + b.Q * _middle[i] * size;
            Move(ref b, jointsBefore[bone] + turnsBefore[bone] * _middle[i] * size, turnsBefore[bone], between);
        }

        _start = _b[Pelvis].X;
        _edges = Edges();
        Join(Pelvis, Spine, Rig.Rest[Rig.Spine], 260, 900, 7, Bend(V3.Up, V3.Up, 0, 32), Bend(V3.Forward, V3.Forward, 0, 34));
        Join(Spine, Chest, Rig.Rest[Rig.Chest], 260, 900, 7, Bend(V3.Up, V3.Up, 0, 30), Bend(V3.Forward, V3.Forward, 0, 34));
        Join(Chest, Neck, Rig.Rest[Rig.Neck], 45, 160, 1.6f, Bend(V3.Up, V3.Up, 0, 38), Bend(V3.Forward, V3.Forward, 0, 46));
        Join(Neck, Head, Rig.Rest[Rig.Head], 45, 160, 1.4f, Bend(V3.Up, V3.Up, 0, 28), Bend(V3.Forward, V3.Forward, 0, 38));
        for (int s = 0; s < 2; s++)
        {
            float side = s == 0 ? -1 : 1;
            int arm = s == 0 ? ArmL : ArmR, thigh = s == 0 ? ThighL : ThighR;
            V3 upper = Along(arm), fore = Along(arm + 1), hinge = upper.Cross(PoleOf(upper, fore)).Normalized();
            V3 sideways = new(side, 0, 0);
            Joint shoulder = Join(Chest, arm, Rig.Rest[Bones[arm]], 60, 130, 1.3f,
                // Forward and out it goes nearly anywhere; not far behind him, nor in through his chest, nor quite straight up.
                Bend(new V3(side * 0.62f, -0.30f, -0.72f).Normalized(), upper, 0, 98), Bend(sideways, upper, 0, 128), Bend(V3.Back, upper, 48, 180), Bend(V3.Up, upper, 28, 180),
                Bend(TwistOf(arm), TwistOf(arm), 0, 120));
            // The shoulder blade comes back to where it sits.
            V3 now = _b[Chest].Q.Inverse() * (joints[Bones[arm]] - _b[Chest].X);
            shoulder.WasA = now - shoulder.InA;
            Hinge(arm, arm + 1, hinge, upper, fore, 45, 90, 0.8f, 3, 142, 95);
            Join(arm + 1, arm + 2, Rig.Rest[Bones[arm + 2]], 10, 30, 0.35f, Bend(fore, Along(arm + 2), 0, 62), Bend(hinge, hinge, 0, 100));

            V3 down = Along(thigh), calf = Along(thigh + 1), knee = down.Cross(PoleOf(down, calf)).Normalized();
            Join(Pelvis, thigh, Rig.Rest[Bones[thigh]], 240, 900, 6,
                Bend(new V3(side * 0.16f, -0.52f, -0.84f).Normalized(), down, 0, 84), Bend(sideways, down, 58, 110), Bend(V3.Right, knee * M.Sign(knee.X), 0, 52));
            Hinge(thigh, thigh + 1, knee, down, calf, 220, 800, 3.2f, 3, 138, 9);
            Join(thigh + 1, thigh + 2, Rig.Rest[Bones[thigh + 2]], 120, 500, 1.6f, Bend(calf, V3.Forward, 52, 128), Bend(V3.Right, V3.Right, 0, 26));
        }

        _bodyJoints = _joints.Count;
        if (holdsRight) _gripR = Grip(HandR);
        if (holdsLeft) _gripL = Grip(HandL);

        var t = new List<Touch>();
        void Put(int part, float x, float y, float z, float round, float grips = 0.75f) => t.Add(new(part, (new V3(x, y, z) - Rig.Rest[Bones[part]] - _middle[part]) * size, round * size, grips));
        for (int k = -1; k <= 1; k += 2)
        {
            Put(Pelvis, k * 0.10f, 0.99f, -0.035f, 0.105f); Put(Pelvis, k * 0.095f, 0.97f, 0.055f, 0.105f); Put(Pelvis, k * 0.13f, 1.04f, 0.01f, 0.095f);
            Put(Spine, k * 0.09f, 1.18f, -0.03f, 0.115f); Put(Spine, k * 0.09f, 1.18f, 0.07f, 0.11f);
            Put(Chest, k * 0.10f, 1.36f, -0.055f, 0.12f); Put(Chest, k * 0.11f, 1.50f, 0.045f, 0.105f); Put(Chest, k * 0.11f, 1.34f, 0.085f, 0.11f);
            Put(Head, k * 0.035f, 1.80f, -0.015f, 0.105f);
            Put(k < 0 ? FootL : FootR, k * 0.19f, 0.030f, 0.055f, 0.030f, 0.9f); Put(k < 0 ? FootL : FootR, k * 0.23f, 0.028f, -0.115f, 0.028f, 0.9f); Put(k < 0 ? FootL : FootR, k * 0.15f, 0.028f, -0.115f, 0.028f, 0.9f);
            Put(k < 0 ? FootL : FootR, k * 0.17f, 0.045f, -0.185f, 0.035f, 0.9f);
        }

        // The hard things he wears, measured on the meshes; the aerial goes through whatever it likes.
        const float Hard = 0.45f;
        void Both(int left, int right, float x, float y, float z, float round) { Put(left, -x, y, z, round, Hard); Put(right, x, y, z, round, Hard); }
        Both(Chest, Chest, 0.041f, 1.411f, -0.074f, 0.125f);
        if (kit.HasFlag(Kit.Helmet)) { Put(Head, 0, 1.782f, -0.078f, 0.130f, Hard); Both(Head, Head, 0.032f, 1.738f, -0.050f, 0.090f); }
        if (kit.HasFlag(Kit.Squad))
        {
            if (kit.HasFlag(Kit.Helmet)) { Put(Head, 0, 1.675f, -0.123f, 0.083f, Hard); Both(Head, Head, 0.017f, 1.814f, 0.019f, 0.044f); }
            Both(Chest, Chest, 0.052f, 1.538f, 0.166f, 0.027f); Both(Chest, Chest, 0.044f, 1.208f, 0.159f, 0.031f);
            Both(ArmL, ArmR, 0.262f, 1.472f, -0.010f, 0.107f); Both(ThighL, ThighR, 0.109f, 0.799f, -0.045f, 0.160f);
            Both(ShinL, ShinR, 0.166f, 0.525f, -0.059f, 0.094f); Both(ShinL, ShinR, 0.189f, 0.315f, 0.015f, 0.125f);
        }
        else Put(Chest, 0, 1.375f, 0.135f, 0.060f, Hard);

        Put(Head, 0, 1.855f, 0.01f, 0.120f); Put(Head, 0, 1.745f, -0.095f, 0.045f);
        foreach (int arm in new[] { ArmL, ArmR })
        {
            On(arm, 0, 0.068f); On(arm, 0.5f, 0.055f); On(arm + 1, 0, 0.050f); On(arm + 1, 0.5f, 0.045f); On(arm + 1, 0.95f, 0.036f); On(arm + 2, 0.7f, 0.032f); On(arm + 2, 1.5f, 0.022f);
        }

        foreach (int leg in new[] { ThighL, ThighR }) { On(leg, 0.30f, 0.098f); On(leg, 0.65f, 0.085f); On(leg + 1, 0, 0.068f); On(leg + 1, 0.4f, 0.066f); On(leg + 1, 0.85f, 0.055f); }

        void On(int part, float share, float round) => t.Add(new(part, (Along(part) * (share * Rig.Offset(Bones[part] + 1).Length()) - _middle[part]) * size, round * size, 0.7f));
        foreach (V3 at in new[] { weapon.Butt, weapon.Butt.Lerp(weapon.Muzzle, 0.4f) + new V3(0, -0.10f, 0), weapon.Butt.Lerp(weapon.Muzzle, 0.42f), weapon.Butt.Lerp(weapon.Muzzle, 0.7f), weapon.Muzzle, weapon.Butt.Lerp(weapon.Muzzle, 0.4f) + new V3(0, 0.07f, 0) })
            t.Add(new(Gun, (at - _middle[Gun]) * size, 0.024f * size, 0.6f));
        _touches = t.ToArray();
        _spare = new float[_touches.Length]; _floor = new float[_touches.Length]; _normal = new V3[_touches.Length]; _pressed = new float[_touches.Length]; _against = new V3[_touches.Length];

        var pairs = new List<Pair>();
        void Keep(int a, float a0, float a1, float ra, int c, float c0, float c1, float rc) => pairs.Add(new(a, End(a, a0), End(a, a1), ra * size, c, End(c, c0), End(c, c1), rc * size));
        V3 End(int part, float share) => part switch
        {
            // Of the trunk a column, from low to high.
            Chest => (new V3(0, M.Lerp(1.26f, 1.50f, share), 0.02f) - Rig.Rest[Rig.Chest] - _middle[Chest]) * size,
            Pelvis => (new V3(M.Lerp(-0.07f, 0.07f, share), 1.03f, 0.01f) - Rig.Rest[Rig.Pelvis] - _middle[Pelvis]) * size,
            Head => (new V3(0, M.Lerp(1.78f, 1.84f, share), 0) - Rig.Rest[Rig.Head] - _middle[Head]) * size,
            Gun => (weapon.Butt.Lerp(weapon.Muzzle, share) - _middle[Gun]) * size,
            _ => (Along(part) * (share * Rig.Offset(Bones[part] + 1).Length()) - _middle[part]) * size,
        };
        foreach ((int arm, int leg) in new[] { (ArmL, ThighL), (ArmR, ThighR) })
        {
            Keep(arm, 0.55f, 1, 0.045f, Chest, 0, 1, 0.165f); Keep(arm + 1, 0.1f, 1, 0.04f, Chest, 0, 1, 0.165f); Keep(arm + 1, 0.1f, 1, 0.04f, Pelvis, 0, 1, 0.13f);
            Keep(arm + 1, 0.1f, 1.4f, 0.04f, Head, 0, 1, 0.11f); Keep(arm + 1, 0.2f, 1.4f, 0.04f, ThighL, 0.2f, 1, 0.08f); Keep(arm + 1, 0.2f, 1.4f, 0.04f, ThighR, 0.2f, 1, 0.08f);
            Keep(leg, 0.3f, 1, 0.075f, Chest, 0, 1, 0.15f); Keep(leg + 1, 0.2f, 0.9f, 0.055f, Pelvis, 0, 1, 0.12f);
            Keep(leg, 0.5f, 1, 0.05f, Gun, 0, 1, 0.025f); Keep(leg + 1, 0.1f, 1, 0.045f, Gun, 0, 1, 0.025f);
        }

        Keep(ThighL, 0.25f, 1, 0.075f, ThighR, 0.25f, 1, 0.075f); Keep(ShinL, 0, 1, 0.055f, ShinR, 0, 1, 0.055f); Keep(ThighL, 0.4f, 1, 0.07f, ShinR, 0, 1, 0.055f); Keep(ShinL, 0, 1, 0.055f, ThighR, 0.4f, 1, 0.07f);
        Keep(ForeL, 0.1f, 1.3f, 0.036f, ForeR, 0.1f, 1.3f, 0.036f); Keep(Chest, 0, 1, 0.13f, Gun, 0, 1, 0.025f); Keep(Pelvis, 0, 1, 0.12f, Gun, 0, 1, 0.025f);
        _pairs = pairs.ToArray(); _pairSpare = new float[_pairs.Length];
        _close = new int[_pairs.Length]; _low = new int[_touches.Length];

        Hit(wound);
        Look();
        // What he touches already, or is in a little, does not throw him out of it: it gives him back his room by and by.
        for (int i = 0; i < _touches.Length; i++) _spare[i] = M.Max(0, Depth(i, _b[_touches[i].Body].At(_touches[i].In), out _));
        for (int i = 0; i < _pairs.Length; i++) _pairSpare[i] = M.Max(0, Closest(_pairs[i], out _, out _, out _));
    }

    private readonly V3[] _middle = new V3[Parts];
    private readonly int _bodyJoints;

    private static void Move(ref Body b, V3 was, Q4 turned, float between)
    {
        b.D = b.Q * b.Axis;
        if (between < 1e-5f) return;
        b.V = ((b.X - was) / between).LimitLength(6);
        Q4 d = b.Q * turned.Inverse();
        if (d.W < 0) d = -d;
        b.W = (new V3(d.X, d.Y, d.Z) * (2 / between)).LimitLength(9);
    }

    private static V3 Along(int part) => part is HandL or HandR ? (Rig.Rest[Bones[part] + 1] - Rig.Rest[Bones[part]]).Normalized() : Rig.Offset(Bones[part] + 1).Normalized();

    private static V3 PoleOf(V3 upper, V3 lower)
    {
        // The knee's bend at rest is small, but it is there.
        V3 off = upper - lower * lower.Dot(upper);
        return off.LengthSquared() < 1e-6f ? V3.Forward : off.Normalized();
    }

    private static V3 TwistOf(int arm) { V3 u = Along(arm); return (V3.Forward - u * u.Dot(V3.Forward)).Normalized(); }

    private static Limit Bend(V3 a, V3 b, float least, float most) => new(a, b, M.Rad(least), M.Rad(most));

    private Joint Join(int a, int b, V3 at, float strong, float stiff, float slack, params Limit[] limits)
    {
        var j = new Joint
        {
            A = a, B = b, InA = (at - Rig.Rest[Bones[a]] - _middle[a]) * _size, InB = (at - Rig.Rest[Bones[b]] - _middle[b]) * _size, Limits = limits,
            Strong = strong, Stiff = stiff, Slack = slack, Holds = (_b[a].Q.Inverse() * _b[b].Q).Normalized(),
        };
        // Whatever he was doing with it, it is no further than it can be: what is a little over the edge keeps that much.
        for (int i = 0; i < limits.Length; i++)
        {
            float now = (_b[a].Q * limits[i].InA).AngleTo(_b[b].Q * limits[i].InB);
            float least = M.Min(limits[i].Least, now), most = M.Max(limits[i].Most, now);
            limits[i] = limits[i] with { Least = least, Most = most, Top = MathF.Cos(least), Bottom = MathF.Cos(most) };
        }

        _joints.Add(j);
        return j;
    }

    /// <summary>A knee or an elbow: it bends one way, about one axis; <paramref name="twist"/> is how far the lower bone may turn about itself.</summary>
    private void Hinge(int a, int b, V3 hinge, V3 upper, V3 lower, float strong, float stiff, float slack, float least, float most, float twist)
    {
        // The bend goes from the upper bone away from the pole.
        V3 folds = -hinge.Cross(upper).Normalized();
        if (folds.Dot(lower) < 0) folds = -folds;
        Join(a, b, Rig.Rest[Bones[b]], strong, stiff, slack, Bend(hinge, lower, 86, 94), Bend(folds, lower, 0, 90 - least), Bend(upper, lower, 0, most), Bend(hinge, hinge, 0, twist));
    }

    private Joint Grip(int hand)
    {
        V3 at = _b[hand].At(Along(hand) * 0.03f * _size);
        var j = new Joint
        {
            A = hand, B = Gun, InA = _b[hand].Q.Inverse() * (at - _b[hand].X), InB = _b[Gun].Q.Inverse() * (at - _b[Gun].X), Strong = 6, Stiff = 25, Slack = 0.3f, Goes = 9, Holds = (_b[hand].Q.Inverse() * _b[Gun].Q).Normalized(),
        };
        _joints.Add(j);
        return j;
    }

    // ---- what the hit does ---------------------------------------------------------------------------------------------

    /// <summary>Which way and how far off the ground ends, for a man on a platform.</summary>
    private (V3, float)[] Edges()
    {
        var edges = new List<(V3, float)>();
        for (int i = 0; i < 16; i++)
        {
            V3 way = new(MathF.Cos(i * MathF.PI / 8), 0, MathF.Sin(i * MathF.PI / 8));
            for (float far = 0.1f; far < 2; far += 0.1f)
                if (_ground(_start + way * far) < _level - 0.8f) { edges.Add((way, M.Max(0, far - 0.2f))); break; }
        }

        return edges.ToArray();
    }

    private float Some(float from, float to) => _luck.RandfRange(from, to);

    private void Hit(Wound w)
    {
        V3 way = _b[Chest].X - w.From;
        way.Y *= 0.3f;
        way = way.LengthSquared() < 1e-4f ? -(_b[Chest].Q * V3.Forward) : way.Normalized();
        V3 at = w.At ?? _b[Chest].X + new V3(Some(-0.15f, 0.15f), Some(-0.4f, 0.2f), Some(-0.15f, 0.15f));
        float least = float.MaxValue;
        for (int i = 0; i < Gun; i++)
        {
            // The line it came along, near where it is said to have ended.
            V3 off = _b[i].X - at; off -= way * (off.Dot(way) * 0.8f);
            float far = off.Length() - (i is Chest ? 0.16f : i is Pelvis or Spine ? 0.12f : i is HandL or HandR ? -0.1f : 0.05f);
            if (far < least) (least, Struck) = (far, i);
        }

        // Most of it goes through or stays in the plate: what is left moves him by a hand's breadth a second.
        if (w.Faints) Struck = Chest; else Shove(Struck, _b[Struck].X.Lerp(at, 0.6f), way * Some(4, 9));
        V3 speed = V3.Zero; float mass = 0;
        for (int i = 0; i < Gun; i++) { speed += _b[i].V * Mass[i]; mass += Mass[i]; }
        speed /= mass;
        float pace = (speed with { Y = 0 }).Length();
        bool low = _b[Pelvis].X.Y - _level < 0.72f * _size;

        // Everything holds at first and lets go in its own time.
        float legL = Some(0.02f, 0.10f), legR = legL + Some(0.02f, 0.12f), trunk = Some(0.10f, 0.30f), arms = Some(0.05f, 0.35f), neck = Some(0.05f, 0.28f), slow = Some(0.08f, 0.22f), curl = Some(4, 14);
        if (_luck.Randf() < 0.5f) (legL, legR) = (legR, legL);
        if (w.Blast > 0)
        {
            Story = "thrown";
            float much = M.Clamp(w.Blast, 0.2f, 1);
            for (int i = 0; i < Parts; i++)
            {
                float front = Some(0.75f, 1.25f) * (i >= ThighL && i < Gun ? 1.15f : 1);
                _b[i].V += (way with { Y = 0 }) * (2.1f * much * front) + V3.Up * (1.25f * much * front);
            }

            legL *= 0.6f; legR *= 0.6f; trunk *= 0.6f; slow *= 0.6f;
        }
        else if (w.Faints)
        {
            // From the knees up, one thing after another, his head early: he does not catch himself and does not tense.
            Story = "faints";
            neck = Some(0, 0.1f); legL = Some(0.05f, 0.25f); legR = legL + Some(0, 0.15f); trunk = Some(0.15f, 0.4f); arms = Some(0, 0.15f); slow = Some(0.18f, 0.32f); curl = Some(14, 26);
            // His knees go first and forward, his hips after them, and his chest sinks over both.
            V3 ahead = (_b[Pelvis].Q * V3.Forward with { Y = 0 }).Normalized();
            float on = Some(0.25f, 0.6f);
            foreach (int i in new[] { Chest, Neck, Head, ArmL, ArmR }) _b[i].V += ahead * on;
            foreach (int i in new[] { ShinL, ShinR, ThighL, ThighR }) _b[i].V += ahead * 0.5f;
            _b[Pelvis].V -= ahead * 0.35f;
        }
        else if (Struck is Head or Neck)
        {
            // The lights go out: everything at once.
            Story = "out";
            legL = Some(0, 0.03f); legR = Some(0, 0.03f); trunk = Some(0, 0.05f); arms = Some(0, 0.05f); neck = 0; slow = Some(0.04f, 0.09f); curl = 0;
        }
        else if (Struck is >= ThighL and < Gun)
        {
            Story = "leg";
            (float gone, float other) = (Some(0, 0.03f), Some(0.22f, 0.45f));
            (legL, legR) = Struck < ThighR ? (gone, other) : (other, gone);
            trunk = Some(0.35f, 0.6f); arms = Some(0.3f, 0.6f); neck = Some(0.35f, 0.65f);
        }
        else if (Struck is Pelvis or Spine)
        {
            // He folds over it and his knees come after, or he sits down on it.
            Story = "belly";
            curl = Some(18, 38); trunk = Some(0.35f, 0.6f); neck = Some(0.3f, 0.6f); arms = Some(0.3f, 0.65f); slow = Some(0.15f, 0.35f);
        }
        else if (pace < 0.5f && _luck.Randf() < 0.4f)
        {
            Story = low ? "sinks" : "sits";
            trunk = Some(0.45f, 0.75f); neck = Some(0.4f, 0.75f); slow = Some(0.15f, 0.3f); curl = Some(12, 24); arms = Some(0.2f, 0.6f);
            // He was on his way to sit down when the rest of him went.
            V3 back = _b[Pelvis].Q * V3.Back with { Y = 0 };
            foreach (int i in new[] { Pelvis, Spine, ThighL, ThighR }) _b[i].V += back.Normalized() * Some(0.35f, 0.7f);
        }
        else Story = pace > 0.5f ? "walked" : "drops";

        // Nobody goes down straight: to one side sooner than onto his own knees.
        _tips = Some(2.2f, 4.6f) * (_luck.Randf() < 0.5f ? -1 : 1);
        float sway = M.Sign(_tips) * Some(0.05f, 0.35f);
        V3 across = _b[Pelvis].Q * V3.Right with { Y = 0 };
        foreach (int i in new[] { Chest, Neck, Head, ArmL, ArmR }) _b[i].V += across.Normalized() * sway;

        for (int i = 0; i < _bodyJoints; i++)
        {
            Joint j = _joints[i];
            (j.Goes, j.Takes) = j.B switch
            {
                Spine or Chest => (trunk, slow * 1.3f), Neck or Head => (neck, slow),
                ArmL or ForeL or HandL => (arms * Some(0.7f, 1.3f), slow), ArmR or ForeR or HandR => (arms * Some(0.7f, 1.3f), slow),
                ThighL or ShinL or FootL => (legL + (j.B == ThighL ? Some(0.02f, 0.10f) : 0), slow), _ => (legR + (j.B == ThighR ? Some(0.02f, 0.10f) : 0), slow),
            };
            // What is torn does not hold at all.
            if (j.B == Struck && Struck >= ArmL) (j.Goes, j.Takes) = (0, 0.05f);
            if (j.B is Spine or Chest) (j.Bends, j.Bent) = (new V3(-1, 0, Some(-0.4f, 0.4f)).Normalized(), M.Rad(curl * 0.5f));
            if (j.B is Neck or Head) (j.Bends, j.Bent) = (new V3(-1, Some(-0.5f, 0.5f), Some(-0.5f, 0.5f)).Normalized(), M.Rad(curl * 0.4f));
            // A knee that gives, gives forward.
            if (j.B is ShinL or ShinR) (j.Bends, j.Bent) = (V3.Left, M.Rad(Some(8, 22)));
        }

        _dropsL = Story is "out" ? Some(0, 0.05f) : Some(0.02f, 0.30f); _dropsR = _luck.Randf() < 0.3f ? Some(0.7f, 1.2f) : Some(0.06f, 0.5f);
        if (Struck is ArmR or ForeR or HandR) _dropsR = 0;
        if (Struck is ArmL or ForeL or HandL) _dropsL = 0;
    }

    private void Shove(int part, V3 at, V3 push)
    {
        ref Body b = ref _b[part];
        b.V += push * b.Light; b.W += b.Eased((at - b.X).Cross(push));
    }

    // ---- the clock -----------------------------------------------------------------------------------------------------

    private float _owed;

    /// <summary>What of him has met the ground and how fast, for whoever listens: his knees, his trunk, an arm or his head, his weapon.</summary>
    public readonly Queue<(int Part, Vector3 At, float Speed)> Landed = new();
    private readonly float[] _heard = { -1, -1, -1, -1 };

    private void Hear(int body, V3 at, float speed)
    {
        int part = body switch { Gun => 3, <= Chest => 1, ShinL or ShinR => 0, FootL or FootR or ThighL or ThighR => -1, _ => 2 };
        if (part < 0 || speed < 0.9f || Time - _heard[part] < 0.2f || Landed.Count > 7) return;
        _heard[part] = Time;
        Landed.Enqueue((part, at, speed));
    }

    /// <summary>Goes on by so many seconds.</summary>
    public void Go(float seconds)
    {
        if (Asleep) return;
        _owed += seconds;
        if (_owed < Tick) return;
        Look();
        for (int n = 0; _owed >= Tick && !Asleep; n++)
        {
            _owed -= Tick;
            Step(Tick);
            if (n % 5 == 4) Look();
        }
    }

    /// <summary>The floor under each part of him, and what stands near him: enough to know a few times a frame.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void Look()
    {
        for (int i = 0; i < _touches.Length; i++)
        {
            ref readonly Touch t = ref _touches[i];
            V3 at = _b[t.Body].At(t.In);
            float y = _ground(at);
            _floor[i] = y;
            if (at.Y - t.Round - y > 0.15f) { _normal[i] = V3.Up; continue; }
            float dx = _ground(at + new V3(0.06f, 0, 0)) - y, dz = _ground(at + new V3(0, 0, 0.06f)) - y;
            _normal[i] = M.Abs(dx) > 0.09f || M.Abs(dz) > 0.09f ? V3.Up : new V3(-dx, 0.06f, -dz).Normalized();
            // Seen from this place it is a plane; its height is taken where he is.
            _spare[i] = M.Max(0, _spare[i]);
        }

        _closes = 0;
        for (int i = 0; i < _pairs.Length; i++) if (Closest(_pairs[i], out _, out _, out _) > -0.09f) _close[_closes++] = i;

        _near.Clear();
        V3 mid = _b[Pelvis].X;
        foreach (Block k in _blocks)
        {
            Vector2 off = new Vector2(mid.X, mid.Z) - k.Middle;
            if (M.Abs(off.Dot(k.Way)) < k.Along + 1.5f && M.Abs(off.Dot(new Vector2(k.Way.Y, -k.Way.X))) < k.Across + 1.5f && k.High > _level - 1.5f && k.Low < _level + 3) _near.Add(k);
        }

        _lows = 0;
        for (int i = 0; i < _touches.Length; i++)
        {
            ref readonly Touch t = ref _touches[i];
            V3 at = _b[t.Body].At(t.In);
            float r = t.Round + 0.09f;
            bool may = at.Y - r < _floor[i];
            for (int k = 0; !may && k < _near.Count; k++)
            {
                Block b = _near[k];
                Vector2 off = new Vector2(at.X, at.Z) - b.Middle;
                may = at.Y - r < b.High && at.Y + r > b.Low && M.Abs(off.Dot(b.Way)) < b.Along + r && M.Abs(off.Dot(new Vector2(b.Way.Y, -b.Way.X))) < b.Across + r;
            }

            if (may) _low[_lows++] = i; else { _pressed[i] = 0; _spare[i] = 0; }
        }
    }

    /// <summary>How deep a round part of him is in the ground or in something, and the way out.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private float Depth(int touch, V3 at, out V3 normal)
    {
        float round = _touches[touch].Round;
        normal = _normal[touch];
        float deep = round - (at.Y - _floor[touch]) * normal.Y;
        foreach (Block k in _near)
        {
            if (at.Y - round > k.High || at.Y + round < k.Low) continue;
            float ox = at.X - k.Middle.X, oz = at.Z - k.Middle.Y, a = ox * k.Way.X + oz * k.Way.Y, c = ox * k.Way.Y - oz * k.Way.X;
            float da = M.Abs(a) - k.Along, dc = M.Abs(c) - k.Across;
            if (da > round || dc > round) continue;
            float up = at.Y - k.High;
            V3 alongWay = new V3(k.Way.X, 0, k.Way.Y) * M.Sign(a), acrossWay = new V3(k.Way.Y, 0, -k.Way.X) * M.Sign(c);
            float d; V3 n;
            if (da <= 0 && dc <= 0 && up <= 0)
            {
                // Its middle is inside: out by the nearest side.
                if (up >= da && up >= dc) (d, n) = (round - up, V3.Up);
                else (d, n) = da > dc ? (round - da, alongWay) : (round - dc, acrossWay);
            }
            else
            {
                V3 gap = alongWay * M.Max(0, da) + acrossWay * M.Max(0, dc) + V3.Up * M.Max(0, up);
                float far = gap.Length();
                if (far >= round) continue;
                (d, n) = (round - far, gap / far);
            }

            if (d > deep) (deep, normal) = (d, n);
        }

        return deep;
    }

    private V3 _over;
    private float _toppling;

    /// <summary>
    /// Folded up on his own heels a slack man could stay where he is, and looks as if he squatted there. Nobody is as even as that: he goes over to the side he is heavier on,
    /// and his legs, bent as far as they go, come out from under him.
    /// </summary>
    private void TopplesOver(float t, float h)
    {
        float hips = _b[Pelvis].X.Y - _floor[0];
        V3 longest = _b[Head].X - _b[FootL].X, other = _b[Head].X - _b[FootR].X;
        longest.Y = other.Y = 0;
        // Doubled over his own legs he is as short as a man asleep in a chair.
        bool up = hips > 0.25f * _size || M.Max(longest.Length(), other.Length()) < 1.05f * _size && t > 0.55f;
        _toppling = M.Clamp(_toppling + (up ? h : -h) / 0.2f, 0, 1);
        if (_toppling <= 0) return;
        if (_over.IsNothing || _toppling < 0.02f)
        {
            V3 across = (_b[Pelvis].Q * V3.Right with { Y = 0 }).Normalized(), under = (_b[FootL].X + _b[FootR].X + _b[ShinL].X + _b[ShinR].X) * 0.25f;
            float heavy = (_b[Chest].X * 0.6f + _b[Pelvis].X * 0.4f - under).Dot(across);
            float side = M.Abs(heavy) > 0.05f ? M.Sign(heavy) : M.Sign(_tips);
            if (Walled(_b[Pelvis].X + across * (side * 0.5f)) && !Walled(_b[Pelvis].X - across * (side * 0.5f))) side = -side;
            _over = across * side;
        }

        float much = _toppling * M.SmoothStep(0.4f, 0.7f, t) * h;
        V3 on = _over * (6.5f * much);
        for (int i = Pelvis; i <= Head; i++) _b[i].V += on;
        _b[ArmL].V += on; _b[ArmR].V += on; _b[ThighL].V += on * 0.6f; _b[ThighR].V += on * 0.6f;
        for (int k = 0; k < 2; k++)
        {
            int foot = k == 0 ? FootL : FootR;
            V3 away = _b[foot].X - _b[Chest].X * 0.5f - _b[Pelvis].X * 0.5f; away.Y = 0;
            float far = away.Length();
            if (far is < 0.05f or > 0.80f) continue;
            away *= 1 / far;
            _b[foot].V += away * (20 * much); _b[foot - 1].V += away * (12 * much);
            // And the head the other way, so that he opens at the hips.
            _b[Head].V -= away * (3 * much); _b[Chest].V -= away * (2.2f * much);
        }
    }

    private bool Walled(V3 at)
    {
        foreach (Block k in _near)
        {
            Vector2 off = new Vector2(at.X, at.Z) - k.Middle;
            if (k.High > _level + 0.3f && k.Low < _level + 0.5f && M.Abs(off.Dot(k.Way)) < k.Along && M.Abs(off.Dot(new Vector2(k.Way.Y, -k.Way.X))) < k.Across + 0.1f) return true;
        }
        return false;
    }

    private float _let;

    /// <summary>A forearm of his stands up in the air.</summary>
    private bool HandUp => Up(HandL) || Up(HandR);
    private bool Up(int hand) => _b[hand].X.Y - _b[Chest].X.Y > 0.12f && _b[hand].X.Y > _b[hand - 1].X.Y - 0.03f;

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void Step(float h)
    {
        Time += h;
        float t = Time;
        V3? carried = Held?.Invoke();
        if (carried is { } to)
        {
            ref Body c = ref _b[Chest];
            c.V += (((to - c.X) / 0.06f).LimitLength(1.6f) - c.V) * 0.3f;
            c.W *= 0.97f; _b[Head].W *= 0.98f;
            if (Turned?.Invoke() is { } lies)
            {
                // Back against whoever has him, and then on his back: his shoulders are turned, and the rest of him follows.
                Quaternion off = lies * ((Quaternion)c.Q).Inverse();
                if (off.W < 0) off = -off;
                Vector3 axis = new(off.X, off.Y, off.Z);
                float by = 2 * Mathf.Atan2(axis.Length(), off.W);
                if (by > 1e-3f) c.W += ((V3)(axis.Normalized() * Mathf.Min(by / 0.10f, 5)) - c.W) * 0.12f;
            }
            if (Seated?.Invoke() is { } sits)
            {
                ref Body seat = ref _b[Pelvis];
                seat.V += ((((V3)sits.Seat - seat.X) / 0.10f).LimitLength(1.9f) - seat.V) * 0.10f;
                for (int k = 0; k < 2; k++)
                {
                    // Out from under him, along the ground.
                    ref Body boot = ref _b[k == 0 ? FootL : FootR];
                    V3 out_ = (V3)sits.Boots - boot.X; out_.Y = 0;
                    if (out_.Length() < 0.08f) continue;
                    // Lifted off it a little, or his own weight on them would fold his legs beneath him.
                    V3 on = (out_ * 5).LimitLength(3.0f);
                    float up = boot.X.Y - _floor[0] < 0.17f ? 0.45f : -0.3f;
                    boot.V += new V3(on.X - boot.V.X, up - boot.V.Y, on.Z - boot.V.Z) * 0.16f;
                    ref Body shin = ref _b[k == 0 ? ShinL : ShinR];
                    shin.V += new V3(on.X - shin.V.X, 0, on.Z - shin.V.Z) * 0.05f;
                }
            }

            _quiet = 0; _let = t;
        }

        // What he does of himself while he goes down he does not do in somebody's arms.
        bool own = Held == null;
        bool held = _gripL != null || _gripR != null;
        if (_gripL != null && t > _dropsL) { _joints.Remove(_gripL); _gripL = null; }
        if (_gripR != null && t > _dropsR) { _joints.Remove(_gripR); _gripR = null; }
        // It drops out of his hands: nobody throws it.
        if (held && _gripL == null && _gripR == null) { _b[Gun].V = _b[Chest].V + (_b[Gun].V - _b[Chest].V).LimitLength(0.7f); _b[Gun].W = _b[Gun].W.LimitLength(3); }
        if (_gripL == null && _gripR == null)
        {
            V3 slides = _b[Gun].V with { Y = 0 };
            _b[Gun].V -= slides - slides.LimitLength(M.Lerp(1.3f, 0.5f, M.SmoothStep(0.2f, 0.8f, t)));
        }
        if (own && t is > 0.4f and < 2.1f) TopplesOver(t, h);

        if (own && _lain <= 0 && t is > 0.05f and < 0.95f)
        {
            // While his legs give, his hips go out one way and what is above them the other.
            V3 tips = _b[Pelvis].Q * V3.Right with { Y = 0 } * (_tips * M.SmoothStep(0.05f, 0.35f, t) * (1 - M.SmoothStep(0.65f, 0.95f, t)) * h);
            _b[Chest].V += tips; _b[Head].V += tips; _b[Neck].V += tips; _b[ArmL].V += tips; _b[ArmR].V += tips; _b[Pelvis].V -= tips * 0.8f;
        }

        // Nobody sits there propped on his own stiff arms, or lies with a hand in the air: what is still up goes on over the way it leans.
        // Let down by somebody he begins with that when he is let go.
        float alone = own ? t : t - _let + 0.6f;
        if (carried is null && alone > 0.8f)
        {
            float more = M.SmoothStep(0.8f, 1.2f, alone) * h;
            if (_b[Chest].X.Y - _floor[0] > 0.34f * _size && _b[Pelvis].X.Y - _floor[0] < 0.32f * _size)
            {
                V3 leans = _b[Chest].X - _b[Pelvis].X; leans.Y = 0;
                V3 on = leans.Length() > 0.06f ? leans.Normalized() : _b[Pelvis].Q * V3.Right with { Y = 0 } * M.Sign(_tips);
                _b[Chest].V += on * (3.5f * more); _b[Head].V += on * (3.5f * more);
                // Elbows give, whichever way they were locked.
                for (int k = 0; k < 2; k++) { int fore = k == 0 ? ForeL : ForeR; _b[fore].V += (_b[fore].Q * V3.Up with { Y = 0 }).Normalized() * (6 * more); }
            }

            // Nor stays on his knees with his face on the ground: they slide out behind him, and his hips come down beside them.
            if (alone < 3 && _b[Pelvis].X.Y - _floor[0] > 0.24f * _size && _b[Chest].X.Y - _floor[0] < 0.36f * _size)
            {
                V3 back = _b[Pelvis].X - _b[Chest].X; back.Y = 0; back = back.Normalized();
                V3 aside = back.Cross(V3.Up) * (_tips >= 0 ? 1 : -1);
                _b[Pelvis].V += (aside * 1.6f + back * 2.4f) * more;
                for (int k = 0; k < 2; k++) { _b[k == 0 ? ShinL : ShinR].V += back * (7 * more); _b[k == 0 ? FootL : FootR].V += back * (9 * more); }
            }

            for (int k = 0; k < 2; k++)
            {
                int hand = k == 0 ? HandL : HandR, arm = hand - 2;
                if (_b[hand].X.Y - _b[arm].X.Y < 0.08f) continue;
                // Where the shoulder lets it go no further that way, back over himself.
                V3 off = (_b[hand].X - _b[Chest].X) * (alone < 1.35f ? 1 : -1.5f); off.Y = 0;
                off = off.Normalized() * (alone < 1.35f ? 1 : 1.5f);
                _b[hand].V += off * (9 * more); _b[hand - 1].V += off * (5 * more);
            }
        }

        for (int i = 0; i < Parts; i++)
        {
            ref Body b = ref _b[i];
            b.Before = b.X; b.QBefore = b.Q;
            b.V.Y -= 9.81f * h;
            b.X += b.V * h;
            Turn(ref b, b.W * h);
        }

        float eases = h * 0.35f, grip = M.Lerp(1, 0.62f, M.SmoothStep(0.35f, 0.7f, t));
        foreach (Joint j in _joints) Solve(j, t, h);
        for (int k = 0; k < _closes; k++)
        {
            int i = _close[k];
            _pairSpare[i] = M.Max(0, _pairSpare[i] - eases);
            ref readonly Pair p = ref _pairs[i];
            if (p.B == Gun && (_gripR != null || _gripL != null)) continue;
            float deep = Closest(p, out V3 a, out V3 b, out V3 n) - _pairSpare[i];
            if (deep > 0) Apart(p.A, a, p.B, b, n, deep, 0.4f);
        }

        for (int k = 0; k < _lows; k++)
        {
            int i = _low[k];
            _spare[i] = M.Max(0, _spare[i] - eases);
            _pressed[i] = 0;
            ref readonly Touch c = ref _touches[i];
            ref Body b = ref _b[c.Body];
            V3 at = b.At(c.In);
            float deep = Depth(i, at, out V3 n) - _spare[i];
            if (deep <= 0) continue;
            V3 arm = at - n * c.Round - b.X;
            float w = b.Light + Weight(b, arm.Cross(n)), push = deep / w;
            float comes = -b.V.Dot(n);
            if (comes > 0.9f) Hear(c.Body, at, comes);
            Nudge(ref b, arm, n * push, 1);
            _pressed[i] = push; _against[i] = n;
            // It does not slide while it is pressed down hard enough.
            V3 slid = b.X + arm - (b.Before + b.QBefore * (b.Q.Inverse() * arm));
            slid -= n * slid.Dot(n);
            float far = slid.Length();
            if (far < 1e-7f) continue;
            V3 s = slid / far;
            float ws = b.Light + Weight(b, arm.Cross(s)), hold = M.Min(far / ws, c.Grips * grip * push);
            Nudge(ref b, arm, -s * hold, 1);
        }

        // He stays near where he was: the rules have him there.
        V3 gone = _b[Pelvis].X - _start; gone.Y = 0;
        float over = gone.Length() - 0.85f;
        if (over > 0) { V3 back = gone.Normalized() * (over * 0.2f); for (int i = 0; i < Gun; i++) _b[i].X -= back; }

        // Nor does his trunk go over the edge of what he stood on.
        foreach ((V3 way, float far) in _edges)
            for (int i = 0; i <= Head; i++)
            {
                float out_ = (_b[i].X - _start).Dot(way) - far;
                if (out_ > 0) _b[i].X -= way * (out_ * 0.3f);
            }

        for (int i = 0; i < Parts; i++)
        {
            ref Body b = ref _b[i];
            b.V = (b.X - b.Before) / h;
            Q4 d = b.Q * b.QBefore.Inverse();
            if (d.W < 0) d = -d;
            b.W = new V3(d.X, d.Y, d.Z) * (2 / h);
        }

        // Nothing bounces.
        for (int k = 0; k < _lows; k++)
        {
            int i = _low[k];
            if (_pressed[i] <= 0) continue;
            ref readonly Touch c = ref _touches[i];
            ref Body b = ref _b[c.Body];
            V3 n = _against[i], arm = b.Q * c.In - n * c.Round;
            float v = (b.V + b.W.Cross(arm)).Dot(n);
            if (v <= 0) continue;
            float p = v / (b.Light + Weight(b, arm.Cross(n)));
            b.V -= n * (p * b.Light); b.W -= b.Eased(arm.Cross(n)) * p;
        }

        // What is slack brakes itself, and more and more as he comes to lie.
        if (_b[Chest].X.Y - _floor[0] < 0.32f * _size && _b[Head].X.Y - _floor[0] < 0.34f * _size && _b[Pelvis].X.Y - _floor[0] < 0.25f * _size || t > 2.0f) _lain += h;
        foreach (Joint j in _joints)
        {
            ref Body a = ref _b[j.A]; ref Body b = ref _b[j.B];
            V3 w = b.W - a.W;
            float fast = w.Length();
            if (fast < 1e-5f) continue;
            V3 n = w / fast;
            float p = M.Min(j.Slack * h * fast * (1 + (j.B is >= ArmL and <= HandR ? 0.5f : 4) * M.SmoothStep(0.1f, 0.8f, _lain)), 0.8f * fast / (Weight(a, n) + Weight(b, n)));
            a.W += a.Eased(n) * p; b.W -= b.Eased(n) * p;
        }

        float quiet = 1 - h * (0.15f + 6 * M.SmoothStep(0.3f, 1.0f, _lain));
        for (int i = 0; i < Parts; i++)
        {
            ref Body b = ref _b[i];
            b.V *= quiet; b.W *= quiet;
        }

        if (Down < 0 && (_b[Pelvis].X.Y + _b[Chest].X.Y) / 2 - _floor[0] < 0.42f * _size) Down = t;
        // Asleep when nothing of him has gone two millimetres in a tenth of a second, twice.
        if (++_ticks % 30 == 0)
        {
            float most = 0;
            for (int i = 0; i < Parts; i++)
            {
                V3 here = _b[i].X, end = here + _b[i].D * 0.2f;
                most = M.Max(most, M.Max(here.DistanceSquaredTo(_still[i * 2]), end.DistanceSquaredTo(_still[i * 2 + 1])));
                (_still[i * 2], _still[i * 2 + 1]) = (here, end);
            }

            _quiet = most < 0.002f * 0.002f ? _quiet + 1 : 0;
        }

        if (carried is null && (t > 0.8f && _quiet >= 2 && (t > 1.9f && (t > 2.6f || !HandUp) || _b[HandL].X.Y - _b[ArmL].X.Y < 0.1f && _b[HandR].X.Y - _b[ArmR].X.Y < 0.1f) || t > (own ? 2.9f : M.Max(4.5f, _let + 1.8f)))) Asleep = true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float Weight(in Body b, V3 turn) => turn.LengthSquared() * b.Across + Sq(b.D.Dot(turn)) * (b.About - b.Across);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float Sq(float x) => x * x;

    /// <summary>What turns <paramref name="b"/> to where <paramref name="a"/> says it should be: twice its vector part is the turn itself while it is small.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static V3 Off(in Q4 a, in Q4 holds, in Q4 b)
    {
        float x = a.W * holds.X + a.X * holds.W + a.Y * holds.Z - a.Z * holds.Y, y = a.W * holds.Y + a.Y * holds.W + a.Z * holds.X - a.X * holds.Z,
            z = a.W * holds.Z + a.Z * holds.W + a.X * holds.Y - a.Y * holds.X, w = a.W * holds.W - a.X * holds.X - a.Y * holds.Y - a.Z * holds.Z;
        float s = w * b.W + x * b.X + y * b.Y + z * b.Z < 0 ? -2 : 2;
        return new V3(x * b.W - w * b.X - y * b.Z + z * b.Y, y * b.W - w * b.Y - z * b.X + x * b.Z, z * b.W - w * b.Z - x * b.Y + y * b.X) * s;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Turn(ref Body b, V3 by)
    {
        b.Q = new Q4(b.Q.X + 0.5f * (by.X * b.Q.W + by.Y * b.Q.Z - by.Z * b.Q.Y), b.Q.Y + 0.5f * (by.Y * b.Q.W + by.Z * b.Q.X - by.X * b.Q.Z),
            b.Q.Z + 0.5f * (by.Z * b.Q.W + by.X * b.Q.Y - by.Y * b.Q.X), b.Q.W - 0.5f * (by.X * b.Q.X + by.Y * b.Q.Y + by.Z * b.Q.Z)).Normalized();
        b.D = b.Q * b.Axis;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Nudge(ref Body b, V3 arm, V3 push, float sign)
    {
        push *= sign;
        b.X += push * b.Light;
        Turn(ref b, b.Eased(arm.Cross(push)));
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void Apart(int ia, V3 a, int ib, V3 b, V3 n, float by, float share)
    {
        ref Body A = ref _b[ia]; ref Body B = ref _b[ib];
        V3 ra = a - A.X, rb = b - B.X;
        float w = A.Light + B.Light + Weight(A, ra.Cross(n)) + Weight(B, rb.Cross(n));
        V3 push = n * (by * share / w);
        Nudge(ref A, ra, push, 1); Nudge(ref B, rb, push, -1);
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void Solve(Joint j, float t, float h)
    {
        ref Body a = ref _b[j.A]; ref Body b = ref _b[j.B];

        // His muscles: they hold him as he was, as well as they still can.
        float left = M.Lerp(1, j.Left, M.SmoothStep(j.Goes, j.Goes + j.Takes, t));
        if (!j.Lies && j.Strong * left > 0.5f)
        {
            Q4 holds = j.Bent != 0 ? j.Holds * new Q4(j.Bends, j.Bent * M.SmoothStep(0, 0.22f, t)) : j.Holds;
            V3 turn = Off(a.Q, holds, b.Q);
            float far = turn.Length();
            if (far > 1e-6f)
            {
                V3 n = turn / far;
                float p = M.Min(far / (Weight(a, n) + Weight(b, n) + 1 / (j.Stiff * left * h * h)), j.Strong * left * h * h);
                Turn(ref a, -a.Eased(n) * p); Turn(ref b, b.Eased(n) * p);
            }
        }

        // A heap that has come to lie holds together of itself: by cloth, straps and weight, up to a point, and past that it gives.
        // Not an arm with its hand in the air: that comes down.
        if (_lain > 0.12f && j.B != Gun && !(t > 0.9f && j.B is >= ArmL and <= HandR && Up(j.B < ArmR ? HandL : HandR)))
        {
            if (!j.Lies) { j.Lies = true; j.Holds = a.Q.Inverse() * b.Q; j.Bent = 0; }
            V3 turn = Off(a.Q, j.Holds, b.Q);
            float far = turn.Length();
            if (far > 1e-6f)
            {
                V3 n = turn / far;
                float most = j.Slack * (j.B is ArmL or ArmR or ForeL or ForeR ? 0.8f : j.B is HandL or HandR or Neck or Head ? 3 : 8) * M.SmoothStep(0.12f, 0.8f, _lain) * h * h, needs = far / (Weight(a, n) + Weight(b, n)), p = M.Min(needs, most);
                Turn(ref a, -a.Eased(n) * p); Turn(ref b, b.Eased(n) * p);
                if (needs > most) j.Holds = j.Holds.Towards(a.Q.Inverse() * b.Q, 1 - most / needs);
            }
        }

        for (int i = 0; i < j.Limits.Length; i++)
        {
            ref readonly Limit l = ref j.Limits[i];
            V3 x = a.Q * l.InA, y = b.Q * l.InB;
            float cos = M.Clamp(x.Dot(y), -1, 1);
            if (cos <= l.Top && cos >= l.Bottom) continue;
            float angle = MathF.Acos(cos), wants = angle < l.Least ? l.Least - angle : angle > l.Most ? l.Most - angle : 0;
            if (wants == 0) continue;
            V3 n = x.Cross(y);
            float s = n.Length();
            if (s < 1e-4f) continue;
            n /= s;
            float p = wants / (Weight(a, n) + Weight(b, n));
            Turn(ref a, -a.Eased(n) * p); Turn(ref b, b.Eased(n) * p);
        }

        V3 ra = a.Q * (j.WasA.IsNothing ? j.InA : j.InA + j.WasA * (1 - M.SmoothStep(0, 0.5f, t))), rb = b.Q * j.InB, gap = b.X + rb - a.X - ra;
        float wide = gap.Length();
        if (wide < 1e-7f) return;
        V3 d = gap / wide;
        float w = a.Light + b.Light + Weight(a, ra.Cross(d)) + Weight(b, rb.Cross(d));
        V3 push = gap / w;
        Nudge(ref a, ra, push, 1); Nudge(ref b, rb, push, -1);
    }

    /// <summary>How deep two parts of him are in each other, and where; the way out for the first.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private float Closest(in Pair p, out V3 onA, out V3 onB, out V3 n)
    {
        V3 a0 = _b[p.A].At(p.A0), a1 = _b[p.A].At(p.A1), b0 = _b[p.B].At(p.B0), b1 = _b[p.B].At(p.B1), u = a1 - a0, v = b1 - b0, r = a0 - b0;
        float a = u.LengthSquared(), e = v.LengthSquared(), f = v.Dot(r), c = u.Dot(r), b = u.Dot(v), denominator = a * e - b * b;
        float s = denominator > 1e-8f ? M.Clamp((b * f - c * e) / denominator, 0, 1) : 0.5f, t = (b * s + f) / e;
        if (t < 0) { t = 0; s = M.Clamp(-c / a, 0, 1); } else if (t > 1) { t = 1; s = M.Clamp((b - c) / a, 0, 1); }
        onA = a0 + u * s; onB = b0 + v * t;
        V3 gap = onA - onB;
        float far = gap.Length();
        n = far < 1e-5f ? V3.Up : gap / far;
        onA -= n * p.RA; onB += n * p.RB;
        return p.RA + p.RB - far;
    }

    // ---- what comes of it ----------------------------------------------------------------------------------------------

    public Quaternion TurnOf(int part) => _b[part].Q;

    /// <summary>Where the bone of a part begins.</summary>
    public Vector3 JointOf(int part) => _b[part].X - _b[part].Q * _middle[part] * _size;

    public Transform3D Weapon => new(new Basis((Quaternion)_b[Gun].Q).Scaled(Vector3.One * _size), _b[Gun].X - _b[Gun].Q * _middle[Gun] * _size);

    /// <summary>Where his shoulder is out of its place in the chest's own frame, left or right: it goes back while he falls.</summary>
    public Vector3 Shoulder(bool right)
    {
        foreach (Joint j in _joints) if (j.B == (right ? ArmR : ArmL)) return (j.InA + j.WasA * (1 - M.SmoothStep(0, 0.5f, Time))) / _size + _middle[Chest] + Rig.Rest[Rig.Chest];
        return Rig.Rest[right ? Rig.UpperArmR : Rig.UpperArmL];
    }

    /// <summary>For checks: the deepest any part of him is in the ground or in something, metres; how far a joint is past its limit, degrees; and how far any two bones have come apart.</summary>
    public (float Deep, float Bent, float Apart, float Reach) Faults()
    {
        Look();
        float deep = 0, bent = 0, apart = 0;
        for (int i = 0; i < _touches.Length; i++) deep = M.Max(deep, Depth(i, _b[_touches[i].Body].At(_touches[i].In), out _) - _spare[i]);
        for (int i = 0; i < _bodyJoints; i++)
        {
            Joint j = _joints[i];
            foreach (Limit l in j.Limits) { float now = (_b[j.A].Q * l.InA).AngleTo(_b[j.B].Q * l.InB); bent = M.Max(bent, M.Max(l.Least - now, now - l.Most)); }
            if (Time > 0.5f) apart = M.Max(apart, _b[j.A].At(j.InA).DistanceTo(_b[j.B].At(j.InB)));
        }

        return (deep, bent * (180 / MathF.PI), apart, ((_b[Pelvis].X - _start) with { Y = 0 }).Length());
    }
}
