using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>Where hips, chest and head are against where a posture has them: metres (right, up, behind) and degrees as in <see cref="Rig.Turn(Vector3)"/>.</summary>
public struct BodyShift
{
    public Vector3 Place, Hip, Chest, Head;

    public static BodyShift Lerp(in BodyShift a, in BodyShift b, float t) => new()
    {
        Place = a.Place.Lerp(b.Place, t), Hip = a.Hip.Lerp(b.Hip, t), Chest = a.Chest.Lerp(b.Chest, t), Head = a.Head.Lerp(b.Head, t),
    };

    public readonly BodyShift Times(float k) => new() { Place = Place * k, Hip = Hip * k, Chest = Chest * k, Head = Head * k };

    public readonly BodyShift Plus(in BodyShift o) => new() { Place = Place + o.Place, Hip = Hip + o.Hip, Chest = Chest + o.Chest, Head = Head + o.Head };

    public readonly BodyShift Mirrored() => new()
    {
        Place = Place with { X = -Place.X }, Hip = new(Hip.X, -Hip.Y, -Hip.Z), Chest = new(Chest.X, -Chest.Y, -Chest.Z), Head = new(Head.X, -Head.Y, -Head.Z),
    };

    public readonly void AddTo(ref Pose p)
    {
        p.Pelvis += Place; p.Hip += Hip; p.Chest += Chest; p.Head += Head;
    }
}

/// <summary>What one man really did, as numbers against time or distance. Written by <c>art/characters/motion/extract.py</c>; credits in SOURCES.md there.</summary>
public static class Recordings
{
    /// <summary>A stretch of body movement with its own clock.</summary>
    public sealed class Piece
    {
        public required string From { get; init; }
        public required BodyShift[] Body { get; init; }
        public float Every { get; init; }
        /// <summary>Of a start: when the first boot leaves the ground, in steps.</summary>
        public float Lift { get; init; }
        public float Seconds => (Body.Length - 1) * Every;

        /// <summary>At a share of its whole length, 0 to 1.</summary>
        public BodyShift At(float share)
        {
            float x = Mathf.Clamp(share, 0, 1) * (Body.Length - 1);
            int i = Math.Min((int)x, Body.Length - 2);
            return BodyShift.Lerp(Body[i], Body[i + 1], x - i);
        }
    }

    /// <summary>One boot in one stride. Everything runs 0 to 1 over its time in the air or on the ground.</summary>
    public sealed class BootTrack
    {
        /// <summary>Steps between putting it down and standing over it, and between that and lifting it; and how far it stands out from the middle.</summary>
        public float Land, Lift, Out;
        /// <summary>In the air: how much of the way it has gone, how far out of the straight line (right), how high, and its tilt.</summary>
        public float[] Go = null!, Side = null!, Rise = null!, Tilt = null!;
        /// <summary>On the ground: its tilt.</summary>
        public float[] Roll = null!;

        public BootTrack Mirrored() => new() { Land = Land, Lift = Lift, Out = Out, Go = Go, Side = Side.Select(x => -x).ToArray(), Rise = Rise, Tilt = Tilt, Roll = Roll };
    }

    /// <summary>Two steps: from standing over the left boot to standing over it again.</summary>
    public sealed class Stride
    {
        public required string From { get; init; }
        public float Speed, Step, Hip;
        public BodyShift[] Body = null!;
        public BootTrack[] Boots = null!;

        /// <param name="phase">Steps: 0 over the left boot, 1 over the right, 2 over the left again.</param>
        public BodyShift At(float phase)
        {
            float x = Mathf.PosMod(phase, 2) * Body.Length / 2;
            int i = (int)x;
            return BodyShift.Lerp(Body[i % Body.Length], Body[(i + 1) % Body.Length], x - i);
        }

        public Stride Mirrored()
        {
            int half = Body.Length / 2;
            return new Stride
            {
                From = From + " mirrored", Speed = Speed, Step = Step, Hip = Hip,
                Body = Body.Select((_, i) => Body[(i + half) % Body.Length].Mirrored()).ToArray(), Boots = new[] { Boots[1].Mirrored(), Boots[0].Mirrored() },
            };
        }
    }

    /// <summary>How the weapon is carried by somebody waiting: in both hands, in the right one, or it hangs on its sling.</summary>
    public enum Carry { Both, One, None }

    /// <summary>A free arm in the chest's frame: the palm, the way to the elbow from the shoulder, and the way the forearm points.</summary>
    public readonly record struct Arm(Vector3 Palm, Vector3 Elbow, Vector3 Fore);

    /// <summary>A stretch of somebody waiting: where he has his body (outright, about his place), where his feet stand (as in <see cref="Pose.FootL"/>) and what his hands do.</summary>
    public sealed class Idle
    {
        public required string From { get; init; }
        public float Every;
        public Carry Arms;
        public BodyShift[] Body = null!;
        public Vector3[][] Feet = null!;
        public float[][] Heels = null!;
        public Arm[][] Hands = null!;
        public float Seconds => (Body.Length - 1) * Every;
    }

    /// <summary>An arm by where its parts point, in the chest's frame, which fits an arm of any length.</summary>
    public readonly record struct Limb(Vector3 Upper, Vector3 Fore, Vector3 Fingers, Vector3 Palm)
    {
        public Limb Towards(in Limb o, float t) => new(Arc(Upper, o.Upper, t), Arc(Fore, o.Fore, t), Arc(Fingers, o.Fingers, t), Arc(Palm, o.Palm, t));

        public Limb Turned(Quaternion by) => new(by * Upper, by * Fore, by * Fingers, by * Palm);

        private static Vector3 Arc(Vector3 a, Vector3 b, float t)
        {
            a = a.Normalized(); b = b.Normalized();
            return t <= 0 || a.Dot(b) > 0.9999f ? a.Lerp(b, t).Normalized() : a.Dot(b) < -0.999f ? a.Lerp(b + new Vector3(0.02f, 0.03f, 0.01f), t).Normalized() : a.Slerp(b, t);
        }
    }

    /// <summary>A throw, whole: the body about where he stood and the way it goes, and both arms.</summary>
    public sealed class Throw
    {
        public required string From { get; init; }
        /// <summary>Seconds: between two pictures, and until it leaves the hand.</summary>
        public float Every, Lets;
        public BodyShift[] Body = null!;
        /// <summary>Left, right.</summary>
        public Limb[][] Arms = null!;
        public float Seconds => (Body.Length - 1) * Every;

        public (BodyShift Body, Limb Left, Limb Right) At(float time)
        {
            float x = Mathf.Clamp(time / Every, 0, Body.Length - 1.001f);
            int i = (int)x;
            return (BodyShift.Lerp(Body[i], Body[i + 1], x - i), Arms[0][i].Towards(Arms[0][i + 1], x - i), Arms[1][i].Towards(Arms[1][i + 1], x - i));
        }
    }

    /// <summary>Over the arm with a step, over the arm with both boots where they are, underhand.</summary>
    public static (Throw Far, Throw Half, Throw Under) Throws => Thrown.Value;
    private static readonly Lazy<(Throw, Throw, Throw)> Thrown = new(() =>
    {
        using JsonDocument file = JsonDocument.Parse(FileAccess.GetFileAsString("res://assets/soldiers/motion/throws.json"));
        Throw read(string kind)
        {
            JsonElement e = file.RootElement.GetProperty(kind);
            static Vector3 at(float[] v, int i) => new(v[i], v[i + 1], v[i + 2]);
            return new Throw
            {
                From = Name(e), Every = Number(e, "every"), Lets = Number(e, "lets"), Body = Shifts(e.GetProperty("body")),
                Arms = e.GetProperty("arms").EnumerateArray().Select(Numbers).Select(a => Enumerable.Range(0, a.Length / 12).Select(i => new Limb(at(a, i * 12), at(a, i * 12 + 3), at(a, i * 12 + 6), at(a, i * 12 + 9))).ToArray()).ToArray(),
            };
        }

        return (read("far"), read("half"), read("under"));
    });

    public static float Sample(float[] v, float share)
    {
        float x = Mathf.Clamp(share, 0, 1) * (v.Length - 1);
        int i = Math.Min((int)x, v.Length - 2);
        return Mathf.Lerp(v[i], v[i + 1], x - i);
    }

    /// <summary>By gait: walk, jog, run, crouched, and limping with a bad left leg. Each with its mirror image after it.</summary>
    public static Stride[][] Strides => Loaded.Value.Strides;
    /// <summary>Out of standing, two steps, the left boot first; and what is left to settle once the last boot, the left, is down.</summary>
    public static Piece[] Starts => Loaded.Value.Starts;
    public static Piece[] Stops => Loaded.Value.Stops;
    public static Piece[] Stands => Loaded.Value.Stands;
    /// <summary>People waiting, whole.</summary>
    public static Idle[] Idles => Loaded.Value.Idles;
    /// <summary>Something flies past his head.</summary>
    public static Piece Duck => Loaded.Value.Duck;
    /// <summary>Up, over and down again, the left boot first.</summary>
    public static Piece Over => Loaded.Value.Over;
    public static Piece[] Downs => Loaded.Value.Downs;
    public static Piece Up => Loaded.Value.Up;
    /// <summary>Collapsing backwards, and coming down on his front.</summary>

    private sealed record All(Stride[][] Strides, Piece[] Starts, Piece[] Stops, Piece[] Stands, Idle[] Idles, Piece Duck, Piece Over, Piece[] Downs, Piece Up);

    private static Idle ReadIdle(JsonElement e)
    {
        float[] numbers(JsonElement v) => v.EnumerateArray().Select(x => x.GetSingle()).ToArray();
        float[] body = numbers(e.GetProperty("body"));
        float[][] feet = e.GetProperty("feet").EnumerateArray().Select(numbers).ToArray(), hands = e.GetProperty("hands").EnumerateArray().Select(numbers).ToArray();
        static Vector3 at(float[] v, int i) => new(v[i], v[i + 1], v[i + 2]);
        return new Idle
        {
            From = e.GetProperty("from").GetString()!, Every = e.GetProperty("every").GetSingle(),
            Arms = e.GetProperty("arms").GetString() switch { "both" => Carry.Both, "one" => Carry.One, _ => Carry.None },
            Body = Enumerable.Range(0, body.Length / 12).Select(i => new BodyShift { Place = at(body, i * 12), Hip = at(body, i * 12 + 3), Chest = at(body, i * 12 + 6), Head = at(body, i * 12 + 9) }).ToArray(),
            Feet = feet.Select(f => Enumerable.Range(0, f.Length / 4).Select(i => at(f, i * 4)).ToArray()).ToArray(),
            Heels = feet.Select(f => Enumerable.Range(0, f.Length / 4).Select(i => f[i * 4 + 3]).ToArray()).ToArray(),
            Hands = hands.Select(h => Enumerable.Range(0, h.Length / 9).Select(i => new Arm(at(h, i * 9), at(h, i * 9 + 3), at(h, i * 9 + 6))).ToArray()).ToArray(),
        };
    }

    private static readonly Lazy<All> Loaded = new(Load);

    private static All Load()
    {
        using JsonDocument file = JsonDocument.Parse(FileAccess.GetFileAsString("res://assets/soldiers/motion/motion.json"));
        JsonElement root = file.RootElement;
        Stride[] strides(string kind) => root.GetProperty(kind).EnumerateArray().Select(ReadStride).SelectMany(s => new[] { s, s.Mirrored() }).ToArray();
        Piece[] pieces(string kind) => root.GetProperty(kind).EnumerateArray().Select(ReadPiece).ToArray();
        return new All(new[] { strides("walk"), strides("jog"), strides("run"), strides("crouch"), strides("limp") }, pieces("start"), pieces("stop"), pieces("stand"), root.GetProperty("idle").EnumerateArray().Select(ReadIdle).ToArray(),
            pieces("duck")[0], pieces("over")[0], pieces("down"), pieces("up")[0]);
    }

    private static Stride ReadStride(JsonElement e) => new()
    {
        From = Name(e), Speed = Number(e, "speed"), Step = Number(e, "step"), Hip = Number(e, "hip"), Body = Shifts(e.GetProperty("body")),
        Boots = e.GetProperty("feet").EnumerateArray().Select(f => new BootTrack
        {
            Land = Number(f, "land"), Lift = Number(f, "lift"), Out = Number(f, "out"), Go = Numbers(f.GetProperty("go")), Side = Numbers(f.GetProperty("side")), Rise = Numbers(f.GetProperty("rise")),
            Tilt = Numbers(f.GetProperty("tilt")), Roll = Numbers(f.GetProperty("roll")),
        }).ToArray(),
    };

    private static Piece ReadPiece(JsonElement e)
    {
        BodyShift[] body = Shifts(e.GetProperty("body"));
        return new Piece
        {
            From = Name(e), Body = body, Lift = e.TryGetProperty("lift", out JsonElement lift) ? lift.GetSingle() : 0,
            Every = e.TryGetProperty("every", out JsonElement every) ? every.GetSingle() : Number(e, "seconds") / (body.Length - 1),
        };
    }

    private static string Name(JsonElement e) => e.GetProperty("from").GetString() ?? "";

    private static float Number(JsonElement e, string name) => e.GetProperty(name).GetSingle();

    private static float[] Numbers(JsonElement e) => e.EnumerateArray().Select(x => x.GetSingle()).ToArray();

    private static BodyShift[] Shifts(JsonElement e) => Numbers(e).Chunk(12).Select(v => new BodyShift { Place = new(v[0], v[1], v[2]), Hip = new(v[3], v[4], v[5]), Chest = new(v[6], v[7], v[8]), Head = new(v[9], v[10], v[11]) }).ToArray();

    private static Vector3[] Places(JsonElement e) => Numbers(e).Chunk(3).Select(v => new Vector3(v[0], v[1], v[2])).ToArray();

    private static Quaternion[] Turns(JsonElement e) => Numbers(e).Chunk(4).Select(v => new Quaternion(v[0], v[1], v[2], v[3]).Normalized()).ToArray();
}
