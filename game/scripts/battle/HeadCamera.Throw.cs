using Godot;

namespace Hexcom.Game.Play;

// With something to throw in his hand the lens rises over his helmet and widens: where it comes down is in the picture then, and the arc on its way there.
public sealed partial class HeadCamera
{
    private const float ToThrow = 0.5f, WiderToThrow = 11f;

    /// <summary>Right behind his hand the arc would be a line straight up: from beside him it is seen to be one.</summary>
    private const float BesideThrow = 0.62f;

    private Glide _tosses;

    /// <summary>He has something to throw in his hand, or it is in the air.</summary>
    public bool Tosses { get; set; }

    /// <summary>Under a ceiling there is not all of that room.</summary>
    private float Rises(Vector3 at) => _tosses.Now < 0.01f ? 0 : Room(at, Vector3.Up, ToThrow * Mathf.Clamp(_tosses.Now, 0f, 1f));
}
