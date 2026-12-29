using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Game.Interface;

namespace Hexcom.Game.Play;

/// <summary>The player's preferences, kept between runs in <c>user://settings.cfg</c>.</summary>
public sealed class Settings
{
    private const string Path = "user://settings.cfg", Section = "raid";

    /// <summary>How many times real time the battle is played at.</summary>
    public float Speed { get; set; } = 2f;

    public float Master { get; set; } = 0.8f;
    public float Effects { get; set; } = 0.9f;
    public float Music { get; set; }
    public float Interface { get; set; } = 0.7f;
    public bool EdgePan { get; set; } = true;

    /// <summary>How far the lens goes for the same way of the mouse, 0 to 1.</summary>
    public float Look { get; set; } = 0.5f;

    /// <summary>Whether the camera glides to what happens off screen.</summary>
    public bool Follow { get; set; } = true;

    /// <summary>The player sees through his soldiers, and looks from above only to plan. Under a new name since that became the rule: what was kept under the old one was a try.</summary>
    public bool Behind { get; set; } = true;

    public int ReachStyle { get; set; }

    /// <summary>The proposed screen of about 2060 instead of the plain one. Kept only when it was chosen on the options page, not when a start asked for it.</summary>
    public bool Slate { get; set; }

    /// <summary>The way in chosen last.</summary>
    public string Way { get; set; } = "gap";

    /// <summary>0 easy, 1 normal, 2 hard. Chosen on the briefing.</summary>
    public int Difficulty { get; set; } = 1;

    /// <summary>Who fights, on both sides: 0 trainees, 1 specialists. Chosen on the briefing.</summary>
    public int Force { get; set; }

    /// <summary>Whether a new player is told things, and which they have been told.</summary>
    public bool Tips { get; set; } = true;

    public HashSet<string> TipsSeen { get; } = new();

    /// <summary>Whether those who are hit bleed: a stain on the cloth, and a little on the ground under the dead.</summary>
    public bool Blood { get; set; } = true;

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
        settings.Music = (float)file.GetValue(Section, "bed", settings.Music).AsDouble();
        settings.Interface = (float)file.GetValue(Section, "interface", settings.Interface).AsDouble();
        settings.EdgePan = file.GetValue(Section, "edge_pan", settings.EdgePan).AsBool();
        settings.Look = Mathf.Clamp((float)file.GetValue(Section, "look", settings.Look).AsDouble(), 0f, 1f);
        settings.Follow = file.GetValue(Section, "follow", settings.Follow).AsBool();
        settings.Behind = file.GetValue(Section, "through", settings.Behind).AsBool();
        settings.ReachStyle = file.GetValue(Section, "reach_style", settings.ReachStyle).AsInt32();
        settings.Slate = file.GetValue(Section, "slate", settings.Slate).AsBool();
        settings.Difficulty = Mathf.Clamp(file.GetValue(Section, "difficulty", settings.Difficulty).AsInt32(), 0, 2);
        settings.Force = Mathf.Clamp(file.GetValue(Section, SquadChoice.Id, settings.Force).AsInt32(), 0, 1);
        settings.Way = file.GetValue(Section, "way", settings.Way).AsString();
        settings.Tips = file.GetValue(Section, "tips", settings.Tips).AsBool();
        settings.TipsSeen.UnionWith(file.GetValue(Section, "tips_seen", System.Array.Empty<string>()).AsStringArray());
        settings.Blood = file.GetValue(Section, "blood", settings.Blood).AsBool();
        settings.Windowed = file.GetValue(Section, "windowed", settings.Windowed).AsBool();
        return settings;
    }

    private static readonly float[] Speeds = { 1f, 1.5f, 2f, 3f, 4f };

    /// <summary>The preferences as the interface lists them.</summary>
    public IReadOnlyList<OptionView> Pages() => new OptionView[]
    {
        new("speed", "Battle speed", OptionKind.Choice, Nearest(Speed), new[] { "Real time", "1.5x", "2x", "3x", "4x" }, "How brisk pauses, turns and waits are. Nobody walks faster than people do. Hold Space while things happen to hurry them."),
        new("follow", "Camera follows the action", OptionKind.Toggle, Follow ? 1f : 0f, null, "Glide to what happens off the screen. Your own hand on the camera always comes first."),
        new("behind", "See with the soldier", OptionKind.Toggle, Behind ? 1f : 0f, null, "The camera stays close behind his head: you see what he sees, and all four of yours while others act. Off, you look on from above. Also on M: a tap changes it, held it shows the other view."),
        new("look", "Mouse speed", OptionKind.Slider, Look, null, "How far he looks round for the same movement of the mouse, while you see with him. Alt gives you the pointer."),
        new("screen", "Screen", OptionKind.Choice, HudStyle.Slate ? 1f : 0f, new[] { "Plain", "Slate" }, "How everything on the screen is drawn. The keys are the same."),
        new("edge", "Pan at the screen's edge", OptionKind.Toggle, EdgePan ? 1f : 0f),
        new("reach", "Movement range drawn as", OptionKind.Choice, ReachStyle, new[] { "Edges", "Contours", "Pool of light" }),
        new("tips", "Tips for a new player", OptionKind.Toggle, Tips ? 1f : 0f, null, "Each is shown once. Turn this off and on again to see them again."),
        new("blood", "Blood", OptionKind.Toggle, Blood ? 1f : 0f, null, "Dark stains on whoever is hit, and a little on the ground under the dead."),
        new("windowed", "Play in a window", OptionKind.Toggle, Windowed ? 1f : 0f, null, "Also on F11."),
        new("master", "Volume", OptionKind.Slider, Master),
        new("effects", "Effects", OptionKind.Slider, Effects),
        new("music", "Music", OptionKind.Slider, Music, null, "A low bed under a fight, and nothing the rest of the time. Off unless you turn it up."),
        new("interface", "Interface sounds", OptionKind.Slider, Interface),
    };

    private static int Nearest(float speed)
    {
        var best = 0;
        for (var i = 1; i < Speeds.Length; i++)
            if (Mathf.Abs(Speeds[i] - speed) < Mathf.Abs(Speeds[best] - speed)) best = i;
        return best;
    }

    /// <summary>One of them changed on the interface. False for one that is not ours.</summary>
    public bool Change(string id, float value)
    {
        switch (id)
        {
            case "speed": Speed = Speeds[Mathf.Clamp((int)value, 0, Speeds.Length - 1)]; break;
            case "follow": Follow = value > 0.5f; break;
            case "behind": Behind = value > 0.5f; break;
            case "look": Look = Mathf.Clamp(value, 0f, 1f); break;
            case "edge": EdgePan = value > 0.5f; break;
            case "screen": HudStyle.Wear(Slate = value > 0.5f); break;
            case "reach": ReachStyle = (int)value; break;
            case SquadChoice.Id: Force = Mathf.Clamp((int)value, 0, 1); break;
            case "difficulty": Difficulty = Mathf.Clamp((int)value, 0, 2); break;
            case "tips":
                Tips = value > 0.5f;
                if (!Tips) TipsSeen.Clear();
                break;
            case "blood": Blood = value > 0.5f; break;
            case "windowed": Windowed = value > 0.5f; break;
            case "master": Master = value; break;
            case "effects": Effects = value; break;
            case "music": Music = value; break;
            case "interface": Interface = value; break;
            default: return false;
        }
        return true;
    }

    public void Save()
    {
        if (!Kept) return;

        var file = new ConfigFile();
        file.SetValue(Section, "speed", Speed);
        file.SetValue(Section, "master", Master);
        file.SetValue(Section, "effects", Effects);
        file.SetValue(Section, "bed", Music);
        file.SetValue(Section, "interface", Interface);
        file.SetValue(Section, "edge_pan", EdgePan);
        file.SetValue(Section, "look", Look);
        file.SetValue(Section, "follow", Follow);
        file.SetValue(Section, "through", Behind);
        file.SetValue(Section, "reach_style", ReachStyle);
        file.SetValue(Section, "blood", Blood);
        file.SetValue(Section, "slate", Slate);
        file.SetValue(Section, "windowed", Windowed);
        file.SetValue(Section, "tips", Tips);
        file.SetValue(Section, "way", Way);
        file.SetValue(Section, "difficulty", Difficulty);
        file.SetValue(Section, SquadChoice.Id, Force);
        file.SetValue(Section, "tips_seen", TipsSeen.ToArray());
        if (file.Save(Path) is var error and not Error.Ok) GD.PushWarning($"settings not saved: {error}");
    }
}
