using Godot;

namespace Hexcom.Game.Fx;

/// <summary>Shader parameters set every frame, named once so that setting them makes no garbage.</summary>
internal static class Param
{
    public static readonly StringName Age = "age";
    public static readonly StringName Head = "head";
    public static readonly StringName Origin = "origin";
    public static readonly StringName Power = "power";
    public static readonly StringName Size = "size";
    public static readonly StringName Tint = "tint";
    public static readonly StringName Kind = "kind";
    public static readonly StringName Strength = "strength";
    public static readonly StringName Brightness = "brightness";
    public static readonly StringName Slim = "slim";
    public static readonly StringName Phase = "phase";
    public static readonly StringName Reveal = "reveal";
    public static readonly StringName Centre = "centre";
    public static readonly StringName Radius = "radius";
    public static readonly StringName ReachUp = "reach_up";
}
