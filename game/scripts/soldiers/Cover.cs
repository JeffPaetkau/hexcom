using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>What a side of his hex gives him.</summary>
public enum CoverKind { None, Half, Full }

/// <summary>Where he can look and shoot past something high, as he faces it.</summary>
public enum Corner { None, Left, Right }

/// <summary>The cover a man makes use of where he stands.</summary>
/// <param name="Kind">Half: down behind it, his head just over it. Full: his shoulder or back to it. None: bent, ready, turned the way the danger is.</param>
/// <param name="Bearing">Compass bearing from him to what he has before him, degrees: the side of the hex it stands on, or any way. The figure turns to the wall as it really lies.</param>
/// <param name="Corner">The end of it he keeps to. None: he looks himself for one within a step, and if there is none he keeps his back to it.</param>
public readonly record struct Cover(CoverKind Kind, float Bearing, Corner Corner = Corner.None)
{
    /// <summary>By the side of the hex, 0 to 5 as in <c>Hex.Directions</c>.</summary>
    public static Cover Side(CoverKind kind, int side, Corner corner = Corner.None) => new(kind, BearingOf(side), corner);

    /// <summary>Compass bearing of a side of a hex.</summary>
    public static float BearingOf(int side) => Mathf.PosMod(120 + 60 * side, 360);
}
