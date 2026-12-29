using Godot;
using Hexcom.Game.Interface;

namespace Hexcom.Game.Play;

// Alt gives the pointer while the mouse looks. Held it is there for as long; tapped it stays until something is done with it, for one hand cannot well hold a
// key at the edge of the board and go to the bar with the other, and the bar was as good as impossible to click.
public sealed partial class Look
{
    /// <summary>Let go of within this it was a tap, milliseconds.</summary>
    private const ulong Tap = 300;

    private bool _held, _kept, _wasKept, _mixed;
    private ulong _since;

    /// <summary>The pointer is out because it was asked for.</summary>
    private bool Points => _held || _kept;

    /// <summary>For the tests: it stays though no key is held.</summary>
    public bool Kept => _kept && !_held;

    private void Listen(bool on)
    {
        if (on)
        {
            _hud.ActionChosen += Used;
            _hud.UnitClicked += Used;
            _hud.PaceChosen += Used;
            _hud.Confirmed += Used;
            _hud.EndTurnPressed += Used;
        }
        else
        {
            _hud.ActionChosen -= Used;
            _hud.UnitClicked -= Used;
            _hud.PaceChosen -= Used;
            _hud.Confirmed -= Used;
            _hud.EndTurnPressed -= Used;
        }
    }

    private void Used(string what) => Used();

    /// <summary>Something was chosen with it, or by a key meanwhile. A key still held has it to the end, but is no tap any more.</summary>
    private void Used() => (_kept, _mixed) = (false, true);

    /// <summary>Another window has the keys: whatever was held or kept here is over, and Alt coming up later belongs to the change of windows.</summary>
    private void Forget() => (_held, _kept, _wasKept, _mixed) = (false, false, false, false);

    /// <summary>True when nobody else is to hear of it.</summary>
    private bool Alt(InputEvent e)
    {
        switch (e)
        {
            case InputEventKey { Echo: true }:
                return false;
            case InputEventKey { Keycode: Key.Alt, Pressed: true } when !_held:
                (_held, _wasKept, _mixed, _since) = (true, _kept, false, Time.GetTicksMsec());
                break;
            case InputEventKey { Keycode: Key.Alt, Pressed: false } when _held:
                _held = false;
                _kept = !_wasKept && !_mixed && Time.GetTicksMsec() - _since <= Tap;
                break;
            case InputEventKey { Pressed: true } when _held:
                // Alt with something else is not Alt.
                _mixed = true;
                break;
            case InputEventKey { Pressed: true } key when _kept && (key.IsAction(Bindings.Forward) || key.IsAction(Bindings.Back) || key.IsAction(Bindings.Left) || key.IsAction(Bindings.Right)):
                // The same press is his step.
                _kept = false;
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click when Kept && !_hud.PageOpen && !_hud.Meets(click.Position):
                // Into the picture: he looks again, and no more than that, or a click to be rid of the pointer would be a shot or a throw.
                _kept = false;
                return true;
        }
        return false;
    }

    /// <summary>It appears where it is wanted and not where it was lost, which nobody remembers.</summary>
    private void Offered()
    {
        var at = _hud.MiddleOfBar;
        if (_real) GetViewport().WarpMouse(at);
        else _hud.PointAt(at);
    }
}
