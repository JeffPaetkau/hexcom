using System.Linq;
using Godot;
using Hexcom.Game.Interface;
using Hexcom.Rules.Sites;
using Side = Hexcom.Rules.Side;

namespace Hexcom.Game.Play;

// The camera behind the soldier: with whom one sees, what he looks at, and the key for it.
public partial class RaidScene
{
    /// <summary>A key let go sooner than this was a tap.</summary>
    private const ulong TapMilliseconds = 300;

    private HeadCamera _head = null!;
    private FourViews _quarters = null!;
    private Vector2? _restedAt = Vector2.Zero;
    private CameraWatch? _cameraWatch;
    private ulong _pressedAt;
    private bool _tapped, _wasUp, _anyPressed;
    private double _trod;

    private void Hang(double delta)
    {
        _head.Speed = _playback.Rate;
        if (_head.On && _started)
        {
            var offer = _intent.Offer;
            // His own turn is his; between turns it stays where the last thing worth seeing took it, and with nobody who is out of it.
            int? InPlay(int? id) => _stage.OwnOf(id) is { InPlay: true } ? id : null;
            var whom = offer?.Reactor ?? _stage.Active ?? InPlay(_head.Whom) ?? InPlay(_stage.Viewer) ?? _stage.Own.FirstOrDefault(o => o.InPlay)?.Id;
            // Where there is a picture for each, they change hands as they grow and shrink.
            if (whom is { } id && (!_over || _head.Whom is null) && !_head.Looking && (_head.Whom is null || !_quarters.Works)) _head.Follow(_cast.Of(id));
            // Anything pressed anew ends the last look at one of ours.
            var pressed = Input.IsAnythingPressed();
            if (pressed && !_anyPressed && _head.Looking) _head.EnoughOfHim();
            _anyPressed = pressed;
            if (_quarters.Works && whom != _head.Whom) { }
            else if (offer is not null) _head.Look(_cast.Of(offer.Subject)?.Feet, true);
            else if (_intent.Open) _head.Look(_intent is { Mode: Mode.Aim, Target: { } target } ? _cast.Of(target)?.Feet : null, true);
        }
        // As long as it is for him to walk, and not only while he does: with every single step the picture would nod and widen, and back again.
        if (_intent.Keyed && _stage.Active is { } on && (_playback.Walks(on) || _intent is { Open: true, Mode: Mode.Move })) _trod = 1.5;
        _head.Treads = (_trod -= delta) > 0;
        // The pointer at the side of the picture, and not on a panel there: he looks that way. Left lying there since before his turn it means nothing.
        var across = _hud.Cursor.X / Mathf.Max(1f, _hud.Screen.X) * 2f - 1f;
        if (!_head.Holding || _head.Since < 0.2f) _restedAt = _hud.Cursor;
        if (_restedAt is { } rested && rested.DistanceTo(_hud.Cursor) > 4f) _restedAt = null;
        _head.Glance = !_intent.Open || _restedAt is not null || _intent.Offer is not null || _hud.CursorOnInterface || _hud.PageOpen ? 0f : Mathf.Sign(across) * Mathf.Clamp((Mathf.Abs(across) - 0.8f) / 0.16f, 0f, 1f);
        if (_asked.FilmEyes) _head.Glance = _filmGlance;
        _marks.FromHim = _head.Holding;
        _quarters.Step(delta, _started && !_menu, _playback.Hurrying ? 3 : 1, _playback.Rate);
        _cast.Eyes = _head.Holding && _started && !_quarters.Split ? _head.Whom : null;
        if (_asked.CameraWatch && _started && _head.Whom is { } him && _cast.Of(him) is { } actor)
            (_cameraWatch ??= new CameraWatch(_head)).Look(_camera.Lens, actor, delta, Note);
    }

    /// <summary>M: a tap changes how the camera is kept, and the choice is remembered; held it is the other view for as long.</summary>
    private void CameraKey(bool pressed)
    {
        if (pressed)
        {
            if (_hud.PageOpen || !_started) return;
            _pressedAt = Time.GetTicksMsec();
            _tapped = true;
            _wasUp = _head.Risen;
            if (!_head.On) _head.Switch(true);
            else _head.Rise(!_head.Risen);
            return;
        }
        if (!_tapped) return;
        _tapped = false;
        var held = Time.GetTicksMsec() - _pressedAt > TapMilliseconds;
        if (!_settings.Behind)
        {
            if (held) _head.Switch(false, false);
            else Keep(true);
        }
        else if (held) _head.Rise(_wasUp);
        else if (_head.Risen) Keep(false);

        void Keep(bool behind)
        {
            _settings.Behind = behind;
            _settings.Save();
            _hud.Options = _settings.Pages();
            _head.Switch(behind);
            _tips.Done("see");
            if (behind) _tips.Say("aside");
        }
    }
}
