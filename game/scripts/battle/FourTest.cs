using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Play;

/// <summary>What it costs to see with all four at once: one picture over the whole screen against four of a quarter each, by turns while a raid goes on.</summary>
public partial class FourTest(Func<IReadOnlyList<Actor>> ours, SceneTree tree, string? picture) : Node
{
    private const double Settle = 1, Look = 4;
    private const int Rounds = 2;

    private sealed record Way(string Name, int Views, float Share, bool Taa, int Rest);

    private static readonly Way[] Ways =
    {
        new("one view, whole screen", 1, 0.55f, true, 1),
        new("four views", 4, 0.55f, true, 1),
        new("four, quiet three every 2nd frame", 4, 0.55f, true, 2),
        new("four, quiet three every 3rd frame", 4, 0.55f, true, 3),
        new("four at half", 4, 0.5f, true, 1),
        new("four, no smoothing", 4, 0.55f, false, 1),
    };

    private readonly List<(SubViewport View, Camera3D Lens, TextureRect Pane)> _views = new();
    private readonly List<double>[] _frames = Ways.Select(_ => new List<double>()).ToArray();
    private readonly List<double>[] _card = Ways.Select(_ => new List<double>()).ToArray();
    private int _at = -1;
    private double _time;
    private ulong _last;
    private long _count;
    private bool _drawn;

    public override void _Ready()
    {
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        var layer = new CanvasLayer { Layer = -1 };
        AddChild(layer);
        for (var i = 0; i < 4; i++)
        {
            var view = new SubViewport { RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, HandleInputLocally = false };
            AddChild(view);
            var lens = new Camera3D { Fov = 50, Near = 0.05f, Far = 4000 };
            view.AddChild(lens);
            lens.MakeCurrent();
            var pane = new TextureRect { Texture = view.GetTexture(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize };
            layer.AddChild(pane);
            RenderingServer.ViewportSetMeasureRenderTime(view.GetViewportRid(), true);
            _views.Add((view, lens, pane));
        }
        GetViewport().Disable3D = true;
        Begin(0);
    }

    private void Begin(int at)
    {
        (_at, _time) = (at, 0);
        var way = Ways[at % Ways.Length];
        var size = GetWindow().Size;
        var shown = GetViewport().GetVisibleRect().Size;
        for (var i = 0; i < 4; i++)
        {
            var (view, _, pane) = _views[i];
            pane.Visible = i < way.Views;
            view.Size = way.Views == 1 ? size : size / 2;
            view.UseTaa = way.Taa;
            view.Scaling3DMode = Viewport.Scaling3DModeEnum.Fsr;
            view.Scaling3DScale = way.Share;
            view.PositionalShadowAtlasSize = 4096;
            pane.Size = way.Views == 1 ? shown : shown / 2;
            pane.Position = way.Views == 1 ? Vector2.Zero : new Vector2(i % 2 * shown.X / 2, i / 2 * shown.Y / 2);
            view.RenderTargetUpdateMode = i < way.Views ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        }
    }

    public override void _Process(double delta)
    {
        var way = Ways[_at % Ways.Length];
        var men = ours();
        _count++;
        for (var i = 0; i < Math.Min(men.Count, way.Views); i++)
        {
            var him = men[i];
            float yaw = Mathf.DegToRad(him.Bearing);
            Vector3 ahead = new(Mathf.Sin(yaw), 0, -Mathf.Cos(yaw)), right = new(Mathf.Cos(yaw), 0, Mathf.Sin(yaw));
            var at = him.Figure.HeadTop + Vector3.Down * 0.06f - ahead * 0.74f + right * 0.31f;
            _views[i].Lens.GlobalPosition = at;
            _views[i].Lens.LookAt(at + ahead + Vector3.Down * 0.12f, Vector3.Up);
            if (way.Rest > 1 && i > 0) _views[i].View.RenderTargetUpdateMode = (_count + i) % way.Rest == 0 ? SubViewport.UpdateMode.Once : SubViewport.UpdateMode.Disabled;
        }

        var now = Time.GetTicksUsec();
        _time += delta;
        if (_time > Settle)
        {
            _frames[_at % Ways.Length].Add((now - _last) / 1000.0);
            _card[_at % Ways.Length].Add(_views.Take(way.Views).Sum(v => RenderingServer.ViewportGetMeasuredRenderTimeGpu(v.View.GetViewportRid())));
        }
        _last = now;
        if (!_drawn && picture is not null && _at == Ways.Length + 1 && _time > 3)
        {
            _drawn = true;
            GetViewport().GetTexture().GetImage().SavePng(picture);
            _time = 0;
        }
        if (_time < Settle + Look) return;
        if (_at + 1 < Ways.Length * Rounds) { Begin(_at + 1); return; }
        for (var i = 0; i < Ways.Length; i++)
        {
            var f = _frames[i].OrderBy(x => x).ToList();
            GD.Print($"four: {Ways[i].Name,-36} {1000 / f.Average(),5:0.0} fps, frame {f.Average():0.0} ms, middle {f[f.Count / 2]:0.0}, one in twenty over {f[f.Count * 95 / 100]:0.0}, card {_card[i].Average():0.0}, {f.Count} frames");
        }
        tree.Quit();
    }
}
