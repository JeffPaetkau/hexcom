using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Fx;

/// <summary>
/// Everything drawn on the ground to plan with. Knows no rules: places and enums in, light on the ground out. Marks are projected onto
/// whatever is there, so slopes, steps and decks need no care from the caller.
/// </summary>
public partial class Marks : Node3D
{
    public ReachStyle Style { get; set; } = ReachStyle.Edge;
    public float Brightness { get; set; } = 1f;

    public void ShowReach(IReadOnlyList<ReachCell> cells, IReadOnlyList<Barrier> barriers, Vector3 from) { }
    public void HideReach() { }
    public void ShowCursor(Vector3 at, CursorKind kind = CursorKind.Neutral) { }
    public void HideCursor() { }
    public void ShowPath(IReadOnlyList<PathStop> stops) { }
    public void HidePath() { }
    public void ShowGhost(Vector3 at, float facingDegrees, bool crouched = false) { }
    public void HideGhost() { }
    public void ShowActive(Vector3 at, MarkSide side = MarkSide.Ours) { }
    public void HideActive() { }
    public void ShowOverwatch(string id, Vector3 apex, IReadOnlyList<Vector2> outline, MarkSide side = MarkSide.Ours) { }
    public void HideOverwatch(string id) { }
    public void ShowSightLines(IReadOnlyList<SightLine> lines) { }
    public void HideSightLines() { }
    public void Ripple(Vector3 at, float radius, MarkSide side = MarkSide.Neutral) { }
    public void ShowNoise(Vector3 at, float radius) { }
    public void HideNoise() { }
    public void ShowContact(string id, ContactMark kind, Vector3 at, float blur = 0f, float freshness = 1f) { }
    public void HideContact(string id) { }
    public void ShowBeacon(string id, BeaconKind kind, Vector3 at, float radius) { }
    public void HideBeacon(string id) { }
    public void ShowThrow(Vector3 from, Vector3 to, float blast, bool allowed = true) { }
    public void HideThrow() { }
    public void HideAll() { }
}
