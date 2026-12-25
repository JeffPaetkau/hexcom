using Godot;

namespace Hexcom.Game.Play;

/// <summary>The player's preferences, kept between runs in <c>user://settings.cfg</c>.</summary>
public sealed class Settings
{
    private const string Path = "user://settings.cfg", Section = "raid";

    /// <summary>How many times real time the battle is played at.</summary>
    public float Speed { get; set; } = 2f;

    public float Master { get; set; } = 0.8f;
    public float Effects { get; set; } = 0.9f;
    public float Music { get; set; } = 0.5f;
    public float Interface { get; set; } = 0.7f;
    public bool EdgePan { get; set; } = true;

    /// <summary>Whether the camera glides to what happens off screen.</summary>
    public bool Follow { get; set; } = true;

    public int ReachStyle { get; set; }
    public bool Windowed { get; set; }

    /// <summary>False for a capture, which must neither depend on nor change what the player chose.</summary>
    public bool Kept { get; init; } = true;

    public static Settings Load()
    {
        var settings = new Settings();
        var file = new ConfigFile();
        if (file.Load(Path) != Error.Ok) return settings;

        settings.Speed = (float)file.GetValue(Section, "speed", settings.Speed).AsDouble();
        settings.Master = (float)file.GetValue(Section, "master", settings.Master).AsDouble();
        settings.Effects = (float)file.GetValue(Section, "effects", settings.Effects).AsDouble();
        settings.Music = (float)file.GetValue(Section, "music", settings.Music).AsDouble();
        settings.Interface = (float)file.GetValue(Section, "interface", settings.Interface).AsDouble();
        settings.EdgePan = file.GetValue(Section, "edge_pan", settings.EdgePan).AsBool();
        settings.Follow = file.GetValue(Section, "follow", settings.Follow).AsBool();
        settings.ReachStyle = file.GetValue(Section, "reach_style", settings.ReachStyle).AsInt32();
        settings.Windowed = file.GetValue(Section, "windowed", settings.Windowed).AsBool();
        return settings;
    }

    public void Save()
    {
        if (!Kept) return;

        var file = new ConfigFile();
        file.SetValue(Section, "speed", Speed);
        file.SetValue(Section, "master", Master);
        file.SetValue(Section, "effects", Effects);
        file.SetValue(Section, "music", Music);
        file.SetValue(Section, "interface", Interface);
        file.SetValue(Section, "edge_pan", EdgePan);
        file.SetValue(Section, "follow", Follow);
        file.SetValue(Section, "reach_style", ReachStyle);
        file.SetValue(Section, "windowed", Windowed);
        if (file.Save(Path) is var error and not Error.Ok) GD.PushWarning($"settings not saved: {error}");
    }
}
