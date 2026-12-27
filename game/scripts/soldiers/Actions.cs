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
        return new Clip { Reaching = true }
            .Key(0.25f, (ref Pose p) => { tilt(ref p); p.LeftSlide = toMag * 0.8f; p.LeftOpen = 0.6f; })
            .Key(0.42f, (ref Pose p) => { tilt(ref p); p.LeftSlide = toMag; })
            .Key(0.58f, (ref Pose p) => { tilt(ref p); p.LeftSlide = toMag + new Vector3(-0.03f, -0.16f, 0.02f); })
            .On(0.55f, s => s.Say(SoldierCue.MagazineOut))
            .Key(0.95f, (ref Pose p) => { tilt(ref p); p.Left(new(-0.17f, -0.50f, -0.12f), new(0.3f, -0.9f, -0.2f), new(0.6f, 0, 0.6f)); p.Head = new(26, 14, 0); p.Chest += new Vector3(9, 9, -5); p.Hip += new Vector3(4, 4, -2); p.Pelvis += new Vector3(-0.02f, -0.03f, 0.01f); })
            .Key(1.10f, (ref Pose p) => { tilt(ref p); p.Left(new(-0.17f, -0.47f, -0.14f), new(0.3f, -0.9f, -0.2f), new(0.6f, 0, 0.6f)); p.Head = new(26, 14, 0); p.Chest += new Vector3(9, 9, -5); p.Hip += new Vector3(4, 4, -2); p.Pelvis += new Vector3(-0.02f, -0.03f, 0.01f); })
            .Key(1.45f, (ref Pose p) => { tilt(ref p); p.LeftSlide = toMag + new Vector3(-0.02f, -0.12f, 0.01f); })
            .Key(1.58f, (ref Pose p) => { tilt(ref p); p.LeftSlide = toMag; p.Hold(new(0.15f, -0.17f, -0.25f), 20, 18, 24); p.Chest += new Vector3(-3, -4, 1); }, Clip.Way.In)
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
        // The rifle up before his left shoulder in the one hand; the throw goes through all of him: back on to the rear leg, a long step, the hip first and
        // the arm last, over and down across him, the rear leg dragged after; then low again and back to where he stood.
        Edit rifle = (ref Pose p) => { p.Aiming = 0; p.Hold(new(-0.09f, -0.40f, -0.22f), 34, 46, 0); };
        Vector3 back = new(0.18f, -52, 0.24f), ahead = new(-0.13f, 4, -0.60f), home = new(-0.145f, 6, -0.16f), after = new(0.16f, -14, 0.02f);
        return new Clip()
            // Off the belt, eyes already on the place.
            .Key(0.28f, (ref Pose p) => { p.Chest = new(12, -8, 2); p.Head = new(2, 0, 0); Shift(ref p, 0.01f, -0.04f, 0.02f); rifle(ref p); p.Right(new(0.21f, -0.47f, -0.08f), new(-0.2f, -0.9f, -0.3f), Left); })
            .On(0.26f, s => s.Brace = (home, back, 0))
            // All of him goes back over the rear leg and winds up; the arm hangs long behind.
            .Key(0.50f, (ref Pose p) =>
            {
                p.Chest = new(-6, -48, 10); p.Hip = new(-2, -36, 6); p.Head = new(-4, 2, 0); Shift(ref p, 0.06f, -0.12f, 0.17f); rifle(ref p);
                p.Right(new(0.46f, -0.34f, 0.12f), new(0.2f, -0.9f, 0.3f), new(-0.3f, -0.2f, -0.9f)); p.RightElbow = new(0.7f, -0.5f, 0.6f);
            })
            .On(0.54f, s => s.Brace = (ahead, back, 0))
            .Key(0.70f, (ref Pose p) =>
            {
                p.Chest = new(-19, -70, 14); p.Hip = new(-7, -50, 9); p.Head = new(-6, 4, 0); Shift(ref p, 0.06f, -0.15f, 0.20f); rifle(ref p);
                p.Right(new(0.50f, 0.10f, 0.24f), new(0.3f, 0.7f, 0.6f), new(0, 0.6f, -0.6f)); p.RightElbow = new(0.8f, -0.3f, 0.5f);
            })
            // The front boot is down: the hip turns, the chest is still behind it, the elbow comes and the hand lags.
            .Key(0.83f, (ref Pose p) =>
            {
                p.Chest = new(-14, -34, 12); p.Hip = new(-2, -8, 4); p.Head = new(-4, 2, 0); Shift(ref p, 0.02f, -0.13f, -0.08f); rifle(ref p);
                p.Right(new(0.40f, 0.30f, 0.20f), new(0.1f, 0.3f, 0.9f), new(0, 0.9f, 0.1f)); p.RightElbow = new(0.7f, 0.5f, -0.4f);
            }, Clip.Way.In)
            .Key(0.92f, (ref Pose p) =>
            {
                p.Chest = new(8, 8, 2); p.Hip = new(8, 16, 0); p.Head = new(0, 0, 0); Shift(ref p, -0.01f, -0.13f, -0.24f); rifle(ref p);
                p.Right(new(0.24f, 0.46f, -0.30f), new(-0.1f, 0.8f, -0.6f), new(0, -0.5f, -0.8f)); p.RightOpen = 0.8f; p.RightElbow = new(0.8f, 0.1f, -0.2f);
            }, Clip.Way.Straight)
            .On(0.91f, s => { s.LetGo(toward, strength); s.Brace = (ahead, back, 52); })
            .Key(1.03f, (ref Pose p) =>
            {
                p.Chest = new(34, 34, -6); p.Hip = new(18, 26, 0); p.Head = new(2, -4, 0); Shift(ref p, -0.03f, -0.17f, -0.35f); rifle(ref p);
                p.Right(new(0.04f, -0.10f, -0.56f), new(-0.4f, -0.4f, -0.8f), new(-0.2f, -0.8f, 0.4f)); p.RightOpen = 0.8f; p.RightElbow = new(0.8f, -0.2f, 0);
            }, Clip.Way.Straight)
            // It swings on past his left knee and the rear leg comes after him.
            .Key(1.20f, (ref Pose p) =>
            {
                p.Chest = new(46, 44, -8); p.Hip = new(22, 30, 0); p.Head = new(6, -6, 0); Shift(ref p, -0.04f, -0.17f, -0.36f); rifle(ref p);
                p.Right(new(-0.16f, -0.42f, -0.36f), new(-0.6f, -0.7f, -0.3f), new(-0.3f, -0.3f, 0.9f)); p.RightOpen = 0.6f; p.RightElbow = new(0.7f, -0.5f, -0.2f);
            }, Clip.Way.Out)
            .On(1.12f, s => s.Brace = (ahead, after, 46))
            // Down out of sight behind what he stands at, both hands to the rifle again.
            .Key(1.46f, (ref Pose p) => { p.Chest = new(34, 10, 0); p.Hip = new(16, 6, 0); p.Head = new(8, 0, 0); Shift(ref p, 0, -0.19f, -0.16f); rifle(ref p); p.Right(new(0.10f, -0.32f, -0.30f), new(-0.3f, -0.2f, -0.9f), new(-0.8f, -0.4f, 0.1f)); p.RightOpen = 0.4f; })
            .On(1.54f, s => s.Brace = null)
            .Key(1.68f, (ref Pose p) => { p.Chest = new(26, 4, 0); p.Hip = new(12, 2, 0); Shift(ref p, 0, -0.14f, -0.02f); })
            .Key(2.00f, null);
    }

    /// <summary>His weight goes there; from one knee it has hardly any further down to go.</summary>
    private static void Shift(ref Pose p, float right, float up, float back)
    {
        bool kneels = p.Pelvis.Y < 0.75f;
        p.Pelvis += new Vector3(right, up < 0 && kneels ? up * -0.35f : up, back * (kneels ? 0.75f : 1));
    }

    public static Clip Radio()
    {
        Edit talk = (ref Pose p) =>
        {
            p.Aiming = 0; p.Hold(new(0.20f, -0.44f, -0.14f), 24, -52, 0);
            p.Left(new(-0.115f, 0.225f, -0.045f), new(0.05f, 0.80f, 0.45f), new(1, 0.1f, 0.1f)); p.LeftOpen = 0.55f;
            p.LeftElbow = new(-0.8f, -1.0f, -0.25f);
        };
        // Up to his ear and down again his hand goes round in front of the shoulder, not through it.
        Edit by = (ref Pose p) => { talk(ref p); p.Left(new(-0.27f, 0.00f, -0.27f), new(0.15f, 0.7f, -0.5f), new(0.9f, 0.1f, 0.2f)); p.LeftOpen = 0.5f; };
        return new Clip()
            .Key(0.26f, by, Clip.Way.In)
            .Key(0.55f, (ref Pose p) => { talk(ref p); p.Head = new(9, 10, -5); })
            .On(0.6f, s => s.Say(SoldierCue.Talk))
            .Key(1.10f, (ref Pose p) => { talk(ref p); p.Head = new(4, 4, -7); })
            .Key(1.70f, (ref Pose p) => { talk(ref p); p.Head = new(11, -8, -4); p.Chest.Y -= 4; })
            .Key(2.30f, (ref Pose p) => { talk(ref p); p.Head = new(5, 8, -6); })
            .Key(2.55f, by).Key(2.90f, null);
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
        return new Clip { Reaching = true }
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
}
