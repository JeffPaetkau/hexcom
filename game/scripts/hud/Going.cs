using System;
using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Interface;

// What is left of the interface of the game before 1 January 2027, seen with his own eyes: the names its wiring still uses, and nothing behind them. None of it
// is drawn. When the wiring in game/scripts/battle is gone, this file goes with it, and with it what HudState marks as of that game.

/// <summary>Not drawn any more.</summary>
public readonly record struct ViewFrame(string Id, Rect2 At, Camera3D? Camera, float Whole);

public enum Signal { Live, Down, Out }

/// <summary>Not drawn any more.</summary>
public sealed record QuarterView
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public int Hp { get; init; }
    public int HpMax { get; init; } = 1;
    public string State { get; init; } = "";
    public bool Grave { get; init; }
    public Signal Signal { get; init; }
    public string? Notices { get; init; }
    public bool ByEar { get; init; }
    public IReadOnlyList<string> Sees { get; init; } = Array.Empty<string>();
}

/// <summary>Not drawn any more.</summary>
public sealed record StepView
{
    public required Vector3 At { get; init; }
    public int? Cost { get; init; }
    public int? Left { get; init; }
    public string? Why { get; init; }
    public float? Heard { get; init; }
    public string? Danger { get; init; }
    public bool Sure { get; init; }
    public string? Asks { get; init; }
    public bool Armed { get; init; }
    public string? Refusal { get; init; }
    public string Key { get; init; } = "W";
    public bool Middle { get; init; }
    public IReadOnlyList<string> Looks { get; init; } = Array.Empty<string>();
    public IReadOnlyList<(string Id, string Name)> Paces { get; init; } = Array.Empty<(string, string)>();
    public string? Pace { get; init; }
}

public static partial class HudStyle
{
    public static string? Look => null;
    public static bool Slate => false;
    public static bool LookGiven => false;
    public static void Wear(bool slate) { }
    public static bool TurnLook() => false;
}

#pragma warning disable CS0067
public partial class BattleHud
{
    public event Action<string>? PaceChosen;
    public event Action? LookChanged;
    public IReadOnlyList<ViewFrame> Views { get; set; } = Array.Empty<ViewFrame>();
    internal bool Split => false;
    public bool Caught { get; set; }
    public bool Shoulder { get; set; }
    public string? Wearer { get; set; }
    public bool GroundMeant { get; set; }
    public (string File, Rect2 Of)? Ground { set { } }
    public bool StrikesOut(bool unfound) => false;
    internal void Pass(float seconds) { }
    internal Vector2 MiddleOfBar => new(Screen.X / 2f, Screen.Y - 60f);
    internal bool Meets(Vector2 at) => Covers(at);
}
