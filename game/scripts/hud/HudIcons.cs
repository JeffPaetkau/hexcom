using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Interface;

/// <summary>
/// Every icon, drawn as SVG on a 24 by 24 field in white and coloured where it is used. They are drawn again at
/// whatever size the window needs, so they stay sharp at any resolution. One family: full silhouettes with the least cut out of them that tells what
/// they are, as on the labels of army stores, and no line thinner than a dot of the smallest screen. They stand beside a word and never for one.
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
        icon = DpiTexture.CreateFromString(Whole(body));
        Made[name] = icon;
        return icon;
    }

    private static string Whole(string body) => "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"96\" height=\"96\" viewBox=\"0 0 24 24\" fill=\"#fff\">" + body + "</svg>";

    /// <summary>All of them on one sheet at the sizes they are used in, on this machine's own processor: for looking at them without a window.</summary>
    internal static Image Sheet()
    {
        var sizes = new[] { 14, 20, 26, 52, 104 };
        var names = new List<string>(Drawings.Keys);
        var sheet = Image.CreateEmpty(names.Count / 4 * 260 + 260, 4 * 130, false, Image.Format.Rgba8);
        sheet.Fill(new Color(0.09f, 0.095f, 0.1f));
        for (var i = 0; i < names.Count; i++)
        {
            var x = i / 4 * 260 + 8;
            foreach (var size in sizes)
            {
                var one = new Image();
                one.LoadSvgFromString(Whole(Drawings[names[i]]), size / 96f);
                sheet.BlendRect(one, new Rect2I(Vector2I.Zero, one.GetSize()), new Vector2I(x, i % 4 * 130 + 118 - size));
                x += size + 6;
            }
        }
        return sheet;
    }

    public static string Of(ActionKind kind) => kind switch
    {
        ActionKind.Move => "move",
        ActionKind.Pace => "walk",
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
        ActionKind.Window => "window",
        ActionKind.TakeCore => "core",
        ActionKind.Turn => "turn",
        ActionKind.Hide => "hide",
        ActionKind.CallIn => "radio",
        ActionKind.Shout => "shout",
        ActionKind.HoldFire => "hold",
        ActionKind.Melee => "melee",
        ActionKind.Leave => "leave",
        ActionKind.Knife => "knife",
        ActionKind.Pistol => "pistol",
        ActionKind.Gas => "gas",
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
        ActionKind.Stand => "Stand up",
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

    /// <summary>How the last news of somebody came, by the word that stands before "2 rounds ago".</summary>
    public static string OfNews(string news) => news switch { "seen" => "eye", "heard" => "ear", "fired" => "flash", _ => "radio" };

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
        ["move"] = "<path d=\"M12 2.5 20.5 10v4.300L12 6.9 3.5 14.300V10z\"/><path d=\"M12 10.2 20.5 17.700V22L12 14.6 3.5 22v-4.300z\"/>",
        ["snap"] = "<path d=\"M11.5 8h4.300c3 0 5.2 1.8 7 4-1.8 2.2-4 4-7 4h-4.300z\"/><rect x=\"1\" y=\"8\" width=\"8.6\" height=\"2.1\"/><rect x=\"4\" y=\"11\" width=\"5.6\" height=\"2.1\"/><rect x=\"1\" y=\"13.9\" width=\"8.6\" height=\"2.1\"/>",
        ["standard"] = "<circle cx=\"12\" cy=\"11.5\" r=\"8.6\" fill=\"none\" stroke=\"#fff\" stroke-width=\"2.6\"/><path d=\"M10.3 10.600h3.400V22h-3.400z\"/><rect x=\"6.5\" y=\"20\" width=\"11\" height=\"2.4\"/>",
        ["aimed"] = "<circle cx=\"12\" cy=\"12\" r=\"7.8\" fill=\"none\" stroke=\"#fff\" stroke-width=\"2\"/><rect x=\"10.9\" y=\"0.6\" width=\"2.2\" height=\"7.2\"/><rect x=\"10.9\" y=\"16.2\" width=\"2.2\" height=\"7.2\"/><rect x=\"0.6\" y=\"10.9\" width=\"7.2\" height=\"2.2\"/><rect x=\"16.2\" y=\"10.9\" width=\"7.2\" height=\"2.2\"/><circle cx=\"12\" cy=\"12\" r=\"1.9\"/>",
        ["burst"] = "<path d=\"M2.3999999999999995 10.4C2.3999999999999995 6.6 3.3999999999999995 4 4.6 2c1.2 2 2.2 4.6 2.2 8.400z\"/><rect x=\"2.1999999999999997\" y=\"11.6\" width=\"4.8\" height=\"7.8\"/><rect x=\"1.7999999999999998\" y=\"20.4\" width=\"5.6\" height=\"1.8\"/><path d=\"M9.8 10.4C9.8 6.6 10.8 4 12 2c1.2 2 2.2 4.6 2.2 8.400z\"/><rect x=\"9.6\" y=\"11.6\" width=\"4.8\" height=\"7.8\"/><rect x=\"9.2\" y=\"20.4\" width=\"5.6\" height=\"1.8\"/><path d=\"M17.2 10.4C17.2 6.6 18.2 4 19.4 2c1.2 2 2.2 4.6 2.2 8.400z\"/><rect x=\"17\" y=\"11.6\" width=\"4.8\" height=\"7.8\"/><rect x=\"16.599999999999998\" y=\"20.4\" width=\"5.6\" height=\"1.8\"/>",
        ["overwatch"] = "<path fill=\"none\" stroke=\"#fff\" stroke-width=\"2.6\" d=\"M12 20 4.7 6.400M12 20 19.3 6.4\"/><path d=\"M2.3 1.2 9 5.5 2.7 8.900zM21.7 1.2 15 5.500l6.3 3.400z\"/><circle cx=\"12\" cy=\"19.6\" r=\"3.4\"/><path fill=\"none\" stroke=\"#fff\" stroke-width=\"2\" d=\"M8.6 9.700a8 8 0 0 1 6.8 0\"/>",
        ["ambush"] = "<path d=\"M4.5 9.800a4.7 4.7 0 0 1 9.4 0v3.700H4.500z\"/><rect x=\"12\" y=\"9.9\" width=\"11.5\" height=\"1.9\"/><path fill-rule=\"evenodd\" d=\"M.8 14.500h22.400V22.500H.8zM11.2 14.500v3.200h1.600v-3.200zM.8 17.700v1.300h22.400v-1.300zM5.8 19v3.500h1.600V19zM16.6 19v3.500h1.600V19z\"/>",
        ["crouch"] = "<path d=\"M7.8 5.400a3.6 3.6 0 0 1 7.2 0h1v1.200h-1.400a3.1 3.1 0 0 1-6.2 0h-.6z\"/><path d=\"M7.6 10h6.600l1 4.200H18v7.200h2v1.800h-5v-6H9.800l-3.2 6H2.200v-2.300h3z\"/><rect x=\"11\" y=\"10.6\" width=\"12\" height=\"1.8\"/>",
        // How he goes: bare figures without a weapon, not to be taken for the order to get down or up.
        ["creep"] = "<circle cx=\"17\" cy=\"8\" r=\"2.7\"/><path d=\"M13.6 11.500L7.600 13.300M7.600 13.300L12 17.300L10.800 21.800M7.600 13.300L6 18L2.600 21M13.400 12L14.800 16.200L18.400 16.800\" fill=\"none\" stroke=\"#fff\" stroke-width=\"2.7\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>",
        ["lock"] = "<path d=\"M7 11V7.500a5 5 0 0 1 10 0V11\" fill=\"none\" stroke=\"#fff\" stroke-width=\"2.6\"/><rect x=\"4.5\" y=\"10.5\" width=\"15\" height=\"11\"/>",
        ["walk"] = "<circle cx=\"12.5\" cy=\"3.8\" r=\"2.7\"/><path d=\"M12 8.400L11.500 14.200M11.500 14.200L8 21.800M11.500 14.200L14.600 17.400L15.800 21.800M12 8.800L8.400 12.800M12 8.800L16.200 12.400\" fill=\"none\" stroke=\"#fff\" stroke-width=\"2.7\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>",
        ["run"] = "<circle cx=\"16\" cy=\"3.8\" r=\"2.7\"/><path d=\"M13.600 8L10.600 14M10.600 14L15.200 16.600L13.600 21.800M10.600 14L7.800 18.600L3 18.600M13.600 8.200L17 12L20.600 10.600M13 8.200L8.400 8.200L6.600 11.800\" fill=\"none\" stroke=\"#fff\" stroke-width=\"2.7\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>",
        ["stand"] = "<path d=\"M7.3 3.900a3.3 3.3 0 0 1 6.6 0h1V5h-1.300a2.9 2.9 0 0 1-5.7 0h-.6z\"/><path d=\"M7 8.200h6.400l.9 4.3-.7 2.100L16.3 23h-3.100l-2.4-6.600L8.2 23H5l2.5-8.400z\"/><rect x=\"10.5\" y=\"8.8\" width=\"12.5\" height=\"1.8\"/><path d=\"M10.2 10.500h6.500v2h-6.500z\"/>",
        ["reload"] = "<path fill-rule=\"evenodd\" d=\"M8.8 8.200h6.900c.1 4.7 1.2 8.9 3.2 13.100l-6.5 2C10.1 18.5 8.9 13.5 8.8 8.200zM11.2 11.200l.2 1.700h3.700l-.2-1.700zM12 15.300l.5 1.7 3.6-.4-.4-1.700z\"/><path d=\"M4.3 2 8.2 7H5.900v9.500H2.700V7H.4z\"/><rect x=\"8.8\" y=\"4.6\" width=\"7\" height=\"1.9\"/>",
        ["cool"] = "<path fill=\"none\" stroke=\"#fff\" stroke-width=\"2.2\" d=\"M12 1.500v21M2.9 6.750l18.2 10.500M21.1 6.75 2.9 17.250M8.8 3.4 12 6.600l3.2-3.200M8.8 20.600l3.2-3.2 3.2 3.2\"/>",
        ["grenade"] = "<path fill-rule=\"evenodd\" d=\"M7.9 9.600h6.200c2.4 1.3 3.7 3.6 3.7 6.3 0 4-2.9 7.1-6.8 7.100s-6.8-3.1-6.8-7.100c0-2.7 1.3-5 3.7-6.300zM4.2 14.200v1.400h13.600v-1.400zM4.5 18v1.400h13V18z\"/><path d=\"M8.7 8.400V3h7.500l4.8 8.2-2 1.2-3.9-6.400h-1.300v2.400z\"/><circle cx=\"4.9\" cy=\"5.7\" r=\"2.6\" fill=\"none\" stroke=\"#fff\" stroke-width=\"1.6\"/>",
        ["smoke"] = "<path fill-rule=\"evenodd\" d=\"M2.5 12.200h8V23h-8zM2.5 15v1.500h8V15z\"/><rect x=\"4.3\" y=\"9.4\" width=\"4.4\" height=\"1.8\"/><circle cx=\"10.2\" cy=\"6.6\" r=\"2.7\"/><circle cx=\"14.6\" cy=\"4.9\" r=\"3.9\"/><circle cx=\"19.4\" cy=\"7.4\" r=\"3.7\"/><circle cx=\"15.6\" cy=\"9.3\" r=\"3.3\"/>",
        ["use"] = "<path fill-rule=\"evenodd\" d=\"M5 1.500h14v21H5zM9.6 5v14h4.800V5z\"/><rect x=\"10.7\" y=\"6.1\" width=\"2.6\" height=\"5.4\"/>",
        // A frame in four, and one pane of it gone.
        ["window"] = "<path fill-rule=\"evenodd\" d=\"M2 2h20v20H2zM4.500 4.500v6.300h6.300V4.500zM13.200 13.200v6.300h6.300v-6.300zM4.500 13.200v6.300h6.300v-6.300zM13.200 4.500v6.300l2.600-2.900 1.200 1.500 2.500-4.900z\"/>",
        ["door"] = "<path d=\"M3 22.500V1.500h14.500V4H5.700v18.500z\"/><path fill-rule=\"evenodd\" d=\"M8 6l12.5-2.400v19.800L8 21.200zM16.4 12.200v3h2v-3z\"/>",
        ["core"] = "<path fill-rule=\"evenodd\" d=\"M3 6.500h18v15H3zM6 10v2h7v-2zM6 14v2h7v-2zM16.5 11.300a2.2 2.2 0 1 0 .1 0z\"/><path d=\"M7.5 5.300V2h9v3.300h-2.400v-1H9.900v1z\"/>",
        ["medical"] = "<path fill-rule=\"evenodd\" d=\"M4 2h16a2 2 0 0 1 2 2v16a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2zM9.7 5.500v4.200H5.500v4.600h4.200v4.200h4.600v-4.200h4.200V9.700h-4.200V5.500z\"/>",
        ["turn"] = "<path fill=\"none\" stroke=\"#fff\" stroke-width=\"3\" d=\"M18.9 14.200A7.3 7.3 0 1 1 13 5.2\"/><path d=\"M12.3.8 19 5.300l-6.7 4.500z\"/>",
        ["hide"] = "<path d=\"M7.3 9.800a4.7 4.7 0 0 1 9.4 0v3.700H7.300z\"/><path fill-rule=\"evenodd\" d=\"M.8 14.500h22.400V22.500H.8zM11.2 14.500v3.200h1.600v-3.200zM.8 17.700v1.300h22.400v-1.300zM5.8 19v3.500h1.600V19zM16.6 19v3.500h1.600V19z\"/>",
        ["radio"] = "<rect x=\"5.4\" y=\"0.8\" width=\"2.2\" height=\"7\"/><path fill-rule=\"evenodd\" d=\"M4 8.600h10.500V23H4zM6.2 11v1.500h6.100V11zM6.2 14v1.500h6.100V14z\"/><path fill=\"none\" stroke=\"#fff\" stroke-width=\"2\" d=\"M16.2 5.600a5.2 5.2 0 0 1 0 6.600M19.2 2.800a9.5 9.5 0 0 1 0 12.2\"/>",
        ["shout"] = "<path d=\"M1.5 9h4.800L14.5 4v15.500l-8.2-5H1.500z\"/><path d=\"M5 16h3.200l1.6 6H6.600z\"/><path fill=\"none\" stroke=\"#fff\" stroke-width=\"2\" d=\"M17 8.300a5 5 0 0 1 0 6.900M19.9 5.300a9.3 9.3 0 0 1 0 12.9\"/>",
        ["hold"] = "<path fill-rule=\"evenodd\" d=\"M7.6 1.500h8.800l6.1 6.100v8.800l-6.1 6.100H7.600l-6.1-6.100V7.600zM8.2 7v10h2.700V7zM13.1 7v10h2.700V7z\"/>",
        ["knife"] = "<path d=\"M22.8 1.2C17 3 11.2 7.600 7.900 12.100l4 4C16.4 12.8 21 7 22.8 1.200z\"/><path d=\"M4.700 10.500l1.700-1.700 8.800 8.800-1.700 1.700z\"/><path d=\"M5.100 14.300l4.600 4.600-4.300 4.300-4.600-4.600z\"/>",
        ["pistol"] = "<rect x=\"13.2\" y=\"5.6\" width=\"10.300\" height=\"4.2\"/><rect x=\"1\" y=\"4.6\" width=\"11\" height=\"5.6\"/><path d=\"M1.900 11.200h5.900l-1.500 9.800H.7z\"/><path fill=\"none\" stroke=\"#fff\" stroke-width=\"1.7\" d=\"M8.500 11.600h3.800v1.500c0 1.900-1.100 2.900-2.900 2.900H7.600\"/>",
        ["gas"] = "<path fill-rule=\"evenodd\" d=\"M1.800 10.400h8.400V23H1.800zM1.800 13.300v1.600h8.400v-1.600zM1.800 18.500v1.600h8.400v-1.600z\"/><path d=\"M3.700 6.800h4.600v2.500H3.700z\"/><path fill=\"none\" stroke=\"#fff\" stroke-width=\"2.2\" d=\"M8.900 4.600c1.900-2.500 3.700-2.500 5.600-.6s3.900 1.900 7.900-1.100M12.600 11c1.500-1.700 2.900-1.700 4.300-.4s2.900 1.300 5.900-.8M12.600 17.400c1.500-1.700 2.900-1.700 4.300-.4s2.900 1.300 5.900-.8\"/>",
        ["tick"] = "<path fill=\"none\" stroke=\"#fff\" stroke-width=\"2.8\" d=\"M3.500 13l5.600 5.600L20.500 6.200\"/>",
        ["melee"] = "<path d=\"M22.5 1.5 10.3 17.300l-3.5-3.500C11 8.6 16.5 4 22.5 1.500z\"/><path d=\"M5.6 14.600l3.8 3.8-4.7 4.5-3.7-3.700z\"/>",
        ["leave"] = "<path d=\"M2 2h10.500v3H5.200v14h7.300v3H2z\"/><path d=\"M8.5 10.300h7V6L23 12l-7.5 6v-4.300h-7z\"/>",

        // ---- What an enemy knows, and how news of him came
        ["eye"] = "<path fill=\"none\" stroke=\"#fff\" stroke-width=\"2.2\" d=\"M2 12s3.8-6.2 10-6.200S22 12 22 12s-3.8 6.2-10 6.200S2 12 2 12z\"/><circle cx=\"12\" cy=\"12\" r=\"3.1\"/>",
        ["eye-lock"] = "<path fill-rule=\"evenodd\" d=\"M12 4.300C4.8 4.3.6 12 .6 12s4.2 7.7 11.4 7.700S23.4 12 23.4 12 19.2 4.3 12 4.300zM12 7.500a4.5 4.5 0 1 1-.1 0z\"/><circle cx=\"12\" cy=\"12\" r=\"2.4\"/>",
        ["eye-closed"] = "<path fill=\"none\" stroke=\"#fff\" stroke-width=\"2.6\" d=\"M2 9c2.2 3.3 5.7 5.5 10 5.500S19.8 12.3 22 9\"/><path fill=\"none\" stroke=\"#fff\" stroke-width=\"2.4\" d=\"M12 14.500v4.700M6.3 13.200l-2.2 3.900M17.7 13.200l2.2 3.9\"/>",
        ["question"] = "<path fill=\"none\" stroke=\"#fff\" stroke-width=\"3.4\" d=\"M7 8.200C7 5.3 9.2 3.6 12 3.600s5 1.7 5 4.500c0 3.6-4.9 3.8-4.9 7.7\"/><circle cx=\"12.1\" cy=\"20\" r=\"2.1\"/>",
        ["exclaim"] = "<path d=\"M9.7 1.800h4.600L13.5 15h-3z\"/><circle cx=\"12\" cy=\"19.8\" r=\"2.4\"/>",
        ["search"] = "<path d=\"M2 10.5 4.8 4h4.900l.8 3h3l.8-3h4.900L22 10.500V20h-8.300v-6h-3.400v6H2z\"/>",
        ["ear"] = "<path fill=\"none\" stroke=\"#fff\" stroke-width=\"2.6\" d=\"M5.8 9.600a6.3 6.3 0 0 1 12.6-.2c0 4.3-3.9 4.9-4.3 8.7-.3 2.8-2.2 3.9-4 3.6-1.5-.2-2.5-1.2-2.8-2.5\"/><path fill=\"none\" stroke=\"#fff\" stroke-width=\"2.2\" d=\"M9.3 10a2.9 2.9 0 0 1 5.7.1c0 2-2 2.2-2.5 4.2\"/>",
        ["flash"] = "<path d=\"M12 .8 13.9 7.4 19.9 4.1 16.6 10.1 23.2 12l-6.6 1.9 3.3 6-6-3.300L12 23.200l-1.9-6.6-6 3.3 3.3-6L.8 12l6.6-1.9-3.3-6 6 3.300z\"/>",
        ["hostile"] = "<path d=\"M12 4.4 19.6 12 12 19.6 4.4 12z\"/>",
        ["round"] = "<path d=\"M8.200 9.500C8.200 5.600 9.800 2.800 12 .8c2.200 2 3.800 4.800 3.800 8.700z\"/><rect x=\"8.200\" y=\"11\" width=\"7.600\" height=\"9\"/><rect x=\"7.400\" y=\"21.200\" width=\"9.200\" height=\"2.200\"/>",
        ["steps"] = "<path d=\"M8.3 2.200c2.1 0 3.2 2 3 4.700l-.5 4.1-4.2.4C5.6 9.3 5 7.5 5.2 5.700c.2-2 1.5-3.5 3.1-3.500zM6.7 12.900l4-.4c.3 2.2-.4 3.7-1.8 3.8-1.3.1-2.2-1.3-2.2-3.400zM15.7 7.800c1.6 0 2.9 1.5 3.1 3.5.2 1.8-.4 3.6-1.4 5.700l-4.2-.4-.5-4.100c-.2-2.7.9-4.7 3-4.700zM13.3 18.100l4 .4c0 2.1-.9 3.5-2.2 3.4-1.4-.1-2.1-1.6-1.8-3.800z\"/>",

        // ---- Facts
        ["health"] = "<path d=\"M8.3 2h7.400v6.300H22v7.400h-6.300V22H8.300v-6.300H2V8.300h6.300z\"/>",
        ["kinetic"] = "<path d=\"M5 10.4C5 6.6 6 4 7.2 2c1.2 2 2.2 4.6 2.2 8.400z\"/><rect x=\"4.800000000000001\" y=\"11.6\" width=\"4.8\" height=\"7.8\"/><rect x=\"4.4\" y=\"20.4\" width=\"5.6\" height=\"1.8\"/><path d=\"M14.600000000000001 10.4C14.600000000000001 6.6 15.600000000000001 4 16.8 2c1.2 2 2.2 4.6 2.2 8.400z\"/><rect x=\"14.4\" y=\"11.6\" width=\"4.8\" height=\"7.8\"/><rect x=\"14\" y=\"20.4\" width=\"5.6\" height=\"1.8\"/>",
        ["energy"] = "<path d=\"M14.5 1 4 13.700h6L8.5 23 20 9.700h-6.300z\"/>",
        ["relief"] = "<path fill-rule=\"evenodd\" d=\"M1 6h12.500v10.500h-1.300a3 3 0 0 0-5.8 0H1zM14.8 9h4.700l3.5 4v3.500h-1.400a3 3 0 0 0-5.8 0h-1z\"/><circle cx=\"9.3\" cy=\"17.6\" r=\"2.1\"/><circle cx=\"18.7\" cy=\"17.6\" r=\"2.1\"/>",
        ["warning"] = "<path fill-rule=\"evenodd\" d=\"M12 2 23 21.500H1zM10.7 9v6.500h2.600V9zM10.7 17v2.400h2.600V17z\"/>",
        ["left"] = "<path fill=\"none\" stroke=\"#fff\" stroke-width=\"3\" d=\"M15.5 4.5 8 12l7.5 7.5\"/>",
        ["right"] = "<path fill=\"none\" stroke=\"#fff\" stroke-width=\"3\" d=\"M8.5 4.5 16 12l-7.5 7.5\"/>",

        // ---- Stand-in busts, for a soldier without a portrait
        ["bust-leader"] = "<g " + Solid + "><path opacity=\".34\" d=\"M2 24c0-4 3-5.600 7-6.600h6c4 1 7 2.600 7 6.600z\"/><path opacity=\".55\" d=\"M8.600 14h6.800v4L12 20.500 8.600 18z\"/><path opacity=\".8\" d=\"M7.800 8h8.400v3.600c0 3-1.800 5.400-4.200 5.400s-4.200-2.400-4.200-5.400z\"/><path d=\"M6.600 8.600C6.200 5 8 3.200 11.600 3c3.800-.2 6.400 1 6.800 3.400.1 1-.6 1.700-1.700 2z\"/><path d=\"M16.400 9h1.500v3.400h-1.500zM12.600 13.700l4.500-1v.9l-4.300 1.100z\"/></g>",
        ["bust-scout"] = "<g " + Solid + "><path opacity=\".34\" d=\"M2.500 24c0-4 2.600-5.400 6-7h7c3.400 1.600 6 3 6 7z\"/><path opacity=\".55\" d=\"M5.800 19.500C5.400 9 7 3 12 3s6.600 6 6.200 16.500L12 22z\"/><path opacity=\".85\" d=\"M8.200 9h7.600v3c0 3-1.600 5.200-3.800 5.200S8.200 15 8.200 12z\"/><path d=\"M7.600 8.700h8.800v3h-3.200l-1.200-1-1.200 1H7.600z\"/></g>",
        ["bust-gunner"] = "<g " + Solid + "><path opacity=\".34\" d=\"M.8 24c0-4.600 3-6 7-7h8.400c4 1 7 2.400 7 7z\"/><path opacity=\".6\" d=\"M1.500 19.400 7 16.400l1.400 3.400L3 23zM22.500 19.400 17 16.400l-1.400 3.400L21 23z\"/><path opacity=\".8\" d=\"M7.600 9h8.800v4c0 3-2 5-4.400 5s-4.400-2-4.400-5z\"/><path d=\"M6 10.400C5.600 5.200 8 2.600 12 2.600s6.400 2.600 6 7.800h-2.200l-.6-1.600H8.800l-.6 1.600z\"/><path d=\"M9.400 14.400h5.200V17L12 18.400 9.400 17z\"/></g>",
        ["bust-marksman"] = "<g " + Solid + "><path opacity=\".34\" d=\"M2 24c0-4 3-5.600 7-6.600h6c4 1 7 2.600 7 6.600z\"/><path opacity=\".55\" d=\"M8.600 14h6.800v4L12 20 8.600 18z\"/><path opacity=\".8\" d=\"M7.900 8.400h8.200v3.200c0 3-1.800 5.400-4.100 5.400s-4.100-2.400-4.100-5.400z\"/><path d=\"M7 8.400C7 5 9 3.400 12 3.400S17 5 17 8.400zM3.800 8.200h9v1.400h-9z\"/><circle cx=\"14.200\" cy=\"10.800\" r=\"1.900\"/><path d=\"M16 10.200h2v1.200h-2z\"/></g>",
        ["bust-theirs"] = "<g " + Solid + "><path opacity=\".32\" d=\"M1.500 24c0-4.400 3-6 7-7h7c4 1 7 2.600 7 7z\"/><path opacity=\".62\" d=\"M6.400 10.400C6.200 5.400 8.400 2.800 12 2.800s5.800 2.600 5.600 7.600l-.4 4-2.700 4h-5l-2.700-4z\"/><path d=\"M7.200 9.400 12 10.800l4.800-1.400-.4 3L12 13.800l-4.400-1.400z\"/><path opacity=\".9\" d=\"M10.400 15.400h3.200v2h-3.200z\"/></g>",
        ["bust-shape"] = "<path opacity=\".7\" stroke-dasharray=\"2 1.700\" stroke-linecap=\"butt\" stroke-width=\"1.100\" d=\"M2 23.500c0-4 3-5.600 6.600-6.600L8 13.500C6.800 7 8.500 3.200 12 3.200S17.200 7 16 13.500l-.6 3.400c3.600 1 6.600 2.600 6.600 6.600\"/>",
    };
}
