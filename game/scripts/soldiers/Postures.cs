using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>How he stands when nothing particular is happening: by stance, mood and whether he is walking or aiming.</summary>
public static class Postures
{
    public static Pose Standing(SoldierMood mood, WeaponSpec weapon)
    {
        Pose p = Common();
        switch (mood)
        {
            case SoldierMood.Relaxed:
                p.Pelvis = new(0.015f, 1.012f, 0.0f);
                p.Hip = new(0, -4, 1); p.Chest = new(1, -2, -1); p.Head = new(2, 0, 0);
                p.Hold(new(0.13f, -0.385f, -0.215f), 50, -36, 8);
                p.FootL = new(-0.145f, 11, -0.135f); p.FootR = new(0.155f, -16, -0.115f);
                break;
            case SoldierMood.Wary:
                // Something is not right: he has stopped, both hands have it, and he is up on his feet.
                p.Pelvis = new(0, 0.978f, -0.02f);
                p.Hip = new(5, -12, 0); p.Chest = new(11, -16, 0); p.Head = new(1, 0, 0);
                p.Shoulder(weapon, 14, -40);
                Tucked(ref p);
                p.FootL = new(-0.165f, 6, -0.27f); p.FootR = new(0.185f, -26, 0.02f);
                p.Tense = 0.5f;
                break;
            default:
                p.Pelvis = new(0, mood == SoldierMood.Combat ? 0.925f : 0.955f, 0.0f);
                p.Hip = new(mood == SoldierMood.Combat ? 9 : 6, -15, 0); p.Chest = new(mood == SoldierMood.Combat ? 19 : 14, -18, 0); p.Head = new(4, 0, 0);
                p.Shoulder(weapon, mood == SoldierMood.Combat ? 2 : 6, mood == SoldierMood.Combat ? -14 : -27);
                Tucked(ref p);
                p.FootL = new(-0.165f, 3, -0.33f); p.FootR = new(0.195f, -32, 0.09f);
                p.Tense = mood == SoldierMood.Combat ? 1 : 0.65f;
                break;
        }

        return p;
    }

    public static Pose Crouched(SoldierMood mood, WeaponSpec weapon)
    {
        Pose p = Common();
        // Down on one knee: the left boot flat ahead, the right on its ball behind, and his weight on that knee.
        p.Pelvis = new(0.01f, Kneeling, 0.06f);
        p.FootL = new(-0.150f, 6, -0.43f); p.FootR = new(0.150f, -14, 0.31f);
        p.HeelR = 62; p.DownR = 1; p.Tense = mood switch { SoldierMood.Relaxed => 0, SoldierMood.Wary => 0.5f, SoldierMood.Combat => 1, _ => 0.65f };
        p.KneeL = new(-0.10f, 0.45f, -1); p.KneeR = new(0.30f, -0.75f, -0.9f);
        switch (mood)
        {
            case SoldierMood.Relaxed:
                p.Hip = new(4, -10, 0); p.Chest = new(12, -8, 0); p.Head = new(5, 0, 0);
                p.Hold(new(0.14f, -0.31f, -0.27f), 44, -12, 6);
                break;
            case SoldierMood.Wary:
                p.Hip = new(6, -14, 0); p.Chest = new(14, -14, 0); p.Head = new(4, 0, 0);
                p.Hold(new(0.14f, -0.26f, -0.26f), 24, -14, 3);
                break;
            default:
                p.Hip = new(8, -16, 0); p.Chest = new(17, -18, 0); p.Head = new(5, 0, 0);
                p.Shoulder(weapon, 3, mood == SoldierMood.Combat ? -9 : -20);
                Tucked(ref p);
                break;
        }

        p.Kneel(Kneeling);
        return p;
    }

    /// <summary>How high his hips are when he kneels to shoot: eyes and muzzle go by it.</summary>
    internal const float Kneeling = 0.475f;

    public static Pose Aiming(bool crouched, float up, WeaponSpec weapon)
    {
        Pose p = crouched ? Crouched(SoldierMood.Combat, weapon) : Standing(SoldierMood.Combat, weapon);
        // The body takes a third of the barrel's rise and fall, and the cheek goes to the stock.
        p.Hip = crouched ? new(9, -16, 0) : new(8, -13, 0);
        p.Chest = new(crouched ? 23 : 21, -17, 1);
        p.Chest.X -= up * 0.75f; p.Hip.X -= up * 0.2f;
        p.Head = new(10 - up, 0, 13);
        p.RightElbow = new(0.42f, -1, 0.10f); p.LeftElbow = new(-0.10f, -1, 0.02f);
        p.Shoulder(weapon, 0, up);
        p.Aiming = 1; p.Tense = 1;
        if (crouched) { p.Kneel(Kneeling); return p; }
        // Feet apart, one ahead, knees soft, and his weight on the front one: he leans into it.
        p.Pelvis = new(-0.01f, 0.945f, -0.075f);
        p.FootL = new(-0.170f, 4, -0.37f); p.FootR = new(0.180f, -30, 0.10f);
        return p;
    }

    /// <summary>The upper body while walking; the legs and the sway come from <see cref="WalkMotion"/>.</summary>
    public static Pose Walking(bool crouched, SoldierPace pace, SoldierMood mood, WeaponSpec weapon)
    {
        Pose p = crouched ? Crouched(mood, weapon) : Standing(mood, weapon);
        p.KneeL = new(-0.10f, 0, -1); p.KneeR = new(0.10f, 0, -1);
        p.HeelR = 0; p.DownL = p.DownR = 0;
        bool ready = mood >= SoldierMood.Alert;
        if (crouched)
        {
            p.Pelvis = new(0, 0.75f, 0.06f);
            p.Hip = new(19, -8, 0); p.Chest = new(38, -14, 0); p.Head = new(6, 0, 0);
            if (ready) { p.Shoulder(weapon, 4, -16); Tucked(ref p); } else p.Hold(new(0.14f, -0.27f, -0.24f), 34, -20, 4);
        }
        else if (pace == SoldierPace.Run)
        {
            // Forward into it, the weapon across his chest.
            p.Pelvis = new(0, 0.945f, 0);
            p.Hip = new(14, 0, 0); p.Chest = new(29, -6, 0); p.Head = new(5, 0, 0);
            p.Hold(new(0.13f, -0.23f, -0.23f), 68, -20, 8);
            Tucked(ref p);
        }
        else
        {
            // Upright, his head up and turning; ready he has the butt in his shoulder and the muzzle down before him.
            p.Pelvis = new(0, 0.985f, 0);
            p.Hip = new(3, ready ? -9 : -2, 0);
            p.Chest = new(ready ? mood == SoldierMood.Combat ? 9 : 6 : pace == SoldierPace.Patrol ? 4 : 7, ready ? -17 : -4, 0);
            p.Head = new(1, 0, 0);
            if (ready) { p.Shoulder(weapon, 10, mood == SoldierMood.Combat ? -26 : -40); Tucked(ref p); }
        }

        p.FootL = new(-0.145f, 3, -0.15f); p.FootR = new(0.145f, -5, -0.15f);
        return p;
    }

    /// <summary>From running to sprinting: further forward from the hips, his eyes still ahead, and the weapon higher and closer, where it does not knock against his thighs.</summary>
    public static void Sprinting(ref Pose p, float much)
    {
        Pose all = p;
        all.Pelvis = new(0, 0.930f, 0);
        all.Hip = new(20, 0, 0); all.Chest = new(38, -5, 0); all.Head = new(1, 0, 0);
        all.Hold(new(0.105f, -0.235f, -0.240f), 74, -22, 8);
        all.RightElbow = new(0.50f, -0.85f, 0.42f); all.LeftElbow = new(-0.42f, -0.9f, 0.32f);
        p = Pose.Lerp(p, all, much);
    }

    /// <summary>Elbows down along his ribs and not out like wings: less of him to hit, and nothing to catch on a door.</summary>
    private static void Tucked(ref Pose p) { p.RightElbow = new(0.34f, -1, 0.16f); p.LeftElbow = new(-0.16f, -1, 0.03f); }

    private static Pose Common() => new()
    {
        GunTurn = Quaternion.Identity, RightTurn = Quaternion.Identity, LeftTurn = Quaternion.Identity,
        RightOn = 1, LeftOn = 1,
        RightElbow = new(0.62f, -0.75f, 0.25f), LeftElbow = new(-0.55f, -0.85f, 0.05f),
        KneeL = new(-0.14f, 0, -1), KneeR = new(0.16f, 0, -1),
        LooseL = new(-0.14f, 0.11f, 0), LooseR = new(0.14f, 0.11f, 0),
    };
}
