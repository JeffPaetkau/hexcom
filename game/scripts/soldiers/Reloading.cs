using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>
/// A reload somebody really did, brought to the weapon he has: hips, chest, weapon and arm go as they went, and at the places where his hand has hold of
/// something it is at that place on ours. Written by <c>art/characters/motion/mixamo.py</c> into a folder that is not in git: where it is missing
/// <see cref="Actions.Reload"/> is played.
/// </summary>
internal sealed class ReloadTake
{
    private const string File = "res://assets/soldiers/motion/local/reload.json";
    public required float Every, Arm;
    public required int Wide;
    public required float[] Rows;
    public required Dictionary<string, float> When;
    public float Seconds => (Rows.Length / Wide - 1) * Every;

    private static readonly Lazy<Dictionary<string, ReloadTake>?> Known = new(() =>
    {
        if (!FileAccess.FileExists(File)) return null;
        using JsonDocument file = JsonDocument.Parse(FileAccess.GetFileAsString(File));
        return file.RootElement.EnumerateObject().ToDictionary(o => o.Name, o => new ReloadTake
        {
            Every = o.Value.GetProperty("every").GetSingle(), Arm = o.Value.GetProperty("arm").GetSingle(), Wide = o.Value.GetProperty("wide").GetInt32(),
            Rows = o.Value.GetProperty("rows").EnumerateArray().Select(x => x.GetSingle()).ToArray(), When = o.Value.GetProperty("when").EnumerateObject().ToDictionary(w => w.Name, w => w.Value.GetSingle()),
        });
    });

    public static ReloadTake? Of(string kind) => Known.Value?.GetValueOrDefault(kind);

    public float this[float time, int column]
    {
        get
        {
            int n = Rows.Length / Wide;
            float x = Mathf.Clamp(time / Every, 0, n - 1.001f);
            int i = (int)x;
            return Mathf.Lerp(Rows[i * Wide + column], Rows[(i + 1) * Wide + column], x - i);
        }
    }

    public Vector3 At(float time, int column) => new(this[time, column], this[time, column + 1], this[time, column + 2]);
}

internal sealed class Reloading : Motion
{
    private static readonly float Arm = (Rig.Rest[Rig.LowerArmL] - Rig.Rest[Rig.UpperArmL]).Length() + (Rig.Rest[Rig.HandL] - Rig.Rest[Rig.LowerArmL]).Length();

    /// <summary>Where his pouches are, from between the shoulders, and the palm at one of them.</summary>
    private static readonly Vector3 Pouch = new(-0.17f, -0.40f, -0.17f);

    private readonly ReloadTake _take;
    private readonly WeaponSpec _weapon;
    private readonly Magazine _what;
    private readonly float _rate, _size;
    private readonly float _leaves, _grabs, _draws, _drops, _pouch, _home, _lets, _cocks, _cocked, _back;
    private readonly Vector3 _grip, _handle;
    private readonly float _held;
    private readonly bool _walking;
    private int _fired;
    private (Vector3 Rel, Vector3 Fingers, Vector3 Palm, Vector3 Elbow, float On, float Body, float Open, Vector3 AtBody) _hand;

    /// <param name="seconds">As long as it may take.</param>
    public Reloading(ReloadTake take, WeaponSpec weapon, Magazine what, float seconds, bool walking)
    {
        (_take, _weapon, _what, _walking) = (take, weapon, what, walking);
        float at(string when) => take.When[when];
        (_leaves, _grabs, _draws, _drops, _pouch) = (at("leaves"), at("grabs"), at("draws"), at("drops"), at("pouch"));
        (_home, _lets, _cocks, _cocked, _back) = (at("home"), at("lets"), at("cocks"), at("cocked"), at("back"));
        _rate = Mathf.Clamp(take.Seconds / seconds, 0.85f, 1.5f);
        _size = Arm / take.Arm;
        // His palm beside it, on the side it looks from, with the thickness of a glove between.
        // Kneeling he took the old one from above, the new one from the side: both are held as that.
        _held = (Gun(_grabs).Transposed() * take.At(_grabs, 27)).Y < -0.5f ? _home : _grabs;
        Basis gun = Gun(_held);
        Vector3 palm = gun.Transposed() * take.At(_held, 27);
        _grip = what.Middle - (palm with { Y = palm.Y * 0.3f }).Normalized() * (what.Half + 0.020f);
        _handle = new Vector3(-0.030f, 0.100f, -0.090f);
    }

    public float Seconds => _take.Seconds / _rate;

    /// <summary>The rules' seconds are real ones, and fingers are no quicker when the play is.</summary>
    public override bool AsInLife => true;

    private Basis Gun(float t) => Rig.Turn(_take.At(t, 15));

    public override bool Step(Soldier s, float dt)
    {
        Time += dt * _rate;
        float[] when = { _grabs, _draws, _drops, _pouch, _home, _cocked };
        while (_fired < when.Length && Time >= when[_fired])
            switch (_fired++)
            {
                case 0: s.Changes.Takes(s, _what); break;
                case 1: s.Say(SoldierCue.MagazineOut); break;
                case 2: s.Changes.Drops(s); break;
                case 3: s.Changes.Fresh(); break;
                case 4: s.Changes.Seats(); s.Say(SoldierCue.MagazineIn); break;
                case 5: s.Say(SoldierCue.Cocked); break;
            }

        return Time >= _take.Seconds;
    }

    public override void End(Soldier s) => s.Changes.Seats();

    public override void Shape(Soldier s, ref Pose p)
    {
        float t = Mathf.Min(Time, _take.Seconds), full = Mathf.SmoothStep(0, 0.26f, t) * (1 - Mathf.SmoothStep(_back - 0.05f, _take.Seconds, t));
        bool behind = _what.Middle.Z > 0;
        Pose q = p;
        q.Aiming = 0; q.Supple = 0.5f;
        float own = _walking || s.Walks ? 0 : 0.75f;
        Vector3 went = _take.At(t, 0), hip = _take.At(t, 3), chest = _take.At(t, 6);
        q.Pelvis += new Vector3(went.X, 0, went.Z) * own; q.Hip += hip * (own * 0.7f); q.Chest += new Vector3(chest.X * 0.6f, chest.Y * 0.7f, chest.Z * 0.7f) * own;
        Vector3 at = _take.At(t, 12) * _size, turn = _take.At(t, 15);
        // A magazine behind the grip: the weapon a little further from him, or there is no getting at it.
        if (behind) at += new Vector3(0.02f, -0.02f, -0.05f);
        // He who was recorded had his right knee on the ground and the weapon down beside it. Over a knee that is up it stays higher and flatter.
        float over = Mathf.Clamp(p.DownL - p.DownR, 0, 1);
        if (over > 0) { at = at.Lerp(new Vector3(at.X * 0.85f, Mathf.Max(at.Y, -0.16f), at.Z - 0.05f), over); turn.X = Mathf.Lerp(turn.X, Mathf.Min(turn.X, 0.35f * turn.X), over); }
        q.Hold(at, turn.Y, -turn.X, turn.Z);
        q.RightOn = 1;

        // The hand by what it has hold of at each of these times, and between them as his went.
        Vector3 rel = _take.At(t, 18) * _size, fore = _weapon.GripLeft.Origin;
        Vector3 off(float when, Vector3 place) => place - _take.At(when, 18) * _size;
        (float When, Vector3 Off)[] keys =
        {
            (_leaves, off(_leaves, fore)), (_grabs, off(_grabs, _grip)), (_draws, off(_draws, _grip + _what.Down * 0.03f)), (_home - 0.10f, off(_home - 0.10f, _grip + _what.Down * 0.085f)), (_home, off(_home, _grip)),
            (_lets, off(_lets, _grip - new Vector3(0.03f, 0, 0))), (_cocks, off(_cocks, _handle)), (_cocked, off(_cocked, _handle + new Vector3(0, 0, 0.095f))), (_back, off(_back, fore)),
        };
        int i = 0;
        while (i < keys.Length - 2 && keys[i + 1].When <= t) i++;
        rel += keys[i].Off.Lerp(keys[i + 1].Off, Mathf.SmoothStep(keys[i].When, keys[i + 1].When, t));
        // On it he does not wander: first it comes straight out a little, and later it goes straight home.
        Vector3 fingers = _take.At(t, 24), palm = _take.At(t, 27);
        // Held the same when he takes the old one and when the new one goes home, so that it stands in the well as that did.
        Basis held = Rig.Turn(turn) * Gun(_held).Transposed();
        if (t > _grabs - 0.08f && t < _draws + 0.08f)
        {
            float has = Mathf.SmoothStep(_grabs - 0.08f, _grabs, t) * (1 - Mathf.SmoothStep(_draws, _draws + 0.08f, t));
            rel = rel.Lerp(_grip + _what.Down * (0.03f * Mathf.SmoothStep(_grabs, _draws, t)), has);
            fingers = fingers.Lerp(held * _take.At(_held, 24), has); palm = palm.Lerp(held * _take.At(_held, 27), has);
        }
        else if (t > _home - 0.26f && t < _lets)
        {
            float home = Mathf.SmoothStep(_home - 0.26f, _home - 0.10f, t) * (1 - Mathf.SmoothStep(_lets - 0.06f, _lets, t));
            rel = rel.Lerp(_grip + _what.Down * (0.10f * (1 - Mathf.SmoothStep(_home - 0.20f, _home - 0.01f, t))), home);
            fingers = fingers.Lerp(held * _take.At(_held, 24), home); palm = palm.Lerp(held * _take.At(_held, 27), home);
        }

        float body = Mathf.SmoothStep(_draws + 0.08f, _pouch - 0.06f, t) * (1 - Mathf.SmoothStep(_pouch - 0.03f, _home - 0.07f, t));
        Vector3 atBody = Pouch + Rig.Turn(q.Chest).Transposed() * ((_take.At(t, 21) - _take.At(_pouch, 21)) * _size);
        float on = 1 - Mathf.SmoothStep(_leaves, _leaves + 0.14f, t) * (1 - Mathf.SmoothStep(_back - 0.14f, _back, t));
        // Eyes on what the hand does; to the front as soon as it is home.
        float looks = Mathf.SmoothStep(_leaves - 0.1f, _grabs, t) * (1 - 0.45f * Mathf.SmoothStep(_drops, _drops + 0.15f, t) * (1 - Mathf.SmoothStep(_pouch, _pouch + 0.15f, t))) * (1 - Mathf.SmoothStep(_home - 0.02f, _lets + 0.12f, t));
        Vector3 see = (at + Rig.Turn(turn) * _what.Middle) - new Vector3(0, 0.17f, -0.05f);
        q.Head = new(Mathf.Lerp(p.Head.X, Mathf.Clamp(Mathf.RadToDeg(Mathf.Atan2(-see.Y, -see.Z)) * 0.62f, 0, 34), looks), Mathf.Lerp(p.Head.Y, Mathf.RadToDeg(Mathf.Atan2(-see.X, -see.Z)) * 0.5f, looks), 0);
        _hand = (rel, fingers, palm, _take.At(t, 30), on, body, _take[t, 33], atBody);
        p = Pose.Lerp(p, q, full);
        // The hand leaves and comes back by its own time.
        Keeps(ref p);
    }

    /// <summary>After everything that has moved his chest and his weapon since: the hand goes by where they are now.</summary>
    public void Keeps(ref Pose p)
    {
        Basis chest = Rig.Turn(p.Chest).Transposed();
        Vector3 at = (p.Gun + p.GunTurn * _hand.Rel).Lerp(_hand.AtBody, _hand.Body);
        p.LeftSlide = Vector3.Zero; p.LeftPlaced = 0;
        p.Left(at, chest * _hand.Fingers, chest * _hand.Palm);
        p.LeftElbow = chest * (_hand.Elbow + new Vector3(-0.15f, -0.25f, 0));
        p.LeftOn = _hand.On; p.LeftOpen = _hand.Open * 0.7f * (1 - _hand.On);
    }
}

/// <summary>For checks: the magazine, his left palm and his weapon, in the world.</summary>
public readonly record struct MagazineLook(bool Out, bool Seen, float FromPalm, float FromWell, float Turned, Vector3 Palm, Transform3D Gun, Transform3D Magazine);

/// <summary>Where his magazine is while he changes it: in the weapon, in his hand, on the ground.</summary>
internal sealed class MagazineChange
{
    private MeshInstance3D? _gun, _shown;
    private Mesh? _whole;
    private Magazine? _what;
    private Transform3D? _inHand;
    private bool _away;
    private Vector3 _was, _speed;

    /// <summary>It is out of the weapon.</summary>
    public bool Out => _gun != null;

    /// <summary>His hand has it.</summary>
    public void Takes(Soldier s, Magazine what)
    {
        if (Out || s.GunShown is not { } gun) return;
        (_gun, _whole, _what, _inHand, _away) = (gun, gun.Mesh, what, null, false);
        Material? look = gun.GetSurfaceOverrideMaterial(0);
        gun.Mesh = what.Without;
        gun.SetSurfaceOverrideMaterial(0, look);
        _shown = new MeshInstance3D { Name = "Magazine", Mesh = what.Itself };
        _shown.SetSurfaceOverrideMaterial(0, look);
        gun.AddChild(_shown);
    }

    public void Drops(Soldier s)
    {
        if (_gun == null || _shown == null) return;
        SpentMagazine.Fall(s, _shown, _what!, _speed.LimitLength(1.6f) * 0.6f);
        _shown.Visible = false; _away = true;
    }

    /// <summary>A full one in his hand, held as the last.</summary>
    public void Fresh() => _away = false;

    public void Seats()
    {
        if (_gun == null) return;
        Material? look = _gun.GetSurfaceOverrideMaterial(0);
        _gun.Mesh = _whole;
        _gun.SetSurfaceOverrideMaterial(0, look);
        _shown?.QueueFree();
        (_gun, _shown, _whole, _what) = (null, null, null, null);
    }

    public MagazineLook Look(Transform3D gun, Transform3D palm)
    {
        if (_shown == null || _what == null) return new(false, false, 0, 0, 0, palm.Origin, gun, gun);
        Transform3D at = gun * _shown.Transform;
        return new(true, !_away, palm.Origin.DistanceTo(at * _what.Middle), _shown.Transform.Origin.Length(), 0, palm.Origin, gun, at);
    }

    /// <summary>After he is drawn: it is where his palm is.</summary>
    public void Places(Transform3D gun, Transform3D palm, Transform3D man, float dt)
    {
        if (_gun == null || _shown == null) return;
        _inHand ??= palm.AffineInverse() * gun;
        Transform3D at = palm * _inHand.Value;
        Transform3D off = gun.AffineInverse() * at;
        // Near its place in the well it goes straight in.
        float near = off.Origin.Length() + 0.1f * off.Basis.GetRotationQuaternion().GetAngle();
        float guided = 1 - Mathf.SmoothStep(0.05f, 0.14f, near);
        Vector3 along = _what!.Down * Mathf.Max(0, off.Origin.Dot(_what.Down));
        off = off.InterpolateWith(new Transform3D(Basis.Identity, along), guided);
        _shown.Transform = off;
        _shown.Visible = !_away;
        _shown.Layers = _gun.Layers; _shown.MaterialOverride = _gun.MaterialOverride; _shown.Transparency = _gun.Transparency; _shown.CastShadow = _gun.CastShadow;
        Vector3 now = man * (at * _what.Middle);
        if (dt > 0) _speed = (now - _was) / dt;
        _was = now;
    }
}
