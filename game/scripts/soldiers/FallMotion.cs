using System;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>
/// Falls as somebody really fell (<see cref="Recordings.Falls"/>): his knees go and he goes down backwards, he pitches onto his front, or hit from the side his
/// knees fold and he goes down over hip and shoulder. He is turned on the way, so that he comes to lie away from where it came from.
/// </summary>
internal sealed class FallMotion : Motion
{
    private const float MostTurn = 1.6f;

    private readonly Recordings.Fall _fall;
    private readonly WholeBody _now = new();
    private readonly float _turn;
    private readonly bool _mirror, _front, _side;
    private float _skip;
    private readonly float[] _own = new float[10];
    private readonly float _settles;
    private bool _begun, _dropped, _down;

    /// <param name="from">The way to whoever shot him, in his own space.</param>
    /// <param name="man">Any number that is his: how he comes to lie and what gives last.</param>
    public FallMotion(Vector3 from, int variant, float man = 0)
    {
        for (int i = 0; i < _own.Length; i++) _own[i] = Mathf.PosMod(Mathf.Sin(man * 12.9f + i * 78.2f + variant) * 43758.5f, 1) * 2 - 1;
        _settles = 0.6f + 0.2f * _own[9];
        _side = Mathf.Abs(from.X) > 0.68f * new Vector2(from.X, from.Z).Length();
        var to = new Vector3(from.X, 0, from.Z);
        bool side = Mathf.Abs(to.X) > 0.68f * to.Length();
        _front = !side && from.Z > 0.25f;
        // On to a shoulder it has to be the one away from the shot.
        _mirror = side ? from.X > 0 : variant % 2 != 0;
        _fall = Recordings.Falls[side ? 2 : _front ? 1 : 0];
        Vector3 away = _front ? from : -from;
        // Away from it lies behind him, before him if it came from behind, or beside him: the rest is turn.
        float lies = !side ? 0 : _mirror ? -Mathf.Pi / 2 : Mathf.Pi / 2;
        _turn = Mathf.Clamp(Mathf.AngleDifference(lies, Mathf.Atan2(away.X, away.Z)), -MostTurn, MostTurn) + (variant % 3 - 1) * 0.16f;
    }

    /// <summary>On his front he first has to get there: his knees give and he topples.</summary>
    private float Lead => _front ? 0.42f : 0;

    private float Length => Lead + _fall.Seconds - _skip;

    public override void Begin(Soldier s)
    {
        if (_begun) return;
        _begun = true;
        if (_front) return;
        // From one knee he has not so far to go.
        float high = s.PelvisHeight + 0.04f;
        int i = 0;
        while (i < _fall.Pelvis.Length - 8 && _fall.Pelvis[i].Y > high) i++;
        _skip = i * _fall.Every;
    }

    public override bool Step(Soldier s, float dt)
    {
        Time += dt;
        if (!_dropped && Time > 0.16f) { _dropped = true; s.DropGun(); }
        if (!_down && Time > (_front ? Lead + 0.20f : 0.68f - _skip)) { _down = true; s.Say(SoldierCue.Fell); }
        return Time >= Length + _settles + 0.05f;
    }

    public override void Shape(Soldier s, ref Pose p)
    {
        float t = Time;
        if (_front)
        {
            Pose topple = p;
            topple.Aiming = 0; topple.LeftOn = topple.RightOn = 0; topple.LeftOpen = topple.RightOpen = 0.6f;
            topple.Pelvis = new(0, 0.56f, -0.34f); topple.Hip = new(38, 0, 0); topple.Chest = new(58, _mirror ? 14 : -14, 0); topple.Head = new(40, 0, 0);
            topple.Loose = 1; topple.LooseL = new(-0.15f, 0.21f, 0.14f); topple.LooseR = new(0.16f, 0.19f, 0.20f); topple.PointL = topple.PointR = 38; topple.FootL.Y = topple.FootR.Y = 0;
            topple.KneeL = new(-0.25f, -0.4f, -1); topple.KneeR = new(0.25f, -0.4f, -1);
            topple.Right(new(0.34f, -0.30f, -0.26f), new(0.1f, -0.5f, -0.8f), Vector3.Down); topple.Left(new(-0.34f, -0.30f, -0.26f), new(-0.1f, -0.5f, -0.8f), Vector3.Down);
            float k = Mathf.Clamp(t / (Lead + 0.05f), 0, 1);
            p = Pose.Lerp(p, topple, k * k);
        }

        Read(Mathf.Max(0, t - Lead + _skip), Mathf.SmoothStep(0, 0.5f, t) * _turn);
        Lie(t);
        p.Body = _now;
        p.Real = _front ? Mathf.SmoothStep(Lead - 0.16f, Lead + 0.12f, t) : Mathf.SmoothStep(0, 0.17f, t);
        p.LeftOn = Mathf.Min(p.LeftOn, 1 - Mathf.SmoothStep(0.05f, 0.18f, t)); p.RightOn = Mathf.Min(p.RightOn, 1 - Mathf.SmoothStep(0.12f, 0.24f, t));
        p.Aiming *= 1 - Mathf.SmoothStep(0, 0.12f, t); p.Slung = 0;
        p.LeftOpen = Mathf.Max(p.LeftOpen, Mathf.SmoothStep(0.05f, 0.2f, t) * 0.55f); p.RightOpen = Mathf.Max(p.RightOpen, Mathf.SmoothStep(0.12f, 0.3f, t) * 0.55f);
    }

    /// <summary>How an arm may come to lie, degrees out from along his body: the upper arm, and the forearm from there.</summary>
    private static readonly (float Upper, float Fore)[] Arms = { (24, 10), (48, 82), (78, 158), (128, 150), (62, 28) };

    /// <summary>
    /// No two lie alike: an arm beside him or out or over his head, one knee drawn up or both legs straight, the face to one side. And when he is down it is not
    /// over yet: his chest sinks, an arm slides off, his head rolls over and a knee falls open, one after the other.
    /// </summary>
    private void Lie(float t)
    {
        float down = Lead + 0.66f - _skip, lies = Mathf.SmoothStep(down - 0.30f, down + 0.20f, t), q = Mathf.Clamp((t - Length + 0.12f) / _settles, 0, 1);
        _now.Exact = lies;
        if (lies <= 0) return;

        // The breath goes out of him: his chest comes down over the hips, whichever side of it is up.
        Vector3 over = new Basis(_now.Chest).Y.Cross(Vector3.Down);
        if (over.LengthSquared() > 0.05f) _now.Chest = new Quaternion(over.Normalized(), Mathf.DegToRad(2.6f * Mathf.SmoothStep(0, 0.55f, q) * lies)) * _now.Chest;
        // A man is as thick at the shoulder as he is anywhere: whichever is under him keeps him off the ground by that much.
        var chest = new Basis(_now.Chest); var hip = new Basis(_now.Hip);
        float lowest = _now.Pelvis.Y + (chest * (Rig.Shoulders - Rig.Rest[Rig.Pelvis])).Y - Mathf.Abs(chest.X.Y) * 0.2114f, short_ = 0.085f - lowest;
        if (short_ > 0 && chest.Y.Cross(Vector3.Up) is var up && up.LengthSquared() > 0.05f)
        {
            _now.Chest = new Quaternion(up.Normalized(), Mathf.Asin(Mathf.Min(0.5f, short_ / 0.49f)) * lies) * _now.Chest;
            chest = new Basis(_now.Chest);
        }

        Vector3 shoulders = _now.Pelvis + chest * (Rig.Shoulders - Rig.Rest[Rig.Pelvis]);
        Vector3 along = -(chest.Y with { Y = 0 }).Normalized();
        int first = (int)((_own[0] + 1) * 2.499f), second = (first + 1 + (int)((_own[1] + 1) * 1.999f)) % 5;
        for (int s = 0; s < 2; s++)
        {
            float side = s == 0 ? 1 : -1;
            bool goes = (_own[8] > 0) == (s == 0), under = _side && chest.X.Y * side > 0;
            float slips = goes ? Mathf.SmoothStep(0.04f + 0.08f * (_own[7] + 1), 0.7f, q) : 1;

            // On his side both arms are before him, the lower one up by his face.
            Vector3 out_ = _side ? -chest.Z : -side * chest.X;
            out_ = (out_ - along * out_.Dot(along)) with { Y = 0 };
            (float upper, float fore) = _side ? under ? (92, 148) : (58, 84) : Arms[s == 0 ? first : second];
            upper += _own[2 + s] * (_side ? 13 : 9); fore += _own[4 + s] * (_side ? 24 : 14);
            // One of the two gives a last time: what was still up beside him goes over.
            if (goes) { upper -= 9 * (1 - slips); fore -= 26 * (1 - slips); }
            Vector3 joint = shoulders + chest * new Vector3(-side * 0.2114f, 0, 0);
            Vector3 elbow = joint + Flat(upper) * 0.3f, hand;
            elbow = Reach(joint, elbow with { Y = joint.Y - 0.29f }, UpperArm, 0.055f);
            hand = Reach(elbow, (elbow + Flat(fore) * 0.2f) with { Y = 0.045f }, Forearm, 0.045f);
            float laid = lies * (goes ? 0.86f + 0.14f * slips : 1);
            Vector3 round = out_.Normalized() + Vector3.Up * 0.5f, bone = Swing(_now.Elbow[s] - joint, elbow - joint, round, laid), next = Swing(_now.Hand[s] - _now.Elbow[s], hand - elbow, round, laid);
            float upperArm = Mathf.Lerp(joint.DistanceTo(_now.Elbow[s]), UpperArm, lies), forearm = Mathf.Lerp(_now.Elbow[s].DistanceTo(_now.Hand[s]), Forearm, lies);
            _now.Elbow[s] = Reach(joint, joint + bone, upperArm, 0.055f * lies);
            _now.Hand[s] = Reach(_now.Elbow[s], _now.Elbow[s] + next, forearm, 0.045f * lies);

            // Legs: on his side they stay as they fell. Otherwise further apart or closer, and with some one knee is drawn up on the ground.
            Vector3 socket = _now.Pelvis + hip * new Vector3(-side * 0.1125f, 0, 0), shin = _now.Ankle[s] - _now.Knee[s], toe = _now.Toe[s] - _now.Ankle[s], knee = _now.Knee[s], ankle = _now.Ankle[s];
            if (_side)
            {
                // The upper leg lies over the lower one or before it, more bent or less.
                Vector3 legs = -(hip.Y with { Y = 0 }).Normalized(), before = -hip.Z;
                before = ((before - legs * before.Dot(legs)) with { Y = 0 }).Normalized();
                bool below = hip.X.Y * side > 0;
                float thigh = below ? 26 + 20 * _own[6] : 54 + 22 * _own[7], calf = thigh - (below ? 42 + 32 * _own[5] : 62 + 30 * _own[8]);
                Vector3 Leg(float degrees) => legs * Mathf.Cos(Mathf.DegToRad(degrees)) + before * Mathf.Sin(Mathf.DegToRad(degrees));
                float settled = Mathf.SmoothStep(0.1f, 0.8f, q);
                knee = Reach(socket, (socket + Leg(thigh) * 0.4f) with { Y = below ? 0.08f : 0.16f - 0.05f * settled }, Thigh, 0.075f);
                ankle = Reach(knee, (knee + Leg(calf) * 0.42f) with { Y = below ? 0.07f : 0.17f - 0.05f * settled }, Shin, 0.07f);
            }
            else
            {
                Vector3 legs = -(hip.Y with { Y = 0 }).Normalized(), wide = -side * hip.X;
                wide = ((wide - legs * wide.Dot(legs)) with { Y = 0 }).Normalized();
                bool drawn = _own[6] > -0.25f && _own[7] > 0 == (s == 0);
                float open = Mathf.SmoothStep(0.2f, 0.9f, q), thigh = drawn ? 34 + 14 * _own[5] + 7 * open : 10 + 7 * _own[4 + s] + 3 * open, calf = drawn ? thigh - 62 - 16 * _own[4] : thigh - 5 + 6 * _own[2 + s];
                Vector3 Leg(float degrees) => legs * Mathf.Cos(Mathf.DegToRad(degrees)) + wide * Mathf.Sin(Mathf.DegToRad(degrees));
                knee = Reach(socket, (socket + Leg(thigh)) with { Y = drawn ? 0.10f + 0.05f * (1 - open) : 0.085f }, Thigh, 0.075f);
                ankle = Reach(knee, (knee + Leg(calf)) with { Y = 0.075f }, Shin, 0.07f);
            }

            _now.Knee[s] = Reach(socket, _now.Knee[s].Lerp(knee, lies), Thigh, 0.075f * lies);
            _now.Ankle[s] = Reach(_now.Knee[s], _now.Ankle[s].Lerp(ankle, lies), Shin, 0.07f * lies);
            // The foot goes with the shin, and lies over on its edge.
            Vector3 now = (_now.Ankle[s] - _now.Knee[s]).Normalized();
            if (shin.LengthSquared() > 1e-4f && shin.Normalized().Dot(now) > -0.99f) toe = new Quaternion(shin.Normalized(), now) * toe;
            if (!_side) toe = toe.Rotated(now, side * (0.35f + 0.25f * _own[3 - s] + 0.25f * q) * lies * (_front ? -1 : 1));
            toe.Y = Mathf.Max(toe.Y, (0.035f - _now.Ankle[s].Y) * lies);
            _now.Toe[s] = _now.Ankle[s] + toe;

            Vector3 Flat(float degrees) => along * Mathf.Cos(Mathf.DegToRad(degrees)) + out_.Normalized() * Mathf.Sin(Mathf.DegToRad(degrees));
        }

        // And the head goes over last, a little further than it stays.
        float rolls = Mathf.SmoothStep(0.15f, 0.72f, q) + 0.22f * Mathf.Sin(Mathf.Clamp((q - 0.55f) / 0.45f, 0, 1) * Mathf.Pi);
        float face = _side || _front ? 0.35f : 1;
        _now.Head = _now.Head * new Quaternion(Vector3.Up, Mathf.DegToRad((_own[6] * 16 * lies + Mathf.Sign(_own[6] + 0.01f) * (17 + 9 * _own[5]) * rolls) * face));
    }

    private static readonly float UpperArm = Rig.Rest[Rig.HandL - 1].DistanceTo(Rig.Rest[Rig.HandL - 2]), Forearm = Rig.Rest[Rig.HandL].DistanceTo(Rig.Rest[Rig.HandL - 1]) + 0.01f,
        Thigh = Rig.Rest[Rig.ShinL].DistanceTo(Rig.Rest[Rig.ThighL]), Shin = Rig.Rest[Rig.ShinL + 1].DistanceTo(Rig.Rest[Rig.ShinL]);

    /// <summary>From one way to another, and if the two are nearly opposite by way of a third, or it would go round one side now and the other the next moment.</summary>
    private static Vector3 Swing(Vector3 from, Vector3 to, Vector3 by, float share)
    {
        if (from.LengthSquared() < 1e-6f || to.LengthSquared() < 1e-6f) return to;
        Vector3 a = from.Normalized(), b = to.Normalized();
        return a * ((1 - share) * (1 - share)) + by.Normalized() * (2 * share * (1 - share) * (0.5f - 0.5f * a.Dot(b))) + (a + b) * (share * (1 - share)) * (0.5f + 0.5f * a.Dot(b)) + b * (share * share);
    }

    /// <summary>The end of a bone of that length on its way from one joint towards a place, and never lower than <paramref name="floor"/> if it can help it.</summary>
    private static Vector3 Reach(Vector3 from, Vector3 to, float length, float floor)
    {
        Vector3 way = to - from;
        if (way.LengthSquared() < 1e-6f) way = Vector3.Forward;
        Vector3 end = from + way.Normalized() * length;
        if (end.Y >= floor) return end;
        float drop = Mathf.Clamp(from.Y - floor, -0.95f * length, 0.95f * length);
        Vector3 flat = way with { Y = 0 };
        if (flat.LengthSquared() < 1e-6f) flat = Vector3.Forward;
        return from + flat.Normalized() * Mathf.Sqrt(length * length - drop * drop) + Vector3.Down * drop;
    }

    private void Read(float seconds, float turn)
    {
        float x = Mathf.Clamp(seconds / _fall.Every, 0, _fall.Pelvis.Length - 1.001f), f = x - (int)x;
        int i = (int)x;
        var about = new Quaternion(Vector3.Up, turn);
        _now.Pelvis = Place(_fall.Pelvis);
        _now.Hip = Turn(_fall.Hip); _now.Chest = Turn(_fall.Chest); _now.Head = Turn(_fall.Head);
        for (int side = 0; side < 2; side++)
        {
            int of = _mirror ? 1 - side : side;
            _now.Ankle[side] = Place(_fall.Ankles[of]); _now.Toe[side] = Place(_fall.Toes[of]); _now.Knee[side] = Place(_fall.Knees[of]);
            _now.Hand[side] = Place(_fall.Hands[of]); _now.Elbow[side] = Place(_fall.Elbows[of]);
        }

        Vector3 Place(Vector3[] v)
        {
            Vector3 at = v[i].Lerp(v[i + 1], f);
            if (_mirror) at.X = -at.X;
            return about * at;
        }

        Quaternion Turn(Quaternion[] v)
        {
            Quaternion q = v[i].Slerp(v[i + 1], f);
            if (_mirror) q = new Quaternion(q.X, -q.Y, -q.Z, q.W);
            return about * q;
        }
    }
}
