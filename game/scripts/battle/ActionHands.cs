using System;
using Godot;

namespace Hexcom.Game.Play;

/// <summary>
/// While the picture is somewhere else no key and no click reaches what is not to be seen: an order would be given blind. Escape, Space or a click ends it.
/// What is let go is passed on, or whoever had the press would never learn of it.
/// </summary>
public sealed partial class ActionHands : Node
{
    private readonly ActionCamera _action = null!;

    public ActionHands() { }
    public ActionHands(ActionCamera action) => _action = action;

    public override void _Input(InputEvent @event)
    {
        if (!_action.Holding || @event is not (InputEventKey { Pressed: true } or InputEventMouseButton { Pressed: true })) return;
        // On the way to somebody seen for the first time anything ends it: whoever presses a key then has seen enough.
        if (_action.Meeting && @event is InputEventMouseButton or InputEventKey { Echo: false } || @event is InputEventKey { Echo: false, Keycode: Key.Escape or Key.Space or Key.Enter } or InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Right }) _action.CutBack();
        GetViewport().SetInputAsHandled();
    }
}
