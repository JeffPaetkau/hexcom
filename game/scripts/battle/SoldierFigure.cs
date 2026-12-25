using System;
using Godot;
using Hexcom.Game.Soldiers;
using Hexcom.Rules.Battles;
using Side = Hexcom.Rules.Side;
using Soldier = Hexcom.Game.Soldiers.Soldier;

namespace Hexcom.Game.Play;

/// <summary>The soldiers' own figure, told what to do in the playback's terms.</summary>
public sealed class SoldierFigure : IFigure
{
    private readonly Soldier _soldier;
    private Showing _showing = Showing.Solid;
    private bool _placed;

    public SoldierFigure(Side side, Role role)
    {
        _soldier = Soldier.Create(LookOf(side, role));
    }

    public static SoldierLook LookOf(Side side, Role role)
        => new(side == Side.Player ? Faction.Squad : Faction.Enemy, Enum.TryParse<SoldierRole>(role.ToString(), out var r) ? r : SoldierRole.Trooper);

    public Node3D Node => _soldier;

    public float Speed { set => _soldier.Speed = value; }

    public void Drive(Vector3 feet, float bearing, float metresPerSecond, bool crouched, double delta)
    {
        if (!_placed)
        {
            _placed = true;
            _soldier.PlaceAt(feet, bearing);
        }
        _soldier.Move(feet, bearing, metresPerSecond / Mathf.Max(0.01f, _soldier.Speed), crouched);
    }

    public void Aim(Vector3? at)
    {
        if (at is { } target) _soldier.AimAt(target);
        else _soldier.LowerWeapon();
    }

    public Vector3 Fire(Vector3 at)
    {
        _soldier.Fire();
        return _soldier.MuzzlePosition;
    }

    public void Hit(Vector3 from) => _soldier.Flinch(from - _soldier.GlobalPosition);

    public void Fall(Vector3 from, bool atOnce)
    {
        _soldier.Instant = atOnce;
        _soldier.Die(from - _soldier.GlobalPosition, (int)(_soldier.GetInstanceId() % 3));
        _soldier.Instant = false;
    }

    public void Do(Deed deed, float seconds)
    {
        switch (deed)
        {
            case Deed.Reload or Deed.Cool:
                _soldier.Reload();
                break;
            case Deed.Use:
                _soldier.Use();
                break;
            case Deed.Call:
                _soldier.Radio();
                break;
            case Deed.Throw:
                _soldier.Throw(_soldier.GlobalPosition - _soldier.GlobalBasis.Z * 10f);
                break;
        }
    }

    public void Show(Showing how, float seconds)
    {
        if (how != Showing.Hidden)
        {
            _soldier.Visible = true;
            _soldier.SetHighlight(how == Showing.Outline ? SoldierHighlight.Outline : SoldierHighlight.None, seconds);
        }
        if (how == Showing.Hidden || _showing == Showing.Hidden) _soldier.Fade(how == Showing.Hidden ? 0f : 1f, seconds);
        _showing = how;
    }

    public void Highlight(bool on) => _soldier.SetHover(on ? Colors.White : null);

    public void CarryCore(bool on) => _soldier.SetCarrying(on);

    public void Feel(Alertness alertness) => _soldier.SetMood(alertness switch
    {
        Alertness.Relaxed => SoldierMood.Relaxed, Alertness.Wary => SoldierMood.Wary, Alertness.Alert => SoldierMood.Alert, _ => SoldierMood.Combat,
    });

    public Vector3 HeadTop => _soldier.HeadTop;
}
