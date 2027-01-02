using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>
/// A whole posture in a handful of numbers a person can write. Everything blends, so an action is a few of these with
/// times between them. The joints are worked out from it by <see cref="PoseSolver"/>.
/// </summary>
/// <remarks>
/// Metres and degrees in the soldier's own space: x to his right, y up, z behind him. Turns are (leaning forward,
/// turning to his left, leaning to his right).
/// </remarks>
public struct Pose
{
    /// <summary>The hip joints' middle; y is its height off the floor.</summary>
    public Vector3 Pelvis;
    public Vector3 Hip;
    /// <summary>The chest's turn from upright, not from the hips: the body between takes up the difference.</summary>
    public Vector3 Chest;
    /// <summary>Where he looks, also from upright.</summary>
    public Vector3 Head;

    /// <summary>The weapon's grip and turn in the chest's frame, whose origin is between the shoulders.</summary>
    public Vector3 Gun;
    public Quaternion GunTurn;
    /// <summary>1: the butt is in the shoulder and the barrel points at the target exactly.</summary>
    public float Aiming;
    /// <summary>1: the weapon hangs on his back.</summary>
    public float Slung;

    public float RightOn, LeftOn;
    /// <summary>Free hands: the palm's place and turn (fingers along x, palm facing z) in the chest's frame.</summary>
    public Vector3 RightHand, LeftHand;
    public Quaternion RightTurn, LeftTurn;
    /// <summary>Moves the left hand from its place on the weapon, in the weapon's frame.</summary>
    public Vector3 LeftSlide;
    /// <summary>Which way the elbows point, in the chest's frame.</summary>
    public Vector3 RightElbow, LeftElbow;
    /// <summary>0 a fist round a grip, 1 a flat hand.</summary>
    public float RightOpen, LeftOpen;
    /// <summary>1: his hands are busy with something small, and no wrist is bent further than half a right angle.</summary>
    public float Supple;
    /// <summary>A left palm that is on something: where, from his own feet, and how much that counts. His body may be lower or further off than the pose has it.</summary>
    public Vector3 LeftPlace;
    public float LeftPlaced;
    /// <summary>1 with the butt in the shoulder, whatever he has on there.</summary>
    public float Butted;

    /// <summary>Where the balls of his feet stand when he is still: x, z and the turn of the foot in y.</summary>
    public Vector3 FootL, FootR;
    /// <summary>How far the heel is raised, degrees.</summary>
    public float HeelL, HeelR;
    public Vector3 KneeL, KneeR;
    /// <summary>1: that knee is on the ground before its boot and carries him, so that his hips can only be a thigh's length from it.</summary>
    public float DownL, DownR;
    /// <summary>0 at his ease, 1 when he may be shot at: shoulders up, head down between them and forward.</summary>
    public float Tense;

    /// <summary>1: the feet leave the ground and go where <see cref="LooseL"/> says (ankles), as when climbing or falling.</summary>
    public float Loose;
    public Vector3 LooseL, LooseR;
    public float PointL, PointR;

    /// <summary>All of him as somebody recorded it, laid over everything above by <see cref="Real"/>, 0 to 1.</summary>
    public WholeBody? Body;
    public float Real;

    public static Pose Lerp(in Pose a, in Pose b, float t)
    {
        if (t <= 0) return a;
        if (t >= 1) return b;
        return new Pose
        {
            Pelvis = a.Pelvis.Lerp(b.Pelvis, t),
            Hip = a.Hip.Lerp(b.Hip, t),
            Chest = a.Chest.Lerp(b.Chest, t),
            Head = a.Head.Lerp(b.Head, t),
            Gun = a.Gun.Lerp(b.Gun, t),
            GunTurn = Mix(a.GunTurn, b.GunTurn, t),
            Aiming = Mathf.Lerp(a.Aiming, b.Aiming, t),
            Slung = Mathf.Lerp(a.Slung, b.Slung, t),
            Butted = Mathf.Lerp(a.Butted, b.Butted, t),
            LeftPlace = a.LeftPlaced <= 0 ? b.LeftPlace : b.LeftPlaced <= 0 ? a.LeftPlace : a.LeftPlace.Lerp(b.LeftPlace, t),
            LeftPlaced = Mathf.Lerp(a.LeftPlaced, b.LeftPlaced, t),
            RightOn = Mathf.Lerp(a.RightOn, b.RightOn, t),
            LeftOn = Mathf.Lerp(a.LeftOn, b.LeftOn, t),
            RightHand = a.RightHand.Lerp(b.RightHand, t),
            LeftHand = a.LeftHand.Lerp(b.LeftHand, t),
            RightTurn = Mix(a.RightTurn, b.RightTurn, t),
            LeftTurn = Mix(a.LeftTurn, b.LeftTurn, t),
            LeftSlide = a.LeftSlide.Lerp(b.LeftSlide, t),
            RightElbow = a.RightElbow.Lerp(b.RightElbow, t),
            LeftElbow = a.LeftElbow.Lerp(b.LeftElbow, t),
            Supple = Mathf.Lerp(a.Supple, b.Supple, t), RightOpen = Mathf.Lerp(a.RightOpen, b.RightOpen, t),
            LeftOpen = Mathf.Lerp(a.LeftOpen, b.LeftOpen, t),
            FootL = a.FootL.Lerp(b.FootL, t),
            FootR = a.FootR.Lerp(b.FootR, t),
            HeelL = Mathf.Lerp(a.HeelL, b.HeelL, t),
            HeelR = Mathf.Lerp(a.HeelR, b.HeelR, t),
            KneeL = a.KneeL.Lerp(b.KneeL, t),
            KneeR = a.KneeR.Lerp(b.KneeR, t),
            DownL = Mathf.Lerp(a.DownL, b.DownL, t), DownR = Mathf.Lerp(a.DownR, b.DownR, t), Tense = Mathf.Lerp(a.Tense, b.Tense, t),
            Loose = Mathf.Lerp(a.Loose, b.Loose, t),
            LooseL = a.LooseL.Lerp(b.LooseL, t),
            LooseR = a.LooseR.Lerp(b.LooseR, t),
            PointL = Mathf.Lerp(a.PointL, b.PointL, t),
            PointR = Mathf.Lerp(a.PointR, b.PointR, t),
            Body = b.Body ?? a.Body, Real = Mathf.Lerp(a.Real, b.Real, t),
        };
    }

    private static Quaternion Mix(Quaternion a, Quaternion b, float t) => a.Normalized().Slerp(b.Normalized(), t).Normalized();

    /// <summary>Puts the grip at <paramref name="at"/> (from the shoulders, upright axes) with the barrel <paramref name="left"/> and <paramref name="up"/> degrees off straight ahead.</summary>
    public void Hold(Vector3 at, float left, float up, float roll = 0)
    {
        Basis chest = Rig.Turn(Chest);
        Gun = chest.Inverse() * at; Butted = 0;
        GunTurn = (chest.Inverse() * Rig.Turn(-up, left, roll)).GetRotationQuaternion();
    }

    /// <summary>Lets him down on the knee he kneels on until his hips are that high: the lower, the further back they are, over his heel.</summary>
    public void Kneel(float high)
    {
        bool right = DownR >= DownL;
        Vector3 foot = right ? FootR : FootL, knee = PoseSolver.Knee(new FootState { Ball = new(foot.X, 0, foot.Z), Yaw = foot.Y, Pitch = right ? HeelR : HeelL });
        Vector3 socket = Rig.Turn(Hip) * Rig.Offset(right ? Rig.ThighR : Rig.ThighL);
        float up = high + socket.Y - knee.Y, aside = Pelvis.X + socket.X - knee.X;
        Pelvis.Y = high;
        Pelvis.Z = knee.Z - socket.Z + Mathf.Sqrt(Mathf.Max(0, PoseSolver.ThighLength * PoseSolver.ThighLength - up * up - aside * aside));
    }

    /// <summary>The weapon hangs on its sling down the front of him, both hands off it.</summary>
    public void Hang()
    {
        Butted = 0;
        Gun = new(0.10f, -0.30f, -0.205f);
        GunTurn = Rig.Turn(56, 34, 14).GetRotationQuaternion();
        RightOn = LeftOn = 0;
    }

    /// <summary>His hands rest on it, low across him.</summary>
    public void Rest()
    {
        Butted = 0;
        Gun = new(0.13f, -0.375f, -0.205f);
        GunTurn = Rig.Turn(36, 52, 8).GetRotationQuaternion();
    }

    /// <summary>Puts the butt in the shoulder with the barrel at these angles.</summary>
    public void Shoulder(WeaponSpec weapon, float left, float up, float roll = 0)
    {
        Basis chest = Rig.Turn(Chest), barrel = Rig.Turn(-up, left, roll);
        Butted = 1;
        Gun = PoseSolver.Hollow - chest.Inverse() * (barrel * weapon.Butt);
        GunTurn = (chest.Inverse() * barrel).GetRotationQuaternion();
    }

    /// <summary>A free right hand: palm centre, where the fingers point and where the palm faces, all in the chest's frame.</summary>
    public void Right(Vector3 at, Vector3 fingers, Vector3 palm)
    {
        RightOn = 0; RightHand = at; RightTurn = Palm(fingers, palm);
    }

    public void Left(Vector3 at, Vector3 fingers, Vector3 palm)
    {
        LeftOn = 0; LeftHand = at; LeftTurn = Palm(fingers, palm);
    }

    public static Quaternion Palm(Vector3 fingers, Vector3 palm)
    {
        Vector3 x = fingers.Normalized();
        Vector3 z = (palm - x * palm.Dot(x)).Normalized();
        return new Basis(x, z.Cross(x), z).GetRotationQuaternion();
    }
}

/// <summary>Joints and turns of a whole man in the soldier's space, for what no posture can say: a body falling.</summary>
public sealed class WholeBody
{
    public Vector3 Pelvis;
    public Quaternion Hip = Quaternion.Identity, Chest = Quaternion.Identity, Head = Quaternion.Identity;
    /// <summary>Left, right.</summary>
    /// <summary>How much of a free hand's place is said here, left and right; the rest is the posture's.</summary>
    public readonly float[] Arm = { 1, 1 };

    /// <summary>1: elbows and knees are where they are said to be, to the centimetre, and not only on that side of him.</summary>
    public float Exact;

    /// <summary>All of him turned about where he stands.</summary>
    public void Turn(float radians)
    {
        if (Mathf.Abs(radians) < 1e-4f) return;
        var by = new Quaternion(Vector3.Up, radians);
        Pelvis = by * Pelvis; Hip = (by * Hip).Normalized(); Chest = (by * Chest).Normalized(); Head = (by * Head).Normalized();
        foreach (Vector3[] joints in new[] { Ankle, Toe, Knee, Hand, Elbow }) for (int i = 0; i < 2; i++) joints[i] = by * joints[i];
    }

    public readonly Vector3[] Ankle = new Vector3[2], Toe = new Vector3[2], Knee = new Vector3[2], Hand = new Vector3[2], Elbow = new Vector3[2];
}
