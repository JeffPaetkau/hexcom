using System;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>
/// What a man does who is on his guard and has nothing to do for the moment: he goes over what lies before him place by place, looks round at the one beside
/// him, takes his weapon better in hand, lets it sink and brings it up again, gets his weight off a leg. Each thing has a time of its own and none is the
/// length of another, so it never comes round again, and no two men do it together.
/// </summary>
internal sealed class Watching
{
    private readonly RandomNumberGenerator _luck;
    private readonly float _sector;

    // Eyes: where to, where they are, how fast.
    private Vector2 _look, _at, _speed;
    private float _shoulders, _until, _way = 1, _mates;

    // His weapon: how it is carried (left, up), and what the left hand is about.
    private Vector2 _carry, _carries;
    private float _carryUntil, _gripUntil, _grip = 9, _gripLong = 1, _slide, _slideFrom, _slideTo, _lift, _roll;

    // His weight, and which boot has gone where.
    private Vector3 _weight, _weighs, _weightSpeed, _left, _right;
    private float _weightUntil, _feetUntil;

    public Watching(RandomNumberGenerator luck)
    {
        _luck = luck;
        _sector = luck.RandfRange(-22, 22);
        _look = _at = new Vector2(_sector + luck.RandfRange(-25, 25), 0); _way = luck.Randf() < 0.5f ? -1 : 1;
        _until = luck.RandfRange(0, 1.5f); _mates = luck.RandfRange(4, 16);
        _carryUntil = luck.RandfRange(2, 14); _gripUntil = luck.RandfRange(3, 16); _weightUntil = luck.RandfRange(1, 9); _feetUntil = luck.RandfRange(8, 30);
    }

    /// <summary>Something calls his eyes there: left of straight ahead, degrees.</summary>
    public void Look(float left, float seconds)
    {
        _look = new Vector2(Mathf.Clamp(left, -85, 85), 0); _until = seconds;
    }

    /// <param name="mate">Where the one beside him is, degrees to his left, if there is one to look at.</param>
    public void Go(float life, bool kneels, Func<float?> mate)
    {
        _mates -= life;
        if ((_until -= life) <= 0) Next(mate);
        // The eyes are there in a quarter of a second; far round it takes longer.
        _speed += ((_look - _at) * 150 - _speed * 23) * life; _at += _speed * life;
        _shoulders = Mathf.Lerp(_shoulders, _at.X, 1 - Mathf.Exp(-life / 0.34f));

        if ((_carryUntil -= life) <= 0)
        {
            _carryUntil = _luck.RandfRange(9, 34);
            _carries = new Vector2(_luck.RandfRange(-7, 7), _luck.Randf() < 0.3f ? _luck.RandfRange(-9, -4) : _luck.RandfRange(-4, 5));
        }

        _carry = _carry.Lerp(_carries, 1 - Mathf.Exp(-life / 0.55f));

        _grip += life / _gripLong;
        if ((_gripUntil -= life) <= 0)
        {
            _gripUntil = _luck.RandfRange(10, 31); _grip = 0; _gripLong = _luck.RandfRange(0.8f, 1.5f);
            _slideFrom = _slide; _slideTo = _luck.RandfRange(-0.010f, 0.045f); _lift = _luck.RandfRange(0.004f, 0.022f); _roll = _luck.RandfRange(-6, 6);
        }

        if (_grip < 1) _slide = Mathf.Lerp(_slideFrom, _slideTo, Mathf.SmoothStep(0.25f, 0.7f, _grip));

        if ((_weightUntil -= life) <= 0)
        {
            _weightUntil = _luck.RandfRange(6, 21);
            // On one knee he sits back on his heel, or comes up off it over the front boot.
            _weighs = kneels ? new Vector3(_luck.RandfRange(-0.03f, 0.03f), 0, _luck.RandfRange(-0.05f, 0.045f)) : new Vector3((_weighs.X > 0 ? -1 : 1) * _luck.RandfRange(0.012f, 0.042f), _luck.RandfRange(-0.014f, 0.004f), _luck.RandfRange(-0.025f, 0.02f));
            if (kneels) _weighs.Y = _weighs.Z > 0 ? 0.2f * _weighs.Z : -0.5f * _weighs.Z;
        }

        _weightSpeed += ((_weighs - _weight) * 11 - _weightSpeed * 6.4f) * life; _weight += _weightSpeed * life;

        if ((_feetUntil -= life) > 0) return;
        _feetUntil = _luck.RandfRange(17, 52);
        var to = new Vector3(_luck.RandfRange(-0.03f, 0.035f), _luck.RandfRange(-9, 9), _luck.RandfRange(-0.09f, 0.09f));
        if (_luck.Randf() < 0.5f) _left = to; else _right = to with { X = -to.X, Z = kneels ? to.Z * 0.7f : to.Z };
    }

    private void Next(Func<float?> mate)
    {
        float chance = _luck.Randf();
        if (_mates <= 0 && chance < 0.45f && mate() is { } left)
        {
            _mates = _luck.RandfRange(11, 38);
            _look = new Vector2(Mathf.Clamp(left, -88, 88), _luck.RandfRange(-3, 3)); _until = _luck.RandfRange(0.7f, 1.5f);
            return;
        }

        if (chance > 0.95f) { _look = new Vector2((_at.X > 0 ? 1 : -1) * _luck.RandfRange(66, 86), 2); _until = _luck.RandfRange(0.6f, 1.1f); return; }
        if (chance > 0.89f) { _look = new Vector2(_look.X * 0.5f + _luck.RandfRange(-10, 10), _luck.RandfRange(14, 26)); _until = _luck.RandfRange(0.4f, 0.9f); return; }
        // From place to place across his piece of the ground, and back.
        float to = Mathf.Clamp(_look.X, _sector - 55, _sector + 55) + _way * _luck.RandfRange(9, 27);
        if (Mathf.Abs(to - _sector) > 46) _way = -Mathf.Sign(to - _sector);
        if (_luck.Randf() < 0.12f) _way = -_way;
        _look = new Vector2(to, _luck.RandfRange(-5, 5)); _until = _luck.RandfRange(0.7f, 2.9f);
    }

    /// <summary>Laid over how he stands, by so much; what goes with the body and the boots by <paramref name="room"/> as well.</summary>
    public void AddTo(ref Pose p, WeaponSpec weapon, float much, float room)
    {
        p.Head += new Vector3(_at.Y, _at.X, -0.05f * _at.X) * much;
        p.Chest.Y += _shoulders * 0.20f * much * room; p.Hip.Y += _shoulders * 0.05f * much * room;
        p.Pelvis += _weight * (much * room);
        p.Hip.Z -= _weight.X * 55 * much * room; p.Chest.Z += _weight.X * 38 * much * room; p.Chest.X -= _weight.Z * 60 * much * room;

        float held = _grip < 1 ? Mathf.Sin(_grip * Mathf.Pi) : 0;
        Vector3 butt = p.Gun + p.GunTurn * weapon.Butt;
        p.GunTurn = (Rig.Turn(-_carry.Y * much * room, (_carry.X + _shoulders * 0.06f) * much * room, _roll * held * much) * new Basis(p.GunTurn)).GetRotationQuaternion();
        p.Gun = p.Gun.Lerp(butt - p.GunTurn * weapon.Butt, p.Butted);
        p.Gun += new Vector3(0, _lift, -0.3f * _lift) * held * much;
        p.LeftSlide += new Vector3(0, 0, (_slide + 0.02f) * much);
        p.LeftOpen = Mathf.Max(p.LeftOpen, 0.45f * Mathf.SmoothStep(0, 0.25f, _grip) * (1 - Mathf.SmoothStep(0.65f, 0.95f, _grip)) * much);
    }

    /// <summary>His boots do not stand for ever where he put them either.</summary>
    public (Vector3 Left, Vector3 Right) Feet => (_left, _right);
}
