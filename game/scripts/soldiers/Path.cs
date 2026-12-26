using System;
using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>A route with its corners rounded, measured along its length.</summary>
public sealed class Route
{
    private readonly List<Vector3> _points = new();
    private readonly List<float> _at = new();

    public Route(IReadOnlyList<Vector3> corners, float round = 0.38f)
    {
        Add(corners[0]);
        for (int i = 1; i < corners.Count - 1; i++)
        {
            Vector3 a = corners[i - 1], b = corners[i], c = corners[i + 1];
            float r = Math.Min(round, Math.Min((b - a).Length(), (c - b).Length()) * 0.49f);
            Vector3 p = b + (a - b).Normalized() * r, q = b + (c - b).Normalized() * r;
            for (int k = 0; k <= 8; k++)
            {
                float t = k / 8f;
                Add(p.Lerp(b, t).Lerp(b.Lerp(q, t), t));
            }
        }

        Add(corners[^1]);
        if (_points.Count == 1) { _points.Add(_points[0]); _at.Add(0); }
    }

    public float Length => _at[^1];
    public Vector3 End => _points[^1];

    public Vector3 At(float s)
    {
        int i = Find(ref s);
        float span = _at[i + 1] - _at[i];
        return _points[i].Lerp(_points[i + 1], span < 1e-5f ? 1 : (s - _at[i]) / span);
    }

    /// <summary>The way he is going at a point, as a turn about up (0 faces -Z).</summary>
    public float Heading(float s)
    {
        Vector3 d = At(Math.Min(s + 0.12f, Length)) - At(Math.Max(s - 0.12f, 0));
        return Heading(d);
    }

    public static float Heading(Vector3 d) => Mathf.Atan2(-d.X, -d.Z);

    private int Find(ref float s)
    {
        s = Mathf.Clamp(s, 0, Length);
        int i = _at.BinarySearch(s);
        if (i < 0) i = ~i - 1;
        return Mathf.Clamp(i, 0, _at.Count - 2);
    }

    private void Add(Vector3 p)
    {
        if (_points.Count > 0)
        {
            float step = (p - _points[^1]).Length();
            if (step < 1e-4f) return;
            _at.Add(_at[^1] + step);
        }
        else
        {
            _at.Add(0);
        }

        _points.Add(p);
    }
}
