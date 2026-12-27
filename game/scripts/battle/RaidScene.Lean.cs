using System;
using System.Linq;
using Godot;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;

namespace Hexcom.Game.Play;

// The shot in the player's hand, as the two it is about: whoever has to lean out for it does, and so does the one whose head is all there is to hit.
// And the grenade in his hand, for which he leans out as well.
public partial class RaidScene
{
    private double _waited;
    private Solids _solids = null!;
    private WallWatch? _wallWatch;
    private PairWatch? _pairWatch;
    private ShotPlan? _posedFor;
    private Vector3? _hisHead;

    private void PoseForTheShot()
    {
        if (_intent.Open) _waited = 0;
        else if ((_referee.Busy || !_playback.Idle) && (_waited += GetProcessDeltaTime()) < 3) _cast.KeepPoses();
        PoseForTheThrow();
        if (_intent is not { Open: true, Mode: Mode.Aim, Target: { } id, FireMode: { } mode } || _survey.Active is not { } me
            || _cast.Of(id) is not { Down: false } target || _cast.Of(me.Id) is not { } shooter) return;
        if (_survey.Plan(new FireOrder(id, mode.Name)).Shot is not { } shot || shot is { LeansTo: null, AtLeaning: false }) return;

        var eye = shot.LeansTo?.ToVector() ?? _footing.At(me.Hex) + Vector3.Up * (float)Body.EyeHeight(me.Stance);
        if (shot.LeansTo is not null) _cast.Pose(shooter, target.Chest, eye);
        if (!shot.AtLeaning || target.Showing == Showing.Hidden) return;
        if (!ReferenceEquals(shot, _posedFor)) (_posedFor, _hisHead) = (shot, HeadOut(id, eye));
        if (_hisHead is { } head) _cast.Pose(target, shooter.Chest, head);
    }

    private void PoseForTheThrow()
    {
        if (_intent is not { Open: true, Mode: Mode.Grenade, Cursor: { } at } || _survey.Active is not { } me || _cast.Of(me.Id) is not { } thrower) return;
        if (_survey.Plan(_intent.ThrowAt(at)).Throw is { Leans: true } arc) _cast.Pose(thrower, Playback.LookOut(at), arc.From.ToVector());
    }

    /// <summary>Which of the places he could lean to is in the open from an eye. The rules say that he leans, not where to.</summary>
    private Vector3? HeadOut(int enemy, Vector3 eye)
    {
        if (_stage.Best(enemy) is not { } contact) return null;
        var open = _referee.View.Field.LeansFrom(contact.Place, contact.Stance).Select(s => s.ToVector()).Where(h => !Blocked(eye, h)).ToList();
        return open.Count > 0 ? open[0] : null;
    }

    private int _filmed;

    private void FilmVaults()
    {
        var now = Engine.GetProcessFrames();
        if (now % 3 != 0 || _cast.All.FirstOrDefault(a => a.Side == Rules.Side.Player && a.Figure is SoldierFigure f && now - f.CrossedOn <= 6 && f.CrossedOn > 0) is not { } over) return;
        Film(over);
    }

    private int _ducks;

    private void FilmDucks()
    {
        var now = Engine.GetProcessFrames();
        if (_cast.All.Where(a => a.Figure is SoldierFigure { ShiedOn: > 0 } f && now - f.ShiedOn < 90 && _stage.OwnOf(a.Id) is not null).MinBy(a => a.Id) is not { } man) return;
        if (_ducks != man.Id) GD.Print($"{(_ducks = man.Id)} ducks, in frame {now}, picture {_filmed}");
        _camera.Set(new Vector2(man.Feet.X, man.Feet.Z), 60f, 16f, 6f);
        if (now % 5 == 0) Film(man);
    }

    private Actor? _dies;
    private int _deathly, _kills;

    /// <summary>By turns from near by and from where one plays.</summary>
    private void FilmKills()
    {
        if (_dies is not { } man) return;
        var near = _kills % 3 != 0;
        float up = near ? 30f : 52f, away = near ? 5.5f : 22f;
        if (_deathly == 0)
        {
            // From where nothing is in the way.
            for (var i = 0; i < 12; i++)
            {
                _filmYaw = 40f + _kills * 53f + i * 30f;
                _camera.Set(new Vector2(man.Feet.X, man.Feet.Z), _filmYaw, up, away);
                _camera.Settle();
                if (!Blocked(_camera.Lens.GlobalPosition, man.Feet + Vector3.Up * 0.5f)) break;
            }
        }

        _camera.Set(new Vector2(man.Feet.X, man.Feet.Z), _filmYaw, up, away);
        var folder = System.IO.Path.Combine(_asked.Shots, $"k{_kills:00}");
        System.IO.Directory.CreateDirectory(folder);
        _deathly++;
        if (_deathly > 2) GetViewport().GetTexture().GetImage().SaveJpg(System.IO.Path.Combine(folder, $"{_deathly:000}.jpg"), 0.93f);
        // From before the shot until he has lain a while; whoever is shot meanwhile is not filmed.
        if (_deathly > 40 && man.Figure is SoldierFigure { Lies: true } && ++_lay > 45 || _deathly > 260) (_dies, _lay, _deathly) = (null, 0, 0);
    }

    private int _lay;
    private float _filmYaw;

    private void Film(Actor over)
    {
        System.IO.Directory.CreateDirectory(_asked.Shots);
        var at = _camera.Lens.UnprojectPosition(over.Chest);
        var whole = GetViewport().GetTexture().GetImage();
        var box = new Rect2I((int)at.X - 200, (int)at.Y - 150, 400, 300).Intersection(new Rect2I(Vector2I.Zero, whole.GetSize()));
        if (box.HasArea()) whole.GetRegion(box).SavePng(System.IO.Path.Combine(_asked.Shots, $"v{_filmed++:000}_{over.Id}.png"));
    }

    private bool Blocked(Vector3 from, Vector3 to)
    {
        var parts = (int)(from.DistanceTo(to) / 0.08f) + 1;
        for (var i = 1; i < parts; i++)
            if (_solids.Depth(from.Lerp(to, i / (float)parts)) > 0f) return true;
        return false;
    }
}
