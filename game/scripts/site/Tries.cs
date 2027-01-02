using System;
using System.Globalization;
using System.Linq;
using Godot;

namespace Hexcom.Game.SiteParts;

/// <summary>Light and air tried out without building anew: in the site's demo picture by picture, and in the raid for the whole of it with <c>--air "..."</c>. Nothing of it is on by itself.</summary>
internal static class Tries
{
    /// <summary>Two other hours, to be looked at: <c>--air late</c>, the sun half as high and everything gold, and <c>--air night</c>, a moon and the yard's own floodlights.</summary>
    private static string Hour(string name) => name switch
    {
        "late" => "sun.light_color=1,0.82,0.62;sun.light_energy=3.6;air.ambient_light_energy=0.5;sun.at=250,12",
        "night" => "sun.light_color=0.72,0.82,1;sun.light_energy=0.30;sun.light_angular_distance=5;air.ambient_light_energy=0.15;air.background_energy_multiplier=0.10;air.fog_light_color=0.05,0.06,0.085;air.tonemap_exposure=1.5;masts=14;sun.at=300,38",
        _ => name,
    };

    public static void Asked(SiteView view)
    {
        var all = OS.GetCmdlineUserArgs();
        var i = Array.IndexOf(all, "--air");
        if (i >= 0 && i + 1 < all.Length) foreach (var one in Hour(all[i + 1]).Split(';', StringSplitOptions.RemoveEmptyEntries)) Set(view, one);
    }

    private static float[] Numbers(string text) => text.Split(',').Select(n => float.Parse(n, CultureInfo.InvariantCulture)).ToArray();

    /// <summary>Anything of the sun or the air, tried by its name in the engine: <c>--set "sun.shadow_blur=1;air.ssao_enabled=true;quality.sun=3;sun.at=246,30"</c>. It stays for the pictures after it.</summary>
    public static void Set(SiteView view, string one, Camera3D? camera = null)
    {
        var (name, text) = (one[..one.IndexOf('=')], one[(one.IndexOf('=') + 1)..]);
        if (name == "quality.sun") { RenderingServer.DirectionalSoftShadowFilterSetQuality((RenderingServer.ShadowQuality)int.Parse(text)); return; }
        if (name == "quality.atlas") { RenderingServer.DirectionalShadowAtlasSetSize(int.Parse(text), true); return; }
        if (name == "quality.ssao") { RenderingServer.EnvironmentSetSsaoQuality((RenderingServer.EnvironmentSsaoQuality)int.Parse(text), true, 0.5f, 2, 50, 300); return; }
        if (name == "quality.ssil") { RenderingServer.EnvironmentSetSsilQuality((RenderingServer.EnvironmentSsilQuality)int.Parse(text), true, 0.5f, 4, 50, 300); return; }
        if (name == "focus")
        {
            if (camera is null) return;
            var at = Numbers(text);
            if (at[0] > 0) new Play.ShotFocus(at[0], at[1], at[2]).Set(camera); else Play.ShotFocus.Clear(camera);
            return;
        }
        if (name == "masts")
        {
            foreach (var old in view.GetChildren().OfType<SpotLight3D>().Where(s => s.Name.ToString().StartsWith("flood")).ToList()) old.QueueFree();
            foreach (var lamp in view.Site.Lamps.Where(l => l.Id.StartsWith("mast")))
            {
                var flood = new SpotLight3D { Name = "flood", LightColor = new Color(1f, 0.86f, 0.66f), LightEnergy = Numbers(text)[0], SpotRange = 24, SpotAngle = 62, SpotAttenuation = 0.9f, SpotAngleAttenuation = 0.6f, ShadowEnabled = true, ShadowBlur = 1.5f };
                view.AddChild(flood);
                var at = new Vector3((float)lamp.At.X, view.HeightAt((float)lamp.At.X, (float)lamp.At.Z) + (float)lamp.Height, (float)lamp.At.Z);
                // Beside the mast, over the yard: from its middle the mast itself would shade a strip of it.
                var side = new Vector3(-at.X, 0, -at.Z).Normalized();
                flood.LookAtFromPosition(at + side * 1.0f - Vector3.Up * 0.5f, at + side * 1.5f - Vector3.Up * 2.5f, Vector3.Forward);
            }
            return;
        }
        if (name.StartsWith("node.")) { foreach (var node in view.GetChildren().OfType<Node3D>().Where(n => n.Name.ToString().StartsWith(name[5..]))) node.Visible = text == "true"; return; }
        if (name == "quality.gihalf") { RenderingServer.GISetUseHalfResolution(text == "true"); return; }
        if (name == "sun.at")
        {
            var (b, h) = (Mathf.DegToRad(Numbers(text)[0]), Mathf.DegToRad(Numbers(text)[1]));
            view.Sun.LookAtFromPosition(new Vector3(Mathf.Sin(b) * Mathf.Cos(h), Mathf.Sin(h), -Mathf.Cos(b) * Mathf.Cos(h)) * 50, Vector3.Zero, Vector3.Up);
            view.Air.SkyRotation = new Vector3(0, -(b - Mathf.DegToRad(216.2f)), 0);
            var way = view.Sun.Position.Normalized();
            Bounce.Tell(Bounce.Work(view.Site, way, GD.Load<Texture2D>("res://assets/site/ground_tone.png").GetImage()), way, view.Sun.LightColor, view.Sun.LightEnergy, view.Air.AmbientLightEnergy);
            return;
        }
        GodotObject on = name.StartsWith("sun.") ? view.Sun : view.Air;
        name = name[4..];
        on.Set(name, text switch { "true" => true, "false" => false, _ when text.Contains(',') => new Color(Numbers(text)[0], Numbers(text)[1], Numbers(text)[2]), _ when on.Get(name).VariantType == Variant.Type.Int => int.Parse(text), _ => Numbers(text)[0] });
    }
}
