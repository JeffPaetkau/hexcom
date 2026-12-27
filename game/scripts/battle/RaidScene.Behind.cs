using System.Linq;
using Godot;
using Hexcom.Game.Interface;
using Hexcom.Rules.Sites;
using Side = Hexcom.Rules.Side;

namespace Hexcom.Game.Play;

// The camera behind the soldier: whom it hangs behind, what it looks at, and the key for it.
public partial class RaidScene
{
    /// <summary>A key let go sooner than this was a tap.</summary>
    private const ulong TapMilliseconds = 300;

    private Shoulder _shoulder = null!;
    private CameraWatch? _cameraWatch;
    private ulong _pressedAt;
    private bool _tapped, _wasUp;

    private void Hang(double delta)
    {
        _shoulder.Speed = _playback.Rate;
        if (_shoulder.On && _started)
        {
            var offer = _intent.Offer;
            // His own turn is his; between turns it stays where the last thing worth seeing took it.
            var whom = offer?.Reactor ?? _stage.Active ?? _shoulder.Whom ?? _stage.Viewer ?? _stage.Own.FirstOrDefault(o => o.InPlay)?.Id;
            if (whom is { } id) _shoulder.Follow(_cast.Of(id));
            if (offer is not null) _shoulder.Watch = _cast.Of(offer.Subject) is { Showing: not Showing.Hidden } subject ? subject.Feet : null;
            else if (_intent.Open) _shoulder.Watch = _intent is { Mode: Mode.Aim, Target: { } target } ? _cast.Of(target)?.Feet : null;
        }
        _shoulder.Stage = _hud.Stage;
        _cast.Eyes = _shoulder.On && _started ? _shoulder.Whom : null;
        if (_asked.CameraWatch && _started && _shoulder.Whom is { } him && _cast.Of(him) is { } actor)
            (_cameraWatch ??= new CameraWatch(_shoulder)).Look(_camera.Lens, actor, delta, Note);
    }

    /// <summary>M: a tap changes how the camera is kept, and the choice is remembered; held it is the other view for as long.</summary>
    private void CameraKey(bool pressed)
    {
        if (pressed)
        {
            if (_hud.PageOpen || !_started) return;
            _pressedAt = Time.GetTicksMsec();
            _tapped = true;
            _wasUp = _shoulder.Risen;
            if (!_shoulder.On) _shoulder.Switch(true);
            else _shoulder.Rise(!_shoulder.Risen);
            return;
        }
        if (!_tapped) return;
        _tapped = false;
        var held = Time.GetTicksMsec() - _pressedAt > TapMilliseconds;
        if (!_settings.Behind)
        {
            if (held) _shoulder.Switch(false);
            else Keep(true);
        }
        else if (held) _shoulder.Rise(_wasUp);
        else if (_shoulder.Risen) Keep(false);

        void Keep(bool behind)
        {
            _settings.Behind = behind;
            _settings.Save();
            _hud.Options = _settings.Pages();
            _shoulder.Switch(behind);
        }
    }

    /// <summary>
    /// From behind him only the building he is in is opened, and the one where whoever he aims at or answers is: the rest look as they are.
    /// </summary>
    private bool OpenBehind(Building building)
    {
        if (building == _shoulder.House) return true;
        foreach (var id in new[] { _intent.Target, _intent.Offer?.Subject })
            if (id is { } i && _cast.Of(i) is { Showing: not Showing.Hidden } actor && Plan.Inside(building.Outline, new Rules.Sites.Point(actor.Feet.X, actor.Feet.Z))) return true;
        return false;
    }
}
