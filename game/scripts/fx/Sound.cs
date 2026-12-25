using Godot;

namespace Hexcom.Game.Fx;

/// <summary>
/// Everything heard. Add one to the tree; <see cref="Instance"/> finds it. Silent in a capture (<c>--shot</c>) and without a display.
/// </summary>
public partial class Sound : Node
{
    public static Sound? Instance { get; private set; }
    public bool Muted { get; set; }

    /// <summary>Volumes from 0 to 1, as a slider would have them.</summary>
    public float this[Volume which] { get => 1f; set { } }

    /// <summary>Play a sound that has no place in the world: the interface, stings.</summary>
    public void Play(Cue cue, float gainDb = 0f) { }

    /// <summary>Play a sound somewhere in the world.</summary>
    public void PlayAt(Cue cue, Vector3 at, float gainDb = 0f) { }

    /// <summary>Start a loop, in a place or (with none) everywhere. The same id again moves it.</summary>
    public void Start(string id, Loop loop, Vector3? at = null, float gainDb = 0f) { }
    public void Stop(string id, float fadeSeconds = 1f) { }

    /// <summary>Cross-fade the music.</summary>
    public void SetMood(Mood mood, float seconds = 3f) { }

    public override void _EnterTree() => Instance = this;
    public override void _ExitTree() { if (Instance == this) Instance = null; }
}
