using System;
using System.Collections.Generic;

namespace Hexcom.Rules.Grounds;

/// <summary>How the doors, panes, fences and smoke of a field stood at one moment.</summary>
internal sealed record FieldState(bool[] Gone, bool[] Locked, bool[] Ajar, IReadOnlyList<Cloud> Clouds);

// A field remembers its answers as it gives them, so two threads may not ask the same one. Whoever works aside has a field of his own and is
// handed the state of things.
public sealed partial class Field
{
    internal FieldState State()
    {
        var gone = new bool[_boxes.Count];
        var locked = new bool[_boxes.Count];
        var ajar = new bool[_boxes.Count];
        foreach (var box in _boxes) (gone[box.Order], locked[box.Order], ajar[box.Order]) = (box.Gone, box.Locked, box.Ajar is not null);
        return new FieldState(gone, locked, ajar, _clouds.ToArray());
    }

    /// <summary>Stand as another field over the same site stood.</summary>
    internal void Take(FieldState state)
    {
        if (state.Gone.Length != _boxes.Count) throw new ArgumentException("Not a field over the same site", nameof(state));
        foreach (var box in _boxes)
        {
            (box.Gone, box.Locked) = (state.Gone[box.Order], state.Locked[box.Order]);
            box.SetAjar(state.Ajar[box.Order]);
        }

        _clouds.Clear();
        _clouds.AddRange(state.Clouds);
        ForgetSteps();
        Changed();
        AirChanged();
    }

    /// <summary>For one who never asks the same twice: what has been answered need not be kept.</summary>
    internal void ForgetLooks()
    {
        _looks.Clear();
        _airs.Clear();
    }
}
