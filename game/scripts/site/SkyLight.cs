using System;
using Godot;

namespace Hexcom.Game.SiteParts;

/// <summary>
/// The light of one real afternoon: a photographed sky (CC0, Poly Haven), shrunk to what shade and puddles need of it. The sun is taken out of the
/// picture, for it is a lamp of its own here and casts shadows; where it stood and what colour it was are printed when the sky is packed, and written below.
/// </summary>
internal static class SkyLight
{
    public const string File = "res://assets/site/sky.exr";

    public static void Pack(string from, string into)
    {
        var sky = Image.LoadFromFile(from);
        sky.Convert(Image.Format.Rgbf);
        int w = sky.GetWidth(), h = sky.GetHeight();
        // The brightest point, then the light within ten degrees of it over what the sky about it gives.
        var (best, sx, sy) = (0f, 0, 0);
        for (var y = 0; y < h / 2; y++) for (var x = 0; x < w; x++) { var l = sky.GetPixel(x, y).Luminance; if (l > best) (best, sx, sy) = (l, x, y); }
        Vector3 To(double x, double y) { double a = (x + 0.5) / w * Math.Tau, e = Math.PI / 2 - (y + 0.5) / h * Math.PI; return new Vector3((float)(Math.Sin(a) * Math.Cos(e)), (float)Math.Sin(e), (float)(-Math.Cos(a) * Math.Cos(e))); }
        var sun = To(sx, sy);
        Vector3 disc = Vector3.Zero, all = Vector3.Zero, up = Vector3.Zero;
        const float cap = 6f;
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            var c = sky.GetPixel(x, y);
            var d = To(x, y);
            var share = (float)(Math.Cos(Math.PI / 2 - (y + 0.5) / h * Math.PI) * 0 + Math.Sin((y + 0.5) / h * Math.PI) * Math.Tau / w * Math.PI / h);
            var v = new Vector3(c.R, c.G, c.B);
            var over = Math.Max(1f, c.Luminance / cap);
            var kept = v / over;
            disc += (v - kept) * share;
            if (d.Y > 0) { all += kept * share; up += kept * share * d.Y; }
            if (over > 1) sky.SetPixel(x, y, new Color(kept.X, kept.Y, kept.Z));
        }
        GD.Print($"sun {best} at {sx},{sy} of {w}x{h}: height {Mathf.RadToDeg(Mathf.Asin(sun.Y)):F1}, bearing in the picture {Mathf.RadToDeg(Mathf.Atan2(sun.X, -sun.Z)):F1}; beam {disc}, sky on the flat {up}, sky {all}");
        sky.Resize(1024, 512, Image.Interpolation.Trilinear);
        sky.SaveExr(into + "/sky.exr");
    }
}
