using System;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>What is his alone in the way he walks.</summary>
public readonly record struct Manner(int Seed, float Reach, float Sway, float Lean);

/// <summary>
/// His legs and what his body does with them, from recorded strides (<see cref="Recordings"/>), driven by the ground he covers and not by a clock: a boot
/// is put down ahead, stays there while he passes over it, and is lifted. At any speed of playback nothing slides.
/// </summary>
/// <remarks>
/// The gait belongs to the speed he is seen at, not to the one the rules give him: played at double speed a walk is a jog, with a jog's long strides and
/// its moment in the air, and not a walk with the legs whirring.
/// </remarks>
public sealed class Gait
{
    /// <summary>Where he will be a given distance further on, and his heading there (radians).</summary>
    public delegate (Vector3 At, float Heading) Ahead(float distance);

    private const int Walk = 0, Jog = 1, Run = 2, Low = 3, Limp = 4, Kinds = 5;

    private struct Side
    {
        public int Next;
        public bool Up, Ends;
        public Vector3 From;
        public float FromYaw, FromPitch, LiftedAt, LandedPitch, Over;
        public Vector3? To;
        public Vector3 Off;
        public float Share, Rate;
    }

    private readonly Feet _feet;
    private readonly Side[] _sides = new Side[2];
    private readonly float[] _share = new float[Kinds];
    private readonly int[] _now = new int[Kinds], _was = new int[Kinds];
    private Manner _manner = new(1, 1, 1, 0);
    private int _first, _stride;
    private float _brief = 1, _early;
    private uint _luck = 1;
    private Recordings.Piece? _start;

    public Gait(Feet feet) => _feet = feet;

    /// <summary>Walking, from the first ground covered until <see cref="Stop"/>.</summary>
    public bool Active { get; private set; }

    /// <summary>How much of it is a sprint: he lifts his boots higher and takes a little shorter steps for his speed, with what he carries.</summary>
    public float Sprint { get; set; }

    /// <summary>He is walked by hand: at his speed within a tenth of a second.</summary>
    public bool Led { get; set; }

    /// <summary>The boot that went first.</summary>
    public int First => _first;

    /// <summary>Counts steps: whole numbers are the moments he stands over a boot.</summary>
    public float Phase { get; private set; }

    /// <summary>Metres from one step to the next just now.</summary>
    public float Step { get; private set; } = 0.7f;

    /// <summary>The boot that came down last.</summary>
    public int Last { get; private set; }

    /// <summary>How much of it is jogging or running, 0 to 1.</summary>
    public float Running => _share[Jog] + _share[Run];

    /// <summary>For checks: whose strides he walks in.</summary>
    public string Whose => Recordings.Strides[Walk][_now[Walk]].From;

    public void Be(Manner manner)
    {
        _manner = manner; _luck = (uint)(manner.Seed * 2654435761L + 12345) | 1;
        for (int k = 0; k < Kinds; k++) _now[k] = _was[k] = Pick(k);
    }

    /// <summary>How badly he is hurt in a leg, 0 to 1, and which: 0 left, 1 right.</summary>
    public float Hurt { get; private set; }
    public int BadLeg { get; private set; }

    public void Limps(float hurt, int leg)
    {
        Hurt = hurt; BadLeg = leg;
        _now[Limp] = _was[Limp] = Pick(Limp);
    }

    /// <summary>Another stride of a kind; of a limp only one with his own bad leg.</summary>
    private int Pick(int kind) => kind == Limp ? Any(Recordings.Strides[kind].Length / 2) * 2 + BadLeg : Any(Recordings.Strides[kind].Length);

    private int Any(int of)
    {
        _luck ^= _luck << 13; _luck ^= _luck >> 17; _luck ^= _luck << 5;
        return (int)(_luck % (uint)of);
    }

    // ---- not the way he faces ----

    private bool _backs;
    private float _back, _aside, _by;
    private int _leads;

    /// <summary>How far his feet, and with them some of his hips, are turned from where he faces, radians to the left.</summary>
    public float Turned0 { get; private set; }

    /// <summary>
    /// He goes another way than he faces: this far to the left of it, radians. A little aside and his feet go along; further, his hips open to it and his chest does
    /// not; beyond that he goes backwards, the same strides the other way round.
    /// </summary>
    /// <returns>What to turn his feet by from the way he goes.</returns>
    public float Goes(float left)
    {
        float off = Mathf.RadToDeg(Mathf.Abs(left)), sign = left < 0 ? -1 : 1;
        if (!Active) _backs = off > 105;
        else if (off > 118) _backs = true;
        else if (off < 92) _backs = false;
        float feet = _backs ? -Bent(180 - off, 18, 0.45f) : Bent(off, 40, 0.42f);
        _aside = Mathf.SmoothStep(40, 75, off) * (1 - Mathf.SmoothStep(125, 160, off));
        Turned0 = Mathf.DegToRad(feet) * sign * Mathf.SmoothStep(28, 60, off);
        _leads = left > 0 ? 0 : 1;
        return _by = Mathf.DegToRad(feet) * sign - left;

        static float Bent(float x, float free, float then) => x < free ? x : free + (x - free) * then;
    }

    private Vector3 _planned;
    private BodyShift _left;
    private float _leaves;

    /// <summary>
    /// He goes another way from one moment to the next. The boots that stand stay where they are; what changes is where in his stride he is: one that was behind him
    /// may be before him now. Counted on as if nothing had happened, he went off and left a boot standing half a metre away.
    /// </summary>
    public void Turns(Vector3 at, Vector3 dir)
    {
        if (!Active || dir.LengthSquared() < 0.5f) return;
        if (_planned == Vector3.Zero || Phase < 0.02f) { _planned = dir; return; }
        float off = _planned.AngleTo(dir);
        bool about = _backs != _back > 0.5f && off > 1;
        if (off < Mathf.DegToRad(38)) { _planned = _planned.Slerp(dir, 0.12f).Normalized(); return; }
        _planned = dir;
        BodyShift before = Body();
        if (about) _back = _backs ? 1 : 0;
        float l = Along(0), r = Along(1);
        ref Side left = ref _sides[0]; ref Side right = ref _sides[1];
        if (!left.Up && !right.Up)
        {
            // Both stand: whichever is further on now counts as the later one.
            int fore = l >= r ? 0 : 1, later = Math.Max(left.Next, right.Next);
            if (_sides[fore].Next != later) { (left.Next, right.Next) = (right.Next, left.Next); _first = 1 - _first; }
            Phase = later - 2 - Mathf.Clamp(fore == 0 ? l : r, 0.12f, 0.5f);
        }
        else
        {
            int stands = left.Up ? 1 : 0, flies = 1 - stands;
            ref Side air = ref _sides[flies];
            Phase = _sides[stands].Next - 2 - Mathf.Clamp(stands == 0 ? l : r, -0.40f, 0.48f);
            ref Feet.Boot boot = ref _feet[flies];
            (air.From, air.FromYaw, air.FromPitch, air.LiftedAt, air.To, air.Share, air.Rate) = (boot.At, boot.Yaw, boot.Pitch, Phase, null, 0, 0);
        }

        _stride = Mathf.FloorToInt(InStride / 2);
        for (int k = 0; k < Kinds; k++) _was[k] = _now[k];
        _start = null;
        (_left, _leaves) = (before.Plus(Body().Times(-1)), 1);

        float Along(int side) => (_feet[side].At - at).Dot(dir) / Mathf.Max(Step, 0.3f);
    }

    /// <summary>For checks.</summary>
    public string Mid => $"back {_back:0.00} aside {_aside:0.00} by {Mathf.RadToDeg(_by):0} phase {Phase:0.00} step {Step:0.00}";

    public void Start(int first)
    {
        Active = true; _back = _backs ? 1 : 0; Phase = 0; _first = first; _stride = 0; Last = 1 - first;
        _sides[first] = new Side { Next = 1 }; _sides[1 - first] = new Side { Next = 2 };
        _start = Recordings.Starts[Any(Recordings.Starts.Length)];
        Array.Clear(_share);
        _planned = Vector3.Zero; _leaves = 0;
    }

    /// <summary>He has come to a stand. A boot in the air is put down where it was going.</summary>
    public void Stop()
    {
        if (!Active) return;
        Active = false;
        for (int s = 0; s < 2; s++)
            if (_sides[s].Up) _feet.PutDown(s);
    }

    /// <summary>Metres from step to step at a speed on the screen, as men choose it.</summary>
    public static float StepAt(float speed, float crouch)
    {
        float up = speed < 2.3f ? 0.70f * Mathf.Sqrt(Mathf.Max(speed, 0.45f) / 1.2f) : speed < 4.5f ? Mathf.Lerp(0.97f, 1.62f, (speed - 2.3f) / 2.2f) : 1.62f + 0.18f * (speed - 4.5f);
        float low = 0.46f * Mathf.Pow(Mathf.Max(speed, 0.4f) / 0.66f, 0.62f);
        // Hurried on by the player he may be faster than anybody runs: then his legs are, too, and his steps no longer than a man's.
        return Mathf.Min(Mathf.Lerp(up, low, crouch), 2.1f);
    }

    private static readonly float[] Shares = new float[Kinds];

    private static void SharesAt(float speed, float crouch, float hurt)
    {
        float jog = Mathf.SmoothStep(2.05f, 2.6f, speed), run = Mathf.SmoothStep(3.7f, 4.8f, speed);
        Shares[Walk] = (1 - jog) * (1 - crouch); Shares[Jog] = jog * (1 - run) * (1 - crouch); Shares[Run] = jog * run * (1 - crouch); Shares[Low] = crouch;
        // Hurried on he still favours the leg, though not as much as when he can take his time.
        float walks = Shares[Walk] * hurt, jogs = Shares[Jog] * 0.75f * hurt, runs = Shares[Run] * 0.5f * hurt;
        Shares[Walk] -= walks; Shares[Jog] -= jogs; Shares[Run] -= runs; Shares[Limp] = walks + jogs + runs;
    }

    /// <summary>A boot of his is on its way through the air.</summary>
    public bool InAir(int side) => Active && _sides[side].Up;

    private enum Of { Land, Lift, Out, Go, Side, Rise, Tilt, Roll }

    private static float Read(Recordings.BootTrack b, Of what, float t) => what switch
    {
        Of.Land => b.Land, Of.Lift => b.Lift, Of.Out => b.Out, Of.Go => Recordings.Sample(b.Go, t), Of.Side => Recordings.Sample(b.Side, t), Of.Rise => Recordings.Sample(b.Rise, t),
        Of.Tilt => Recordings.Sample(b.Tilt, t), _ => Recordings.Sample(b.Roll, t),
    };

    /// <summary>The same step seen from its end: he comes down on the ball where he left with it.</summary>
    private static float Backwards(Recordings.BootTrack b, Of what, float t) => what switch
    {
        Of.Land => b.Lift * 0.9f, Of.Lift => b.Land, Of.Go => 1 - Read(b, what, 1 - t), Of.Out => b.Out + 0.02f,
        Of.Tilt or Of.Roll => 0.7f * Read(b, what, 1 - t), _ => Read(b, what, 1 - t),
    };

    private float Mixed(int side, Of what, float t = 0)
    {
        float sum = 0, turn = Turned;
        for (int k = 0; k < Kinds; k++)
        {
            if (_share[k] < 0.001f) continue;
            float now = Both(Recordings.Strides[k][_now[k]].Boots[side]);
            if (turn < 1) now = Mathf.Lerp(Both(Recordings.Strides[k][_was[k]].Boots[side]), now, turn);
            sum += _share[k] * now;
        }

        return sum;

        float Both(Recordings.BootTrack b) => _back <= 0 ? Read(b, what, t) : _back >= 1 ? Backwards(b, what, t) : Mathf.Lerp(Read(b, what, t), Backwards(b, what, t), _back);
    }

    /// <summary>One stride passes into the next over the first half of a step.</summary>
    private float Turned => Mathf.SmoothStep(0, 1, Mathf.Clamp(Mathf.PosMod(InStride, 2) / 0.6f, 0, 1));

    /// <summary>The phase in a recorded stride, which begins over the left boot.</summary>
    private float InStride => Phase + (_first == 0 ? 1 : 0);

    /// <summary>How high his boots have to go for whoever lies on his way, and where one can be put down beside him.</summary>
    public float High { get; set; }
    public Func<Vector3, float, Vector3>? Beside { get; set; }

    /// <param name="seconds">Real ones.</param>
    /// <summary>
    /// Whether he runs or walks, for a caller who knows; null: as men do at the speed he is seen at. A walk that is played fast is still a walk, only
    /// with quicker steps, and a run played slowly still a run: the player has to see which of them was paid for.
    /// </summary>
    public bool? Runs { get; set; }

    /// <summary>The speed that belongs to how he goes, which need not be the one he is seen at.</summary>
    private float Meant(float speed) => Runs switch { true => Mathf.Max(speed, 2.8f), false => Mathf.Min(speed, 2.0f), _ => speed };

    /// <param name="speed">Metres a second as they are seen.</param>
    public void Advance(float covered, float seconds, float speed, float crouch, Ahead ahead, Func<Vector3, float> ground, Func<Vector3, Vector3>? spare = null)
    {
        float meant = Meant(speed);
        SharesAt(meant, crouch, Hurt);
        _early = 0.17f * Hurt * (1 - Mathf.SmoothStep(3.4f, 4.6f, speed));
        bool fresh = _share[0] + _share[1] + _share[2] + _share[3] + _share[4] < 0.5f;
        float quick = fresh ? 1 : 1 - Mathf.Exp(-seconds / 0.12f);
        for (int k = 0; k < Kinds; k++) _share[k] = Mathf.Lerp(_share[k], Shares[k], quick);
        _back = fresh ? _backs ? 1 : 0 : Mathf.MoveToward(_back, _backs ? 1 : 0, seconds / 0.18f);
        _early *= 1 - _back;
        Step = Mathf.Lerp(Step, StepAt(meant, crouch) * _manner.Reach * (1 - 0.10f * Hurt) * (1 - 0.20f * _back) * (1 - 0.34f * _aside) * (1 - 0.07f * Sprint), quick);
        _hurries = Mathf.Max(5, speed * 4) * seconds;
        // Nobody was recorded hurrying bent double: then his boots are down for less of each step, as they are in any gait that goes faster.
        _brief = Mathf.Lerp(1, 0.74f, _share[Low] * Mathf.SmoothStep(1.1f, 2.8f, speed));
        Phase += covered / Step;
        _leaves = Mathf.MoveToward(_leaves, 0, seconds / 0.22f);

        int stride = Mathf.FloorToInt(InStride / 2);
        if (stride != _stride)
        {
            _stride = stride;
            for (int k = 0; k < Kinds; k++) { _was[k] = _now[k]; _now[k] = Pick(k); }
        }

        for (int side = 0; side < 2; side++) Boot(side, covered, seconds, speed, ahead, ground, spare);
    }

    private float _hurries;

    /// <summary>He is about to stand: how far he still has to go, and where each boot belongs then (the place, and its turn). The last steps end there.</summary>
    public (float Left, Func<int, (Vector3 At, float Yaw)> Boots)? Ends { get; set; }

    private void Boot(int side, float covered, float seconds, float speed, Ahead ahead, Func<Vector3, float> ground, Func<Vector3, Vector3>? spare)
    {
        ref Side s = ref _sides[side];
        ref Feet.Boot boot = ref _feet[side];
        // Never further from under him than his legs reach.
        float land = Mathf.Clamp(Mixed(side, Of.Land) * _brief, 0.15f, 0.54f / Step), lift = Mathf.Clamp(Mixed(side, Of.Lift) * _brief, 0.15f, (0.60f - (side != BadLeg ? _early : 0)) / Step);
        float size = Mathf.Clamp(Step / Mathf.Max(0.3f, Reference), 0.7f, 1.35f);
        for (int guard = 0; guard < 4; guard++)
        {
            float landAt = s.Next - land, liftAt = Mathf.Max(s.Next - 2 + lift, s.Next == 1 ? (_start?.Lift ?? 0.1f) * 0.4f : 0.12f);
            if (!s.Up)
            {
                if (Phase < liftAt) break;
                s.Up = true; s.From = boot.At; s.FromYaw = boot.Yaw; s.FromPitch = boot.Pitch; s.LiftedAt = liftAt; s.To = null; s.Share = 0; s.Rate = 0; s.Off = Vector3.Zero; s.Ends = false;
            }

            // Out of a stand or out of a turn he is quick, but no boot is through the air in less time than that: it comes down nearer under him instead.
            if (Led || s.Next < 3) landAt = Mathf.Max(landAt, Mathf.Min(s.LiftedAt + 0.20f * speed / Step, s.Next - 0.12f));
            // Coming to a stand he has both boots down when he is there, and not one of them still on its way to a step he will not take.
            // Once it is the last step it stays that: his step grows shorter as he brakes, and it would be one and not one by turns.
            bool last = s.Ends = Ends is { } so && (s.Ends || (s.Next - Phase) * Step > so.Left);
            if (last) landAt = Mathf.Min(landAt, Phase + Mathf.Max(0, Ends!.Value.Left - 0.02f) / Step);
            float t = Mathf.Clamp((Phase - s.LiftedAt) / Mathf.Max(landAt - s.LiftedAt, 0.08f), 0, 1);
            float goes = Mathf.Max(0, t - s.Share) / Mathf.Max(seconds, 1e-5f);
            if ((last || s.Next < 3 && !Led) && seconds > 1e-5f)
            {
                // Hurried up it does not whip: it gathers speed.
                float whole = s.To is { } at0 ? ((at0 - s.From) with { Y = 0 }).Length() : 0.5f;
                goes = Mathf.MoveToward(s.Rate, Mathf.Min(goes, Mathf.Max(6.5f, 2.1f * speed) / (2.0f * Mathf.Max(0.4f, whole))), 50 * Mathf.Max(1, speed / 3) * seconds);
                t = Mathf.Min(1, s.Share + goes * seconds);
            }

            (s.Share, s.Rate) = (t, goes);
            // The good leg hurries to take over: it comes down hardly past the bad one, which then goes out in front by a whole step.
            float early = side != BadLeg ? _early : 0;
            (Vector3 at, float heading) = ahead(Mathf.Max(s.Next - Phase, 0) * Step * (s.Next < 3 ? 1 - (s.Next == 1 ? 0.27f : 0.07f) * _aside : 1) - early);
            float off = Mathf.Clamp(Mixed(side, Of.Out), 0.045f, 0.15f) + 0.012f;
            var right = new Vector3(Mathf.Cos(heading), 0, -Mathf.Sin(heading));
            Vector3 to = at + right * (side == 0 ? -off : off);
            // Aside the one on that side keeps ahead of the other, so that they hardly cross.
            if (_aside > 0) to += new Vector3(-Mathf.Sin(heading - _by), 0, -Mathf.Cos(heading - _by)) * ((side == _leads ? 0.10f : -0.10f) * _aside);
            float turned = heading + Mathf.DegToRad(side == 0 ? 6 : -7);
            if (last && Ends is { } ends)
            {
                (to, turned) = ends.Boots(side);
                // One that is further on already is not taken back: he puts it down where it is and squares up later.
                Vector3 whole = (to - s.From) with { Y = 0 }, gone = (boot.At - s.From) with { Y = 0 };
                float least = gone.Length() / Mathf.Max(0.5f, Mixed(side, Of.Go, t));
                if (whole.Length() < least && gone.LengthSquared() > 0.01f) to = s.From + gone.Normalized() * least;
            }

            if (Beside is { } beside) to = beside(to, heading);
            // Told in mid-air that he is there already, or that it goes on after all, he puts it down nearer or further, but not with a jerk.
            if (s.To is { } meant) to = meant.MoveToward(to with { Y = meant.Y }, Led ? _hurries * Mathf.Lerp(0.9f, 0.3f, Mathf.SmoothStep(0.6f, 1, t)) : last ? Mathf.Min(_hurries, 4.5f * seconds) : _hurries);
            to.Y = ground(to);
            s.To = to;
            float yaw = turned;
            float e = Mixed(side, Of.Go, t), rise = to.Y - s.From.Y;
            Vector3 now = s.From.Lerp(to, e) + right * (Mixed(side, Of.Side, t) * size);
            // Up or down a slope or a kerb it goes high early and comes down late.
            now.Y = s.From.Y + rise * (rise > 0 ? Mathf.SmoothStep(0, 0.55f, t) : Mathf.SmoothStep(0.45f, 1, t)) + Mixed(side, Of.Rise, t) * size * (1 + 0.22f * Sprint);
            // Over whoever lies there: up at once, across, and down behind him.
            s.Over = Mathf.MoveToward(s.Over, High > 0 ? High + 0.10f : 0, seconds * 2.5f);
            if (s.Over > 0) now.Y += s.Over * Mathf.SmoothStep(0, 0.35f, t) * (1 - Mathf.SmoothStep(0.62f, 1, t));
            // Out of a wall's way it is led and not thrown.
            s.Off = s.Off.MoveToward(spare != null ? spare(now) - now : Vector3.Zero, 2.2f * seconds);
            boot.At = now + s.Off;
            boot.Yaw = Mathf.LerpAngle(s.FromYaw, yaw, Mathf.SmoothStep(0, 0.9f, t));
            boot.Pitch = Mixed(side, Of.Tilt, t) + (s.FromPitch - Mixed(side, Of.Tilt)) * (1 - Mathf.SmoothStep(0, 0.35f, t));
            boot.Flat = Mathf.Lerp(1 - Mathf.SmoothStep(0, 0.34f, t), Mathf.SmoothStep(0.62f, 1, t), _back);
            boot.Moving = false;
            if (t < 1) return;
            boot.At = to + s.Off; boot.Yaw = yaw;
            s.LandedPitch = boot.Pitch; s.Up = false; s.Next += 2; Last = side;
            _feet.Land(side);
        }

        // On the ground it rolls: heel to flat to the ball.
        int n = s.Next - 2;
        float down = (Phase - (n - land)) / (land + lift);
        boot.Flat = 1;
        float roll = Mixed(side, Of.Roll, down);
        // The one he stood on keeps the tilt it had, a knee on the ground say, until it rolls off.
        if (n < 1) boot.Pitch = Mathf.Lerp(boot.Pitch, n == 0 && down > 0.5f ? Mathf.Max(roll, 0) : Mathf.Max(boot.Pitch, 0), 1 - Mathf.Exp(-covered / 0.10f));
        else boot.Pitch = roll + (s.LandedPitch - Mixed(side, Of.Roll)) * (1 - Mathf.SmoothStep(0, 0.22f, down));
    }

    /// <summary>How long the steps were that were recorded.</summary>
    private float Reference
    {
        get
        {
            float sum = 0;
            for (int k = 0; k < Kinds; k++) sum += _share[k] * Recordings.Strides[k][_now[k]].Step;
            return sum;
        }
    }

    /// <summary>What hips, chest and head do with the legs.</summary>
    public BodyShift Body() => _leaves > 0 ? Striding().Plus(_left.Times(_leaves * _leaves * (3 - 2 * _leaves))) : Striding();

    private BodyShift Striding()
    {
        var sum = new BodyShift();
        float phase = InStride, turn = Turned;
        for (int k = 0; k < Kinds; k++)
        {
            if (_share[k] < 0.001f) continue;
            BodyShift now = Of(Recordings.Strides[k][_now[k]]);
            // Whoever was recorded only acted it: more of the drop and of the lurch over the leg.
            if (k == Limp) { now = now.Times(1.35f); now.Place.Y *= 1.5f; now.Chest.Z *= 1.5f; }
            if (turn < 1) now = BodyShift.Lerp(Of(Recordings.Strides[k][_was[k]]), now, turn);
            sum = sum.Plus(now.Times(_share[k]));
        }

        float size = Mathf.Clamp(Step / Mathf.Max(0.3f, Reference), 0.8f, 1.2f);
        sum = sum.Times(size);
        sum.Place = sum.Place with { X = Mathf.Clamp(sum.Place.X, -0.06f, 0.06f) * _manner.Sway };
        sum.Hip.Z *= _manner.Sway; sum.Chest.Y *= _manner.Sway; sum.Chest.X += _manner.Lean;
        if (_start is not { } start || Phase >= 2) return sum;
        // The first two steps are those of somebody who sets off.
        BodyShift off = start.At(Phase / 2);
        if (_first == 1) off = off.Mirrored();
        off.Head *= 0.5f;
        return BodyShift.Lerp(off, sum, Mathf.Max(Mathf.Max(_back, _aside), Mathf.SmoothStep(0.7f, 1.9f, Phase + 1.2f * Running)));

        BodyShift Of(Recordings.Stride s) => _back <= 0 ? s.At(phase) : BodyShift.Lerp(s.At(phase), s.At(-phase), _back);
    }
}
