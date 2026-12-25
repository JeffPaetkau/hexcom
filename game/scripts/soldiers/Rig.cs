using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>
/// The skeleton: 23 bones, every one of them unturned at rest, so a bone's pose is simply how far it has turned in
/// the soldier's own space. He stands on the origin facing -Z, his right is +X.
/// </summary>
/// <remarks>
/// The joints are Sgt. Morgan's (MPFB's), measured from his exported rig, with the sole of the boot on the floor.
/// <c>art/characters/tactical/rig.py</c> holds the same numbers for the meshes' weights: change both or neither.
/// </remarks>
public static class Rig
{
    public const int Pelvis = 0, Spine = 1, Chest = 2, Neck = 3, Head = 4;
    public const int ClavicleL = 5, UpperArmL = 6, LowerArmL = 7, HandL = 8, FingersL = 9;
    public const int ClavicleR = 10, UpperArmR = 11, LowerArmR = 12, HandR = 13, FingersR = 14;
    public const int ThighL = 15, ShinL = 16, FootL = 17, ToesL = 18;
    public const int ThighR = 19, ShinR = 20, FootR = 21, ToesR = 22;
    public const int Count = 23;

    public static readonly string[] Names =
    {
        "Pelvis", "Spine", "Chest", "Neck", "Head",
        "Clavicle.L", "UpperArm.L", "LowerArm.L", "Hand.L", "Fingers.L",
        "Clavicle.R", "UpperArm.R", "LowerArm.R", "Hand.R", "Fingers.R",
        "Thigh.L", "Shin.L", "Foot.L", "Toes.L",
        "Thigh.R", "Shin.R", "Foot.R", "Toes.R",
    };

    public static readonly int[] Parents =
    {
        -1, 0, 1, 2, 3,
        2, 5, 6, 7, 8,
        2, 10, 11, 12, 13,
        0, 15, 16, 17,
        0, 19, 20, 21,
    };

    /// <summary>Where each joint is when he stands in the A-pose the meshes were made in.</summary>
    public static readonly Vector3[] Rest =
    {
        new(0, 1.0269f, 0.0146f), new(0, 1.1288f, 0.0369f), new(0, 1.2664f, 0.0406f), new(0, 1.6276f, -0.0026f), new(0, 1.7203f, -0.0332f),
        new(-0.0241f, 1.5488f, -0.0184f), new(-0.2114f, 1.5199f, -0.0076f), new(-0.4393f, 1.2686f, -0.0112f), new(-0.5746f, 1.1397f, -0.2029f), new(-0.6210f, 1.0880f, -0.2880f),
        new(0.0241f, 1.5488f, -0.0184f), new(0.2114f, 1.5199f, -0.0076f), new(0.4393f, 1.2686f, -0.0112f), new(0.5746f, 1.1397f, -0.2029f), new(0.6210f, 1.0880f, -0.2880f),
        new(-0.1125f, 1.0269f, 0.0146f), new(-0.1582f, 0.5706f, -0.0198f), new(-0.1996f, 0.1117f, 0.0f), new(-0.1720f, 0.0620f, -0.1514f),
        new(0.1125f, 1.0269f, 0.0146f), new(0.1582f, 0.5706f, -0.0198f), new(0.1996f, 0.1117f, 0.0f), new(0.1720f, 0.0620f, -0.1514f),
    };

    /// <summary>The middle of the palm at rest: X along the fingers, Z out of the palm, the thumb on -Y (right) or +Y (left).</summary>
    public static readonly Transform3D PalmR = new(new Basis(new Vector3(0.429f, -0.473f, -0.769f), new Vector3(0.501f, -0.584f, 0.639f), new Vector3(-0.751f, -0.660f, -0.013f)).Orthonormalized(), new Vector3(0.5868f, 1.0880f, -0.2571f));
    public static readonly Transform3D PalmL = new(new Basis(new Vector3(-0.429f, -0.473f, -0.769f), new Vector3(0.501f, 0.584f, -0.639f), new Vector3(0.751f, -0.660f, -0.013f)).Orthonormalized(), new Vector3(-0.5868f, 1.0880f, -0.2571f));

    /// <summary>Midway between the shoulder joints: the origin of the frame weapons and free hands are placed in.</summary>
    public static readonly Vector3 Shoulders = new(0, 1.5199f, -0.0076f);

    /// <summary>The sole under the ball of the foot, and under the heel, from the ankle joint. The ankle is <see cref="AnkleHeight"/> up.</summary>
    public const float BallAhead = 0.150f, HeelBehind = 0.070f, AnkleHeight = 0.1117f;

    public static Vector3 Offset(int bone) => Parents[bone] < 0 ? Rest[bone] : Rest[bone] - Rest[Parents[bone]];

    /// <summary>A turn in degrees: x leans forward, y turns to his left, z leans to his right.</summary>
    public static Basis Turn(Vector3 degrees) => Turn(degrees.X, degrees.Y, degrees.Z);

    public static Basis Turn(float forward, float left, float right) =>
        new Basis(Vector3.Up, Mathf.DegToRad(left)) * new Basis(Vector3.Right, -Mathf.DegToRad(forward)) * new Basis(Vector3.Back, -Mathf.DegToRad(right));

    public static Skeleton3D Build()
    {
        var skeleton = new Skeleton3D { Name = "Skeleton" };
        for (int i = 0; i < Count; i++)
        {
            skeleton.AddBone(Names[i].Replace('.', '_'));
            skeleton.SetBoneParent(i, Parents[i]);
            skeleton.SetBoneRest(i, new Transform3D(Basis.Identity, Offset(i)));
            skeleton.SetBonePosePosition(i, Offset(i));
        }

        return skeleton;
    }

    public static Skin BuildSkin()
    {
        var skin = new Skin();
        for (int i = 0; i < Count; i++)
        {
            skin.AddBind(i, new Transform3D(Basis.Identity, -Rest[i]));
        }

        return skin;
    }
}
