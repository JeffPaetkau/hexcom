using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Game.Fx;

namespace Hexcom.Game.Play;

/// <summary>
/// What light in the air costs and gives: one still picture with and without each part of it, by turns, on the whole screen and four times at a quarter each.
/// <c>--air-test</c> with a scenario; <c>fire</c> after it keeps somebody shooting past the camera. A picture of each way goes to <c>--shots</c>.
/// </summary>
public partial class AirTest(SiteView site, Effects fx, Solids solids, string folder, bool shoots) : Node
{
    private const double Settle = 0.4, Look = 0.8;
    private const int Rounds = 3;

    private sealed record Way(string Name, bool Air, bool Clouds);

    private static readonly Way[] Ways =
    {
        new("as it is", true, true),
        new("no air", false, true),
        new("no smoke", true, false),
    };

    private readonly List<(SubViewport View, Camera3D Lens)> _quarters = new();
    private readonly CanvasLayer _panes = new() { Layer = -1, Visible = false };
    private readonly List<double>[] _card = Enumerable.Range(0, Ways.Length * 2).Select(_ => new List<double>()).ToArray();
    private double _time, _shot;
    private int _at = -1, _flash;
    private int _drawn;

    private Way Now => Ways[_at % Ways.Length];
    private bool Four => _at / Ways.Length % 2 == 1;

    public override void _Ready()
    {
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        AddChild(_panes);
        var screen = GetViewport();
        RenderingServer.ViewportSetMeasureRenderTime(screen.GetViewportRid(), true);
        for (var i = 0; i < 4; i++)
        {
            var view = new SubViewport { Size = GetWindow().Size / 2, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, UseTaa = true, Scaling3DMode = screen.Scaling3DMode, Scaling3DScale = screen.Scaling3DScale, PositionalShadowAtlasSize = 4096 };
            AddChild(view);
            var lens = new Camera3D();
            view.AddChild(lens);
            var shown = screen.GetVisibleRect().Size;
            _panes.AddChild(new TextureRect { Texture = view.GetTexture(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Size = shown / 2, Position = new Vector2(i % 2 * shown.X / 2, i / 2 * shown.Y / 2) });
            RenderingServer.ViewportSetMeasureRenderTime(view.GetViewportRid(), true);
            _quarters.Add((view, lens));
        }
        Begin(0);
    }

    private void Begin(int at)
    {
        (_at, _time, _drawn) = (at, 0, 0);
        site.AirLit = Now.Air;
        foreach (var cloud in fx.GetChildren().OfType<SmokeCloud>()) cloud.Visible = Now.Clouds;
        _panes.Visible = Four;
        GetViewport().Disable3D = Four;
        foreach (var (view, _) in _quarters) view.RenderTargetUpdateMode = Four ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
    }

    public override void _Process(double delta)
    {
        if (GetViewport().GetCamera3D() is not { } eye) return;
        foreach (var (_, lens) in _quarters) (lens.GlobalTransform, lens.Fov, lens.Near, lens.Far, lens.CullMask) = (eye.GlobalTransform, eye.Fov, eye.Near, eye.Far, eye.CullMask);
        _time += delta;
        if (shoots) Shoot(eye, Math.Min(delta, 0.03));
        if (_time > Settle)
            _card[_at % _card.Length].Add(Four ? _quarters.Sum(q => RenderingServer.ViewportGetMeasuredRenderTimeGpu(q.View.GetViewportRid())) : RenderingServer.ViewportGetMeasuredRenderTimeGpu(GetViewport().GetViewportRid()));
        if (_flash > 0) _flash--;
        // With somebody shooting one picture of the flash, and one of the dust where it hit.
        if (_at < Ways.Length && _time > Settle + Look * 0.4 && (_drawn < 1 && (!shoots || _flash == 1) || shoots && _drawn == 1 && _shot > 0.1))
        {
            _drawn++;
            // Small and quick: a whole one takes as long to write as all the measuring.
            var picture = GetViewport().GetTexture().GetImage();
            picture.Resize(1920, 1080, Image.Interpolation.Bilinear);
            picture.SaveJpg(System.IO.Path.Combine(folder, $"air-{Now.Name.Replace(' ', '-')}{(_drawn > 1 ? "-dust" : "")}.jpg"), 0.95f);
        }
        if (_time < Settle + Look) return;
        if (_at + 1 < _card.Length * Rounds) { Begin(_at + 1); return; }
        for (var i = 0; i < _card.Length; i++)
        {
            var c = _card[i].OrderBy(x => x).ToList();
            GD.Print($"air: {(i < Ways.Length ? "one view" : "four views"),-10} {Ways[i % Ways.Length].Name,-24} card {c[c.Count / 2]:0.00} ms, one in twenty over {c[c.Count * 95 / 100]:0.00}, {c.Count} frames");
        }
        GetTree().Quit();
    }

    /// <summary>A rifle an arm's length ahead of the camera, at whatever stands there.</summary>
    private void Shoot(Camera3D eye, double delta)
    {
        if ((_shot += delta) < 0.35) return;
        _shot = 0;
        Vector3 ahead = -eye.GlobalBasis.Z, from = eye.GlobalPosition + ahead * 1.5f + eye.GlobalBasis.X * 0.35f - eye.GlobalBasis.Y * 0.25f;
        var to = from + ahead * (solids.First(from, ahead, 40f) ?? 40f);
        fx.Fire(Gun.Rifle, from, new[] { new Landing(to, Surface.Concrete, -ahead) });
        _flash = 3;
    }
}
