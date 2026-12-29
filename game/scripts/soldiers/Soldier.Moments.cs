using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>Something small that somebody does who waits.</summary>
public enum Moment { OverShoulder, Headset, Magazine, Visor, Shoulders, Neck, About }

// Now and then, while nothing happens: a look over the shoulder, a wipe across the visor. Over at once when something does.
public partial class Soldier
{
    /// <summary>Who is at which just now: no two men are ever seen at the same.</summary>
    private static readonly Dictionary<Moment, Soldier> AtIt = new();
    private const int Together = 2;
    private static int _stirs;

    /// <summary>Something has happened that anybody would attend to: everybody leaves off what he is at, and does not take it up again for a while.</summary>
    public static void Stir() => _stirs++;

    /// <summary>He has to keep his eyes on something and both hands on his weapon.</summary>
    public bool OnWatch { get; set; }

    private Clip? _moment;
    private Moment _which;
    private float _momentOn, _momentIn = -1;
    private int _stirred;

    /// <summary>For checks: what he is at.</summary>
    internal Moment? AtMoment => _moment != null && _momentOn > 0 ? _which : null;

    private bool Free => !Dead && !OnWatch && _target == null && !_gait.Active && _motion == null && _queue.Count == 0 && _lean == null && _walking < 0.02f && _down > 1.5f && Crowded <= 0 && _guard < 0.05f && _shot <= 0
        && _shies <= 0.01f && _reeling >= 1.4f && Mathf.Abs(Mathf.AngleDifference(Yaw, WantsYaw)) < 0.05f && _drivenMoving == false && Visible
        && (Look.Faction == Faction.Squad ? Mood is SoldierMood.Alert or SoldierMood.Wary : Mood == SoldierMood.Relaxed && _idles > 0.95f);

    /// <summary>The radio speaks in his ear. False when he has something better to do than to put a hand to it.</summary>
    public bool Hears() => Look.Faction == Faction.Squad && Free && Begins(Moment.Headset);

    internal bool Begins(Moment what)
    {
        if (_moment != null || !Free || !_feet.Settled || AtIt.Count >= Together || AtIt.ContainsKey(what)) return false;
        (_moment, _which, _stirred) = (Of(what), what, _stirs);
        AtIt[what] = this;
        return true;
    }

    private void LeaveOff()
    {
        _moment = null; _momentOn = 0;
        if (AtIt.TryGetValue(_which, out Soldier? who) && who == this) AtIt.Remove(_which);
    }

    private void Moments(ref Pose p, float life)
    {
        if (_momentIn < 0) _momentIn = _luck.RandfRange(6, 50);
        if (_moment is not { } moment)
        {
            if (_stirred != _stirs) { _stirred = _stirs; _momentIn = Mathf.Max(_momentIn, _luck.RandfRange(14, 40)); }
            if ((_momentIn -= life) > 0 || !Free) return;
            _momentIn = _luck.RandfRange(28, 85);
            // Where the camera looks over his shoulder his head is the player's.
            Moment[] all = Look.Faction != Faction.Squad ? _seat != null ? new[] { Moment.About } : new[] { Moment.About, Moment.Shoulders, Moment.Neck }
                : Looks is null ? new[] { Moment.OverShoulder, Moment.Magazine, Moment.Visor, Moment.Shoulders } : new[] { Moment.Magazine, Moment.Shoulders };
            // The same again is the last thing he does.
            if (!Begins(all[(int)(_luck.Randi() % (uint)all.Length)] is var one && one == _which && all.Length > 1 ? all[(Array.IndexOf(all, one) + 1) % all.Length] : one)) _momentIn = _luck.RandfRange(4, 12);
            return;
        }

        bool goes = _stirred == _stirs && Free;
        _momentOn = Mathf.MoveToward(_momentOn, goes ? 1 : 0, life / (goes ? 0.10f : 0.22f));
        bool over = moment.Step(this, goes ? life : 0);
        if (over || _momentOn <= 0) { LeaveOff(); return; }
        Pose q = p;
        moment.Shape(this, ref q);
        p = Pose.Lerp(p, q, Ease(_momentOn));
    }

    private Clip Of(Moment what)
    {
        float side = _luck.Randf() < 0.5f ? -1 : 1;
        WeaponSpec weapon = _weapon;
        Vector3 up = Vector3.Up, right = Vector3.Right;
        // Both hands' work done with one: it hangs from the right, muzzle down.
        Edit held = (ref Pose p) => p.Hold(new(0.19f, -0.41f, -0.17f), 27, -50, 0);
        switch (what)
        {
            case Moment.OverShoulder:
            {
                Edit turn(float head, float chest, float down) => (ref Pose p) => { p.Head = new(down, p.Chest.Y * 0.3f + side * head, side * -3); p.Chest += new Vector3(-1, side * chest, 0); p.Hip.Y += side * chest * 0.3f; };
                return new Clip().Key(0.38f, turn(58, 9, 5)).Key(0.78f, turn(98, 30, 3)).Key(1.25f, turn(103, 32, 1)).Key(1.60f, turn(92, 29, 6)).Key(2.30f, null);
            }

            case Moment.Headset:
            {
                Edit listens(float down, float turned) => (ref Pose p) =>
                {
                    held(ref p); p.Head = new(down, turned, -7); p.Chest += new Vector3(2, 3, -1);
                    p.Left(new(-0.115f, 0.225f, -0.045f), new(0.05f, 0.80f, 0.45f), new(1, 0.1f, 0.1f)); p.LeftOpen = 0.55f; p.LeftElbow = new(-0.8f, -1.0f, -0.25f);
                };
                Edit by = (ref Pose p) => { listens(6, 0)(ref p); p.Left(new(-0.27f, 0.00f, -0.27f), new(0.15f, 0.7f, -0.5f), new(0.9f, 0.1f, 0.2f)); p.LeftOpen = 0.5f; };
                return new Clip().Key(0.26f, by, Clip.Way.In).Key(0.55f, listens(9, 6)).Key(1.2f, listens(13, -3)).Key(1.9f, listens(10, 2)).Key(2.15f, by).Key(2.55f, null);
            }

            case Moment.Magazine:
            {
                // Tilted so that he can see it, a tug at it and a push, and it is in.
                Edit at(float pull, float off) => (ref Pose p) =>
                {
                    p.Hold(new(0.125f, -0.215f, -0.235f), 40, 6, 24); p.Head = new(27, 12, 0); p.Chest += new Vector3(3, 0, 0);
                    var gun = new Basis(p.GunTurn);
                    p.Left(p.Gun + gun * (weapon.Magazine + new Vector3(-0.012f - 0.05f * off, -0.055f - pull - 0.05f * off, 0.004f)), gun * new Vector3(0.25f, 0.92f, -0.25f), gun * new Vector3(0.95f, -0.2f, 0.1f));
                    p.LeftElbow = new(-0.5f, -1, -0.1f); p.LeftOpen = 0.25f + 0.35f * off;
                };
                return new Clip().Key(0.34f, at(0, 1)).Key(0.58f, at(0, 0)).Key(0.78f, at(0.010f, 0)).Key(0.94f, at(-0.004f, 0), Clip.Way.In).Key(1.25f, at(0, 0)).Key(1.50f, at(0, 1)).Key(1.95f, null);
            }

            case Moment.Visor:
            {
                // The back of the glove across it, from the one side to the other.
                Edit wipes(float x, float z, float down) => (ref Pose p) =>
                {
                    held(ref p); p.Head = new(13, p.Chest.Y * 0.5f + x * 40, 0); p.Chest += new Vector3(3, 0, 0);
                    // By where his head is and not by his chest: kneeling he has it further back.
                    Reaches(ref p, 0, At(Rig.Head, new Vector3(x, 0.050f - down, z)), WayOf(Rig.Head, new Vector3(0.80f, 0.60f, 0)), WayOf(Rig.Head, new Vector3(0, 0, 1))); p.LeftElbow = new(-1, -0.5f, -0.4f); p.LeftOpen = 0.75f;
                };
                return new Clip().Key(0.26f, wipes(-0.10f, -0.26f, 0.12f)).Key(0.48f, wipes(0.020f, -0.200f, 0)).Key(0.82f, wipes(-0.085f, -0.185f, 0.005f)).Key(1.04f, wipes(0.015f, -0.200f, 0.020f)).Key(1.28f, wipes(-0.085f, -0.190f, 0.03f)).Key(1.50f, wipes(-0.12f, -0.27f, 0.14f)).Key(1.95f, null);
            }

            case Moment.Shoulders:
            {
                Edit roll(float fore, float over, float high, float nods) => (ref Pose p) => { p.Chest += new Vector3(fore, 0, side * over); p.Pelvis.Y += high; p.Head += new Vector3(nods, 0, side * over * -2.2f); p.Gun.Y += high * 0.8f; };
                return new Clip().Key(0.45f, roll(6, 4, -0.004f, 9)).Key(0.85f, roll(1, 7, 0.012f, 3)).Key(1.25f, roll(-8, 0, 0.016f, -7)).Key(1.70f, roll(-3, -7, 0.004f, 2)).Key(2.35f, null);
            }

            case Moment.Neck:
            {
                Edit rubs(float x, float y, float down, float over) => (ref Pose p) =>
                {
                    held(ref p); p.Head = new(down, 6, over); p.Chest += new Vector3(4, 0, 0);
                    p.Left(new(x - 0.015f, y, 0.07f), new(0.75f, 0.35f, 0.30f), new(0.25f, 0, -1)); p.LeftElbow = new(-0.75f, -0.35f, -1); p.LeftOpen = 0.6f;
                };
                Edit by = (ref Pose p) => { held(ref p); p.Head += new Vector3(6, 0, 0); p.Left(new(-0.33f, 0.09f, -0.10f), new(0.2f, 0.9f, 0.3f), new(0.8f, 0, -0.5f)); p.LeftElbow = new(-1, -0.4f, -0.3f); p.LeftOpen = 0.6f; };
                return new Clip().Key(0.50f, by).Key(0.85f, rubs(-0.045f, 0.125f, 17, -6)).Key(1.20f, rubs(-0.030f, 0.095f, 20, 5)).Key(1.55f, rubs(-0.055f, 0.130f, 16, -8)).Key(1.95f, rubs(-0.035f, 0.100f, 12, 3)).Key(2.35f, by).Key(2.95f, null);
            }

            default:
            {
                // He looks about him as people do who are bored: slowly, at the sky, at his boots. Nothing holds his eye.
                Edit to(float left, float down) => (ref Pose p) => { p.Head = new(down, p.Chest.Y + side * left, side * left * -0.06f); p.Chest += new Vector3(down * 0.12f, side * left * 0.16f, 0); };
                return new Clip().Key(1.1f, to(42, -9)).Key(1.9f, to(48, -13)).Key(3.0f, to(-22, -4)).Key(3.7f, to(-28, 9)).Key(4.5f, to(-6, 24)).Key(5.2f, to(-2, 22)).Key(6.1f, null);
            }
        }
    }
}
