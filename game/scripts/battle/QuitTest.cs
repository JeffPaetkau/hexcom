using System;
using Godot;
using Hexcom.Game.Interface;

namespace Hexcom.Game.Play;

/// <summary>
/// Leaves the game at a bad moment, to see that it closes cleanly: "briefing" by Escape and a click on Quit while the outpost is still being put
/// together, "menu" by the same in a player's turn, "close" by the window's cross in the very frame in which the reach is being worked out.
/// </summary>
public sealed partial class QuitTest : Node
{
    private static readonly Vector2 Button = new(270f, 533f);
    private readonly string _when;
    private readonly BattleHud _hud;
    private readonly Func<bool> _ordering, _working;
    private int _frame;

    public QuitTest(string when, BattleHud hud, Func<bool> ordering, Func<bool> working) => (_when, _hud, _ordering, _working) = (when, hud, ordering, working);

    public override void _Process(double delta)
    {
        if (_frame == 0 && !(_when switch { "briefing" => Engine.GetProcessFrames() > 40, "menu" => _ordering(), _ => _working() })) return;
        _frame++;
        if (_when == "close")
        {
            if (_frame > 1) return;
            GD.Print($"quit test: closed in frame {Engine.GetProcessFrames()}");
            GetWindow().PropagateNotification((int)NotificationWMCloseRequest);
            GetWindow().EmitSignal(Window.SignalName.CloseRequested);
            return;
        }
        var at = GetViewport().GetFinalTransform() * Button;
        if (_frame == 1) GetViewport().PushInput(new InputEventKey { Keycode = Key.Escape, PhysicalKeycode = Key.Escape, Pressed = true });
        if (_frame == 4) GetViewport().PushInput(new InputEventKey { Keycode = Key.Escape, PhysicalKeycode = Key.Escape, Pressed = false });
        if (_frame == 6)
        {
            GetViewport().PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at });
            _hud.PointAt(Button);
        }
        if (_frame is 9 or 11) GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = _frame == 9, Position = at, GlobalPosition = at });
        if (_frame == 9) GD.Print($"quit test: clicked in frame {Engine.GetProcessFrames()}, working {_working()}");
    }
}
