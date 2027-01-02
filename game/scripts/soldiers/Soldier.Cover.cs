using System;
using Godot;

namespace Hexcom.Game.Soldiers;

// Cover: how he keeps himself behind something where he stands, how he comes out of it to shoot and goes back, and what he does there while nothing happens.
// The rules say which side of his hex it is on and how much it covers; where the wall really stands, how high it is and where it ends he feels for himself.
public partial class Soldier
{
    /// <summary>How he makes use of it at one place.</summary>
    private sealed record Hold
    {
        public Cover Of;
        public Vector3 At;
        /// <summary>Out of his own place to the wall, and along it to the end he keeps to.</summary>
        public Vector3 Wall, Along;
        /// <summary>From his place: how far the face of it is, its top, and how far along it ends.</summary>
        public float Face, Top, End = 9;
        /// <summary>How far it goes to his right and to his left as he faces it.</summary>
        public float Right = 9, Left = 9;
        /// <summary>He has an end to look past.</summary>
        public bool Ends;
        public float Yaw;
        public int Way;
        /// <summary>1: the wall is on his left.</summary>
        public float Side;
        /// <summary>He faces it.</summary>
        public bool Faces;
        public bool Low;
        public float Drop, Bend;
        /// <summary>Where his eyes are at home, degrees to his left of where his feet point.</summary>
        public float Looks;
        public Vector3 Aside;
        /// <summary>How much of him is in something there, summed; and the room behind him.</summary>
        public float Within, Room = 9;
        /// <summary>How far he may put his head and shoulders out: less where something else stands before him.</summary>
        public float Glance = 1;
    }

    private Cover? _cover;
    private Hold? _hold;
    private (Vector3 At, Cover Of, SoldierStance Stance, bool Down)? _holdFor;
    private bool _suppressed;

    /// <summary>As <see cref="Barrier"/>, with what he can be behind and is not led off: a shut door. Null: the same.</summary>
    public Func<Vector3, float>? Shelter { get; set; }

    /// <summary>What he has taken cover by, if anything.</summary>
    public Cover? InCover => _cover;

    /// <summary>He makes use of this where he stands, or will when he gets there. Null: he stands as anywhere. Said again it changes nothing.</summary>
    public void TakeCover(Cover? cover)
    {
        if (_cover == cover) return;
        _cover = cover;
        if (cover == null) { _hold = null; _holdFor = null; _restedFor.At = Vector3.Inf; }
    }

    /// <summary>Under fire: he keeps as low as what he has before him lets him.</summary>
    public bool Suppressed
    {
        get => _suppressed;
        set { if (_suppressed == value) return; _suppressed = value; _glance = 0; if (value) _joltSpeed += new Vector3(0, -0.5f, 0); }
    }

    /// <summary>Seconds until he has to be out and on his target, at a speed of one; null: in his own time.</summary>
    public float? ShootsIn { get; set; }
    private float _leanTakes = LeanSeconds;

    /// <summary>His weapon is on the target and he is where he had to go for it.</summary>
    public bool OnTarget => LeanedOut || _target != null && !Leaning && _lean == null && !_gait.Active && _motion == null && _queue.Count == 0 && _pose.Aiming > 0.97f && Mathf.Abs(Mathf.AngleDifference(Yaw, WantsYaw)) < 0.05f;

    /// <summary>He is behind it, and not on his way or out of it to shoot.</summary>
    private bool Behind => _hold != null && _target == null && !_gait.Active && _fallen == null && _motion?.Share == null;

    /// <summary>How far he is down into it already on his last steps, 0 to 1.</summary>
    private float _arrive, _keeps;
    private bool _nears;

    internal float Comes => _arrive;
    internal string Gives => $"off {_off:0.00} guard {_guard:0.00} highs {_highs:0.00}";
    internal string Looking => $"glance {_glances:0.00}";
    internal string Pitches => $"{_feet[0].Pitch:0} {_feet[1].Pitch:0} L {_feet[0].At.X:0.00},{_feet[0].At.Z:0.00} {_feet[0].Time:0.00} R {_feet[1].At.X:0.00},{_feet[1].At.Z:0.00} {_feet[1].Time:0.00} at {GlobalPosition.X:0.00},{GlobalPosition.Z:0.00} pulled {_solver.Pulled:0.00} out {_out:0.00}";

    private bool Arrives => _arrive > 0.72f && _hold != null;

    /// <summary>He is down for it, whatever stance he was told: behind something low, and under fire with nothing before him.</summary>
    private bool GetsDown => _cover is { Kind: CoverKind.Half } || _suppressed && _cover is { Kind: CoverKind.None };

    // ---- the plan --------------------------------------------------------------------------------------------------------

    /// <summary>Worked out again when he, the danger or his stance is another.</summary>
    private void Holds(Vector3 at)
    {
        if (_cover is not { } cover) { _hold = null; return; }
        bool low = GetsDown || Stance == SoldierStance.Crouched;
        var now = (at, cover, low ? SoldierStance.Crouched : SoldierStance.Standing, _suppressed);
        if (_holdFor is { } was && was.Of == cover && was.Stance == now.Item3 && was.Down == _suppressed && was.At.DistanceTo(at) < 0.03f) return;
        _holdFor = now;
        _hold = PlanHold(at, cover, low);
        if (Barrier != null && cover.Kind != CoverKind.None && _hold.Within > 0.03f)
        {
            // Another wall in the way, a corner of the room or a crate behind him: the other way round, or less far along it.
            foreach ((int turns, float along) in Others1)
            {
                Hold other = PlanHold(at, cover, low, turns, along);
                if (other.Within + 0.01f * turns + 0.01f * (1 - along) < _hold.Within) _hold = other;
                if (_hold.Within < 0.02f) break;
            }
        }
        if (_hold.Of.Kind != CoverKind.None) _beside = _hold;
        _keeps = 0;
        _stillFor = null;
    }

    private float Deep(Vector3 at) => (Shelter ?? Barrier)?.Invoke(at) ?? -0.6f;

    /// <summary>From a place the way to the face of something, metres; null if there is none within a step.</summary>
    private float? FaceOf(Vector3 from, Vector3 way, float most = 0.9f)
    {
        float before = 0;
        for (float on = 0; on < most; on += 0.04f)
        {
            if (Deep(from + way * on) > 0)
            {
                float a = before, b = on;
                for (int i = 0; i < 6; i++) { float m = (a + b) / 2; if (Deep(from + way * m) > 0) b = m; else a = m; }
                return b;
            }

            before = on;
        }

        return null;
    }

    private static readonly (int Turns, float Along)[] Others1 = { (0, 0.4f), (0, 0), (1, 1), (1, 0), (2, 1), (2, 0) };

    /// <param name="turns">1: with his other side to it, 2: with his face to it, or his back where it is high.</param>
    /// <param name="far">How much of the way along it to its end he goes.</param>
    private Hold PlanHold(Vector3 at, Cover cover, bool low, int turns = 0, float far = 1)
    {
        using var part = Stalls.Of("soldier.rest");
        float bearing = -Mathf.DegToRad(cover.Bearing);
        Vector3 wall = new Basis(Vector3.Up, bearing) * Vector3.Forward;
        uint chance = (uint)Mathf.Abs((int)(_seed * 977) + Mathf.RoundToInt(at.X * 7) * 31 + Mathf.RoundToInt(at.Z * 7) * 17);
        var hold = new Hold { Of = cover, At = at, Wall = wall, Face = 0.46f, Top = cover.Kind == CoverKind.Half ? 1.0f : 2.5f, Low = low };
        if (cover.Kind == CoverKind.None) return hold with { Yaw = bearing, Way = (int)(chance % 3) };

        // Where it stands: the nearest face the way he was told, or a little to either side of that.
        float high = cover.Kind == CoverKind.Half ? 0.35f : 1.0f;
        Vector3 chest = at + Vector3.Up * high;
        float touch = 0;
        bool found = false;
        if (Barrier != null)
        {
            float best = 9;
            for (int i = 0; i < 7; i++)
            {
                float turn = (i + 1) / 2 * (i % 2 == 0 ? 1 : -1) * 0.17f;
                Vector3 way = wall.Rotated(Vector3.Up, turn);
                if (FaceOf(chest, way) is not { } face) continue;
                // Square to it: two feelers beside each other.
                Vector3 beside = way.Cross(Vector3.Up) * 0.10f;
                Vector3 square = way;
                float? r = FaceOf(chest + beside, way), l = FaceOf(chest - beside, way);
                // Near its end only one of them meets it.
                if (r is { } r0 && Mathf.Abs(r0 - face) > 0.12f) r = null;
                if (l is { } l0 && Mathf.Abs(l0 - face) > 0.12f) l = null;
                if (r != null || l != null) square = way.Rotated(Vector3.Up, Mathf.Atan2((r ?? face) - (l ?? face), r != null && l != null ? 0.20f : 0.10f));
                float straight = face * Mathf.Max(0.3f, way.Dot(square)), bad = straight + Mathf.Abs(turn) * 0.35f;
                if (bad >= best) continue;
                best = bad; found = true; hold.Wall = square; hold.Face = face * way.Dot(square); touch = (way * face).Dot(square.Cross(Vector3.Up));
            }

            wall = hold.Wall;
            float up = high;
            Vector3 within = at + wall * (hold.Face + 0.03f) + wall.Cross(Vector3.Up) * touch;
            while (up < 2.6f && Deep(within + Vector3.Up * up) > -0.005f) up += 0.03f;
            float under = up - 0.03f;
            for (int i = 0; i < 5; i++) { float m = (under + up) / 2; if (Deep(within + Vector3.Up * m) > -0.002f) under = m; else up = m; }
            hold.Top = up;
        }

        // Where it ends, to his right and to his left as he faces it.
        Vector3 right = wall.Cross(Vector3.Up);
        float rightEnd = EndOf(right), leftEnd = EndOf(-right);
        float EndOf(Vector3 way)
        {
            if (Barrier != null && !found) return 9;
            if (Barrier == null) return cover.Corner == (way == right ? Corner.Right : Corner.Left) ? 0.45f : 9;
            // From where he would touch it on: thin as it may be and a little askew, somewhere in the first hand's breadth there is something of it.
            for (float on = way == right ? touch : -touch; on < 1.25f; on += 0.04f)
            {
                bool there = false;
                for (float into = -0.03f; into < 0.14f && !there; into += 0.03f) there = Deep(at + wall * (hold.Face + into) + way * on + Vector3.Up * high) > 0;
                if (!there) return on;
            }

            return 9;
        }

        Corner corner = cover.Corner != Corner.None ? cover.Corner : rightEnd >= 9 && leftEnd >= 9 ? Corner.None : rightEnd <= leftEnd ? Corner.Right : Corner.Left;
        bool toRight = (corner != Corner.None ? corner == Corner.Right : chance % 2 == 0) ^ turns == 1;
        hold.Side = toRight ? 1 : -1; hold.Along = toRight ? right : -right; hold.End = toRight ? rightEnd : leftEnd; hold.Ends = hold.End < 9; hold.Right = rightEnd; hold.Left = leftEnd;
        float along = Route.Heading(hold.Along);
        hold.Way = (int)(chance / 8 % 4);
        float quarter;
        if (cover.Kind == CoverKind.Half)
        {
            hold.Faces = (hold.Way is 0 or 1 or 3 || turns == 2) && hold.Top is > 0.62f and < 1.4f;
            quarter = hold.Way == 2 ? 24 : 38;
        }
        // His shoulder to it, or the blade of it; with nothing to look past, his back.
        else quarter = turns == 2 ? 66 : hold.Ends ? hold.Way switch { 0 => 12, 1 => 24, 2 => 36, _ => 18 } : 66;
        hold.Yaw = hold.Faces ? Route.Heading(wall) + Mathf.DegToRad(hold.Way == 1 ? -14 : 8) : along - hold.Side * Mathf.DegToRad(quarter);
        hold.Looks = hold.Faces ? 0 : cover.Kind == CoverKind.Half ? hold.Side * (quarter + 62) : hold.Side * (quarter + (hold.Ends ? 14 : -8));

        // Down behind something low his eyes come just over it, and under it while he is kept down.
        var facing = new Basis(Vector3.Up, hold.Yaw);
        float size = Scale.X;
        for (int turn = 0; turn < (low ? 5 : 1); turn++)
        {
            Pose p = Held(hold);
            Feel(p, out Vector3 eye);
            if (cover.Kind != CoverKind.Half) break;
            float wants = Mathf.Clamp((_suppressed ? hold.Top - 0.17f : hold.Top + (hold.Faces ? 0.055f : 0.03f)) / size, 0.72f, 1.62f), off = wants - eye.Y;
            if (Mathf.Abs(off) < 0.01f) break;
            // First from the hips; what they cannot give, he bends for.
            float was = hold.Drop;
            hold.Drop = Mathf.Clamp(hold.Drop + off, -0.10f, 0.42f);
            hold.Bend = Mathf.Clamp(hold.Bend - (off - (hold.Drop - was)) * 95, -12, 46);
        }

        // To it until the first part of him touches, and along it so far that nothing of him is seen past the end.
        Pose stands = Held(hold);
        (float to, float on) = Feel(stands, out _);
        float reach = Mathf.Clamp(hold.Face - (to + 0.006f) * size, -0.42f, 0.36f), by = 0;
        if (hold.Ends) by = Mathf.Clamp(hold.End - 0.05f - on * size, -0.45f, 0.38f);
        if (hold.Ends && cover.Kind == CoverKind.Half && by > 0) by = 0;
        hold.Aside = (wall * reach + hold.Along * (by * far)).LimitLength(0.55f);
        Vector3 before = hold.Aside;
        if (Barrier is { } barrier)
        {
            // What stands there is not always as straight as it felt: off it by what is still in it.
            for (int turn = 0; turn < 3; turn++)
            {
                (float deep, float sum) = Sunk(hold.Aside);
                if (turn > 0 && sum >= hold.Within) { hold.Aside = before; break; }
                hold.Within = sum; before = hold.Aside;
                if (deep < 0.01f || turn == 2) break;
                hold.Aside = (hold.Aside - wall * (deep + 0.01f)).LimitLength(0.55f);
            }

            // And a look past the end only so far as nothing is before him there.
            for (; hold.Glance > 0.3f; hold.Glance -= 0.3f)
            {
                Pose looks = Held(hold);
                Glances(ref looks, hold, hold.Glance);
                Feel(looks, out _);
                if (Sunk(hold.Aside).Sum < hold.Within + 0.02f) break;
            }

            if (hold.Glance <= 0.3f) hold.Glance = 0;

            (float Deep, float Sum) Sunk(Vector3 aside)
            {
                var frame = new Transform3D(facing.Scaled(Scale), at + aside);
                float deep = 0, sum = 0;
                for (int i = 0; i < Rig.Count; i++) In(frame * _trial.Joints[i], Thick(i) * 0.5f);
                for (int i = 0; i <= 12; i++) In(frame * (_trial.Gun * (_weapon.Butt with { Y = _weapon.Muzzle.Y }).Lerp(_weapon.Muzzle, i / 12f)), 0.03f);
                return (deep, sum);

                void In(Vector3 part, float thick)
                {
                    float into = barrier(part) + thick;
                    if (into <= 0) return;
                    sum += into; deep = Mathf.Max(deep, into);
                }
            }
        }

        // How far he may give way before he is in what is behind him.
        hold.Room = (FaceOf(at + Vector3.Up * 0.5f, -wall, 0.8f) ?? 9) - 0.26f;
        return hold;

        (float To, float On) Feel(in Pose p, out Vector3 eye)
        {
            _trial.Solve(p, new FootState { Ball = p.FootL with { Y = 0 }, Yaw = p.FootL.Y, Pitch = p.HeelL, Flat = 1 }, new FootState { Ball = p.FootR with { Y = 0 }, Yaw = p.FootR.Y, Pitch = p.HeelR, Flat = 1 }, _weapon, Vector3.Forward, Vector3.Zero);
            eye = _trial.Joints[Rig.Head] + _trial.Turns[Rig.Head] * PoseSolver.Eye;
            Vector3 inWall = facing.Inverse() * wall, inAlong = facing.Inverse() * hold.Along;
            float most = -9, far = -9, top = hold.Top / size;
            for (int i = 0; i < Rig.Count; i++)
            {
                Part(_trial.Joints[i], Thick(i));
            }

            for (int i = 0; i <= 6; i++) Part(_trial.Gun * (_weapon.Butt with { Y = _weapon.Muzzle.Y }).Lerp(_weapon.Muzzle, i / 6f), 0.045f);
            Transform3D back = _trial.ChestFrame;
            for (int i = -1; i <= 1; i += 2) { Part(back * new Vector3(0.14f * i, -0.10f, _solver.Behind - 0.02f), 0.01f); Part(back * new Vector3(0.13f * i, -0.38f, _solver.Behind - 0.04f), 0.01f); }
            return (most, far);

            void Part(Vector3 at, float thick)
            {
                far = Mathf.Max(far, at.Dot(inAlong) + thick);
                if (at.Y - thick * 0.7f < top) most = Mathf.Max(most, at.Dot(inWall) + thick);
            }
        }
    }

    /// <summary>About how thick he is there with what he has on, from the joint.</summary>
    private static float Thick(int bone) => bone switch
    {
        Rig.Pelvis or Rig.Spine => 0.155f, Rig.Chest => 0.165f, Rig.Neck => 0.08f, Rig.Head => 0.125f,
        Rig.UpperArmL or Rig.UpperArmR => 0.085f, Rig.LowerArmL or Rig.LowerArmR => 0.06f, Rig.HandL or Rig.HandR or Rig.FingersL or Rig.FingersR => 0.045f,
        Rig.ThighL or Rig.ThighR => 0.11f, Rig.ShinL or Rig.ShinR => 0.075f, Rig.FootL or Rig.FootR => 0.055f, _ => 0.045f,
    };

    // ---- how he holds himself ----------------------------------------------------------------------------------------------

    /// <summary>His posture in it, before breath, glances and hands on the wall.</summary>
    private Pose Held(Hold hold)
    {
        SoldierMood mood = Carriage == SoldierMood.Relaxed ? SoldierMood.Wary : Carriage;
        float own = Mathf.Sin(_seed * 7.1f), other = Mathf.Sin(_seed * 13.7f + 1), m = hold.Side;
        Pose p;
        if (hold.Of.Kind == CoverKind.None)
        {
            // Nothing before him: small, on both feet, and ready to be off.
            if (hold.Low)
            {
                p = Postures.Crouched(SoldierMood.Combat, _weapon);
                if (_suppressed) { p.Pelvis.Y -= 0.06f; p.Hip.X += 9; p.Chest.X += 17; p.Head.X += 12; p.Shoulder(_weapon, 3, -14); }
                return p;
            }
            p = Postures.Standing(SoldierMood.Combat, _weapon);
            float deep = 0.095f + 0.02f * own;
            p.Pelvis += new Vector3(0, -deep, 0.02f);
            p.Hip.X += 7; p.Chest.X += 9 + 2 * other; p.Head.X += 2;
            p.Shoulder(_weapon, 3 + 3 * other, -20 + 5 * own);
            p.RightElbow = new(0.34f, -1, 0.16f); p.LeftElbow = new(-0.16f, -1, 0.03f);
            p.FootL = new(-0.185f, 5, -0.37f); p.FootR = new(0.205f, -34, 0.16f); p.HeelR = 10;
            if (hold.Way == 1) { p.FootL = new(-0.215f, 22, 0.07f); p.FootR = new(0.185f, -8, -0.35f); p.HeelR = 0; p.HeelL = 8; p.Hip.Y += 24; p.Chest.Y += 10; p.Shoulder(_weapon, 4, -19 + 5 * own); }
            return p;
        }

        if (!hold.Low)
        {
            p = Postures.Standing(SoldierMood.Alert, _weapon);
            bool back = !hold.Ends;
            // His knees are bent and his weight is on the boot behind: nobody who is shot at stands to attention.
            p.Pelvis = new(back ? 0 : 0.012f * m, (back ? 0.935f : 0.908f) - 0.014f * own, back ? -0.045f : 0.015f);
            p.Hip = new(back ? -1 : 7, 0, -m * (back ? 0 : 3)); p.Chest = new(back ? 1 : 10 + 2 * other, 0, -m * (back ? 1 : 5)); p.Head = new(3, hold.Looks, 0);
            // The boot away from the wall is the one behind: on that he stands, and from it he goes out.
            p.FootL = new(-0.150f, 7, m > 0 ? -0.34f : 0.10f); p.FootR = new(0.160f, -14, m > 0 ? 0.12f : -0.32f);
            if (back) { p.FootL = new(-0.165f, 12, -0.22f); p.FootR = new(0.165f, -14, -0.17f); }
            if (_suppressed) { p.Pelvis.Y -= 0.035f; p.Chest.X += 7; p.Head.X += 10; }
            Carries(ref p, hold.Way == 2);
            return p;
        }

        p = Postures.Crouched(SoldierMood.Wary, _weapon);
        p.Pelvis = new(0.01f, 0.465f, 0.03f);
        p.FootL = new(-0.150f, 6, -0.38f); p.FootR = new(0.155f, -14, 0.29f); p.HeelL = 0; p.HeelR = 62; p.Tense = 1;
        p.KneeL = new(-0.14f, 0.45f, -1); p.KneeR = new(0.28f, -0.75f, -0.9f);
        if (hold.Faces)
        {
            // Close up to it: the front boot nearly at its foot, and his weight over that.
            p.FootL.Z = -0.30f; p.FootR.Z = 0.35f;
            p.Hip = new(14, -6, 3 * own); p.Chest = new(25 + 3 * other, -9, 4 * own); p.Head = new(3, 0, 0);
            if (hold.Way == 1) { SwapLegs(ref p); p.Hip.Y = 10; }
        }
        else
        {
            // The knee on the wall's side is down.
            if (m > 0) SwapLegs(ref p);
            p.Hip = new(6, 0, -m * 3); p.Chest = new(13 + 3 * other, 0, -m * 5); p.Head = new(4, hold.Looks, 0);
            if (hold.Of.Kind == CoverKind.Half) { p.Hip.Y = m * 6; p.Chest.Y = m * 14; }
        }

        // Higher than a thigh is long he is off that knee.
        p.Kneel(p.Pelvis.Y); p.Pelvis.Y += hold.Drop;
        if (hold.Drop < 0.03f) p.Kneel(p.Pelvis.Y); else { float off = 1 - Mathf.Clamp((hold.Drop - 0.03f) / 0.05f, 0, 1); p.DownL *= off; p.DownR *= off; }
        p.Pelvis.Z -= 0.03f * Mathf.Clamp(hold.Drop / 0.2f, 0, 1);
        p.Hip.X += hold.Bend * 0.5f; p.Chest.X += hold.Bend;
        // Too high to kneel: both knees bent, the hind one off the ground.
        float up = Mathf.Clamp(hold.Drop / 0.16f, 0, 1);
        if (up > 0) { p.KneeR = p.KneeR.Lerp(new(0.20f, 0, -1), up); p.KneeL = p.KneeL.Lerp(new(-0.20f, 0, -1), up); p.HeelL *= 1 - 0.55f * up; p.HeelR *= 1 - 0.55f * up; }
        Carries(ref p, !hold.Faces && (hold.Of.Kind == CoverKind.Half || hold.Way == 2));
        return p;

        void Carries(ref Pose q, bool low)
        {
            if (low) HoldLow(ref q); else q.Hold(new(0.085f + 0.01f * own, -0.235f, -0.205f), 16, 66 + 5 * other, 0);
            q.RightElbow = new(0.24f, -1, 0.18f); q.LeftElbow = new(-0.20f, -1, 0.10f);
        }
    }

    // ---- what goes on there ------------------------------------------------------------------------------------------------

    private float _glance, _glances, _glanceSpeed, _glanceNext = 2;
    private float _behindIt;
    /// <summary>What he was behind when he put his head out: with that he takes it in again.</summary>
    private Hold? _looksPast;

    /// <summary>Laid over how he keeps himself: a look past the end or over the top now and then.</summary>
    private void CoverLife(ref Pose p, float life)
    {
        bool now = Behind && _lean == null && _motion == null;
        _keeps = now ? _keeps + life : 0;
        _behindIt = Mathf.MoveToward(_behindIt, now ? 1 : 0, life / (now ? 0.35f : 0.18f));
        if (_hold is not { } hold) { _glances = _glanceSpeed = _glance = 0; return; }
        if ((_glanceNext -= life) <= 0)
        {
            // A look is short and the time between two is long, and both are never the same.
            bool out_ = _glance <= 0 && now && !_suppressed && _shies < 0.05f && hold.Of.Kind != CoverKind.None && (hold.Ends || hold.Of.Kind == CoverKind.Half);
            if (out_) _looksPast = hold;
            _glance = out_ ? _luck.RandfRange(0.65f, 1) * hold.Glance : 0;
            _glanceNext = out_ ? _luck.RandfRange(0.7f, 1.9f) : _luck.RandfRange(3.5f, 13);
            if (out_) _watching?.Look(hold.Faces ? _luck.RandfRange(-25, 25) : 0, _glanceNext + 0.2f);
        }

        float to = now && !_suppressed ? _glance : 0;
        _glanceSpeed += ((to - _glances) * 62 - _glanceSpeed * 14.5f) * life; _glances += _glanceSpeed * life;
        float g = _glances * (1 - 0.6f * (1 - _behindIt));
        if (_looksPast != hold) _glance = 0;
        if (_looksPast is { } looks) Glances(ref p, looks, g);
    }

    private static void Glances(ref Pose p, Hold hold, float g)
    {
        float m = hold.Side;
        CoverKind past = hold.Of.Kind;
        if (past == CoverKind.Full && Mathf.Abs(g) > 0.001f)
        {
            // From the hips, over the boot that is nearer the end: shoulder and head past it, the weapon stays in.
            p.Hip += new Vector3(7, 0, 0) * g; p.Chest += new Vector3(17, m * 8, m * 2) * g; p.Head += new Vector3(-9, m * 42, m * 5) * g;
            p.Pelvis += new Vector3(0, -0.02f, -0.085f) * g;
        }
        else if (past == CoverKind.Half && Mathf.Abs(g) > 0.001f)
        {
            p.Pelvis += new Vector3(0, 0.085f, -0.015f) * g; p.Chest.X -= 3 * g; p.Head.X += 2 * g;
        }
    }

    /// <summary>Where he is drawn and the way he is turned in it.</summary>
    private void KeepBehind()
    {
        // Turning to something or throwing he turns where that wants him; loading or on the radio he stays as he is.
        if (_hold is not { } hold || !Behind || _motion is not (null or Clip or WaitMotion)) return;
        WantsYaw = hold.Yaw;
    }

    // ---- nothing of him in it ------------------------------------------------------------------------------------------------

    /// <summary>What he is behind, or was just now: turning away from it and leaving it he is still beside it.</summary>
    private Hold? _beside;
    private float _off, _offSpeed;

    /// <summary>With something at his shoulder he turns the way that keeps his front clear of it, and not before his weapon is in against him.</summary>
    private (float Off, float Most) TurnsClear(float off, float most)
    {
        if (_beside is not { } wall || _gait.Active || Flat(GlobalPosition - wall.At) > 0.9f || Mathf.Abs(off) < 0.35f) return (off, most);
        float to = Mathf.AngleDifference(Yaw, Route.Heading(wall.Wall));
        // The wall lies between the way he faces and the way he will, and the other way round is open.
        if (_target == null && !wall.Faces && Mathf.Abs(off) > 1.9f && to * off > 0 && Mathf.Abs(to) > 0.5f && Mathf.Abs(to) < Mathf.Abs(off) - 0.5f) off -= Mathf.Sign(off) * Mathf.Tau;
        return (off, _target != null ? most : most * Mathf.Lerp(0.2f, 1, _guard));
    }

    /// <summary>
    /// Whatever he does beside it, he is drawn so far off it that no part of him or of his weapon is in it: reckoned from where he is and from where he will be in a
    /// moment, so that he has given way before he would have touched.
    /// </summary>
    private void KeepsOff(in Pose p, Vector3 aim, float dt)
    {
        if (_beside is { } gone && (Flat(GlobalPosition - gone.At) > 2.3f || _fallen != null || _motion?.Share != null)) _beside = null;
        float need = 0;
        if (_beside is { } wall && _fallen == null && !Seated)
        {
            bool still = Behind && _hold!.Of.Kind != CoverKind.None && !_gait.Active && _lean == null && _keeps > 1.2f && Mathf.Abs(_turnSpeed) < 0.01f && _shies < 0.01f && _ached > 1.5f && Mathf.Abs(_glances) < 0.01f && _motion == null;
            if (!still)
            {
                Vector3 right = wall.Wall.Cross(Vector3.Up), here = GlobalPosition + wall.Wall * _off;
                need = Into(_solver, here, Yaw);
                if (Mathf.Abs(_turnSpeed) > 0.3f) need = Mathf.Max(need, Mathf.Max(Into(_solver, here, Yaw + _turnSpeed * 0.08f), Into(_solver, here, Yaw + _turnSpeed * 0.16f)));
                if (_gait.Active) need = Mathf.Max(need, Into(_solver, here + _drivenDir * Mathf.Min(_going * 0.14f, _behind), Yaw + _turnSpeed * 0.1f));

                float Into(PoseSolver s, Vector3 ground, float yaw)
                {
                    var at = new Transform3D(new Basis(Vector3.Up, yaw).Scaled(Scale), ground - wall.At);
                    // Coming down behind it again he is lower in a moment.
                    float most = 0, sinks = _lean != null && _target == null && wall.Of.Kind == CoverKind.Half ? 0.07f : 0;
                    for (int i = 0; i < Rig.Count; i++) Part(at * s.Joints[i], Thick(i));
                    for (int i = 0; i <= 6; i++) Part(at * (s.Gun * (_weapon.Butt with { Y = _weapon.Muzzle.Y }).Lerp(_weapon.Muzzle, i / 6f)), 0.045f);
                    Part(at * s.Joints[Rig.LowerArmL].Lerp(s.Joints[Rig.HandL], 0.5f), 0.05f); Part(at * s.Joints[Rig.LowerArmR].Lerp(s.Joints[Rig.HandR], 0.5f), 0.05f);
                    return most;

                    void Part(Vector3 part, float thick)
                    {
                        float deep = part.Dot(wall.Wall) + thick * Scale.X - wall.Face, along = part.Dot(right);
                        if (deep > most && part.Y - thick * 0.7f - sinks < wall.Top && along < wall.Right && along > -wall.Left && Deep(part + wall.At - new Vector3(0, sinks, 0)) > -thick) most = deep;
                    }
                }
            }
        }

        need = Mathf.Min(need, 0.34f);
        if (_beside is { } before) need = Mathf.Min(need, Mathf.Max(0, before.Room + _aside.Dot(before.Wall)));
        float stiff = need > _off ? 17 : 6;
        _offSpeed += ((need - _off) * stiff * stiff - _offSpeed * 2 * stiff) * dt;
        _off += _offSpeed * dt;
        if (Mathf.Abs(_off) < 1e-4f && Mathf.Abs(_offSpeed) < 1e-3f) _off = _offSpeed = 0;
        _offBy = _beside is { } b ? b.Wall * -_off : _offBy.MoveToward(Vector3.Zero, dt * 0.5f);
        if (_beside == null) _off = _offSpeed = 0;
    }

    private Vector3 _offBy;

    // ---- out of it and back --------------------------------------------------------------------------------------------------

    /// <summary>Where his eye has to go to have the target before him: past an end of what is high, over the top of what is low. Null: he has it from where he is.</summary>
    private Vector3? WayOut(Vector3 target)
    {
        if (_cover == null) return null;
        Holds(Post);
        if (_hold is not { } hold || hold.Of.Kind == CoverKind.None) return null;
        Vector3 to = ((target - Post) with { Y = 0 }).Normalized();
        if (to.Dot(hold.Wall) < 0.12f) return null;
        if (hold.Of.Kind == CoverKind.Half)
        {
            float size = Scale.X, up = Mathf.Max(1.10f * size, hold.Top + 0.10f);
            return Post + hold.Aside + to * 0.12f - hold.Wall * 0.06f + Vector3.Up * up;
        }

        Vector3? best = null; float least = 9;
        foreach (float side in stackalloc[] { 1f, -1f })
        {
            Vector3 way = hold.Along * side;
            float end = side > 0 ? hold.End : 9;
            if (side < 0) for (float on = 0; on < 1.25f; on += 0.03f) if (Deep(Post + hold.Wall * (hold.Face + 0.05f) + way * on + Vector3.Up) < 0) { end = on; break; }
            if (end >= 9) continue;
            Vector3 eye = Post + way * (end + 0.20f) + hold.Wall * (hold.Face - 0.20f) + Vector3.Up * ((Stance == SoldierStance.Crouched ? 1.10f : 1.65f) * Scale.X);
            // Aiming back past the edge he has to be further out, or his barrel lies against it.
            for (int further = 0; further < 4 && Grazes(eye); further++) eye += way * 0.07f;
            float bad = side > 0 ? 0 : 0.5f + Mathf.Max(0, end - hold.End) * 0.5f;
            Vector3 line = (target - eye).Normalized();
            for (float on = 0.1f; on < 2.2f; on += 0.1f) if (Deep(eye + line * on) > -0.04f) { bad += 2; break; }
            if (bad < least) (best, least) = (eye, bad);
        }

        return best;

        bool Grazes(Vector3 eye)
        {
            Vector3 line = (target - eye).Normalized();
            for (float on = 0; on < 1.1f; on += 0.08f) if (Deep(eye + line * on) > -0.09f) return true;
            return false;
        }
    }

    /// <summary>For checks.</summary>
    internal string HowHeHolds => _hold is not { } h ? "no hold" : $"{h.Of.Kind} face {h.Face:0.00} top {h.Top:0.00} end {h.End:0.00} way {h.Way} side {h.Side:0} faces {h.Faces} in {h.Within:0.00} room {h.Room:0.00} drop {h.Drop:0.00} bend {h.Bend:0} aside {h.Aside.X:0.00},{h.Aside.Z:0.00} turned {Mathf.RadToDeg(Mathf.AngleDifference(h.Yaw, Rotation.Y)):0} yaw {Mathf.RadToDeg(h.Yaw):0} wall {Mathf.RadToDeg(Route.Heading(h.Wall)):0} of {h.Of.Bearing:0} {Looking} berth {Berth.X:0.00},{Berth.Z:0.00} eye {EyePosition.Y - GlobalPosition.Y:0.00}";
}
