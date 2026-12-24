using System.Linq;
using Godot;

namespace Hexcom.Game;

/// <summary>
/// Hangs a weapon on a soldier: his skeleton carries a bone <c>socket.&lt;name&gt;</c> for every place a thing can
/// go (hand_R, hand_L, stock, ready, back, holster) and a weapon carries a node of the same name for the point of it that goes there.
/// </summary>
/// <remarks>
/// Both are written by art/characters/sgt_morgan/scripts/godot/figure.py from scripts/stages/sockets.json, the one place the
/// frames are defined. A weapon's own origin is its grip, so in the right hand it needs no offset, and any weapon made the same way fits.
/// </remarks>
public static class Equipment
{
    /// <summary>
    /// Puts <paramref name="weapon"/> on the figure's socket, taking it off whatever it hung on before. Returns the node it hangs from,
    /// or null if the figure has no such socket (a .glb from before 2026-12-23).
    /// </summary>
    public static BoneAttachment3D? Hang(Node figure, Node3D weapon, string socket)
    {
        if (figure.FindChildren("*", "Skeleton3D", true, false).FirstOrDefault() is not Skeleton3D skeleton) return null;
        var bone = "socket." + socket;
        if (skeleton.FindBone(bone) < 0) return null;

        // Dots are not allowed in node names.
        var name = "Socket_" + socket;
        if (skeleton.GetNodeOrNull<BoneAttachment3D>(name) is not { } hook)
        {
            hook = new BoneAttachment3D { Name = name };
            skeleton.AddChild(hook);
            hook.BoneName = bone;
        }

        weapon.GetParent()?.RemoveChild(weapon);
        hook.AddChild(weapon);
        weapon.Transform = weapon.FindChild(socket, true, false) is Node3D point ? Local(weapon, point).AffineInverse() : Transform3D.Identity;
        return hook;
    }

    /// <summary>A point's transform in its weapon's own frame, whether or not either is in the tree yet.</summary>
    private static Transform3D Local(Node3D weapon, Node3D point)
    {
        var t = Transform3D.Identity;
        for (Node node = point; node != weapon && node is Node3D n; node = n.GetParent()) t = n.Transform * t;
        return t;
    }
}
