using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Play;

/// <summary>
/// Where the frame goes, on this card and at this size: over a still picture each costly thing is taken away in turn, round and round, and what that saved is printed. Of each the quickest
/// quarter counts: every second frame or so the desktop is drawn in between by Windows (2.5 ms at 4K), and that is not ours.
/// </summary>
public sealed partial class Trials : Node
{
    private const int Each = 26, Settling = 12, Rounds = 4;

    private readonly List<(string Name, Action<bool> On, List<double> Times)> _trials = new();
    private readonly Dictionary<string, (double Seen, double Shade, double Draws)> _drawn = new();
    private int _frame = -240;

    public Trials(SiteView site, Node3D marks, Node3D cast, CanvasLayer hud, Viewport view)
    {
        var (air, sun) = (site.Air, site.Sun);
        var (scale, mode) = (view.Scaling3DScale, view.Scaling3DMode);
        void Try(string name, Action<bool> on) => _trials.Add((name, on, new()));
        List<GeometryInstance3D> Seen(Node under) => under.FindChildren("*", "GeometryInstance3D", true, false).Cast<GeometryInstance3D>().Where(n => n.IsVisibleInTree()).ToList();
        static string Kind(Node n) { var name = n.Name.ToString(); var cut = name.IndexOfAny("0123456789".ToCharArray()); return (cut > 0 ? name[..cut] : name).TrimEnd('_', '-'); }

        Try("everything", _ => { });
        Try("soldiers", on => cast.Visible = on);
        var people = Seen(cast).Where(n => n.CastShadow != GeometryInstance3D.ShadowCastingSetting.Off).Select(n => (Node: n, n.CastShadow)).ToList();
        Try("shadows of soldiers", on => people.ForEach(p => p.Node.CastShadow = on ? p.CastShadow : GeometryInstance3D.ShadowCastingSetting.Off));
        // The site by kinds of thing: those of a building by what they are, the patches by what grows or lies in them.
        foreach (var kind in site.GetChildren().OfType<GeometryInstance3D>().Where(n => n.Visible).GroupBy(n => n.Name.ToString() is var s && s.EndsWith("_out") ? "walls outside" : s.EndsWith("_in") ? "walls inside" : s.EndsWith("_shade") ? "shade of walls" : s.StartsWith("room_") ? "rooms" : s.StartsWith("door_") ? "doors" : s.StartsWith("glass_") ? "panes" : s.StartsWith("floor_") ? "floors" : Kind(n)))
        {
            var all = kind.ToList();
            Try(kind.Key, on => all.ForEach(n => n.Visible = on));
        }
        Try("marks", on => marks.Visible = on);
        Try("interface", on => hud.Visible = on);
        Try("shadow of the sun", on => sun.ShadowEnabled = on);
        Try("far half of it", on => sun.DirectionalShadowMode = on ? DirectionalLight3D.ShadowMode.Parallel2Splits : DirectionalLight3D.ShadowMode.Orthogonal);
        Try("disc of the sun", on => sun.LightAngularDistance = on ? 0.7f : 0);
        Try("sun's filter, low", on => RenderingServer.DirectionalSoftShadowFilterSetQuality(on ? RenderingServer.ShadowQuality.SoftLow : RenderingServer.ShadowQuality.SoftVeryLow));
        Try("lamps in rooms", on => site.Mute = on ? null : "in-");
        Try("daylight in rooms", on => site.Mute = on ? null : "day-");
        Try("air of rooms", on => air.VolumetricFogEnabled = on);
        Try("haze", on => air.FogEnabled = on);
        Try("smoothing (TAA)", on => view.UseTaa = on);
        Try("FSR", on => view.Scaling3DMode = on ? mode : Viewport.Scaling3DModeEnum.Bilinear);
        Try("MSAA if any", on => view.Msaa3D = Viewport.Msaa.Disabled);
        Try("adjustments", on => air.AdjustmentEnabled = on);
        var lod = view.MeshLodThreshold;
        foreach (var at in new[] { 2f, 4f, 8f }) Try($"finest meshes, {at}", on => view.MeshLodThreshold = on ? lod : at);
        // A shader told otherwise, everywhere on the site.
        var painted = site.FindChildren("*", "GeometryInstance3D", true, false).Cast<GeometryInstance3D>()
            .SelectMany(n => new[] { n.MaterialOverride }.Concat(n switch { MeshInstance3D m => Of(m.Mesh), MultiMeshInstance3D m => Of(m.Multimesh.Mesh), _ => Array.Empty<Material>() })).OfType<ShaderMaterial>().Distinct().ToList();
        static IEnumerable<Material> Of(Mesh? mesh) => mesh is null ? Array.Empty<Material>() : Enumerable.Range(0, mesh.GetSurfaceCount()).Select(mesh.SurfaceGetMaterial);
        void Told(string name, string file, Func<string, string> otherwise)
        {
            var own = painted.Where(m => m.Shader?.ResourcePath.GetFile().StartsWith(file) == true).ToList();
            if (own.Count == 0) { GD.Print($"trial: nothing is painted with {file}"); return; }
            var was = own[0].Shader;
            var other = new Shader { Code = otherwise(was.Code.Replace("#include \"site_", "#include \"res://shaders/site_").Replace("#include \"room_", "#include \"res://shaders/room_").Replace("#include \"bounce", "#include \"res://shaders/bounce")) };
            Try(name, on => own.ForEach(m => m.Shader = on ? was : other));
        }
        string Inlined(string code) => code.Replace("#include \"res://shaders/site_kit.gdshaderinc\"", FileAccess.GetFileAsString("res://shaders/site_kit.gdshaderinc"));
        static string Flat(string code) => code[..code.IndexOf("void fragment()", StringComparison.Ordinal)] + "void fragment() { ALBEDO = vec3(0.3); }";
        Told("ground: anisotropy", "site_ground", c => c.Replace("_anisotropic", ""));
        Told("ground: shine", "site_ground", c => c.Replace("diffuse_burley, specular_schlick_ggx", "diffuse_lambert, specular_disabled"));
        Told("ground: all its paint", "site_ground", Flat);
        Told("ground: paint and light", "site_ground", c => Flat(c).Replace("diffuse_burley, specular_schlick_ggx", "unshaded"));
        Told("yard: anisotropy", "site_kit", c => Inlined(c).Replace("_anisotropic", ""));
        Told("yard: shine", "site_kit", c => c.Replace("diffuse_burley, specular_schlick_ggx", "diffuse_lambert, specular_disabled"));
        Told("yard: all its paint", "site_kit", Flat);
        Try("size .55, not .50", on => view.Scaling3DScale = on ? scale : 0.5f);
        Try("site", on => site.Visible = on);
    }

    public override void _Ready()
    {
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
    }

    public override void _Process(double delta)
    {
        if (++_frame < 0) return;
        var (name, on, times) = _trials[_frame / Each % _trials.Count];
        var at = _frame % Each;
        if (at == 0) on(false);
        if (at > Settling) times.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(GetViewport().GetViewportRid()));
        if (at == Each - 1)
        {
            double Of(Viewport.RenderInfoType type, Viewport.RenderInfo what) => GetViewport().GetRenderInfo(type, what);
            _drawn[name] = (Of(Viewport.RenderInfoType.Visible, Viewport.RenderInfo.PrimitivesInFrame), Of(Viewport.RenderInfoType.Shadow, Viewport.RenderInfo.PrimitivesInFrame), Of(Viewport.RenderInfoType.Visible, Viewport.RenderInfo.DrawCallsInFrame));
            on(true);
        }
        if (_frame < Each * _trials.Count * Rounds - 1) return;
        var (whole, all) = (Quick(_trials[0].Times), _drawn["everything"]);
        GD.Print($"trial everything: {whole:0.00} ms, {all.Seen / 1000:0}k triangles and {all.Shade / 1000:0}k for shadows, {all.Draws:0} draws");
        foreach (var t in _trials.Skip(1).OrderBy(t => Quick(t.Times)))
            GD.Print($"trial without {t.Name,-22} {whole - Quick(t.Times),6:0.00} ms less, {(all.Seen - _drawn[t.Name].Seen) / 1000,6:0}k triangles, {(all.Shade - _drawn[t.Name].Shade) / 1000,6:0}k for shadows, {all.Draws - _drawn[t.Name].Draws,4:0} draws");
        GetTree().Quit();
        static double Quick(List<double> times) { var s = times.Order().ToList(); return s[s.Count / 4]; }
    }
}
