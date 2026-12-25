using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>The short actions, as key postures. Places are in the chest's frame: x right, y up, z behind, from between the shoulders.</summary>
internal static class Actions
{
    private static readonly Vector3 Up = Vector3.Up, Down = Vector3.Down, Fore = Vector3.Forward, Right = Vector3.Right, Left = Vector3.Left;

    public static Clip Reload(WeaponSpec w)
    {
        Vector3 toMag = w.Magazine - w.ForeEnd;
        Edit tilt = (ref Pose p) =>
        {
            p.Aiming = 0; p.Hold(new(0.15f, -0.20f, -0.26f), 20, 14, 24); p.Head = new(24, 6, 0);
        };
        return new Clip()
            .Key(0.25f, (ref Pose p) => { tilt(ref p); p.LeftSlide = toMag * 0.8f; p.LeftOpen = 0.6f; })
            .Key(0.42f, (ref Pose p) => { tilt(ref p); p.LeftSlide = toMag; })
            .Key(0.58f, (ref Pose p) => { tilt(ref p); p.LeftSlide = toMag + new Vector3(-0.03f, -0.16f, 0.02f); })
            .On(0.55f, s => s.Say(SoldierCue.MagazineOut))
            .Key(0.95f, (ref Pose p) => { tilt(ref p); p.Left(new(-0.17f, -0.50f, -0.12f), new(0.3f, -0.9f, -0.2f), new(0.6f, 0, 0.6f)); p.Head = new(34, 14, 0); })
            .Key(1.10f, (ref Pose p) => { tilt(ref p); p.Left(new(-0.17f, -0.47f, -0.14f), new(0.3f, -0.9f, -0.2f), new(0.6f, 0, 0.6f)); p.Head = new(34, 14, 0); })
            .Key(1.45f, (ref Pose p) => { tilt(ref p); p.LeftSlide = toMag + new Vector3(-0.02f, -0.12f, 0.01f); })
            .Key(1.58f, (ref Pose p) => { tilt(ref p); p.LeftSlide = toMag; p.Hold(new(0.15f, -0.185f, -0.26f), 20, 16, 24); }, Clip.Way.In)
            .On(1.58f, s => s.Say(SoldierCue.MagazineIn))
            .Key(1.72f, (ref Pose p) => { tilt(ref p); p.LeftSlide = toMag; })
            .Key(1.92f, (ref Pose p) => { tilt(ref p); p.LeftSlide = new Vector3(-0.03f, 0.10f, -0.09f) - w.ForeEnd; p.LeftOpen = 0.4f; })
            .Key(2.04f, (ref Pose p) => { tilt(ref p); p.LeftSlide = new Vector3(-0.03f, 0.10f, 0.02f) - w.ForeEnd; })
            .On(2.04f, s => s.Say(SoldierCue.Cocked))
            .Key(2.45f, null);
    }

    /// <summary>The right boot goes back, he winds up over it, strides at the target with the left and throws over the top with his whole body.</summary>
    public static Clip Throw(Vector3 toward, float strength)
    {
        Edit low = (ref Pose p) => { p.Aiming = 0; p.Hold(new(-0.04f, -0.34f, -0.24f), 58, -14, 0); p.Head = new(-4, 0, 0); };
        Vector3 back = new(0.17f, -48, 0.20f), ahead = new(-0.12f, 2, -0.50f), home = new(-0.145f, 6, -0.18f);
        return new Clip()
            .Key(0.30f, (ref Pose p) => { low(ref p); p.Right(new(0.20f, -0.48f, -0.10f), new(-0.2f, -0.9f, -0.3f), Left); p.Chest = new(8, 0, 0); })
            .On(0.32f, s => s.Brace = (home, back, 0))
            .Key(0.72f, (ref Pose p) =>
            {
                low(ref p); p.Chest = new(-16, -58, 12); p.Hip = new(-5, -40, 6); p.Head = new(-4, 6, 0);
                p.Right(new(0.40f, 0.14f, 0.30f), new(0.1f, 0.7f, 0.7f), new(0, 0.6f, -0.6f)); p.RightElbow = new(0.8f, -0.4f, 0.5f);
                p.Pelvis += new Vector3(0.05f, -0.07f, 0.15f);
            })
            .On(0.64f, s => s.Brace = (ahead, back, 0))
            .Key(0.86f, (ref Pose p) =>
            {
                low(ref p); p.Chest = new(-6, -22, 6); p.Hip = new(3, -8, 0);
                p.Right(new(0.34f, 0.44f, 0.02f), new(0, 0.95f, 0.2f), Fore); p.RightElbow = new(0.8f, 0.3f, -0.4f);
                p.Pelvis += new Vector3(0.01f, -0.08f, -0.06f);
            }, Clip.Way.In)
            .Key(0.94f, (ref Pose p) =>
            {
                low(ref p); p.Chest = new(14, 12, 0); p.Hip = new(8, 10, 0);
                p.Right(new(0.20f, 0.36f, -0.46f), new(-0.1f, 0.6f, -0.8f), new(0, -0.6f, -0.6f)); p.RightOpen = 0.8f; p.RightElbow = new(0.8f, -0.2f, 0);
                p.Pelvis += new Vector3(-0.01f, -0.10f, -0.18f);
            }, Clip.Way.Straight)
            .On(0.92f, s => { s.LetGo(toward, strength); s.Brace = (ahead, back, 34); })
            .Key(1.16f, (ref Pose p) =>
            {
                low(ref p); p.Chest = new(36, 34, -6); p.Hip = new(15, 20, 0); p.Head = new(2, -8, 0);
                p.Right(new(-0.06f, -0.26f, -0.48f), new(-0.4f, -0.5f, -0.8f), new(-0.2f, -0.8f, 0.4f)); p.RightOpen = 0.8f;
                p.Pelvis += new Vector3(-0.03f, -0.13f, -0.27f);
            }, Clip.Way.Out)
            .Key(1.40f, (ref Pose p) => { low(ref p); p.Chest = new(22, 16, -2); p.Hip = new(8, 8, 0); p.Pelvis += new Vector3(0, -0.08f, -0.16f); p.Right(new(0.02f, -0.34f, -0.36f), new(-0.4f, -0.5f, -0.8f), new(-0.2f, -0.8f, 0.4f)); })
            .On(1.42f, s => s.Brace = null)
            .Key(1.90f, null);
    }

    public static Clip Radio()
    {
        Edit talk = (ref Pose p) =>
        {
            p.Aiming = 0; p.Hold(new(0.20f, -0.44f, -0.14f), 24, -52, 0);
            p.Left(new(-0.115f, 0.225f, -0.045f), new(0.05f, 0.80f, 0.45f), new(1, 0.1f, 0.1f)); p.LeftOpen = 0.55f;
            p.LeftElbow = new(-0.8f, -1.0f, -0.25f);
        };
        return new Clip()
            .Key(0.45f, (ref Pose p) => { talk(ref p); p.Head = new(9, 10, -5); })
            .On(0.5f, s => s.Say(SoldierCue.Talk))
            .Key(1.10f, (ref Pose p) => { talk(ref p); p.Head = new(4, 4, -7); })
            .Key(1.70f, (ref Pose p) => { talk(ref p); p.Head = new(11, -8, -4); p.Chest.Y -= 4; })
            .Key(2.30f, (ref Pose p) => { talk(ref p); p.Head = new(5, 8, -6); })
            .Key(2.80f, null);
    }

    public static Clip Sign(SoldierSign sign)
    {
        Edit low = (ref Pose p) => { p.Aiming = 0; p.Hold(new(0.19f, -0.40f, -0.16f), 28, -42, 0); };
        Edit high = (ref Pose p) => { low(ref p); p.Left(new(-0.34f, 0.22f, -0.16f), new(-0.05f, 1, 0.05f), Fore); p.LeftElbow = new(-0.9f, -0.5f, -0.2f); };
        var c = new Clip();
        switch (sign)
        {
            case SoldierSign.Halt:
                c.Key(0.35f, high, Clip.Way.Out).Key(1.15f, high);
                break;
            case SoldierSign.Forward:
                c.Key(0.35f, (ref Pose p) => { high(ref p); p.LeftOpen = 1; p.LeftTurn = Pose.Palm(Up, Right); })
                    .Key(0.55f, (ref Pose p) => { high(ref p); p.LeftOpen = 1; p.LeftTurn = Pose.Palm(Up, Right); p.LeftHand += new Vector3(0, 0.03f, 0.08f); })
                    .Key(0.80f, (ref Pose p) => { low(ref p); p.Left(new(-0.16f, 0.06f, -0.55f), new(0.1f, 0.05f, -1), Right); p.LeftOpen = 1; p.Chest += new Vector3(4, -6, 0); }, Clip.Way.In)
                    .Key(1.20f, (ref Pose p) => { low(ref p); p.Left(new(-0.16f, 0.04f, -0.55f), new(0.1f, 0.0f, -1), Right); p.LeftOpen = 1; p.Chest += new Vector3(4, -6, 0); });
                break;
            default:
                for (int i = 0; i < 2; i++)
                {
                    c.Key(0.30f + i * 0.42f, (ref Pose p) => { low(ref p); p.Left(new(-0.36f, 0.02f, -0.34f), new(-0.2f, 0.1f, -1), Down); p.LeftOpen = 1; });
                    c.Key(0.52f + i * 0.42f, (ref Pose p) => { low(ref p); p.Left(new(-0.36f, -0.26f, -0.36f), new(-0.2f, -0.1f, -1), Down); p.LeftOpen = 1; });
                }

                break;
        }

        return c.Key((sign == SoldierSign.GetDown ? 0.94f : 1.2f) + 0.45f, null);
    }

    public static Clip Use()
    {
        Edit low = (ref Pose p) => { p.Aiming = 0; p.Hold(new(0.20f, -0.44f, -0.12f), 22, -54, 0); p.Head = new(16, 4, 0); p.Chest += new Vector3(5, -8, 0); p.LeftOpen = 0.75f; };
        Edit at(float x, float y, float z) => (ref Pose p) => { low(ref p); p.Left(new(x, y, z), new(0.1f, 0.65f, -0.7f), new(0.1f, -0.6f, -0.75f)); p.LeftElbow = new(-0.7f, -0.8f, 0); p.LeftOpen = 0.75f; };
        return new Clip()
            .Key(0.40f, at(-0.10f, -0.14f, -0.46f))
            .Key(0.55f, at(-0.08f, -0.14f, -0.50f)).Key(0.68f, at(-0.07f, -0.11f, -0.47f)).Key(0.80f, at(-0.05f, -0.10f, -0.50f))
            .Key(0.95f, at(-0.03f, -0.16f, -0.47f)).Key(1.07f, at(-0.02f, -0.17f, -0.50f)).On(1.07f, s => s.Say(SoldierCue.Used))
            .Key(1.45f, at(-0.02f, -0.17f, -0.50f)).Key(1.90f, null);
    }

    public static Clip LookAround()
    {
        Edit turn(float yaw, float body, float down) => (ref Pose p) => { p.Head = new(down, yaw, 0); p.Chest.Y += body; p.Hip.Y += body * 0.4f; };
        return new Clip()
            .Key(0.50f, turn(56, 16, 3)).Key(1.05f, turn(64, 18, 1))
            .Key(1.75f, turn(-50, -20, 4)).Key(2.35f, turn(-60, -22, 0))
            .Key(2.90f, null);
    }

    public static Clip Lower() => new Clip().Key(0.15f, null);

    /// <summary>Falls. <paramref name="from"/> is the way the blow came from in his own space.</summary>
    public static Clip Fall(Vector3 from, int variant)
    {
        float s = variant % 2 == 0 ? 1 : -1;
        if (from.Z < -0.35f && Mathf.Abs(from.X) < 0.8f) return Backwards(s);
        if (from.Z > 0.35f && Mathf.Abs(from.X) < 0.8f) return Forwards(s);
        return Sideways(from.X >= 0 ? -1 : 1);
    }

    private static void Limp(ref Pose p)
    {
        p.Aiming = 0; p.LeftOn = p.RightOn = 0; p.RightOpen = p.LeftOpen = 0.7f;
        p.RightElbow = new(0.6f, -0.2f, 0.7f); p.LeftElbow = new(-0.6f, -0.2f, 0.7f);
    }

    private static Clip Backwards(float s) => new Clip { Holds = true }
        .Key(0.14f, (ref Pose p) =>
        {
            Limp(ref p); p.Chest = new(-18, 14 * s, 6 * s); p.Hip = new(-4, 6 * s, 0); p.Head = new(18, 0, 0); p.Pelvis += new Vector3(0, -0.05f, 0.12f);
            p.Right(new(0.36f, -0.20f, -0.30f), new(0.4f, 0.1f, -0.9f), Down); p.Left(new(-0.38f, -0.10f, -0.26f), new(-0.4f, 0.3f, -0.8f), Down);
        }, Clip.Way.Out)
        .On(0.12f, k => k.DropGun())
        .Key(0.46f, (ref Pose p) =>
        {
            Limp(ref p); p.Chest = new(-34, 12 * s, 10 * s); p.Hip = new(-24, 6 * s, 4 * s); p.Head = new(6, 0, 0); p.Pelvis = new(0.03f * s, 0.52f, 0.40f);
            p.Right(new(0.46f, 0.04f, -0.26f), new(0.5f, 0.6f, -0.5f), Down); p.Left(new(-0.46f, 0.08f, -0.24f), new(-0.5f, 0.7f, -0.4f), Down);
            p.KneeL = new(-0.3f, 0.7f, -1); p.KneeR = new(0.3f, 0.7f, -1);
        }, Clip.Way.In)
        .Key(0.76f, (ref Pose p) => { Supine(ref p, s); p.Head = new(-50, 0, 0); p.Pelvis.Y += 0.02f; }, Clip.Way.In)
        .On(0.74f, k => k.Say(SoldierCue.Fell))
        .Key(0.90f, (ref Pose p) => { Supine(ref p, s); p.Chest.X += 7; p.Head = new(-62, 8 * s, 0); }, Clip.Way.Out)
        .Key(1.25f, (ref Pose p) => Supine(ref p, s), Clip.Way.In);

    private static void Supine(ref Pose p, float s)
    {
        Limp(ref p);
        p.Pelvis = new(0.04f * s, 0.17f, 0.62f); p.Hip = new(-86, 5 * s, 0); p.Chest = new(-80, 9 * s, 0); p.Head = new(-86, 34 * s, 0);
        p.Right(new(0.50f, 0.10f, 0.10f), new(0.6f, 0.7f, 0.1f), new(0, 0, -1)); p.Left(new(-0.44f, -0.34f, 0.10f), new(-0.4f, -0.9f, 0.05f), new(0, 0, -1));
        p.RightElbow = new(0.7f, -0.6f, 0.3f); p.LeftElbow = new(-0.8f, 0.2f, 0.4f);
        p.Loose = 1; p.LooseL = new(-0.23f, 0.10f, s > 0 ? -0.26f : 0.0f); p.LooseR = new(0.24f, 0.10f, s > 0 ? 0.02f : -0.24f);
        p.FootL.Y = 32; p.FootR.Y = -38; p.PointL = p.PointR = 26;
        p.KneeL = new(-0.7f, 0.8f, -0.2f); p.KneeR = new(0.7f, 0.8f, -0.2f);
    }

    private static Clip Forwards(float s) => new Clip { Holds = true }
        .Key(0.15f, (ref Pose p) =>
        {
            Limp(ref p); p.Chest = new(-14, -8 * s, 0); p.Hip = new(-8, 0, 0); p.Head = new(-22, 0, 0); p.Pelvis += new Vector3(0, -0.06f, -0.10f);
            p.Right(new(0.40f, -0.18f, -0.10f), new(0.5f, 0.2f, -0.6f), Down); p.Left(new(-0.40f, -0.18f, -0.10f), new(-0.5f, 0.2f, -0.6f), Down);
        }, Clip.Way.Out)
        .On(0.14f, k => k.DropGun())
        .Key(0.52f, (ref Pose p) =>
        {
            Limp(ref p); p.Chest = new(20, 6 * s, 6 * s); p.Hip = new(6, 0, 0); p.Head = new(34, 0, 0); p.Pelvis = new(0, 0.50f, -0.16f);
            p.Right(new(0.32f, -0.42f, -0.16f), new(0.1f, -0.7f, -0.6f), new(0, -0.5f, 0.5f)); p.Left(new(-0.32f, -0.42f, -0.16f), new(-0.1f, -0.7f, -0.6f), new(0, -0.5f, 0.5f));
            p.KneeL = new(-0.25f, -0.5f, -1); p.KneeR = new(0.25f, -0.5f, -1); p.HeelL = p.HeelR = 55;
            p.Loose = 0.8f; p.LooseL = new(-0.16f, 0.16f, 0.26f); p.LooseR = new(0.17f, 0.16f, 0.22f); p.PointL = p.PointR = 62;
        }, Clip.Way.In)
        .Key(0.92f, (ref Pose p) => { Prone(ref p, s); p.Pelvis.Y += 0.03f; p.Head = new(70, 20 * s, 0); }, Clip.Way.In)
        .On(0.90f, k => k.Say(SoldierCue.Fell))
        .Key(1.05f, (ref Pose p) => { Prone(ref p, s); p.Chest.X -= 5; }, Clip.Way.Out)
        .Key(1.35f, (ref Pose p) => Prone(ref p, s), Clip.Way.In);

    private static void Prone(ref Pose p, float s)
    {
        Limp(ref p);
        p.Pelvis = new(0.03f * s, 0.155f, -0.46f); p.Hip = new(88, 6 * s, 0); p.Chest = new(85, 12 * s, 0); p.Head = new(78, 58 * s, 0);
        p.Right(new(0.42f, s > 0 ? 0.26f : -0.36f, -0.12f), new(0.1f, s > 0 ? 1 : -1, 0), Fore); p.Left(new(-0.42f, s > 0 ? -0.36f : 0.26f, -0.12f), new(-0.1f, s > 0 ? -1 : 1, 0), Fore);
        p.RightElbow = new(1, 0, -0.1f); p.LeftElbow = new(-1, 0, -0.1f);
        p.Loose = 1; p.LooseL = new(-0.20f, 0.15f, 0.42f); p.LooseR = new(0.30f, 0.15f, 0.24f); p.PointL = p.PointR = 32; p.FootL.Y = 20; p.FootR.Y = -30;
        p.KneeL = new(-0.6f, -0.3f, -0.5f); p.KneeR = new(1, 0, -0.5f);
    }

    /// <param name="s">+1 onto his right side, -1 onto his left.</param>
    private static Clip Sideways(float s) => new Clip { Holds = true }
        .Key(0.14f, (ref Pose p) =>
        {
            Limp(ref p); p.Chest = new(6, 0, 20 * s); p.Hip = new(0, 0, 8 * s); p.Head = new(4, 0, -10 * s); p.Pelvis += new Vector3(0.09f * s, -0.05f, 0);
            p.Right(new(0.34f, -0.24f, -0.20f), new(0.4f, 0, -0.9f), Down); p.Left(new(-0.34f, -0.24f, -0.20f), new(-0.4f, 0, -0.9f), Down);
        }, Clip.Way.Out)
        .On(0.16f, k => k.DropGun())
        .Key(0.50f, (ref Pose p) =>
        {
            Limp(ref p); p.Chest = new(30, -8 * s, 24 * s); p.Hip = new(12, 0, 16 * s); p.Head = new(30, 0, 14 * s); p.Pelvis = new(0.18f * s, 0.46f, 0.04f);
            p.Right(new(0.26f, -0.44f, -0.22f), new(0, -0.8f, -0.4f), Left); p.Left(new(-0.26f, -0.44f, -0.22f), new(0, -0.8f, -0.4f), Right);
        }, Clip.Way.In)
        .Key(0.82f, (ref Pose p) => { OnSide(ref p, s); p.Pelvis.Y += 0.02f; p.Head = new(16, 0, 60 * s); }, Clip.Way.In)
        .On(0.80f, k => k.Say(SoldierCue.Fell))
        .Key(0.96f, (ref Pose p) => { OnSide(ref p, s); p.Chest.Z -= 6 * s; }, Clip.Way.Out)
        .Key(1.30f, (ref Pose p) => OnSide(ref p, s), Clip.Way.In);

    private static void OnSide(ref Pose p, float s)
    {
        Limp(ref p);
        p.Pelvis = new(0.44f * s, 0.20f, 0.03f); p.Hip = new(8, 0, 84 * s); p.Chest = new(16, 0, 82 * s); p.Head = new(22, 0, 80 * s);
        p.Right(s > 0 ? new(0.10f, 0.34f, -0.36f) : new(0.16f, -0.24f, -0.34f), new(0, s > 0 ? 1 : -0.4f, -0.6f), s > 0 ? Left : new(-0.6f, 0, 0.4f));
        p.Left(s > 0 ? new(-0.16f, -0.24f, -0.34f) : new(-0.10f, 0.34f, -0.36f), new(0, s > 0 ? -0.4f : 1, -0.6f), s > 0 ? new(0.6f, 0, 0.4f) : Right);
        p.Loose = 1;
        Vector3 low = new(-0.26f * s, 0.09f, -0.10f), high = new(-0.12f * s, 0.24f, -0.34f);
        p.LooseR = s > 0 ? low : high; p.LooseL = s > 0 ? high : low;
        p.PointL = p.PointR = 20; p.FootL.Y = p.FootR.Y = 0;
        p.KneeL = p.KneeR = new(0.1f * s, 0.1f, -1);
    }
}
