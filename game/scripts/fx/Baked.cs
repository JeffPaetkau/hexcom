using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Godot;

namespace Hexcom.Game.Fx;

/// <summary>
/// The noise that smoke, dust and stains are cut from. It is the same every time, so it was worked out once (<c>FxDemo --bake-noise</c>) and is kept in the assembly.
/// </summary>
/// <remarks>
/// It used to be drawn with the engine's own objects on another thread at every start, and one start in some hundreds died there, why was never found. Reading it
/// touches nothing of the engine and may be done anywhere; the pictures are made of it on the main thread only.
/// </remarks>
internal static class Baked
{
    private const string Name = "fx.noise";

    /// <summary>Where it lies in the source, for whoever bakes it again.</summary>
    public const string File = "res://assets/fx/noise.bin";

    private sealed record Part(int Wide, int High, int Deep, bool Smaller, int Format, byte[] Data);

    private static readonly Lazy<Dictionary<string, Part>> Parts = new(() =>
    {
        using var file = typeof(Baked).Assembly.GetManifestResourceStream(Name) ?? throw new InvalidOperationException("The noise is not in the assembly.");
        using var from = new BinaryReader(new BrotliStream(file, CompressionMode.Decompress));
        var parts = new Dictionary<string, Part>();
        for (var left = from.ReadInt32(); left > 0; left--)
            parts[from.ReadString()] = new Part(from.ReadInt32(), from.ReadInt32(), from.ReadInt32(), from.ReadBoolean(), from.ReadInt32(), from.ReadBytes(from.ReadInt32()));
        return parts;
    });

    /// <summary>Unpack it, on whatever thread has the time.</summary>
    public static void Read() => _ = Parts.Value;

    /// <summary>One of the pictures, on the main thread.</summary>
    public static ImageTexture Picture(string name)
    {
        var p = Parts.Value[name];
        using var image = Image.CreateFromData(p.Wide, p.High, p.Smaller, (Image.Format)p.Format, p.Data);
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>The noise with depth, on the main thread.</summary>
    public static ImageTexture3D Solid(string name)
    {
        var p = Parts.Value[name];
        var size = p.Data.Length / p.Deep;
        var layers = new Godot.Collections.Array<Image>(Enumerable.Range(0, p.Deep).Select(z => Image.CreateFromData(p.Wide, p.High, false, (Image.Format)p.Format, p.Data.AsSpan(z * size, size).ToArray())));
        var solid = new ImageTexture3D();
        solid.Create((Image.Format)p.Format, p.Wide, p.High, p.Deep, false, layers);
        return solid;
    }

    // ---- baking -----------------------------------------------------------------------------------------------------------

    /// <summary>Work all of it out again and write it down: only after something below was changed. The game has to be built again to have it.</summary>
    public static void Bake()
    {
        var parts = new Dictionary<string, Part> { ["Grain"] = Flat(Grain()), ["Billows"] = Boil() };
        foreach (var kind in Enum.GetValues<Stains.Kind>()) parts[kind.ToString()] = Flat(Stain(kind));
        using var file = System.IO.File.Create(ProjectSettings.GlobalizePath(File));
        using var to = new BinaryWriter(new BrotliStream(file, CompressionLevel.SmallestSize));
        to.Write(parts.Count);
        foreach (var (name, p) in parts)
        {
            to.Write(name);
            to.Write(p.Wide); to.Write(p.High); to.Write(p.Deep); to.Write(p.Smaller); to.Write(p.Format); to.Write(p.Data.Length);
            to.Write(p.Data);
        }

        static Part Flat(Image i) => new(i.GetWidth(), i.GetHeight(), 1, i.HasMipmaps(), (int)i.GetFormat(), i.GetData());
    }

    private static Image Grain()
    {
        var grain = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Simplex, Frequency = 0.022f, FractalOctaves = 4, Seed = 11 };
        var picture = grain.GetSeamlessImage(256, 256);
        picture.GenerateMipmaps();
        return picture;
    }

    private static Part Boil()
    {
        const int side = 48;
        var noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, Frequency = 0.055f, FractalOctaves = 3, Seed = 23 };
        var layers = noise.GetSeamlessImage3D(side, side, side);
        return new Part(side, side, side, false, (int)layers[0].GetFormat(), layers.SelectMany(l => l.GetData()).ToArray());
    }

    /// <summary>Each stain is drawn once from noise: a dark middle, a paler broken rim, ragged edges.</summary>
    private static Image Stain(Stains.Kind kind)
    {
        const int side = 128;
        var noise = new FastNoiseLite { Frequency = kind == Stains.Kind.Scorch ? 0.035f : 0.06f, FractalOctaves = 4, Seed = 5 + (int)kind };
        var image = Image.CreateEmpty(side, side, true, Image.Format.Rgba8);
        for (var y = 0; y < side; y++)
            for (var x = 0; x < side; x++)
            {
                float u = (x + 0.5f) / side * 2f - 1f, v = (y + 0.5f) / side * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v), a = Mathf.Atan2(v, u), n = noise.GetNoise2D(x, y);
                var ray = noise.GetNoise2D(Mathf.Cos(a) * 40f + 300f, Mathf.Sin(a) * 40f);
                Color c;
                switch (kind)
                {
                    case Stains.Kind.Pock:
                        var hole = Mathf.SmoothStep(0.34f, 0.18f, r + n * 0.15f);
                        var rim = Mathf.SmoothStep(0.85f, 0.35f, r + ray * 0.5f + n * 0.2f);
                        c = new Color(0.60f, 0.58f, 0.55f).Lerp(new Color(0.05f, 0.05f, 0.05f), hole);
                        c.A = Mathf.Max(hole, rim * 0.75f);
                        break;
                    case Stains.Kind.Burn:
                        c = new Color(0.03f, 0.028f, 0.028f) { A = Mathf.SmoothStep(0.95f, 0.15f, r + ray * 0.35f + n * 0.2f) };
                        break;
                    case Stains.Kind.Crack:
                        var lines = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 4.5f + ray * 5f)), 40f) * (1f - r);
                        c = new Color(0.85f, 0.92f, 0.95f) { A = Mathf.Clamp(lines + Mathf.SmoothStep(0.22f, 0.10f, r + n * 0.1f), 0f, 1f) };
                        break;
                    case Stains.Kind.Blood:
                        var wet = Mathf.SmoothStep(0.80f, 0.52f, r + n * 0.42f + ray * 0.10f);
                        c = new Color(0.075f, 0.018f, 0.014f).Lerp(new Color(0.045f, 0.008f, 0.007f), Mathf.SmoothStep(0.6f, 0.2f, r + n * 0.3f)) with { A = 0.93f * wet };
                        break;
                    case Stains.Kind.Dent:
                        // A hole with its lip of bare steel, and the paint sprung off a finger's breadth round it.
                        var through = Mathf.SmoothStep(0.25f, 0.19f, r + n * 0.03f);
                        var lip = Mathf.SmoothStep(0.44f, 0.30f, r + n * 0.10f + ray * 0.10f);
                        var sprung = Mathf.SmoothStep(0.72f, 0.46f, r + n * 0.30f + ray * 0.22f);
                        c = new Color(0.17f, 0.155f, 0.145f).Lerp(new Color(0.42f, 0.41f, 0.40f), lip).Lerp(new Color(0.015f, 0.015f, 0.015f), through);
                        c.A = Mathf.Max(Mathf.Max(through, lip), sprung * 0.55f);
                        break;
                    case Stains.Kind.Scuff:
                        c = new Color(0.10f, 0.08f, 0.06f) { A = 0.75f * Mathf.SmoothStep(0.9f, 0.1f, r + ray * 0.4f + n * 0.3f) };
                        break;
                    default:
                        // Not a star: a scraped middle, soot in blots round it, and thrown grit that thins out.
                        var blots = n * 0.9f + ray * 0.15f;
                        c = new Color(0.10f, 0.09f, 0.08f).Lerp(new Color(0.30f, 0.27f, 0.235f), Mathf.SmoothStep(0.30f, 0.08f, r + n * 0.2f));
                        c.A = 0.72f * Mathf.SmoothStep(0.85f, 0.10f, r + blots * (0.15f + r * 0.7f));
                        break;
                }
                c.A *= Mathf.SmoothStep(1f, 0.88f, r);
                image.SetPixel(x, y, c);
            }
        image.GenerateMipmaps();
        return image;
    }
}
