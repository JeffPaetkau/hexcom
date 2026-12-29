using System;
using System.Runtime.CompilerServices;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>
/// A vector for the many thousand sums a falling body takes. Godot's own does the same, but the editor's build of its library is not optimised: there every sum is a call.
/// </summary>
internal struct V3
{
    public float X, Y, Z;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public V3(float x, float y, float z) => (X, Y, Z) = (x, y, z);

    public static V3 Zero => default;
    public static V3 Up => new(0, 1, 0);
    public static V3 Right => new(1, 0, 0);
    public static V3 Left => new(-1, 0, 0);
    public static V3 Forward => new(0, 0, -1);
    public static V3 Back => new(0, 0, 1);

    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static V3 operator +(in V3 a, in V3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static V3 operator -(in V3 a, in V3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static V3 operator -(in V3 a) => new(-a.X, -a.Y, -a.Z);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static V3 operator *(in V3 a, float s) => new(a.X * s, a.Y * s, a.Z * s);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static V3 operator /(in V3 a, float s) => a * (1 / s);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public readonly float Dot(in V3 b) => X * b.X + Y * b.Y + Z * b.Z;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public readonly V3 Cross(in V3 b) => new(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public readonly float LengthSquared() => X * X + Y * Y + Z * Z;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public readonly float Length() => MathF.Sqrt(LengthSquared());
    public readonly V3 Normalized() => LengthSquared() < 1e-20f ? default : this / Length();
    public readonly float DistanceTo(in V3 b) => (this - b).Length();
    public readonly float DistanceSquaredTo(in V3 b) => (this - b).LengthSquared();
    public readonly float AngleTo(in V3 b) => MathF.Atan2(Cross(b).Length(), Dot(b));
    public readonly V3 LimitLength(float most) => Length() is var l && l > most ? this * (most / l) : this;
    public readonly V3 Lerp(in V3 b, float s) => this + (b - this) * s;
    public readonly bool IsNothing => X == 0 && Y == 0 && Z == 0;

    public static implicit operator V3(Vector3 v) => new(v.X, v.Y, v.Z);
    public static implicit operator Vector3(in V3 v) => new(v.X, v.Y, v.Z);
}

/// <summary>A turn, for the same.</summary>
internal struct Q4
{
    public float X, Y, Z, W;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Q4(float x, float y, float z, float w) => (X, Y, Z, W) = (x, y, z, w);

    public Q4(in V3 axis, float angle)
    {
        (float s, float c) = MathF.SinCos(angle * 0.5f);
        (X, Y, Z, W) = (axis.X * s, axis.Y * s, axis.Z * s, c);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Q4 operator *(in Q4 a, in Q4 b) => new(a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y, a.W * b.Y + a.Y * b.W + a.Z * b.X - a.X * b.Z, a.W * b.Z + a.Z * b.W + a.X * b.Y - a.Y * b.X, a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static V3 operator *(in Q4 q, in V3 v)
    {
        float x = 2 * (q.Y * v.Z - q.Z * v.Y), y = 2 * (q.Z * v.X - q.X * v.Z), z = 2 * (q.X * v.Y - q.Y * v.X);
        return new V3(v.X + q.W * x + q.Y * z - q.Z * y, v.Y + q.W * y + q.Z * x - q.X * z, v.Z + q.W * z + q.X * y - q.Y * x);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Q4 operator -(in Q4 a) => new(-a.X, -a.Y, -a.Z, -a.W);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public readonly Q4 Inverse() => new(-X, -Y, -Z, W);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly Q4 Normalized()
    {
        float s = 1 / MathF.Sqrt(X * X + Y * Y + Z * Z + W * W);
        return new Q4(X * s, Y * s, Z * s, W * s);
    }

    /// <summary>Part of the way from one to the other, which are near each other.</summary>
    public readonly Q4 Towards(Q4 b, float share)
    {
        if (X * b.X + Y * b.Y + Z * b.Z + W * b.W < 0) b = -b;
        return new Q4(X + (b.X - X) * share, Y + (b.Y - Y) * share, Z + (b.Z - Z) * share, W + (b.W - W) * share).Normalized();
    }

    public static implicit operator Q4(Quaternion q) => new(q.X, q.Y, q.Z, q.W);
    public static implicit operator Quaternion(in Q4 q) => new(q.X, q.Y, q.Z, q.W);
}

/// <summary>And the few sums on single numbers.</summary>
internal static class M
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static float Min(float a, float b) => a < b ? a : b;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static float Max(float a, float b) => a > b ? a : b;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static float Abs(float a) => MathF.Abs(a);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static float Clamp(float a, float least, float most) => a < least ? least : a > most ? most : a;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static float Lerp(float a, float b, float s) => a + (b - a) * s;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static float Sign(float a) => a > 0 ? 1 : a < 0 ? -1 : 0;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float SmoothStep(float from, float to, float x)
    {
        x = Clamp((x - from) / (to - from), 0, 1);
        return x * x * (3 - 2 * x);
    }

    public static float Rad(float degrees) => degrees * (MathF.PI / 180);
}
