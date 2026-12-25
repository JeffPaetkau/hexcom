using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Interface;

/// <summary>
/// Every icon, drawn as SVG on a 24 by 24 field in white and coloured where it is used. They are drawn again at
/// whatever size the window needs, so they stay sharp at any resolution.
/// </summary>
public static class HudIcons
{
    private static readonly Dictionary<string, Texture2D> Made = new();

    public static Texture2D Get(string name)
    {
        if (Made.TryGetValue(name, out var icon)) return icon;
        if (!Drawings.TryGetValue(name, out var body))
        {
            GD.PushWarning($"no icon {name}");
            body = Drawings["question"];
        }
        // Rendered at four times the field so that a large use has the detail even where the engine does not redraw it.
        var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"96\" height=\"96\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"#fff\" " +
                  "stroke-width=\"1.6\" stroke-linecap=\"square\" stroke-linejoin=\"miter\">" + body + "</svg>";
        icon = DpiTexture.CreateFromString(svg);
        Made[name] = icon;
        return icon;
    }

    public static string Of(ActionKind kind) => kind switch
    {
        ActionKind.Move => "move",
        ActionKind.SnapShot => "snap",
        ActionKind.StandardShot => "standard",
        ActionKind.AimedShot => "aimed",
        ActionKind.Burst => "burst",
        ActionKind.Overwatch => "overwatch",
        ActionKind.Ambush => "ambush",
        ActionKind.Crouch => "crouch",
        ActionKind.Stand => "stand",
        ActionKind.Reload => "reload",
        ActionKind.Cool => "cool",
        ActionKind.Grenade => "grenade",
        ActionKind.Smoke => "smoke",
        ActionKind.Use => "use",
        ActionKind.Door => "door",
        ActionKind.TakeCore => "core",
        ActionKind.Turn => "turn",
        ActionKind.Hide => "hide",
        ActionKind.CallIn => "radio",
        ActionKind.Shout => "shout",
        ActionKind.HoldFire => "hold",
        ActionKind.Melee => "melee",
        ActionKind.Leave => "leave",
        _ => "use",
    };

    /// <summary>The word under the icon on the action bar, short enough for its cell.</summary>
    public static string Short(ActionKind kind) => kind switch
    {
        ActionKind.SnapShot => "Snap",
        ActionKind.StandardShot => "Standard",
        ActionKind.AimedShot => "Aimed",
        ActionKind.TakeCore => "Take core",
        ActionKind.CallIn => "Call it in",
        ActionKind.HoldFire => "Hold",
        _ => kind.ToString(),
    };

    public static string Of(Mind mind) => mind switch
    {
        Mind.Unaware => "eye-closed",
        Mind.Suspicious => "question",
        Mind.Searching => "search",
        Mind.Alerted => "exclaim",
        _ => "eye-lock",
    };

    public static string Of(Notice notice) => notice switch
    {
        Notice.Hidden => "eye-closed",
        Notice.Exposed => "eye",
        Notice.Suspected => "eye",
        _ => "eye-lock",
    };

    public static string Bust(string role, bool theirs) => theirs ? "bust-theirs" : role.ToLowerInvariant() switch
    {
        "leader" => "bust-leader",
        "scout" => "bust-scout",
        "gunner" => "bust-gunner",
        "marksman" => "bust-marksman",
        _ => "bust-leader",
    };

    private const string Solid = "fill=\"#fff\" stroke=\"none\"";

    private static readonly Dictionary<string, string> Drawings = new()
    {
        // ---- Orders
        ["move"] = "<path d=\"M5 19.5 12 13.5 19 19.5M5 12.5 12 6.5 19 12.5\"/><path d=\"M12 2.2v.1\" stroke-width=\"2.4\"/>",
        ["snap"] = "<path d=\"M12 5.5h3.5a4 4 0 0 1 4 4V12M19.5 15v.5a4 4 0 0 1-4 4H12\"/><path d=\"M2.5 9H9M4.5 12.5H11M2.5 16H9\"/><circle cx=\"15\" cy=\"12.5\" r=\"1.5\" " + Solid + "/>",
        ["standard"] = "<circle cx=\"12\" cy=\"12\" r=\"6.6\"/><path d=\"M12 2.4v5M12 16.6v5M2.4 12h5M16.6 12h5\"/>",
        ["aimed"] = "<circle cx=\"12\" cy=\"12\" r=\"8.4\"/><circle cx=\"12\" cy=\"12\" r=\"4\"/><path d=\"M12 1.6v3M12 19.4v3M1.6 12h3M19.4 12h3\"/><circle cx=\"12\" cy=\"12\" r=\"1.4\" " + Solid + "/>",
        ["burst"] = "<path " + Solid + " d=\"M4 9 6 5.5 8 9v8H4zM10 9l2-3.5L14 9v8h-4zM16 9l2-3.5L20 9v8h-4z\"/><path d=\"M4 19.6h4M10 19.6h4M16 19.6h4\"/>",
        ["overwatch"] = "<path d=\"M12 20.5 2.6 7.5A15 15 0 0 1 21.4 7.5z\"/><path d=\"M6.9 9.6a11 11 0 0 1 10.2 0\" stroke-width=\"1.2\"/><circle cx=\"12\" cy=\"13.4\" r=\"1.7\" " + Solid + "/>",
        ["ambush"] = "<path d=\"M3 4.5 8.6 9M8.8 4.9V9.2H4.4M21 4.5 15.4 9M15.2 4.9v4.3h4.4M12 22v-5.4M9 19l3-3 3 3\" stroke-width=\"1.5\"/><path " + Solid + " d=\"M12 9.8 14.4 12.2 12 14.6 9.6 12.2z\"/>",
        ["crouch"] = "<circle cx=\"13.4\" cy=\"7.4\" r=\"2.2\" " + Solid + "/><path d=\"M11.6 11 8 14.6l5.2 1.6L10.6 21M8 14.6 5 20.6M11.6 11l5 2.6\" stroke-width=\"2\"/><path d=\"M20 4.5v6M17.8 8.4 20 10.6l2.2-2.2\" stroke-width=\"1.4\"/>",
        ["stand"] = "<circle cx=\"10\" cy=\"4.6\" r=\"2.2\" " + Solid + "/><path d=\"M10 8.6v6.2L7.6 21M10 14.8 12.4 21M10 9l-3.4 4M10 9l3.6 4\" stroke-width=\"2\"/><path d=\"M19 10.6v-6M16.8 6.6 19 4.4l2.2 2.2\" stroke-width=\"1.4\"/>",
        ["reload"] = "<path d=\"M8.6 8.2 15.6 7l2 12.4-7 1.2z\"/><path d=\"M10 11.4l4.4-.8M10.5 14.4l4.4-.8M11 17.4l4.4-.8\" stroke-width=\"1.2\"/><path d=\"M3.4 13.6V7.8A4.4 4.4 0 0 1 7.8 3.4h3M8.8 1.2l2.4 2.2-2.4 2.3\" stroke-width=\"1.5\"/>",
        ["cool"] = "<path d=\"M12 2.4v19.2M3.7 7.2l16.6 9.6M20.3 7.2 3.7 16.8M9.4 4 12 6.6 14.6 4M9.4 20l2.6-2.6 2.6 2.6M3.9 10.6l3.5-1-.9-3.5M20.1 13.4l-3.5 1 .9 3.5M20.1 10.6l-3.5-1 .9-3.5M3.9 13.4l3.5 1-.9 3.5\" stroke-width=\"1.4\"/>",
        ["grenade"] = "<path d=\"M7 11.2a5.6 6.2 0 1 0 8.4 0z\"/><path d=\"M8.6 11V7.4h5.2V11M8.6 7.4V5h7.2l3.4 5.4v3\"/><circle cx=\"5.4\" cy=\"5.6\" r=\"1.9\" stroke-width=\"1.3\"/><path d=\"M6.2 15.6h10\" stroke-width=\"1.2\"/>",
        ["smoke"] = "<path d=\"M7 16.4a4.300 4.300 0 0 1-.6-8.500 5.700 5.700 0 0 1 10.900-1.100A4.900 4.900 0 0 1 17.600 16.400z\"/><path d=\"M10.200 12.600a2.700 2.700 0 0 1 4.600-1.900\" stroke-width=\"1.300\"/><path d=\"M4.500 20h7M14.500 20h5\" stroke-width=\"1.500\"/>",
        ["use"] = "<path d=\"M4 4h11v7M4 4v16h7\"/><path d=\"M7 8h5M7 11.4h3\" stroke-width=\"1.3\"/><path d=\"M13 13l8 3-3.6 1.6L15.6 21z\" " + Solid + "/>",
        ["door"] = "<path d=\"M4 21V3h10v18M2.5 21h19\"/><path d=\"M14 5.2l5 2V21\"/><path d=\"M11 11.4v2\" stroke-width=\"2\"/>",
        ["core"] = "<path d=\"M12 2.4 20.3 7.2v9.6L12 21.6 3.7 16.8V7.2z\"/><path d=\"M12 7.4 16 9.7v4.6l-4 2.3-4-2.3V9.7z\" " + Solid + "/><path d=\"M12 2.4v3M20.3 16.8l-2.6-1.5M3.7 16.8l2.6-1.5\" stroke-width=\"1.3\"/>",
        ["turn"] = "<path d=\"M19.4 14.5A7.6 7.6 0 1 1 16.6 6M17 2v4.4h-4.4\"/><path d=\"M12 12.4V8\"/>",
        ["hide"] = "<path d=\"M3 20h18M5 20v-7h14v7\"/><circle cx=\"12\" cy=\"8.4\" r=\"2.2\" " + Solid + "/>",
        ["radio"] = "<path d=\"M8 21V10h8v11zM10.4 10V3\"/><path d=\"M10.4 13.6h3.2M10.4 16.6h3.2\" stroke-width=\"1.3\"/><path d=\"M15 6.6a4 4 0 0 0-2-3.4M18.4 7.4A8 8 0 0 0 15 1.6\" stroke-width=\"1.4\"/>",
        ["shout"] = "<path d=\"M3 9.4h4l6-4.6v14.4L7 14.6H3z\"/><path d=\"M16.4 8.6a5 5 0 0 1 0 6.8M19.2 5.8a9 9 0 0 1 0 12.4\" stroke-width=\"1.4\"/>",
        ["hold"] = "<circle cx=\"12\" cy=\"12\" r=\"8.6\"/><path d=\"M9.4 8.6v6.8M14.6 8.6v6.8\" stroke-width=\"2\"/>",
        ["melee"] = "<path d=\"M19.8 3.6 9 14.4M19.8 3.6 19 8.8 11.4 16.4 9 14.4zM6.4 11.8l5.8 5.8M9 15 4 20\"/>",
        ["leave"] = "<path d=\"M12.6 4H4v16h8.6\"/><path d=\"M9 12h11.4M16.4 8l4 4-4 4\"/>",

        // ---- What an enemy knows
        ["eye"] = "<path d=\"M1.8 12S5.6 5.6 12 5.6 22.2 12 22.2 12 18.4 18.4 12 18.4 1.8 12 1.8 12z\"/><circle cx=\"12\" cy=\"12\" r=\"2.7\" " + Solid + "/>",
        ["eye-lock"] = "<path " + Solid + " d=\"M12 4.8C5 4.8 1 12 1 12s4 7.2 11 7.2S23 12 23 12 19 4.8 12 4.8zm0 3a4.2 4.2 0 1 1 0 8.4 4.2 4.2 0 0 1 0-8.4z\" fill-rule=\"evenodd\"/><circle cx=\"12\" cy=\"12\" r=\"2.1\" " + Solid + "/>",
        ["eye-closed"] = "<path d=\"M2.4 9.6c2.2 3 5.6 5 9.6 5s7.4-2 9.6-5\"/><path d=\"M12 14.8v3.4M6.6 13.4 4.9 16.3M17.4 13.4l1.7 2.9\"/>",
        ["question"] = "<path d=\"M7.4 8.6A4.6 4.6 0 0 1 12 4.2c2.7 0 4.7 1.8 4.7 4.2 0 3.4-4.6 3.6-4.6 7\" stroke-width=\"2.6\"/><path d=\"M12.1 19.6v.2\" stroke-width=\"3\"/>",
        ["exclaim"] = "<path d=\"M12 4.2v9.4\" stroke-width=\"3.2\"/><path d=\"M12 19.2v.2\" stroke-width=\"3.4\"/>",
        ["search"] = "<circle cx=\"10.4\" cy=\"10.2\" r=\"6\" stroke-width=\"2.2\"/><path d=\"M15 14.8l5 5\" stroke-width=\"2.8\"/>",
        ["hostile"] = "<path d=\"M12 4.4 19.6 12 12 19.6 4.4 12z\" " + Solid + "/>",

        // ---- Facts
        ["shield"] = "<path d=\"M12 2.6 20 5.4v6.2c0 4.8-3.4 8-8 9.8-4.6-1.8-8-5-8-9.8V5.4z\"/>",
        ["shield-low"] = "<path d=\"M12 2.6 20 5.4v6.2c0 4.8-3.4 8-8 9.8-4.6-1.8-8-5-8-9.8V5.4z\"/><path " + Solid + " d=\"M4 12h16c-.2 4.600-3.600 7.700-8 9.400-4.400-1.700-7.800-4.800-8-9.400z\"/>",
        ["shield-high"] = "<path fill=\"#fff\" d=\"M12 2.6 20 5.4v6.2c0 4.8-3.4 8-8 9.8-4.6-1.8-8-5-8-9.8V5.4z\"/>",
        ["shield-none"] = "<path stroke-dasharray=\"2.6 2.6\" stroke-linecap=\"butt\" d=\"M12 2.6 20 5.4v6.2c0 4.8-3.4 8-8 9.8-4.6-1.8-8-5-8-9.8V5.4z\"/>",
        ["bank"] = "<path d=\"M12 2.8a9.2 9.2 0 1 1-8.6 6\"/><path " + Solid + " d=\"M13.4 6.4 7.8 13h3.6l-1 5 5.800-6.800h-3.700z\"/>",
        ["health"] = "<path " + Solid + " d=\"M9 3h6v6h6v6h-6v6H9v-6H3V9h6z\"/>",
        ["noise"] = "<path d=\"M3 9.4h4l5-4v13.2l-5-4H3z\" fill=\"#fff\"/><path d=\"M15.400 8.800a4.600 4.600 0 0 1 0 6.400M18.400 6a8.600 8.600 0 0 1 0 12\"/>",
        ["light"] = "<path d=\"M2.500 12h7M14 12h7.500\" stroke-width=\"2\"/><path d=\"M12 3.600v3.200M12 17.200v3.200M6 6l2.200 2.200M18 6l-2.200 2.200M6 18l2.200-2.200M18 18l-2.200-2.200\" stroke-width=\"1.4\"/><circle cx=\"12\" cy=\"12\" r=\"2.300\" " + Solid + "/>",
        ["quiet"] = "<path d=\"M3 9.400h4l5-4v13.200l-5-4H3z\"/><path d=\"M15.600 9.600l4.800 4.800M20.400 9.600l-4.800 4.800\"/>",
        ["steps"] = "<path " + Solid + " d=\"M8.300 3.200c1.900 0 2.900 1.900 2.700 4.400l-.5 3.600-3.600.4C6 9.600 5.500 7.900 5.700 6.300 5.900 4.500 6.900 3.200 8.300 3.200zM7.200 13l3.400-.4c.3 1.900-.3 3.200-1.500 3.300-1.200.1-1.900-1.100-1.900-2.900zM15.700 8.200c1.400 0 2.400 1.300 2.600 3.100.2 1.600-.3 3.300-1.200 5.300l-3.600-.4-.5-3.600c-.2-2.500.8-4.400 2.700-4.400zM13.400 17.600l3.400.4c0 1.800-.7 3-1.900 2.900-1.200-.1-1.800-1.400-1.500-3.300z\"/>",
        ["moving"] = "<path d=\"M4 6l6 6-6 6M11 6l6 6-6 6\"/>",
        ["ghost"] = "<path stroke-dasharray=\"3 2.600\" stroke-linecap=\"butt\" d=\"M12 3.200 20.800 12 12 20.800 3.200 12z\"/><path d=\"M12 8.600v4l2.600 1.600\" stroke-width=\"1.500\"/>",
        ["thinks"] = "<path d=\"M3 8V3h5M16 3h5v5M21 16v5h-5M8 21H3v-5\"/><path d=\"M5.800 12S8.200 8.200 12 8.200s6.200 3.800 6.200 3.800-2.400 3.800-6.200 3.800S5.800 12 5.800 12z\" stroke-width=\"1.300\"/><circle cx=\"12\" cy=\"12\" r=\"1.500\" " + Solid + "/>",
        ["exit"] = "<path d=\"M12.600 4H4v16h8.600\"/><path d=\"M9 12h11.400M16.400 8l4 4-4 4\"/>",
        ["relief"] = "<path d=\"M12 3v10M7.600 8.800 12 13.200l4.400-4.400M4 17h16M7 20.600h10\"/>",
        ["flag"] = "<path d=\"M5 21.500V3\"/><path d=\"M5 4h13.500l-3 4 3 4H5\" fill=\"#fff\"/>",
        ["clock"] = "<circle cx=\"12\" cy=\"12\" r=\"8.800\"/><path d=\"M12 6.600V12l3.800 2.400\"/>",
        ["down"] = "<path d=\"M12 3C7.500 3 4.500 6 4.500 10c0 2.600 1.200 4.400 3 5.500V20h9v-4.500c1.800-1.100 3-2.900 3-5.500 0-4-3-7-7.500-7z\"/><circle cx=\"9\" cy=\"10.600\" r=\"1.700\" " + Solid + "/><circle cx=\"15\" cy=\"10.600\" r=\"1.700\" " + Solid + "/><path d=\"M12 17v3\"/>",
        ["warning"] = "<path d=\"M12 3.400 21.600 20H2.400z\"/><path d=\"M12 9.600v5\" stroke-width=\"2\"/><path d=\"M12 17.400v.1\" stroke-width=\"2\"/>",
        ["left"] = "<path d=\"M14.500 5.500 8 12l6.500 6.500\" stroke-width=\"2\"/>",
        ["right"] = "<path d=\"M9.500 5.500 16 12l-6.500 6.500\" stroke-width=\"2\"/>",
        ["arrow"] = "<path d=\"M3 12h17M14 6l6 6-6 6\" stroke-width=\"2\"/>",
        ["tick"] = "<path d=\"M4.500 12.500 10 18 19.500 7\" stroke-width=\"2\"/>",
        ["kinetic"] = "<path " + Solid + " d=\"M9 9.500 12 3.500l3 6V19H9zM8 20.200h8V22H8z\"/>",
        ["energy"] = "<path " + Solid + " d=\"M14 2 5 13.500h5.500L9 22l9.500-12H13z\"/>",

        // ---- Stand-in busts, for a soldier without a portrait
        ["bust-leader"] = "<g " + Solid + "><path opacity=\".34\" d=\"M2 24c0-4 3-5.600 7-6.600h6c4 1 7 2.600 7 6.600z\"/><path opacity=\".55\" d=\"M8.600 14h6.800v4L12 20.500 8.600 18z\"/><path opacity=\".8\" d=\"M7.800 8h8.400v3.600c0 3-1.800 5.400-4.200 5.400s-4.200-2.400-4.200-5.400z\"/><path d=\"M6.600 8.600C6.200 5 8 3.200 11.600 3c3.800-.2 6.400 1 6.800 3.400.1 1-.6 1.700-1.700 2z\"/><path d=\"M16.400 9h1.500v3.400h-1.500zM12.600 13.700l4.500-1v.9l-4.300 1.100z\"/></g>",
        ["bust-scout"] = "<g " + Solid + "><path opacity=\".34\" d=\"M2.500 24c0-4 2.600-5.400 6-7h7c3.400 1.600 6 3 6 7z\"/><path opacity=\".55\" d=\"M5.800 19.500C5.400 9 7 3 12 3s6.600 6 6.200 16.500L12 22z\"/><path opacity=\".85\" d=\"M8.200 9h7.600v3c0 3-1.600 5.200-3.800 5.200S8.200 15 8.200 12z\"/><path d=\"M7.600 8.700h8.800v3h-3.200l-1.200-1-1.200 1H7.600z\"/></g>",
        ["bust-gunner"] = "<g " + Solid + "><path opacity=\".34\" d=\"M.8 24c0-4.600 3-6 7-7h8.400c4 1 7 2.400 7 7z\"/><path opacity=\".6\" d=\"M1.500 19.400 7 16.400l1.400 3.400L3 23zM22.500 19.400 17 16.400l-1.400 3.400L21 23z\"/><path opacity=\".8\" d=\"M7.600 9h8.800v4c0 3-2 5-4.400 5s-4.400-2-4.400-5z\"/><path d=\"M6 10.400C5.600 5.200 8 2.600 12 2.600s6.400 2.600 6 7.800h-2.200l-.6-1.600H8.800l-.6 1.600z\"/><path d=\"M9.400 14.400h5.200V17L12 18.400 9.400 17z\"/></g>",
        ["bust-marksman"] = "<g " + Solid + "><path opacity=\".34\" d=\"M2 24c0-4 3-5.600 7-6.600h6c4 1 7 2.600 7 6.600z\"/><path opacity=\".55\" d=\"M8.600 14h6.800v4L12 20 8.600 18z\"/><path opacity=\".8\" d=\"M7.900 8.400h8.200v3.200c0 3-1.800 5.400-4.100 5.400s-4.100-2.400-4.100-5.400z\"/><path d=\"M7 8.400C7 5 9 3.400 12 3.400S17 5 17 8.400zM3.800 8.200h9v1.400h-9z\"/><circle cx=\"14.200\" cy=\"10.800\" r=\"1.900\"/><path d=\"M16 10.200h2v1.200h-2z\"/></g>",
        ["bust-theirs"] = "<g " + Solid + "><path opacity=\".32\" d=\"M1.500 24c0-4.400 3-6 7-7h7c4 1 7 2.600 7 7z\"/><path opacity=\".62\" d=\"M6.400 10.400C6.200 5.400 8.400 2.800 12 2.800s5.800 2.600 5.600 7.600l-.4 4-2.700 4h-5l-2.700-4z\"/><path d=\"M7.200 9.400 12 10.800l4.800-1.400-.4 3L12 13.800l-4.400-1.400z\"/><path opacity=\".9\" d=\"M10.400 15.400h3.200v2h-3.200z\"/></g>",
        ["bust-shape"] = "<path opacity=\".7\" stroke-dasharray=\"2 1.700\" stroke-linecap=\"butt\" stroke-width=\"1.100\" d=\"M2 23.500c0-4 3-5.600 6.600-6.600L8 13.500C6.800 7 8.500 3.200 12 3.200S17.200 7 16 13.500l-.6 3.400c3.600 1 6.600 2.600 6.600 6.600\"/>",
    };
}
