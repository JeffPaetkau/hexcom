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
