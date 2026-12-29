using System;
using System.Collections.Generic;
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
        // Before a shut door there is nothing to lean out at yet.
        if (_intent is not { Open: true, Mode: Mode.Grenade, ThrowsIn: null, Cursor: { } at } || _survey.Active is not { } me || _cast.Of(me.Id) is not { } thrower) return;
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
    private int _staged;
    private List<Actor>? _players;

    private void StageFalls()
    {
        if (!_started) return;
        _players ??= _cast.All.Where(a => a.Side == Hexcom.Rules.Side.Player && !a.Down && a.Figure is SoldierFigure).Take(4).ToList();
        if (_players.Count == 0) { _players = null; return; }
        const int Each = 120, Before = 100;
        int n = _staged++ - Before, who = Mathf.Clamp(n / Each, 0, _players.Count - 1), at = n - who * Each;
        var man = _players[who];
        var last = who == _players.Count - 1;
        Look(n < 0 ? 4f : last && at > 100 ? 3.2f : 5.5f, last && at > 100 ? 55f : 32f);
        if (_staged == 30) Take("hide-0-before");
        if (_staged == 31) man.Figure.Show(Showing.Hidden, 0.35f);
        if (_staged == 80) Take("hide-1-after");
        if (_staged == 81) man.Figure.Show(Showing.Solid, 0.1f);
        if (n < 0) return;
        if (at == 12)
        {
            var from = man.Feet + new Vector3(0, 1.4f, -12).Rotated(Vector3.Up, 1.1f + who * 1.7f);
            _playback.Stage(man, from, man.Chest + new Vector3(0.06f, who * 0.12f - 0.15f, 0));
        }
        if (at is > 0 and < Each) { System.IO.Directory.CreateDirectory(System.IO.Path.Combine(_asked.Shots, $"k{who + 1:00}")); Take($"k{who + 1:00}/{at:000}"); }
        if (!last) return;
        if (at is 150 or 300 or 600 or 900) Take($"stain-{at / 30:00}s");
        if (at == 901) Soldiers.Soldier.Blood = _effects.Blood = false;
        if (at == 910) Take("stain-off");
        if (at == 911) Soldiers.Soldier.Blood = _effects.Blood = true;
        if (at > 912) GetTree().Quit();

        void Look(float away, float up)
        {
            if (_staged == 1 || at == 0)
                for (var i = 0; i < 12; i++)
                {
                    _filmYaw = 40f + who * 53f + i * 30f;
                    _camera.Set(new Vector2(man.Feet.X, man.Feet.Z), _filmYaw, up, away);
                    _camera.Settle();
                    if (!Blocked(_camera.Lens.GlobalPosition, man.Feet + Vector3.Up * 0.5f)) break;
                }
            var on = last && at > 100 && man.Figure.Bleeds is { } wet ? wet : man.Feet;
            _camera.Set(new Vector2(on.X, on.Z), _filmYaw, up, away);
        }

        void Take(string name) => GetViewport().GetTexture().GetImage()?.SaveJpg(System.IO.Path.Combine(_asked.Shots, name + ".jpg"), 0.94f);
    }

    private int _eyed;
    private float _filmGlance;
    private Actor? _seer;

    private void FilmBehindHim()
    {
        if (!_started) return;
        _seer ??= _cast.All.FirstOrDefault(a => a.Id == _stage.Active && a.Side == Hexcom.Rules.Side.Player && a.Figure is SoldierFigure) ?? _cast.All.First(a => a.Side == Hexcom.Rules.Side.Player && !a.Down && a.Figure is SoldierFigure);
        int t = _eyed++;
        if (t == 0) { _head.Switch(true, false); _head.Follow(_seer); _head.Settle(); }
        Vector3 Off(float right) => _seer.Feet + Vector3.Up * 1.5f + Bearings.Ahead(_seer.Bearing).Rotated(Vector3.Up, -Mathf.DegToRad(right)) * 6;
        _filmGlance = t is >= 30 and < 90 ? 1 : t is >= 90 and < 160 ? -1 : 0;
        if (t == 186) _seer.Figure.Do(Deed.Reload, 2.6f);
        if (t == 276) _seer.Figure.Aim(Off(10));
        if (t == 318) _seer.Figure.Aim(null);
        if (t is >= 350 and < 480) _seer.Figure.Drive(_seer.Feet, _seer.Bearing, 0, t < 420, 1 / 30.0);
        if (t is >= 480 and < 560)
        {
            _seer.Bearing += 110f * Mathf.SmoothStep(0, 1, Mathf.Clamp((t - 479) / 20f, 0, 1)) - 110f * Mathf.SmoothStep(0, 1, Mathf.Clamp((t - 480) / 20f, 0, 1));
            _seer.Figure.Drive(_seer.Feet, _seer.Bearing, 0, false, 1 / 30.0);
        }

        if (t % 6 == 0) GetViewport().GetTexture().GetImage()?.SaveJpg(System.IO.Path.Combine(_asked.Shots, $"{t:000}.jpg"), 0.92f);
        if (t > 560) GetTree().Quit();
    }

    private int _four;
    private TimeSpan _busy;
    private readonly List<(double Frame, double Card, double Draws, double Scripts)> _costs = new();

    private void FourFall(double delta)
    {
        if (!_started || ++_four < 240) return;
        var screen = GetViewport().GetViewportRid();
        if (_four == 240) RenderingServer.ViewportSetMeasureRenderTime(screen, true);
        var four = _cast.All.Where(a => a.Side == Hexcom.Rules.Side.Player && a.Figure is SoldierFigure).Take(4).ToList();
        if (_four > 250) _costs.Add((delta * 1000, RenderingServer.ViewportGetMeasuredRenderTimeGpu(screen), RenderingServer.ViewportGetMeasuredRenderTimeCpu(screen), Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000));
        if (_four > 250 && delta > 0.03) GD.Print($"four: {delta * 1000:0} ms at frame {_four}, processor {(System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime - _busy).TotalMilliseconds:0} ms, {Note()}, sweeps {GC.CollectionCount(0)}/{GC.CollectionCount(1)}/{GC.CollectionCount(2)}, pipelines {Performance.GetMonitor(Performance.Monitor.PipelineCompilationsDraw)}, after {_playback.LastPlayed}");
        _busy = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime;
        if (_four == 370) Tell("standing");
        if (_four == 371) foreach (var man in four) man.Figure.Fall(man.Feet + Vector3.Forward * 9 + Vector3.Up, false, man.Chest, 0);
        if (_four == 440) GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_asked.Shots, "four.png"));
        if (_four == 430) Tell("falling");
        if (_four != 700) return;
        Tell("lying");
        GetTree().Quit();

        void Tell(string when)
        {
            string Of(Func<(double Frame, double Card, double Draws, double Scripts), double> what) { var v = _costs.Select(what).Order().ToList(); return $"{v[v.Count / 2]:0.00} (19 of 20 under {v[v.Count * 19 / 20]:0.00}, most {v[^1]:0.0})"; }
            GD.Print($"four {when}: frame {Of(c => c.Frame)} ms, card {Of(c => c.Card)}, draws {Of(c => c.Draws)}, scripts {Of(c => c.Scripts)}");
            _costs.Clear();
        }
    }

    private (Actor A, Actor B)? _passing;
    private int _passes, _passed;

    /// <summary><c>--film-passing</c>: two men who come closer to each other than their shoulders are wide, one of them walking, from near by.</summary>
    private void FilmPassing()
    {
        if (_passing is null && _pairWatch?.Passing is { } two) (_passing, _passes, _passed) = (two, _passes + 1, 0);
        if (_passing is not { } men) return;
        var mid = (men.A.Feet + men.B.Feet) / 2;
        if (_passed == 0)
            for (var i = 0; i < 12; i++)
            {
                _filmYaw = 40f + i * 30f;
                _camera.Set(new Vector2(mid.X, mid.Z), _filmYaw, 38f, 5f);
                _camera.Settle();
                if (!Blocked(_camera.Lens.GlobalPosition, mid + Vector3.Up * 0.8f)) break;
            }
        _camera.Set(new Vector2(mid.X, mid.Z), _filmYaw, 38f, 5f);
        var folder = System.IO.Path.Combine(_asked.Shots, $"p{_passes:00}");
        System.IO.Directory.CreateDirectory(folder);
        if (++_passed > 2) GetViewport().GetTexture().GetImage().SaveJpg(System.IO.Path.Combine(folder, $"{_passed:000}-{Engine.GetProcessFrames()}{(_pairWatch?.Now is { } bad ? $"-{bad.Deep * 100:0}cm" : "")}.jpg"), 0.93f);
        if (_passed > 42) _passing = null;
    }

    /// <summary>For <c>--shot-when</c>: one of theirs leaves the turn order, seen ("falls") or not ("falls unseen"), or the four pictures stand with one of ours down or out ("dark").</summary>
    private bool Leaving(string when) => when switch
    {
        "falls" or "falls unseen" => _hud.StrikesOut(when != "falls"),
        "dark" => _hud.Split && _hud.Views.All(v => v.Whole <= 0) && _feed.State.Quarters.Any(q => q.Signal != Interface.Signal.Live),
        _ => false,
    };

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
        // Every fourth is watched until the ground under him has taken what it takes, a picture now and then.
        var late = _kills % 4 == 0;
        if (_deathly > 2 && (_deathly < 140 || _deathly % 15 == 0)) GetViewport().GetTexture().GetImage().SaveJpg(System.IO.Path.Combine(folder, $"{_deathly:000}.jpg"), 0.93f);
        // From before the shot until he has lain a while; whoever is shot meanwhile is not filmed.
        if (_deathly > 40 && man.Figure is SoldierFigure { Lies: true } && ++_lay > (late ? 700 : 45) || _deathly > (late ? 900 : 260)) (_dies, _lay, _deathly) = (null, 0, 0);
    }

    private Actor? _knifes, _knifed;
    private double _since;
    private int _takes;

    private void FilmKnife(double delta)
    {
        if (_knifes is null)
        {
            if (_cast.All.FirstOrDefault(a => a.Figure.TakesOne) is not { } by) return;
            (_knifes, _since) = (by, 0);
            _knifed = _cast.All.Where(a => a.Side != by.Side).MinBy(a => a.Feet.DistanceTo(by.Feet));
            GD.Print($"knife: {by.Id} at {by.Feet} takes {_knifed!.Id} at {_knifed.Feet}, {by.Feet.DistanceTo(_knifed.Feet):0.00} m apart, he faces {Mathf.Abs(Bearings.Difference(_knifed.Bearing, Bearings.From(by.Feet, _knifed.Feet))):0} degrees off away");
        }

        var frame = (int)(_since * 60);
        _since += delta;
        if (DisplayServer.GetName() == "headless" ? frame % 15 == 0 : false)
            GD.Print($"knife {_since:0.0}: {(_knifes.Figure as SoldierFigure)?.Tells} / {(_knifed?.Figure as SoldierFigure)?.Tells}, busy {_knifes.Figure.TakesOne}, at him {_playback.Quiet}");
        else if (DisplayServer.GetName() != "headless" && _takes++ % 2 == 0)
        {
            System.IO.Directory.CreateDirectory(_asked.Shots);
            GetViewport().GetTexture().GetImage()?.SaveJpg(System.IO.Path.Combine(_asked.Shots, $"knife{_takes:000}.jpg"), 0.92f);
        }

        if (_since > 5.5) _knifes = null;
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
