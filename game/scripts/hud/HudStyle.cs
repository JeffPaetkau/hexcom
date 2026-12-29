using System;
using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Interface;

/// <summary>
/// The look of the interface in one place: colours, type and the few drawing tools every part uses.
/// </summary>
/// <remarks>
/// It is meant to read as a survey or fire control instrument laid over a camera picture: flat ground, hairlines, small plain type. Nothing
/// glows, nothing has a frame for the sake of it, and there are two signal colours, amber and red, both muted. Ours is a grey that leans to blue,
/// theirs a grey that leans to red. What is not a warning is not coloured.
/// The layout is for 1600 by 900 units, which the window scales; sizes below are in those units.
/// </remarks>
public static class HudStyle
{
    private static readonly Queue<string> Looks = new(Array.IndexOf(OS.GetCmdlineUserArgs(), "--look") is >= 0 and var i && i + 1 < OS.GetCmdlineUserArgs().Length ? OS.GetCmdlineUserArgs()[i + 1].Split(',') : Array.Empty<string>());

    static HudStyle() => TurnLook();

    /// <summary>Which proposal for the screen of about 2060 is up: "slate", which can be played, "visor", which is a picture only, or null for the interface as it is.</summary>
    public static string? Look { get; private set; }

    /// <summary>The slate: one instrument along the foot, the place from above beside it, everything in a cool, measured hand.</summary>
    public static bool Slate { get; private set; }

    /// <summary>A look was asked for with the start, and what the player chose before does not count.</summary>
    public static bool LookGiven { get; } = Array.IndexOf(OS.GetCmdlineUserArgs(), "--look") >= 0;

    /// <summary>Change to the slate or back while playing. Everything on the screen sees it by itself with the next frame.</summary>
    public static void Wear(bool slate) => (Look, Slate) = (slate ? "slate" : null, slate);

    /// <summary>Go on to the next look asked for, so that one start gives a picture of each.</summary>
    public static bool TurnLook()
    {
        if (!Looks.TryDequeue(out var next)) return false;
        Look = next == "now" ? null : next;
        Slate = Look == "slate";
        return true;
    }

    public static Color Ink => Slate ? new(0.90f, 0.945f, 0.95f) : new(0.92f, 0.92f, 0.9f);
    public static Color Soft => Slate ? new(0.74f, 0.81f, 0.83f) : new(0.77f, 0.78f, 0.775f);
    public static Color Faint => Slate ? new(0.59f, 0.67f, 0.695f) : new(0.62f, 0.635f, 0.635f);

    /// <summary>Our own people, and what is chosen.</summary>
    public static Color Ours => Slate ? new(0.60f, 0.85f, 0.89f) : new(0.68f, 0.79f, 0.83f);

    /// <summary>Their people, where nothing is said of how bad it is.</summary>
    public static readonly Color Theirs = new(0.86f, 0.66f, 0.6f);
    public static readonly Color Amber = new(0.89f, 0.71f, 0.42f);

    /// <summary>The core's: on the briefing, over its place, and on whoever carries it.</summary>
    public static readonly Color Gold = new(0.9f, 0.83f, 0.6f);
    public static readonly Color Orange = new(0.88f, 0.57f, 0.38f);
    public static readonly Color Red = new(0.86f, 0.41f, 0.35f);
    public static readonly Color Good = new(0.74f, 0.84f, 0.74f);
    public static Color Dark => Slate ? new(0.025f, 0.036f, 0.042f) : new(0.03f, 0.034f, 0.036f);
    public static Color Hair => Slate ? new(0.60f, 0.85f, 0.89f, 0.24f) : new(1f, 1f, 0.98f, 0.17f);

    /// <summary>The colour of what an enemy knows: grey while it is nothing, then amber, orange, red.</summary>
    public static Color Of(Mind mind) => mind switch
    {
        Mind.Unaware => new Color(0.8f, 0.8f, 0.78f),
        Mind.Suspicious => new Color(0.88f, 0.79f, 0.58f),
        Mind.Searching => Amber,
        Mind.Alerted => Orange,
        _ => Red,
    };

    public static Color Of(Notice notice) => notice switch
    {
        Notice.Hidden => Soft,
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
        BannerKind.Quiet => Ink,
        BannerKind.Alert => Amber,
        _ => Red,
    };

    /// <summary>A chance as a colour, with only three steps, because finer ones cannot be told apart.</summary>
    public static Color OfChance(float chance) => chance >= 0.65f ? Good : chance >= 0.35f ? Ink : Amber;

    /// <summary>A soldier's health: plain while he is well, so that colour means trouble.</summary>
    public static Color OfHealth(float share) => share > 0.6f ? Ink : share > 0.3f ? Amber : Red;

    public static Color Fade(this Color colour, float alpha) => new(colour, colour.A * alpha);

    // ---- Type: one condensed family, and hardly any weight in it: size and grey do the ranking.

    private static Font? _file;
    private static readonly Dictionary<(int, int, bool), Font> Faces = new();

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
        if (Faces.TryGetValue((weight, spacing, Slate), out var face)) return face;
        var tag = TextServerManager.GetPrimaryInterface().NameToTag("wght");
        var made = new FontVariation { BaseFont = File(), VariationOpentype = new Godot.Collections.Dictionary { { tag, weight } } };
        if (spacing != 0) made.SpacingGlyph = spacing;
        // Every figure as wide as the next, so that a number that runs does not tremble.
        if (Slate) made.OpentypeFeatures = new Godot.Collections.Dictionary { { TextServerManager.GetPrimaryInterface().NameToTag("tnum"), 1 } };
        Faces[(weight, spacing, Slate)] = made;
        return made;
    }

    public static Font Body => Face(480);
    public static Font Strong => Face(600);
    public static Font Heavy => Face(600);
    public static Font Caps => Face(520, 1);
    public static Font Title => Face(560, 1);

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
        on.DrawStringOutline(font, baseline, text, HorizontalAlignment.Left, -1, size, 4, new Color(Dark, 0.6f * colour.A));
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

    /// <summary>A filled shape with a smooth edge.</summary>
    public static void Fill(this CanvasItem on, Vector2[] shape, Color colour)
    {
        if (colour.A <= 0.003f || shape.Length < 3) return;
        // Put very far outside the picture a small shape collapses by rounding, and the renderer complains of it.
        var twice = 0f;
        for (var i = 0; i < shape.Length; i++) twice += (shape[i] - shape[0]).Cross(shape[(i + 1) % shape.Length] - shape[0]);
        if (Mathf.Abs(twice) < 1f) return;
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

    public static void Fill(this CanvasItem on, Rect2 at, Color colour) => on.DrawRect(at, colour);

    /// <summary>A hairline just inside a rectangle.</summary>
    public static void Outline(this CanvasItem on, Rect2 at, Color colour, float width = 1f)
    {
        on.DrawRect(new Rect2(at.Position, at.Size.X, width), colour);
        on.DrawRect(new Rect2(at.Position.X, at.End.Y - width, at.Size.X, width), colour);
        on.DrawRect(new Rect2(at.Position.X, at.Position.Y + width, width, at.Size.Y - 2 * width), colour);
        on.DrawRect(new Rect2(at.End.X - width, at.Position.Y + width, width, at.Size.Y - 2 * width), colour);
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

    /// <summary>
    /// The one sign for how far something has got, about men on either side: an open diamond for nothing, filled from below by quarters. A small
    /// thing on purpose; what it means stands beside it in words wherever there is room.
    /// </summary>
    public static void Degree(this CanvasItem on, Vector2 at, float r, float fill, Color colour, float width = 1.2f)
    {
        var shape = Diamond(at, r);
        on.Fill(Diamond(at, r + 1.5f), new Color(Dark, 0.55f * colour.A));
        var level = Mathf.Ceil(Mathf.Clamp(fill, 0, 1) * 4f - 0.01f) / 4f;
        if (level >= 0.99f) on.Fill(shape, colour);
        else if (level > 0.01f)
        {
            var top = at.Y + r - 2 * r * level;
            foreach (var part in Geometry2D.IntersectPolygons(shape, new[] { new Vector2(at.X - r, top), new Vector2(at.X + r, top), new Vector2(at.X + r, at.Y + r), new Vector2(at.X - r, at.Y + r) }))
                on.Fill(part, colour);
        }
        on.Outline(shape, colour, width);
    }

    /// <summary>One of theirs: the enemy's diamond of every army's map, in the colour of how bad it is, with what he is about cut out of it.</summary>
    public static void Hostile(this CanvasItem on, Vector2 at, float r, string sign, Color colour, bool lit = false)
    {
        on.Fill(Diamond(at, r + 1.8f), new Color(Dark, 0.7f * colour.A));
        on.Fill(Diamond(at, r), colour);
        if (lit) on.Outline(Diamond(at, r + 2.5f), Ink.Fade(colour.A), 1.4f);
        on.Icon(sign, at, r * 1.18f, new Color(Dark, colour.A));
    }

    /// <summary>Whether one of ours is seen, as a ring: empty in somebody's view, with a point when they suspect, full when they know.</summary>
    public static void Seen(this CanvasItem on, Vector2 at, float r, Notice notice)
    {
        var colour = Of(notice);
        if (notice == Notice.Noticed) on.DrawCircle(at, r, colour, true, -1, true);
        else on.DrawArc(at, r, 0, Mathf.Tau, 20, colour.Fade(notice == Notice.Hidden ? 0.6f : 1), 1.2f, true);
        if (notice == Notice.Suspected) on.DrawCircle(at, r * 0.45f, colour, true, -1, true);
    }

    public static void Cross(this CanvasItem on, Vector2 at, float r, Color colour, float width = 1.5f)
    {
        on.DrawLine(at + new Vector2(-r, -r), at + new Vector2(r, r), colour, width, true);
        on.DrawLine(at + new Vector2(-r, r), at + new Vector2(r, -r), colour, width, true);
    }

    public static Vector2[] Diamond(Vector2 at, float r) => new[] { at + new Vector2(0, -r), at + new Vector2(r, 0), at + new Vector2(0, r), at + new Vector2(-r, 0) };

    /// <summary>A key in a thin box, the same everywhere a key is named. Returns its width.</summary>
    public static float Key(this CanvasItem on, Vector2 at, string key, Color colour, float height = 18f)
    {
        var size = Mathf.RoundToInt(height * 0.72f);
        var width = Mathf.Max(height, Width(key, Strong, size) + 10f);
        on.Outline(new Rect2(at, width, height), colour.Fade(0.45f));
        on.WordsMid(at + new Vector2(width / 2f, (height - size) / 2f), key, Strong, size, colour);
        return width;
    }

    public static float KeyWidth(string key, float height = 18f)
        => Mathf.Max(height, Width(key, Strong, Mathf.RoundToInt(height * 0.72f)) + 10f);

    /// <summary>Seconds, from ticks of a tenth.</summary>
    public static string Seconds(int ticks) => (ticks / 10f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

    public static string Percent(float share) => $"{Mathf.RoundToInt(share * 100f)}%";
}

/// <summary>
/// The ground behind a part: flat, dark, with a hairline round it. What lies behind is only darkened, not blurred, since a blur needs a copy of
/// the whole screen, which at 4K cost more than everything drawn on it.
/// </summary>
public partial class HudGlass : Control
{
    // Null is the ground every part has, which goes by the look that is worn.
    private Color? _tint, _edge;

    public HudGlass()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ShowBehindParent = true;
    }

    public Color Edge { set { if (_edge != value) { _edge = value; QueueRedraw(); } } }
    public Color Tint { set { if (_tint != value) { _tint = value; QueueRedraw(); } } }

    public void Place(Rect2 at)
    {
        Position = at.Position;
        Size = at.Size;
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), _tint ?? new Color(HudStyle.Dark, HudStyle.Slate ? 0.86f : 0.82f));
        var edge = _edge ?? HudStyle.Hair;
        if (edge.A <= 0.003f) return;
        if (HudStyle.Slate) this.Measured(Vector2.Zero, Size.X, Size.Y > 60);
        else this.Outline(new Rect2(Vector2.Zero, Size), edge);
    }
}

public static class HudShade
{
    private static Texture2D? _both, _right, _top;

    /// <summary>A dark band that fades out to the left and right, to put words on without drawing a box.</summary>
    public static void Shade(this CanvasItem on, Rect2 at, float strength)
        => on.DrawTextureRect(_both ??= Soft(x => Rise(x / 0.3f) * Rise((1 - x) / 0.3f)), at, false, new Color(HudStyle.Dark, strength));

    /// <summary>The same for words that stand against the left edge: full there, gone at the right.</summary>
    public static void ShadeFromLeft(this CanvasItem on, Rect2 at, float strength)
        => on.DrawTextureRect(_right ??= Soft(x => Rise((1 - x) / 0.65f)), at, false, new Color(HudStyle.Dark, strength));

    /// <summary>The upper edge of the picture taken down a little, for what is written along it.</summary>
    public static void ShadeFromTop(this CanvasItem on, Rect2 at, float strength)
    {
        if (_top is null)
        {
            var image = Image.CreateEmpty(1, 64, false, Image.Format.Rgba8);
            for (var y = 0; y < 64; y++) image.SetPixel(0, y, new Color(1, 1, 1, Rise(1 - (y + 0.5f) / 64f)));
            _top = ImageTexture.CreateFromImage(image);
        }
        on.DrawTextureRect(_top, at, false, new Color(HudStyle.Dark, strength));
    }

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
