using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>Those who lie on the ground, for the boots of those who do not.</summary>
public interface IUnderfoot
{
    int Count { get; }

    /// <summary>Whether anybody lies within a step of there.</summary>
    bool Near(Vector3 at);

    /// <summary>The nearest place for a boot that is on nobody; yaw in radians.</summary>
    Vector3 Beside(Vector3 boot, float yaw);

    /// <summary>How high a boot has to go on its way from one place to another, metres; 0 where nobody lies.</summary>
    float Over(Vector3 from, Vector3 to);

    /// <summary>How deep a point is in one of them, metres; below 0 how far off.</summary>
    float In(Vector3 at);
}
