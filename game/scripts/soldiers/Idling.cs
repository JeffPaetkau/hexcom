using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>Something near a man with time on his hands that he can sit on or lean against.</summary>
/// <param name="Edge">The middle of the edge he gets, in the world, at the height of its top.</param>
/// <param name="Out">Away from it, level.</param>
public readonly record struct Seat(Vector3 Edge, Vector3 Out)
{
    /// <summary>How far in from the edge, and how far to either side, he puts his hands: leaning on it, and with his back to it.</summary>
    internal const float In = 0.10f, Wide = 0.24f, Behind = 0.05f, Apart = 0.34f;

    /// <summary>The nearest edge he can sit down on, lean against or lean on, from where he stands, where nothing lies in the way of his hands.</summary>
    /// <param name="yaw">The way he has to face: he does not turn his back on it.</param>
    /// <param name="things">All that stands there, and whether it is a bunk, which gives.</param>
    public static Seat? Near(Vector3 at, float yaw, IEnumerable<(Block Of, bool Bunk)> things)
    {
        var all = things.ToList();
        Seat? best = null;
        float least = 9;
        Vector2 flat = new(at.X, at.Z), fore = new(-Mathf.Sin(yaw), -Mathf.Cos(yaw));
        foreach ((Block box, bool bunk) in all)
        {
            float high = box.High - at.Y;
            if (high is < 0.40f or > 1.01f || Mathf.Min(box.Along, box.Across) < 0.18f) continue;
            Vector2 across = new(box.Way.Y, -box.Way.X), off = flat - box.Middle, own = new(off.Dot(box.Way), off.Dot(across));
            for (int side = 0; side < 4; side++)
            {
                bool ends = side < 2;
                float sign = side % 2 == 0 ? 1 : -1, half = ends ? box.Along : box.Across, wide = ends ? box.Across : box.Along;
                if (wide < 0.32f || bunk && wide < 0.8f) continue;
                Vector2 outward = (ends ? box.Way : across) * sign, along = ends ? across : box.Way;
                float from = (ends ? own.X : own.Y) * sign - half;
                if (from < 0.05f) continue;
                float facing = outward.Dot(fore);
                // Not across it: with his back to it he sits, facing it he leans on it, if it is high enough.
                if (facing is > -0.26f and < 0.2f || facing <= -0.26f && high < 0.64f) continue;
                float straight = ends ? own.Y : own.X;
                for (int k = -3; k <= 3; k++)
                {
                    float place = Mathf.Clamp(straight + 0.11f * k, -wide + 0.32f, wide - 0.32f);
                    Vector2 edge = box.Middle + outward * half + along * place;
                    float far = edge.DistanceTo(flat) + (high < 0.64f ? 0 : 0.1f) + (facing > 0 ? (1 - facing) * 0.2f : 0);
                    if (far >= 0.85f) continue;
                    // A desk's own foot is no place to sit, nor one under something else; and rather a step further than a hand in somebody's plate.
                    if (Taken(edge - outward * 0.06f, 0.02f, 0.03f, 0.5f) || Taken(edge + outward * 0.20f, 0.05f, -0.15f, 0.5f)) continue;
                    (float in_, float apart) = facing <= -0.26f ? (In, Wide) : (Behind, Apart);
                    foreach (int s in stackalloc[] { -1, 1 }) if (high >= 0.64f && Taken(edge - outward * in_ + along * apart * s, 0.09f, 0.004f, 0.12f)) far += 0.4f;
                    if (far >= least) continue;
                    least = far;
                    best = new(new Vector3(edge.X, box.High, edge.Y), new Vector3(outward.X, 0, outward.Y));
                }

                bool Taken(Vector2 spot, float round, float over, float upTo)
                {
                    foreach ((Block b, _) in all)
                    {
                        if (b.High <= box.High + over || b.Low >= box.High + upTo) continue;
                        Vector2 o = spot - b.Middle;
                        if (Mathf.Abs(o.Dot(b.Way)) < b.Along + round && Mathf.Abs(o.Cross(b.Way)) < b.Across + round) return true;
                    }

                    return false;
                }
            }
        }

        return best;
    }
}

/// <summary>
/// What somebody does who has stood there for an hour and expects nothing: whole recorded stretches of people waiting (<see cref="Recordings.Idles"/>),
/// weight on one leg, a few steps and back, a hand on the hip while the rifle hangs. Every man goes through them in an order of his own.
/// </summary>
internal sealed class Idling
{
    private static int _men;

    private readonly RandomNumberGenerator _luck;
    private readonly int _man = _men++;
    private int _at, _was = -1, _count;
    private float _time, _over = 1, _wasTime;
    private bool _mirror, _wasMirror;

    private const float Between = 1.7f;

    public Idling(RandomNumberGenerator luck)
    {
        _luck = luck;
        // Two men who come after one another never begin alike.
        _at = _man * 7 % Recordings.Idles.Length; _mirror = _man % 2 == 1;
        _time = luck.RandfRange(0, Recordings.Idles[_at].Seconds * 0.6f);
    }

    public void Go(float life)
    {
        Recordings.Idle now = Recordings.Idles[_at];
        _time += life; _wasTime += life;
        _over = Mathf.MoveToward(_over, 1, life / Between);
        if (_time < now.Seconds - Between) return;
        (_was, _wasTime, _wasMirror) = (_at, _time, _mirror);
        _count++;
        _at = (_at + 1 + (int)(_luck.Randi() % (uint)(Recordings.Idles.Length - 1))) % Recordings.Idles.Length;
        _mirror = _luck.Randf() < 0.5f; _time = 0; _over = 0;
    }

    /// <param name="room">1 in the open; towards 0 he has no room to walk about in.</param>
    public Pose Now(WeaponSpec weapon, float room)
    {
        Pose p = Read(Recordings.Idles[_at], _time, _mirror, weapon, room);
        if (_over >= 1 || _was < 0) return p;
        // The feet go straight on to where the next one has them: he steps there.
        Pose q = Pose.Lerp(Read(Recordings.Idles[_was], _wasTime, _wasMirror, weapon, room), p, _over * _over * (3 - 2 * _over));
        (q.FootL, q.FootR) = _over < 0.35f ? (q.FootL, q.FootR) : (p.FootL, p.FootR);
        if (_over < 0.35f) { Pose o = Read(Recordings.Idles[_was], _wasTime, _wasMirror, weapon, room); (q.FootL, q.FootR) = (o.FootL, o.FootR); }
        return q;
    }

    private static Pose Read(Recordings.Idle idle, float time, bool mirror, WeaponSpec weapon, float room)
    {
        float x = Mathf.Clamp(time / idle.Every, 0, idle.Body.Length - 1.001f), f = x - (int)x;
        int i = (int)x, step = f < 0.5f ? i : i + 1;
        Pose p = Postures.Standing(SoldierMood.Relaxed, weapon);
        BodyShift b = BodyShift.Lerp(idle.Body[i], idle.Body[i + 1], f);
        if (mirror) b = b.Mirrored();
        Vector3 l = idle.Feet[0][step], r = idle.Feet[1][step];
        float hl = idle.Heels[0][step], hr = idle.Heels[1][step];
        if (mirror) (l, r, hl, hr) = (Other(r), Other(l), hr, hl);
        if (room < 1)
        {
            // By a wall he does all of it on the spot.
            Vector3 stay = new(b.Place.X * (1 - room), 0, b.Place.Z * (1 - room));
            b.Place -= stay; l -= stay; r -= stay;
        }

        p.Pelvis = b.Place; p.Hip = b.Hip; p.Chest = b.Chest; p.Head = b.Head;
        p.FootL = l; p.FootR = r; p.HeelL = hl; p.HeelR = hr;
        float turn = Mathf.DegToRad(b.Hip.Y);
        p.KneeL = new Vector3(-0.12f, 0, -1).Rotated(Vector3.Up, turn); p.KneeR = new Vector3(0.12f, 0, -1).Rotated(Vector3.Up, turn);
        // The weapon goes with the chest, low across him, and his right hand stays on it: nobody has a sling to be seen. The left leaves it only for something
        // well away from it; the man recorded had no weapon, and a hand open beside it looks as if he had dropped it.
        p.Rest();
        if (idle.Arms != Recordings.Carry.Both)
        {
            const int side = 0;
            Recordings.Arm[] arm = idle.Hands[mirror ? 1 - side : side];
            Vector3 palm = arm[i].Palm.Lerp(arm[i + 1].Palm, f), elbow = arm[i].Elbow.Lerp(arm[i + 1].Elbow, f), fore = arm[i].Fore.Lerp(arm[i + 1].Fore, f);
            if (mirror) { palm.X = -palm.X; elbow.X = -elbow.X; fore.X = -fore.X; }
            Vector3 inward = new Vector3(-palm.X, 0, -palm.Z * 0.6f).Normalized();
            float off = (palm - (p.Gun + new Basis(p.GunTurn) * weapon.GripLeft.Origin)).Length(), on = p.LeftOn * (1 - Mathf.SmoothStep(0.30f, 0.42f, off));
            if (on < 1) { Vector3 rest = p.LeftElbow; p.Left(palm, fore, inward); p.LeftElbow = (elbow * 3).Lerp(rest, on); p.LeftOpen = 0.35f * (1 - on); p.LeftOn = on; }
        }

        return p;

        static Vector3 Other(Vector3 foot) => new(-foot.X, -foot.Y, foot.Z);
    }

    /// <summary>Sitting on the edge of something, half sitting on something higher, or leaning on it with both hands: his own small doings laid over it.</summary>
    /// <param name="edge">The edge in his own space, and the way out from it.</param>
    public Pose At(Vector3 edge, Vector3 outward, WeaponSpec weapon)
    {
        Pose own = Now(weapon, 0), p = Postures.Standing(SoldierMood.Relaxed, weapon);
        float high = edge.Y, face = Mathf.Atan2(-outward.X, -outward.Z), deg = Mathf.RadToDeg(face);
        Vector3 side = new(-outward.Z, 0, outward.X);
        Vector3 spot(float outwards, float right) => new Vector3(edge.X, 0, edge.Z) + outward * outwards + side * right;
        // What the recorded man did with his head and shoulders, about the way this one faces.
        BodyShift stir = new() { Hip = own.Hip * 0.25f, Chest = own.Chest * 0.45f, Head = own.Head * 0.8f, Place = Vector3.Zero };
        bool low = high < 0.64f;
        bool lean = _man % 3 == 0;
        if (deg is > 105 or < -105)
        {
            // Facing it: bent over it, both hands flat on the top.
            deg = Mathf.Wrap(deg + 180, -180, 180);
            Vector3 fore = -outward, right = -side;
            Vector3 at(float back, float r) => new Vector3(edge.X, 0, edge.Z) + outward * back + right * r;
            Vector3 hips = at(0.40f, 0);
            p.Pelvis = hips with { Y = 0.965f };
            p.Hip = new(18, deg, 0); p.Chest = new(34, deg, 0); p.Head = new(20, deg, 0);
            Vector3 l = at(0.40f, -0.16f), r2 = at(0.52f, 0.17f);
            p.FootL = new(l.X, deg + 8, l.Z); p.FootR = new(r2.X, deg - 14, r2.Z); p.HeelR = 0;
            p.KneeL = p.KneeR = fore;
            // On his back: hanging in front of him it would be in the table.
            p.Hang(); p.Slung = 1;
            Basis chest = Rig.Turn(p.Chest + stir.Chest with { X = 0 }).Transposed();
            // From between the shoulders, which are about half a metre above the hips along his back.
            Vector3 shoulders = p.Pelvis + Rig.Turn(p.Chest) * new Vector3(0, 0.49f, 0);
            Vector3 hand(float r) => chest * (at(-Seat.In, r) + Vector3.Up * (high + 0.035f) - shoulders);
            p.Left(hand(-Seat.Wide), chest * (fore - right * 0.3f), chest * Vector3.Down); p.Right(hand(Seat.Wide), chest * (fore + right * 0.3f), chest * Vector3.Down);
            p.LeftElbow = new(-0.8f, -0.3f, 0.5f); p.RightElbow = new(0.8f, -0.3f, 0.5f); p.LeftOpen = p.RightOpen = 0.9f;
            stir.Hip = Vector3.Zero; stir.Chest *= 0; stir.Head = own.Head * 0.55f;
        }
        else
        {
            float sits = low ? 0.10f : 0.05f, pelvis = high + (low ? 0.115f : 0.085f), feet = low ? 0.44f : 0.36f;
            p.Pelvis = spot(low ? -0.16f : 0.02f, 0) with { Y = pelvis };
            p.Hip = new(low ? -4 : 2, deg, 0); p.Chest = new(low ? 26 : 9, deg, 0); p.Head = new(low ? 12 : 6, deg, 0);
            Vector3 l = spot(feet, -0.17f), r2 = spot(feet - (low ? 0.06f : -0.10f), 0.16f);
            p.FootL = new(l.X, deg + 12, l.Z); p.FootR = new(r2.X, deg - 10, r2.Z); p.HeelR = 0;
            p.KneeL = outward - side * 0.35f + Vector3.Up * 0.6f; p.KneeR = outward + side * 0.35f + Vector3.Up * 0.6f;
            if (low)
            {
                // The rifle across his thighs, his forearms on it.
                Hold(new(0.16f, -0.36f, -0.26f), 74, -4);
            }
            else if (lean) Hold(new(0.13f, -0.35f, -0.22f), 58, -30);
            else
            {
                p.Hang();
                Basis chest = Rig.Turn(p.Chest).Transposed();
                Vector3 shoulders = p.Pelvis + Rig.Turn(p.Chest) * new Vector3(0, 0.49f, 0);
                Vector3 hand(float r) => chest * (spot(-Seat.Behind, r) + Vector3.Up * (high + 0.035f) - shoulders);
                p.Left(hand(-Seat.Apart), chest * outward, chest * Vector3.Down); p.Right(hand(Seat.Apart), chest * outward, chest * Vector3.Down);
                p.LeftElbow = new(-0.7f, -0.2f, 1); p.RightElbow = new(0.7f, -0.2f, 1); p.LeftOpen = p.RightOpen = 0.8f;
                stir.Chest *= 0.4f;
            }

            void Hold(Vector3 at, float left, float up)
            {
                Basis chest = Rig.Turn(p.Chest), body = Rig.Turn(0, deg, 0);
                p.Gun = chest.Inverse() * (body * at);
                p.GunTurn = (chest.Inverse() * body * Rig.Turn(-up, left, 6)).GetRotationQuaternion();
            }
        }

        stir.AddTo(ref p);
        return p;
    }
}
