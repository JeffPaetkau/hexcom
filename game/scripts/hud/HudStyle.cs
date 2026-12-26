using System;
using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Interface;

/// <summary>
/// The look of the interface in one place: colours, type and the few drawing tools every part uses.
/// </summary>
/// <remarks>
/// Colour has a job. Cyan is ours and what can be pressed. Amber to red is them, and how bad it is. White is a fact.
/// Grey is small print. Nothing else on the screen is saturated, so the battlefield keeps its colours to itself.
/// The layout is for 1600 by 900 units, which the window scales; sizes below are in those units.
/// </remarks>
public static class HudStyle
{
    public static readonly Color Ink = new(0.93f, 0.97f, 0.98f);
    public static readonly Color Soft = new(0.71f, 0.8f, 0.835f);
    public static readonly Color Faint = new(0.5f, 0.6f, 0.645f);
    public static readonly Color Cyan = new(0.38f, 0.86f, 0.96f);
    public static readonly Color Amber = new(1f, 0.71f, 0.27f);

    /// <summary>The core's and nothing else's: on the briefing, over its place, and on whoever carries it.</summary>
    public static readonly Color Gold = new(1f, 0.8f, 0.3f);
    public static readonly Color Orange = new(1f, 0.52f, 0.2f);
    public static readonly Color Red = new(1f, 0.33f, 0.27f);
    public static readonly Color Good = new(0.56f, 0.93f, 0.76f);
    public static readonly Color Dark = new(0.02f, 0.042f, 0.055f);
    public static readonly Color Hair = new(0.66f, 0.86f, 0.93f, 0.2f);

    /// <summary>The colour of what an enemy knows: pale while it is nothing, then amber, orange, red.</summary>
    public static Color Of(Mind mind) => mind switch
    {
        Mind.Unaware => new Color(0.74f, 0.84f, 0.87f),
        Mind.Suspicious => new Color(1f, 0.82f, 0.4f),
        Mind.Searching => Amber,
        Mind.Alerted => Orange,
        _ => Red,
    };

    public static Color Of(Notice notice) => notice switch
    {
        Notice.Hidden => Cyan,
        Notice.Exposed => Ink,
        Notice.Suspected => Amber,
        _ => Red,
    };

    public static Color Of(Verdict verdict) => verdict switch
    {
        Verdict.Good => Good,
        Verdict.Doubtful => Amber,
        Verdict.Bad => Red,
        _ => Soft,
    };

    public static Color Of(BannerKind kind) => kind switch
    {
        BannerKind.Quiet => Cyan,
        BannerKind.Alert => Amber,
        _ => Red,
    };

    /// <summary>A chance as a colour, with only three steps, because finer ones cannot be told apart.</summary>
    public static Color OfChance(float chance) => chance >= 0.65f ? Good : chance >= 0.35f ? Ink : Amber;

    /// <summary>A soldier's health: white while he is well, so that colour means trouble.</summary>
    public static Color OfHealth(float share) => share > 0.6f ? Ink : share > 0.3f ? Amber : Red;

    public static Color Fade(this Color colour, float alpha) => new(colour, colour.A * alpha);

    // ---- Type: one condensed family in four weights. Labels are capitals set wide; figures are heavy.

    private static Font? _file;
    private static readonly Dictionary<(int, int), Font> Faces = new();

    private static Font File()
    {
        if (_file is not null) return _file;
        const string path = "res://assets/hud/SofiaSansCondensed.ttf";
        _file = ResourceLoader.Exists(path)
            ? ResourceLoader.Load<Font>(path)
            : new SystemFont { FontNames = new[] { "Sofia Sans Condensed", "Bahnschrift Condensed", "Bahnschrift", "Roboto Condensed", "Arial Narrow", "Segoe UI" } };
        return _file;
    }

    public static Font Face(int weight, int spacing = 0)
    {
        if (Faces.TryGetValue((weight, spacing), out var face)) return face;
        var tag = TextServerManager.GetPrimaryInterface().NameToTag("wght");
        var made = new FontVariation { BaseFont = File(), VariationOpentype = new Godot.Collections.Dictionary { { tag, weight } } };
        if (spacing != 0) made.SpacingGlyph = spacing;
        Faces[(weight, spacing)] = made;
        return made;
    }

    public static Font Body => Face(500);
    public static Font Strong => Face(680);
    public static Font Heavy => Face(780);
    public static Font Caps => Face(640, 1);
    public static Font Title => Face(700, 3);

    // ---- Drawing. All positions are the top left of what is drawn, never a baseline, so rows can be added up.

    public static float Width(string text, Font font, int size) => font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;

    /// <summary>One line of text with its top left at a point. Returns how wide it was.</summary>
    public static float Words(this CanvasItem on, Vector2 at, string text, Font font, int size, Color colour)
    {
        on.DrawString(font, at + new Vector2(0, Mathf.Round(size * 0.80f)), text, HorizontalAlignment.Left, -1, size, colour);
        return Width(text, font, size);
    }

    public static void WordsRight(this CanvasItem on, Vector2 topRight, string text, Font font, int size, Color colour)
        => on.Words(topRight - new Vector2(Width(text, font, size), 0), text, font, size, colour);

    public static void WordsMid(this CanvasItem on, Vector2 topMiddle, string text, Font font, int size, Color colour)
        => on.Words(topMiddle - new Vector2(Width(text, font, size) / 2f, 0), text, font, size, colour);

    /// <summary>A small label in capitals.</summary>
    public static float Label(this CanvasItem on, Vector2 at, string text, Color colour, int size = 12)
        => on.Words(at, text.ToUpperInvariant(), Caps, size, colour);

    /// <summary>Text over the battlefield, where there is no glass behind it: with a soft dark edge.</summary>
    public static float WordsOver(this CanvasItem on, Vector2 at, string text, Font font, int size, Color colour)
    {
        var baseline = at + new Vector2(0, Mathf.Round(size * 0.80f));
        on.DrawStringOutline(font, baseline, text, HorizontalAlignment.Left, -1, size, 6, new Color(Dark, 0.55f * colour.A));
        on.DrawString(font, baseline, text, HorizontalAlignment.Left, -1, size, colour);
        return Width(text, font, size);
    }

    /// <summary>Text broken over lines to a width. Returns the height it took.</summary>
    public static float Paragraph(this CanvasItem on, Vector2 at, string text, Font font, int size, float width, Color colour, float leading = 1.28f)
    {
        var y = 0f;
        foreach (var line in Break(text, font, size, width))
        {
            on.Words(at + new Vector2(0, y), line, font, size, colour);
            y += Mathf.Round(size * leading);
        }
        return y;
    }

    public static List<string> Break(string text, Font font, int size, float width)
    {
        var lines = new List<string>();
        var line = "";
        foreach (var word in text.Split(' '))
        {
            var longer = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && Width(longer, font, size) > width) { lines.Add(line); line = word; }
            else line = longer;
        }
        if (line.Length > 0) lines.Add(line);
        return lines;
    }

    /// <summary>Text cut to a width with a full stop of dots, for names we do not control.</summary>
    public static string Fit(string text, Font font, int size, float width)
    {
        if (Width(text, font, size) <= width) return text;
        while (text.Length > 1 && Width(text + "…", font, size) > width) text = text[..^1];
        return text.TrimEnd() + "…";
    }

    public static void Icon(this CanvasItem on, string name, Vector2 centre, float size, Color colour)
        => on.DrawTextureRect(HudIcons.Get(name), new Rect2(centre - new Vector2(size, size) / 2f, new Vector2(size, size)), false, colour);

    public static Vector2[] Cut(Rect2 r, float tl, float tr, float br, float bl)
    {
        var points = new List<Vector2>(8);
        void Add(Vector2 a, Vector2 b) { points.Add(a); if (a != b) points.Add(b); }
        var (p, e) = (r.Position, r.End);
        Add(new(p.X, p.Y + tl), new(p.X + tl, p.Y));
        Add(new(e.X - tr, p.Y), new(e.X, p.Y + tr));
        Add(new(e.X, e.Y - br), new(e.X - br, e.Y));
        Add(new(p.X + bl, e.Y), new(p.X, e.Y - bl));
        return points.ToArray();
    }

    public static Vector2[] Cut(Rect2 r, float both) => Cut(r, both, 0, both, 0);

    /// <summary>A filled shape with a smooth edge.</summary>
    public static void Fill(this CanvasItem on, Vector2[] shape, Color colour)
    {
        if (colour.A <= 0.003f || shape.Length < 3) return;
        on.DrawColoredPolygon(shape, colour);
    }

    public static void Outline(this CanvasItem on, Vector2[] shape, Color colour, float width = 1f)
    {
        if (colour.A <= 0.003f) return;
        var closed = new Vector2[shape.Length + 2];
        shape.CopyTo(closed, 0);
        closed[^2] = shape[0];
        closed[^1] = shape[1];
        on.DrawPolyline(closed, colour, width, true);
    }

    public static void Line(this CanvasItem on, Vector2 from, Vector2 to, Color colour, float width = 1f)
        => on.DrawLine(from, to, colour, width, from.X != to.X && from.Y != to.Y);

    public static void Dashes(this CanvasItem on, Vector2 from, Vector2 to, Color colour, float width, float dash, float gap, float phase = 0f)
    {
        var length = from.DistanceTo(to);
        if (length < 0.5f) return;
        var along = (to - from) / length;
        for (var at = -(phase % (dash + gap)); at < length; at += dash + gap)
        {
            var a = Mathf.Max(at, 0f);
            var b = Mathf.Min(at + dash, length);
            if (b > a) on.DrawLine(from + along * a, from + along * b, colour, width, true);
        }
    }

    public const float CorePlateWide = 46f;

    /// <summary>A solid gold plate that says CORE. The only filled plate there is, so that it is found at a glance.</summary>
    public static void CorePlate(this CanvasItem on, Rect2 at)
    {
        on.Fill(Cut(at, 4, 0, 4, 0), Gold);
        const int size = 13;
        var wide = Width("CORE", Caps, size);
        var x = at.Position.X + (at.Size.X - wide - 13) / 2f;
        on.Icon("core", new Vector2(x + 5, at.GetCenter().Y), 12, Dark);
        on.Words(new Vector2(x + 14, at.GetCenter().Y - size / 2f + 0.5f), "CORE", Caps, size, Dark);
    }

    public static Vector2[] Hexagon(Vector2 centre, float radius)
    {
        var points = new Vector2[6];
        for (var i = 0; i < 6; i++) points[i] = centre + Vector2.Up.Rotated(i * Mathf.Tau / 6f) * radius;
        return points;
    }

    /// <summary>A key as a small outlined cap, the same everywhere a key is named. Returns its width.</summary>
    public static float Key(this CanvasItem on, Vector2 at, string key, Color colour, float height = 18f)
    {
        var size = Mathf.RoundToInt(height * 0.72f);
        var width = Mathf.Max(height, Width(key, Strong, size) + 10f);
        var box = Cut(new Rect2(at, width, height), 3, 3, 3, 3);
        on.Fill(box, new Color(Dark, 0.5f * colour.A));
        on.Outline(box, colour.Fade(0.55f));
        on.WordsMid(at + new Vector2(width / 2f, (height - size) / 2f), key, Strong, size, colour);
        return width;
    }

    public static float KeyWidth(string key, float height = 18f)
        => Mathf.Max(height, Width(key, Strong, Mathf.RoundToInt(height * 0.72f)) + 10f);

    /// <summary>Seconds, from ticks of a tenth.</summary>
    public static string Seconds(int ticks) => (ticks / 10f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

    public static string Percent(float share) => $"{Mathf.RoundToInt(share * 100f)}%";
}

/// <summary>A sheet of glass behind a part.</summary>
public partial class HudGlass : ColorRect
{
    private static Shader? _shader;
    private readonly ShaderMaterial _look;

    public HudGlass()
    {
        _shader ??= ResourceLoader.Load<Shader>("res://shaders/hud_glass.gdshader");
        _look = new ShaderMaterial { Shader = _shader };
        Material = _look;
        MouseFilter = MouseFilterEnum.Ignore;
        ShowBehindParent = true;
        Cut = new Vector4(0, 12, 0, 12);
        Resized += () => _look.SetShaderParameter("size", Size);
    }

    /// <summary>Corner cuts: top left, top right, bottom right, bottom left.</summary>
    public Vector4 Cut { set => _look.SetShaderParameter("cut", value); }

    /// <summary>A line of the accent on the left, top, right or bottom edge, in pixels.</summary>
    public Vector4 Bar { set => _look.SetShaderParameter("bar", value); }
    public Color Accent { set => _look.SetShaderParameter("accent", value); }
    public Color Edge { set => _look.SetShaderParameter("edge", value); }
    public Color Tint { set => _look.SetShaderParameter("tint", value); }
    public float Sheen { set => _look.SetShaderParameter("sheen", value); }
    public float Blur { set => _look.SetShaderParameter("blur", value); }

    public void Place(Rect2 at)
    {
        Position = at.Position;
        Size = at.Size;
        _look.SetShaderParameter("size", at.Size);
    }
}

public static class HudShade
{
    private static Texture2D? _both, _right;

    /// <summary>A dark band that fades out to the left and right, to put words on without drawing a box.</summary>
    public static void Shade(this CanvasItem on, Rect2 at, float strength)
        => on.DrawTextureRect(_both ??= Soft(x => Rise(x / 0.3f) * Rise((1 - x) / 0.3f)), at, false, new Color(HudStyle.Dark, strength));

    /// <summary>The same for words that stand against the left edge: full there, gone at the right.</summary>
    public static void ShadeFromLeft(this CanvasItem on, Rect2 at, float strength)
        => on.DrawTextureRect(_right ??= Soft(x => Rise((1 - x) / 0.65f)), at, false, new Color(HudStyle.Dark, strength));

    private static float Rise(float t) { t = Mathf.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }

    /// <summary>Soft above and below as well, or the band is seen as a band.</summary>
    private static Texture2D Soft(System.Func<float, float> across)
    {
        const int w = 128, h = 32;
        var image = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var v = (y + 0.5f) / h;
                image.SetPixel(x, y, new Color(1, 1, 1, across((x + 0.5f) / w) * Rise(v / 0.28f) * Rise((1 - v) / 0.28f)));
            }
        return ImageTexture.CreateFromImage(image);
    }
}
