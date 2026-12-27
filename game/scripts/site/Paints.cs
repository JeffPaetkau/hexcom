using Godot;

namespace Hexcom.Game.SiteParts;

/// <summary>The site's materials, one of each, and the palette everything is painted from.</summary>
/// <remarks>
/// The scheme: bone-white and grey-green plate over dark steel, orange for the station's own marks, amber and black for hazards. The ground is a
/// quiet grey-buff in the middle of the scale: a light squad and a near-black enemy both stand off it, and strong orange means a lamp, a door or a sign.
/// </remarks>
internal sealed class Paints
{
    public ShaderMaterial Outside { get; }
    public ShaderMaterial Inside { get; }
    public ShaderMaterial WallOutside { get; }
    public ShaderMaterial WallInside { get; }
    public ShaderMaterial Decals { get; }
    public ShaderMaterial Ground { get; }
    public ShaderMaterial Scrub { get; }
    public ShaderMaterial Field { get; }
    public ShaderMaterial Glass { get; }
    public ShaderMaterial Beam { get; }

    public Paints()
    {
        var albedo = GD.Load<TextureLayered>("res://assets/site/site_albedo.webp");
        var surface = GD.Load<TextureLayered>("res://assets/site/site_surface.webp");
        var scans = GD.Load<TextureLayered>("res://assets/site/scans_colour.webp");
        var scanned = GD.Load<TextureLayered>("res://assets/site/scans_surface.webp");
        var noise = GD.Load<Texture2D>("res://assets/site/site_noise.png");

        ShaderMaterial Of(string shader)
        {
            var m = new ShaderMaterial { Shader = GD.Load<Shader>($"res://shaders/{shader}.gdshader") };
            m.SetShaderParameter("albedo_map", albedo);
            m.SetShaderParameter("surface_map", surface);
            m.SetShaderParameter("noise_map", noise);
            if (shader is "site_kit" or "site_wall")
            {
                m.SetShaderParameter("scan_colour", scans);
                m.SetShaderParameter("scan_surface", scanned);
            }
            return m;
        }

        Outside = Of("site_kit");
        Inside = Of("site_kit");
        Inside.SetShaderParameter("weather", 0.12f);
        WallOutside = Of("site_wall");
        WallInside = Of("site_wall");
        WallInside.SetShaderParameter("weather", 0.12f);
        Ground = Of("site_ground");
        Ground.SetShaderParameter("albedo_soft", albedo);
        Ground.SetShaderParameter("surface_soft", surface);
        Decals = Of("site_decal");
        Decals.SetShaderParameter("sheet", GD.Load<Texture2D>("res://assets/site/site_decals.png"));
        Decals.RenderPriority = 1;
        Scrub = Of("site_scrub");
        Field = Of("site_field");
        Field.RenderPriority = 2;
        Glass = Of("site_glass");
        Beam = Of("site_beam");
        Beam.RenderPriority = 3;
    }

    public void Alarm(float amount)
    {
        foreach (var m in new[] { Outside, Inside, WallOutside, WallInside, Glass, Field }) m.SetShaderParameter("alarm", amount);
    }

    /// <summary>How much of their light the lit parts give: one with power, nearly nothing without.</summary>
    public void Power(float amount)
    {
        foreach (var m in new[] { Outside, Inside, WallOutside, WallInside, Glass }) m.SetShaderParameter("glow_scale", Mathf.Lerp(0.03f, 1f, amount));
    }

    // The palette, in sRGB.
    private static Color C(float r, float g, float b) => new(r, g, b);

    public static readonly Finish Bone = new(Stuff.Paint, C(0.72f, 0.72f, 0.69f), 0.55f);
    public static readonly Finish Sage = new(Stuff.Paint, C(0.45f, 0.49f, 0.45f), 0.55f);
    public static readonly Finish Slate = new(Stuff.Paint, C(0.33f, 0.36f, 0.39f), 0.5f);
    public static readonly Finish Orange = new(Stuff.Paint, C(0.80f, 0.37f, 0.13f), 0.5f);
    public static readonly Finish Amber = new(Stuff.Paint, C(0.85f, 0.60f, 0.18f), 0.5f);
    public static readonly Finish Rust = new(Stuff.Paint, C(0.50f, 0.25f, 0.17f), 0.65f);
    public static readonly Finish Teal = new(Stuff.Paint, C(0.22f, 0.40f, 0.43f), 0.55f);
    public static readonly Finish Olive = new(Stuff.Paint, C(0.40f, 0.41f, 0.30f), 0.6f);
    public static readonly Finish Sand = new(Stuff.Paint, C(0.58f, 0.55f, 0.48f), 0.6f);
    public static readonly Finish Red = new(Stuff.Paint, C(0.62f, 0.17f, 0.12f), 0.5f);

    public static readonly Finish Steel = new(Stuff.Steel, C(0.52f, 0.53f, 0.54f), 0.42f, 0.85f);
    public static readonly Finish DarkSteel = new(Stuff.Steel, C(0.27f, 0.28f, 0.30f), 0.5f, 0.6f);
    public static readonly Finish Black = new(Stuff.Dark, C(0.13f, 0.135f, 0.145f), 0.6f, 0.1f);
    public static readonly Finish Rubber = new(Stuff.Dark, C(0.10f, 0.10f, 0.10f), 0.85f);
    public static readonly Finish Tread = new(Stuff.Tread, C(0.42f, 0.43f, 0.44f), 0.5f, 0.6f);
    public static readonly Finish Grille = new(Stuff.Grille, C(0.36f, 0.38f, 0.40f), 0.5f, 0.5f);
    public static readonly Finish Concrete = new(Stuff.Concrete, C(0.58f, 0.59f, 0.60f), 0.85f);
    public static readonly Finish DarkConcrete = new(Stuff.Concrete, C(0.41f, 0.425f, 0.44f), 0.85f);
    public static readonly Finish Canvas = new(Stuff.Cloth, C(0.47f, 0.44f, 0.34f), 0.9f);
    public static readonly Finish Blanket = new(Stuff.Cloth, C(0.33f, 0.38f, 0.42f), 0.9f);

    public static readonly Finish WarmLight = new(Stuff.Dark, C(1.0f, 0.80f, 0.52f), 0.4f, 0, 5f);
    public static readonly Finish CyanLight = new(Stuff.Dark, C(0.42f, 0.92f, 1.0f), 0.4f, 0, 4f);
    public static readonly Finish WhiteLight = new(Stuff.Dark, C(0.92f, 0.97f, 1.0f), 0.4f, 0, 4f);
    public static readonly Finish CyanStrip = new(Stuff.Dark, C(0.30f, 0.86f, 1.0f), 0.4f, 0, 3.2f, Lit.Strip);
    public static readonly Finish WarmStrip = new(Stuff.Dark, C(1.0f, 0.66f, 0.30f), 0.4f, 0, 3.2f, Lit.Strip);
    public static readonly Finish RedBlink = new(Stuff.Dark, C(1.0f, 0.10f, 0.05f), 0.4f, 0, 7f, Lit.Blink);
    public static readonly Finish GreenLight = new(Stuff.Dark, C(0.30f, 1.0f, 0.50f), 0.4f, 0, 3f);
    public static readonly Finish RedLight = new(Stuff.Dark, C(1.0f, 0.16f, 0.08f), 0.4f, 0, 3.5f);

    /// <summary>The colour a lamp of a given name throws.</summary>
    public static Color LampColour(string name) => name switch
    {
        "warm" => C(1.0f, 0.84f, 0.66f),
        "cyan" => C(0.90f, 0.96f, 1.0f),
        "red" => C(1.0f, 0.20f, 0.10f),
        _ => C(0.88f, 0.94f, 1.0f),
    };

    public static Finish LampFinish(string name) => name switch { "warm" => WarmLight, "red" => RedBlink, _ => WhiteLight };
}
