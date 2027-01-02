using Godot;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.SiteParts;

/// <summary>The site's materials, one of each, and the palette everything is painted from.</summary>
/// <remarks>
/// The colours are those of cheap paint left out of doors, close together and in the middle of the scale: whoever walks about here has to be what the eye goes to.
/// </remarks>
internal sealed class Paints
{
    public ShaderMaterial Outside { get; }
    public ShaderMaterial Inside { get; }
    public ShaderMaterial WallOutside { get; }
    public ShaderMaterial WallInside { get; }
    /// <summary>As the walls, but they can dissolve, which costs something: see site_wall.gdshaderinc.</summary>
    public ShaderMaterial RoofOutside { get; }
    public ShaderMaterial RoofInside { get; }
    public ShaderMaterial Decals { get; }
    /// <summary>The same marks within doors, where there is less light to see them by.</summary>
    public ShaderMaterial DecalsInside { get; }
    public ShaderMaterial Ground { get; }
    /// <summary>Grass from afar, and as a soldier has it round his knees.</summary>
    public ShaderMaterial Scrub { get; }
    public ShaderMaterial ScrubNear { get; }
    public ShaderMaterial Pebble { get; }
    /// <summary>What lies at the feet of whoever looks over a soldier's shoulder (<see cref="Underfoot"/>).</summary>
    public ShaderMaterial Turf { get; }
    public ShaderMaterial Grit { get; }
    /// <summary>The same further off, up the slopes.</summary>
    public ShaderMaterial TurfFar { get; }
    public ShaderMaterial GritFar { get; }

    /// <summary>What a floor is made of; each building has its own copy (<see cref="FloorOf"/>), with its own plan in it.</summary>
    private ShaderMaterial Floor { get; }
    private readonly System.Collections.Generic.List<ShaderMaterial> _floors = new();
    public ShaderMaterial Litter { get; }
    public ShaderMaterial Field { get; }
    public ShaderMaterial Wire { get; }
    public ShaderMaterial Glass { get; }

    public Paints()
    {
        var albedo = GD.Load<TextureLayered>("res://assets/site/site_albedo.webp");
        var surface = GD.Load<TextureLayered>("res://assets/site/site_surface.webp");
        var scans = GD.Load<TextureLayered>("res://assets/site/scans_colour.webp");
        var scanned = GD.Load<TextureLayered>("res://assets/site/scans_surface.webp");
        var noise = GD.Load<Texture2D>("res://assets/site/site_noise.png");
        Stalls.Note("  paints: pictures");

        ShaderMaterial Of(string shader)
        {
            var m = new ShaderMaterial { Shader = GD.Load<Shader>($"res://shaders/{shader}.gdshader") };
            m.SetShaderParameter("albedo_map", albedo);
            m.SetShaderParameter("surface_map", surface);
            m.SetShaderParameter("noise_map", noise);
            if (shader is "site_kit" or "site_wall" or "site_roof" or "site_foot" or "site_ghost")
            {
                m.SetShaderParameter("scan_colour", scans);
                m.SetShaderParameter("scan_surface", scanned);
            }
            return m;
        }

        Outside = Of("site_kit");
        Inside = Of("site_kit");
        Inside.SetShaderParameter("weather", 0.12f);
        for (var i = 0; i < 2; i++)
        {
            _feet[i] = Of("site_foot");
            _ghosts[i] = Of("site_ghost");
            // Before the marks on the ground, and before smoke and glass.
            _ghosts[i].RenderPriority = -4;
            if (i == 1) foreach (var m in new[] { _feet[i], _ghosts[i] }) m.SetShaderParameter("weather", 0.12f);
        }
        WallOutside = Of("site_wall");
        WallInside = Of("site_wall");
        WallInside.SetShaderParameter("weather", 0.12f);
        RoofOutside = Of("site_roof");
        RoofInside = Of("site_roof");
        RoofInside.SetShaderParameter("weather", 0.12f);
        Ground = Of("site_ground");
        Ground.SetShaderParameter("albedo_soft", albedo);
        Ground.SetShaderParameter("surface_soft", surface);
        Ground.SetShaderParameter("surface_near", surface);
        Ground.SetShaderParameter("to_sun", SiteView.ToSun);
        Decals = Of("site_decal");
        Decals.SetShaderParameter("sheet", GD.Load<Texture2D>("res://assets/site/site_decals.png"));
        Decals.RenderPriority = -3;      // then the dark under a man, then smoke, then everything else that is seen through
        DecalsInside = (ShaderMaterial)Decals.Duplicate();
        DecalsInside.SetShaderParameter("sky", 0.5f);
        var painted = GD.Load<Texture2D>("res://assets/site/ground_colour.jpg");
        Scrub = Of("site_scrub");
        Scrub.SetShaderParameter("blades", GD.Load<Texture2D>("res://assets/site/site_blades.png"));
        Scrub.SetShaderParameter("colour_map", painted);
        Scrub.SetShaderParameter("reach", (float)OutpostGround.Baked);
        ScrubNear = (ShaderMaterial)Scrub.Duplicate();
        Scrub.SetShaderParameter("begins", Grass.Near * 0.86f);
        ScrubNear.SetShaderParameter("ends", Grass.Near);
        Floor = Of("site_floor");
        Pebble = Of("site_pebble");
        Pebble.SetShaderParameter("scan_colour", scans);
        Pebble.SetShaderParameter("scan_surface", scanned);
        Pebble.SetShaderParameter("colour_map", painted);
        Pebble.SetShaderParameter("reach", (float)OutpostGround.Baked);
        Pebble.SetShaderParameter("layer", (float)Scans.Of("pebble-a").Layer[0]);
        Turf = (ShaderMaterial)Scrub.Duplicate();
        Turf.SetShaderParameter("begins", -1f);
        Turf.SetShaderParameter("ends", Underfoot.Gone);
        Turf.SetShaderParameter("full", Underfoot.Full);
        Turf.SetShaderParameter("of_ground", 0.55f);
        Grit = (ShaderMaterial)Pebble.Duplicate();
        Grit.SetShaderParameter("gone", Underfoot.Gone);
        Grit.SetShaderParameter("full", Underfoot.Full);
        TurfFar = (ShaderMaterial)Turf.Duplicate();
        GritFar = (ShaderMaterial)Grit.Duplicate();
        TurfFar.SetShaderParameter("ends", Underfoot.Furthest);
        GritFar.SetShaderParameter("gone", Underfoot.Furthest);
        foreach (var m in new[] { TurfFar, GritFar })
        {
            m.SetShaderParameter("low", 1f);
            m.SetShaderParameter("comes", Underfoot.Gone * 0.85f);
        }
        Litter = Of("site_litter");
        Field = Of("site_field");
        Field.RenderPriority = 2;
        Wire = Of("site_wire");
        Glass = Of("site_glass");
        // Before smoke, which goes at -1: drawn after it a pane or a fence behind a cloud stood out in front of it.
        Wire.RenderPriority = Glass.RenderPriority = -2;
    }

    /// <summary>What a thing wears that is being seen through (<see cref="SiteView.SeeThrough"/>): out of doors and in a room.</summary>
    public ShaderMaterial Foot(bool inside) => _feet[inside ? 1 : 0];
    public ShaderMaterial Ghost(bool inside) => _ghosts[inside ? 1 : 0];
    private readonly ShaderMaterial[] _feet = new ShaderMaterial[2], _ghosts = new ShaderMaterial[2];

    /// <summary>A floor painted this colour.</summary>
    public ShaderMaterial FloorOf(Color paint)
    {
        var floor = (ShaderMaterial)Floor.Duplicate();
        floor.SetShaderParameter("paint", paint);
        _floors.Add(floor);
        return floor;
    }

    public void Alarm(float amount)
    {
        foreach (var m in new[] { Outside, Inside, WallOutside, WallInside, RoofOutside, RoofInside, Glass, Field, _feet[0], _feet[1], _ghosts[0], _ghosts[1] }) m.SetShaderParameter("alarm", amount);
    }

    /// <summary>How much of their light the lit parts give: one with power, nearly nothing without.</summary>
    public void Power(float amount)
    {
        foreach (var m in new[] { Outside, Inside, WallOutside, WallInside, RoofOutside, RoofInside, Glass, _feet[0], _feet[1], _ghosts[0], _ghosts[1] }) m.SetShaderParameter("glow_scale", Mathf.Lerp(0.03f, 1f, amount));
        foreach (var m in new[] { Inside, WallInside, RoofInside, _feet[1], _ghosts[1] }) m.SetShaderParameter("unlit", 1 - amount);
        foreach (var m in _floors) m.SetShaderParameter("unlit", 1 - amount);
        DecalsInside.SetShaderParameter("sky", Mathf.Lerp(0.17f, 0.5f, amount));
    }

    // The palette, in sRGB. Nothing here is a colour anybody would name: it is primer, galvanising, field drab and whatever twenty summers leave of white.
    private static Color C(float r, float g, float b) => new(r, g, b);

    public static readonly Finish Bone = new(Stuff.Dark, C(0.600f, 0.590f, 0.555f), 0.65f);
    public static readonly Finish Sage = new(Stuff.Paint, C(0.420f, 0.435f, 0.385f), 0.65f);
    public static readonly Finish Slate = new(Stuff.Paint, C(0.345f, 0.350f, 0.350f), 0.6f);
    public static readonly Finish Ochre = new(Stuff.Paint, C(0.560f, 0.450f, 0.235f), 0.65f);
    public static readonly Finish Olive = new(Stuff.Paint, C(0.345f, 0.345f, 0.265f), 0.7f);
    public static readonly Finish Sand = new(Stuff.Paint, C(0.530f, 0.490f, 0.410f), 0.7f);
    public static readonly Finish Red = new(Stuff.Paint, C(0.440f, 0.175f, 0.135f), 0.6f);

    public static readonly Finish Steel = new(Stuff.Steel, C(0.50f, 0.50f, 0.50f), 0.45f, 0.75f);
    public static readonly Finish DarkSteel = new(Stuff.Steel, C(0.265f, 0.265f, 0.265f), 0.65f, 0.4f);
    public static readonly Finish Iron = new(Stuff.Rust, C(0.470f, 0.400f, 0.350f), 0.85f, 0.1f);
    public static readonly Finish Galvanised = new(Stuff.Steel, C(0.50f, 0.50f, 0.49f), 0.62f, 0.45f);
    public static readonly Finish Black = new(Stuff.Dark, C(0.13f, 0.13f, 0.13f), 0.7f, 0.05f);
    public static readonly Finish Rubber = new(Stuff.Dark, C(0.115f, 0.112f, 0.108f), 0.92f);
    public static readonly Finish Tread = new(Stuff.Tread, C(0.40f, 0.40f, 0.39f), 0.6f, 0.4f);
    public static readonly Finish Grille = new(Stuff.Grille, C(0.36f, 0.36f, 0.35f), 0.6f, 0.3f);
    public static readonly Finish Concrete = new(Stuff.Cast, C(0.560f, 0.545f, 0.515f), 0.9f);
    public static readonly Finish Canvas = new(Stuff.Cloth, C(0.440f, 0.410f, 0.330f), 0.95f);
    public static readonly Finish Blanket = new(Stuff.Cloth, C(0.310f, 0.325f, 0.330f), 0.95f);

    public static readonly Finish WarmLight = new(Stuff.Dark, C(1.0f, 0.86f, 0.66f), 0.4f, 0, 2.2f);
    public static readonly Finish WhiteLight = new(Stuff.Dark, C(0.95f, 0.97f, 1.0f), 0.4f, 0, 2.2f);
    public static readonly Finish RedBlink = new(Stuff.Dark, C(1.0f, 0.10f, 0.05f), 0.4f, 0, 5f, Lit.Blink);
    public static readonly Finish GreenLight = new(Stuff.Dark, C(0.35f, 1.0f, 0.50f), 0.4f, 0, 2f);
    public static readonly Finish RedLight = new(Stuff.Dark, C(1.0f, 0.16f, 0.08f), 0.4f, 0, 2.5f);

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
