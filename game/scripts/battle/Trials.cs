using System;
using Godot;

namespace Hexcom.Game.Play;

/// <summary>Turns one costly thing off at a time over a still picture and prints what it saved: where the frame goes, on this card, at this size.</summary>
public sealed partial class Trials : Node
{
    private const double Each = 2.0, Settling = 0.6;

    private readonly (string Name, Action On, Action Off)[] _trials;
    private int _at;
    private double _time, _sum;
    private int _frames;

    public Trials(SiteView site, Marks_ marks, Node3D cast, CanvasLayer hud, Viewport view)
    {
        var air = site.Air;
        var sun = site.Sun;
        var scale = view.Scaling3DScale;
        var mode = view.Scaling3DMode;
        void Nothing() { }
        void Draw(Viewport.Scaling3DModeEnum how, float share, bool smooth)
        {
            view.Scaling3DMode = how;
            view.Scaling3DScale = share;
            view.Msaa3D = smooth ? Viewport.Msaa.Msaa2X : Viewport.Msaa.Disabled;
        }
        void Back()
        {
            Draw(mode, scale, true);
            view.ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Disabled;
        }
        _trials = new (string, Action, Action)[]
        {
            ("as it is", Nothing, Nothing),
            ("no ssao", () => air.SsaoEnabled = false, () => air.SsaoEnabled = true),
            ("no glow", () => air.GlowEnabled = false, () => air.GlowEnabled = true),
            ("no sun shadow", () => sun.ShadowEnabled = false, () => sun.ShadowEnabled = true),
            ("sun shadow 4096", () => RenderingServer.DirectionalShadowAtlasSetSize(4096, true), () => RenderingServer.DirectionalShadowAtlasSetSize(8192, true)),
            ("soft filter 1", () => RenderingServer.DirectionalSoftShadowFilterSetQuality(RenderingServer.ShadowQuality.SoftVeryLow), () => RenderingServer.DirectionalSoftShadowFilterSetQuality(RenderingServer.ShadowQuality.SoftMedium)),
            ("no msaa", () => view.Msaa3D = Viewport.Msaa.Disabled, () => view.Msaa3D = Viewport.Msaa.Msaa2X),
            ("scale 0.5", () => view.Scaling3DScale = 0.5f, () => view.Scaling3DScale = scale),
            ("bilinear", () => view.Scaling3DMode = Viewport.Scaling3DModeEnum.Bilinear, () => view.Scaling3DMode = mode),
            ("fsr1 .5, msaa", () => Draw(Viewport.Scaling3DModeEnum.Fsr, 0.5f, true), Back),
            ("fsr1 .59, fxaa", () => { Draw(Viewport.Scaling3DModeEnum.Fsr, 0.59f, false); view.ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Fxaa; }, Back),
            ("fsr1, taa", () => { Draw(mode, scale, false); view.UseTaa = true; }, () => { Back(); view.UseTaa = false; }),
            ("fsr2 .5", () => Draw(Viewport.Scaling3DModeEnum.Fsr2, 0.5f, false), Back),
            ("fsr2 .59", () => Draw(Viewport.Scaling3DModeEnum.Fsr2, 0.59f, false), Back),
            ("no marks", () => marks.Set(false), () => marks.Set(true)),
            ("no soldiers", () => cast.Visible = false, () => cast.Visible = true),
            ("no interface", () => hud.Visible = false, () => hud.Visible = true),
            ("no site", () => site.Visible = false, () => site.Visible = true),
            ("as it is", Nothing, Nothing),
        };
    }

    /// <summary>Something that can be shown or hidden.</summary>
    public sealed record Marks_(Action<bool> Set);

    public override void _Ready()
    {
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
        _trials[0].On();
    }

    public override void _Process(double delta)
    {
        _time += delta;
        if (_time > Settling)
        {
            _sum += RenderingServer.ViewportGetMeasuredRenderTimeGpu(GetViewport().GetViewportRid());
            _frames++;
        }
        if (_time < Each) return;
        GD.Print($"trial {_trials[_at].Name,-18} {_sum / _frames:0.0} ms gpu, {_frames / (Each - Settling):0} fps");
        _trials[_at].Off();
        _time = _sum = 0;
        _frames = 0;
        if (++_at >= _trials.Length)
        {
            GetTree().Quit();
            return;
        }
        _trials[_at].On();
    }
}
