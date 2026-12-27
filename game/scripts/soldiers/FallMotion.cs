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
    private readonly bool _mirror, _front;
    private float _skip;
    private bool _begun, _dropped, _down;

    /// <param name="from">The way to whoever shot him, in his own space.</param>
    public FallMotion(Vector3 from, int variant)
    {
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
        return Time >= Length + 0.05f;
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
        p.Body = _now;
        p.Real = _front ? Mathf.SmoothStep(Lead - 0.16f, Lead + 0.12f, t) : Mathf.SmoothStep(0, 0.17f, t);
        p.LeftOn = Mathf.Min(p.LeftOn, 1 - Mathf.SmoothStep(0.05f, 0.18f, t)); p.RightOn = Mathf.Min(p.RightOn, 1 - Mathf.SmoothStep(0.12f, 0.24f, t));
        p.Aiming *= 1 - Mathf.SmoothStep(0, 0.12f, t); p.Slung = 0;
        p.LeftOpen = Mathf.Max(p.LeftOpen, Mathf.SmoothStep(0.05f, 0.2f, t) * 0.55f); p.RightOpen = Mathf.Max(p.RightOpen, Mathf.SmoothStep(0.12f, 0.3f, t) * 0.55f);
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
