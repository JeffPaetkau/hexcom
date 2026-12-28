using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.SiteParts;

/// <summary>What stands on the roofs against the hills, and tells from a mile off what year it is.</summary>
internal static partial class Parts
{
    /// <summary>
    /// A radar under its dome, on a drum of a plinth: the dome in gores bolted edge to edge, chalked by the sun, washed darker down the weather side. The
    /// roundest thing for a day's walk.
    /// </summary>
    public static void Dome(Kit k, Vector3 at, float r, float plinth)
    {
        k.Push(at);
        var shell = new Finish(Stuff.Dark, new Color(0.585f, 0.580f, 0.550f), 0.78f);
        var lap = shell.Darker(0.80f);
        if (plinth > 0.3f)
        {
            k.Lathe(new Vector2[] { new(r * 0.90f, 0), new(r * 0.90f, plinth - 0.10f), new(r * 0.96f, plinth - 0.08f), new(r * 0.96f, plinth), new(0, plinth) }, Paints.Concrete.Darker(0.98f), 28);
            k.Box(new Vector3(0, plinth * 0.48f, r * 0.89f), new Vector3(0.52f, plinth * 0.78f, 0.05f), Ebon, 0.01f);
            k.Decal(Marks.Runs, new Vector3(r * 0.63f, plinth * 0.5f, r * 0.645f), new Vector3(1, 0, 1), Vector3.Up, r * 0.7f, plinth * 0.8f, new Color(1, 1, 1, 0.6f), 0, 0.02f);
        }
        // Rather more than half a ball, cut off where it is bolted down.
        const float low = -0.52f;
        var middle = plinth - Mathf.Sin(low) * r;
        const int up = 9;
        var gore = new List<Vector2>();
        for (var i = 0; i <= up; i++) { var a = Mathf.Lerp(low, Mathf.Pi / 2, (float)i / up); gore.Add(new Vector2(Mathf.Max(0, Mathf.Cos(a) * r), middle + Mathf.Sin(a) * r)); }
        var p = new Vector3[up * 2 + 1, 37];
        for (var i = 0; i <= up * 2; i++)
        for (var j = 0; j <= 36; j++)
        {
            float a = Mathf.Lerp(low, Mathf.Pi / 2, i / (up * 2f)), b = Mathf.Tau * j / 36;
            p[i, j] = new Vector3(Mathf.Cos(a) * Mathf.Cos(b) * r, middle + Mathf.Sin(a) * r, Mathf.Cos(a) * Mathf.Sin(b) * r);
        }
        k.Net(p, shell, new Vector3(0, middle, 0), true);
        k.Lathe(new Vector2[] { new(r * 0.90f, plinth), new(r * 0.93f, plinth + 0.02f), new(r * 0.93f, plinth + 0.09f), new(r * 0.90f, plinth + 0.10f) }, Ebon, 32);
        // The seams: gores that change width at each belt, so that no four corners meet.
        Vector3 On(float a, float b) => new(Mathf.Cos(a) * Mathf.Cos(b) * r, middle + Mathf.Sin(a) * r, Mathf.Cos(a) * Mathf.Sin(b) * r);
        float[] belts = { low + 0.10f, 0.12f, 0.62f, 1.12f };
        for (var i = 0; i < belts.Length; i++)
        {
            var ring = new List<Vector3>();
            for (var j = 0; j <= 32; j++) ring.Add(On(belts[i], Mathf.Tau * j / 32));
            k.Pipe(ring, r * 0.006f, lap, 0.01f, 4);
            var n = i < 2 ? 12 : i == 2 ? 8 : 4;
            var end = i + 1 < belts.Length ? belts[i + 1] : Mathf.Pi / 2;
            for (var j = 0; j < n; j++)
            {
                var b = Mathf.Tau * (j + (i % 2) * 0.5f) / n;
                var line = new List<Vector3>();
                for (var s = 0; s <= 4; s++) line.Add(On(Mathf.Lerp(belts[i], end, s / 4f), b));
                k.Pipe(line, r * 0.006f, lap, 0.01f, 4);
            }
        }
        k.Pop();
    }

    /// <summary>
    /// A cooler of the tall kind: a slab-sided tower on four feet with air drawn in through slots from knee to shoulder and thrown out of the open top.
    /// </summary>
    public static void Chimney(Kit k, Vector3 at, float w, float h, float turn = 0)
    {
        k.Push(at, turn);
        var shell = new Finish(Stuff.Dark, new Color(0.495f, 0.500f, 0.478f), 0.70f);
        var dark = Ebon;
        foreach (var x in new[] { -0.36f, 0.36f }) foreach (var z in new[] { -0.36f, 0.36f }) k.Box(new Vector3(x * w, 0.07f, z * w), new Vector3(0.12f, 0.14f, 0.12f), Paints.Concrete.Darker(0.85f), 0.01f);
        k.Box(new Vector3(0, 0.12f + (h - 0.34f) / 2, 0), new Vector3(w, h - 0.34f, w), shell, w * 0.10f);
        for (var i = 0; i < 4; i++)
        {
            k.Push(Vector3.Zero, i * 90);
            // Three slots a side with their fins just inside them.
            foreach (var x in new[] { -0.25f, 0, 0.25f })
            {
                k.Box(new Vector3(x * w, h * 0.46f, w / 2 - 0.004f), new Vector3(w * 0.17f, h * 0.58f, 0.012f), dark, 0);
                k.Box(new Vector3(x * w, h * 0.46f, w / 2 + 0.003f), new Vector3(w * 0.12f, h * 0.56f, 0.006f), Paints.Grille.Darker(0.62f), 0);
            }
            k.Box(new Vector3(0, h * 0.80f, w / 2 + 0.001f), new Vector3(w * 0.80f, 0.012f, 0.004f), dark, 0);
            k.Decal(Marks.Runs, new Vector3(0, h * 0.42f, w / 2), Vector3.Back, Vector3.Up, w * 0.8f, h * 0.7f, new Color(1, 1, 1, 0.5f), 0, 0.012f);
            k.Pop();
        }
        // The throat, with its fan down inside.
        var r = w * 0.44f;
        k.Lathe(new Vector2[] { new(r, h - 0.24f), new(r, h - 0.05f), new(r - 0.02f, h), new(r - 0.07f, h), new(r - 0.09f, h - 0.05f), new(r - 0.09f, h - 0.20f), new(0, h - 0.20f) }, shell.Darker(0.80f), 24);
        k.Lathe(new Vector2[] { new(r - 0.095f, h - 0.17f), new(0, h - 0.17f) }, Paints.Grille.Darker(0.35f), 20);
        k.Drum(new Vector3(0, h - 0.17f, 0), r * 0.26f, 0.07f, dark, 14, 0.01f);
        for (var i = 0; i < 2; i++) { k.Push(new Vector3(0, h - 0.03f, 0), i * 90 + 45); k.Box(Vector3.Zero, new Vector3(r * 1.9f, 0.018f, 0.018f), dark, 0); k.Pop(); }
        k.Pop();
    }

    /// <summary>
    /// A cooling stack: a waisted shell of composite standing clear of the roof on a ring of slanted legs, so that it draws from under itself, with fins up the outside
    /// of it, a rolled lip, and the dark down its throat.
    /// </summary>
    public static void Stack(Kit k, Vector3 at, float r, float h)
    {
        k.Push(at);
        var shell = new Finish(Stuff.Dark, new Color(0.545f, 0.550f, 0.530f), 0.78f);
        const float skirt = 0.42f;
        float Waist(float t) => r * (1 - 0.36f * Mathf.Sin(Mathf.Pi * Mathf.Min(1, t * 0.80f)) - 0.06f * t);
        k.Lathe(new Vector2[] { new(r + 0.28f, 0), new(r + 0.28f, 0.10f), new(r + 0.20f, 0.14f), new(0, 0.14f) }, Paints.Concrete.Darker(0.92f), 36);
        k.Lathe(new Vector2[] { new(r - 0.30f, 0.14f), new(r - 0.30f, skirt + 0.10f), new(0, skirt + 0.10f) }, Ebon.Darker(0.7f), 28);
        const int legs = 14;
        for (var i = 0; i < legs; i++)
        {
            float a = Mathf.Tau * i / legs, b = a + Mathf.Tau / legs * 0.5f;
            foreach (var s in new[] { -1f, 1f }) k.Bar(new Vector3(Mathf.Cos(b + s * 0.20f) * (r + 0.12f), 0.12f, Mathf.Sin(b + s * 0.20f) * (r + 0.12f)), new Vector3(Mathf.Cos(b) * (r - 0.02f), skirt + 0.06f, Mathf.Sin(b) * (r - 0.02f)), 0.035f, shell.Darker(0.7f), 6);
        }
        var side = new Vector2[15];
        side[0] = new(r - 0.10f, skirt);
        for (var i = 0; i <= 10; i++) side[i + 1] = new(Waist(i / 10f), Mathf.Lerp(skirt + 0.04f, h - 0.10f, i / 10f));
        var lip = Waist(1);
        (side[12], side[13], side[14]) = (new(lip + 0.05f, h - 0.04f), new(lip + 0.01f, h), new(lip - 0.09f, h - 0.03f));
        k.Lathe(side, shell, 40);
        // Down its throat, and the fan at the bottom of it.
        k.Lathe(new Vector2[] { new(lip - 0.09f, h - 0.03f), new(lip - 0.13f, h - 0.55f) }, Ebon.Darker(0.55f), 30);
        k.Push(new Vector3(0, h - 0.60f, 0));
        FanFace(k, lip - 0.12f, shell.Darker(0.55f), 2);
        k.Pop();
        // Fins, and two bands that hold it together.
        for (var i = 0; i < 20; i++)
        {
            k.Push(Vector3.Zero, 360f * i / 20);
            var fin = new Vector2[12];
            for (var q = 0; q < 6; q++) { float t = 0.06f + 0.80f * q / 5f, y = Mathf.Lerp(skirt + 0.04f, h - 0.10f, t); fin[q] = new(Waist(t) + 0.055f, y); fin[11 - q] = new(Waist(t) - 0.03f, y); }
            for (var q = 0; q < 5; q++) k.Prism(new[] { fin[q], fin[q + 1], fin[10 - q], fin[11 - q] }, 0.035f, shell.Darker(0.90f), 0);
            k.Pop();
        }
        foreach (var t in new[] { 0.30f, 0.74f })
        {
            float y = Mathf.Lerp(skirt + 0.04f, h - 0.10f, t), wide = Waist(t);
            k.Lathe(new Vector2[] { new(wide - 0.02f, y - 0.05f), new(wide + 0.07f, y - 0.05f), new(wide + 0.07f, y + 0.05f), new(wide - 0.02f, y + 0.05f) }, Ebon.Darker(1.3f), 36);
        }
        for (var i = 0; i < 4; i++) { var n = new Vector3(Mathf.Cos(i * 1.57f + 0.3f), 0, Mathf.Sin(i * 1.57f + 0.3f)); k.Decal(Marks.Runs, n * (Waist(0.5f) + 0.06f) + Vector3.Up * h * 0.6f, n, Vector3.Up, 0.8f, h * 0.55f, new Color(1, 1, 1, 0.6f), 0, 0.03f); }
        k.Pop();
    }

    /// <summary>A flat antenna on a stand of two legs and a stay, leaning back to look over the hills.</summary>
    public static void Panel(Kit k, Vector3 at, float wide, float tall, float turn, float lean = 0.42f)
    {
        k.Push(at, turn);
        var up = tall * 0.5f * Mathf.Cos(lean) + 0.30f;
        foreach (var s in new[] { -1f, 1f })
        {
            k.Block(new Vector3(s * wide * 0.32f, 0, -0.12f), new Vector3(0.18f, 0.10f, tall * 0.75f), Paints.Concrete.Darker(0.9f), 0.01f);
            k.Bar(new Vector3(s * wide * 0.32f, 0.08f, 0.20f), new Vector3(s * wide * 0.32f, up - tall * 0.25f, 0.06f + tall * 0.10f), 0.022f, Paints.Galvanised, 6);
            k.Bar(new Vector3(s * wide * 0.32f, 0.08f, -tall * 0.42f), new Vector3(s * wide * 0.32f, up + tall * 0.18f, -tall * 0.14f), 0.022f, Paints.Galvanised, 6);
        }
        k.Push(new Transform3D(new Basis(Vector3.Right, -lean), new Vector3(0, up, 0)));
        k.Box(Vector3.Zero, new Vector3(wide, tall, 0.09f), Ebon, 0.02f);
        k.Box(new Vector3(0, 0, 0.05f), new Vector3(wide - 0.05f, tall - 0.05f, 0.05f), Paints.Bone.Darker(0.90f), 0.02f);
        k.Box(new Vector3(0, 0, 0.076f), new Vector3(0.010f, tall - 0.05f, 0.003f), Ebon, 0);
        k.Decal(Marks.Runs, new Vector3(0, 0, 0.075f), Vector3.Back, Vector3.Up, wide * 0.9f, tall * 0.9f, new Color(1, 1, 1, 0.55f), 0, 0.006f);
        k.Pop();
        k.Pop();
    }
}
