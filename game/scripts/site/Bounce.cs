using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.SiteParts;

/// <summary>
/// The light the ground throws back, and where the sun falls: a map of the yard, half a metre to a point, worked out while the site is built. Walls, things and soldiers
/// read it (bounce.gdshaderinc) instead of a light the engine would have to find out every frame: SDFGI costs 3 to 5 ms at 4K and 330 MB, voxels 2.6 ms and 40 s of baking,
/// SSIL 4 ms, this nothing that can be measured. It holds for walls that open and roofs that lift, because it is the yard's and not the rooms'.
/// </summary>
internal static class Bounce
{
    private const int Side = 384;
    private const float Reach = (float)OutpostGround.Baked, Cell = 2 * Reach / Side;

    /// <summary>In the alpha of the map: full sun 1, shade 0, within doors this.</summary>
    private const float Indoors = -1f;

    public static Image Work(Site site, Vector3 sun, Image ground)
    {
        int n = Side * Side;
        float[] low = new float[n], top = new float[n];
        var within = new bool[n];
        var tone = new Vector3[n];
        float At(int i) => -Reach + (i + 0.5f) * Cell;
        Parallel.For(0, Side, j =>
        {
            for (var i = 0; i < Side; i++) top[j * Side + i] = low[j * Side + i] = (float)site.Ground.Height(At(i), At(j));
        });
        for (var j = 0; j < Side; j++) for (var i = 0; i < Side; i++)
        {
            var c = ground.GetPixel(i * ground.GetWidth() / Side, j * ground.GetHeight() / Side).SrgbToLinear();
            tone[j * Side + i] = new Vector3(c.R, c.G, c.B);
        }

        void Stand(double x, double z, double round, Func<Point, bool> covers, float height, bool house)
        {
            int i0 = Math.Max(0, (int)((x - round + Reach) / Cell)), i1 = Math.Min(Side - 1, (int)((x + round + Reach) / Cell)), j0 = Math.Max(0, (int)((z - round + Reach) / Cell)), j1 = Math.Min(Side - 1, (int)((z + round + Reach) / Cell));
            for (var j = j0; j <= j1; j++) for (var i = i0; i <= i1; i++)
            {
                if (!covers(new Point(At(i), At(j)))) continue;
                var k = j * Side + i;
                top[k] = Math.Max(top[k], low[k] + height);
                within[k] |= house;
            }
        }

        foreach (var b in site.Buildings)
        {
            var middle = new Point(b.Outline.Average(p => p.X), b.Outline.Average(p => p.Z));
            Stand(middle.X, middle.Z, b.Outline.Max(p => p.DistanceTo(middle)), p => Plan.Inside(b.Outline, p), (float)b.RoofHeight, true);
        }
        foreach (var p in site.Props.Where(p => p.Height > 0.7))
            Stand(p.Centre.X, p.Centre.Z, (p.Width + p.Depth) / 2 + 1, q => Plan.ToLocal(p.Centre, p.TurnDegrees, q) is var (u, v) && Math.Abs(u) < p.Width / 2 + 0.1 && Math.Abs(v) < p.Depth / 2 + 0.1, (float)p.Height, false);
        foreach (var w in site.Walls.Where(w => w.Building is null && w.Matter == Matter.Solid))
            Stand((w.A.X + w.B.X) / 2, (w.A.Z + w.B.Z) / 2, w.A.DistanceTo(w.B) / 2 + 1, q => Plan.DistanceTo(w.A, w.B, q) < 0.3, (float)w.Top, false);

        // Towards the sun from the ground, and from a man's chest: what stands higher than the ray keeps it off.
        var flat = new Vector2(sun.X, sun.Z);
        float rise = sun.Y / flat.Length() * Cell;
        flat = flat.Normalized();
        float[] floor = new float[n], chest = new float[n];
        Parallel.For(0, Side, j =>
        {
            for (var i = 0; i < Side; i++)
            {
                var k = j * Side + i;
                if (within[k]) { chest[k] = Indoors; continue; }
                floor[k] = Free(i, j, low[k] + 0.1f);
                chest[k] = Free(i, j, low[k] + 1.1f);
            }
        });
        float Free(int i, int j, float y)
        {
            var free = 1f;
            for (var s = 1; s < 90; s++)
            {
                int x = Mathf.RoundToInt(i + flat.X * s), z = Mathf.RoundToInt(j + flat.Y * s);
                if (x < 0 || z < 0 || x >= Side || z >= Side) break;
                free = Math.Min(free, Mathf.Clamp(0.5f + (y + rise * s - top[z * Side + x]) / (0.12f + 0.02f * s), 0, 1));
                if (free <= 0) break;
            }
            return free;
        }

        // What a wall gets of it comes from some metres of ground, not from a point.
        var light = new Vector3[n];
        for (var k = 0; k < n; k++) light[k] = within[k] ? Vector3.Zero : tone[k] * floor[k];
        for (var pass = 0; pass < 3; pass++) { light = Smear(light, 1, 0); light = Smear(light, 0, 1); }
        Vector3[] Smear(Vector3[] v, int dx, int dz)
        {
            var to = new Vector3[n];
            Parallel.For(0, Side, j =>
            {
                for (var i = 0; i < Side; i++)
                {
                    var sum = Vector3.Zero;
                    for (var s = -2; s <= 2; s++) sum += v[Math.Clamp(j + s * dz, 0, Side - 1) * Side + Math.Clamp(i + s * dx, 0, Side - 1)];
                    to[j * Side + i] = sum / 5;
                }
            });
            return to;
        }

        var made = Image.CreateEmpty(Side, Side, false, Image.Format.Rgbah);
        for (var j = 0; j < Side; j++) for (var i = 0; i < Side; i++) { var (v, a) = (light[j * Side + i], chest[j * Side + i]); made.SetPixel(i, j, new Color(v.X, v.Y, v.Z, a)); }
        made.GenerateMipmaps();
        return made;
    }

    /// <summary>For every shader that asks. The sky's own share is what an open place has of it at noon or now, in the units of the lamp.</summary>
    public static void Tell(Image map, Vector3 toSun, Color sun, float energy, float sky)
    {
        RenderingServer.GlobalShaderParameterSet("bounce_map", ImageTexture.CreateFromImage(map));
        RenderingServer.GlobalShaderParameterSet("sun_way", toSun);
        var c = sun.SrgbToLinear();
        RenderingServer.GlobalShaderParameterSet("sun_light", new Vector3(c.R, c.G, c.B) * energy);
        RenderingServer.GlobalShaderParameterSet("sky_light", new Vector3(0.62f, 0.70f, 0.80f) * (sky / SiteView.SkyEnergy));
    }

    /// <summary>The site is gone: in the hangar and before a plain wall a soldier has the lamps there and no sun at his back.</summary>
    public static void Forget()
    {
        RenderingServer.GlobalShaderParameterSet("bounce_map", GD.Load<Texture2D>("res://assets/site/bounce_none.png"));
        RenderingServer.GlobalShaderParameterSet("sun_light", Vector3.Zero);
        RenderingServer.GlobalShaderParameterSet("sky_light", new Vector3(0.10f, 0.11f, 0.13f));
        RenderingServer.GlobalShaderParameterSet("roof_off", 0f);
        RenderingServer.GlobalShaderParameterSet("room_map", GD.Load<Texture2D>("res://assets/site/room_none.png"));
    }
}
