using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>
/// The clothes as they are worn: gloves hung on the fingers, and where a rifle's butt lies in them. Working that out takes half a second an outfit, so what a
/// player's own raid has worked out is kept in the user's folder, and good for as long as neither the clothes nor this program change.
/// </summary>
internal static class Fitting
{
    private const string Store = "user://worn/";

    /// <summary>So many makings of an outfit are kept: this one, and one of another copy of the game.</summary>
    private const int Most = 2;

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Mesh> Men = new();
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> Unkept = new();

    /// <summary>Whether what is worked out now is worth keeping: a builder's hundred test runs are not.</summary>
    public static bool Keeps { get; set; }

    /// <summary>The man in this outfit with his gloves on, or null if there is none.</summary>
    public static Mesh? Man(string outfit, string source)
    {
        if (Men.TryGetValue(outfit, out Mesh? known)) return known;
        if (!ResourceLoader.Exists(source)) return null;
        string file = Store + outfit + "-" + Mark(source);
        if (Find(file) is { } found)
        {
            Fit.Known(outfit, found.Pockets);
            return Men[outfit] = found.Man;
        }

        Mesh made = Hands.Hang(GD.Load<Mesh>(source));
        Unkept[outfit] = file;
        return Men[outfit] = made;
    }

    /// <summary>Put away what has been worked out since the last time. On any thread, when there is time for the disk.</summary>
    public static void Keep()
    {
        if (!Keeps) return;
        foreach ((string outfit, string file) in Unkept.ToArray())
        {
            if (!Unkept.TryRemove(outfit, out _) || Fit.KnownOf(outfit) is not { } pockets) continue;
            DirAccess.MakeDirRecursiveAbsolute(Store);
            // The measurements last: without them the rest is not looked at, so a half written one does no harm.
            if (ResourceSaver.Save(Men[outfit], file + ".res") != Error.Ok) continue;
            using (var says = FileAccess.Open(file + ".txt", FileAccess.ModeFlags.Write))
                says?.StoreString(string.Join(' ', pockets.SelectMany(p => new[] { p.X, p.Y, p.Z }).Select(n => n.ToString("R", CultureInfo.InvariantCulture))));
            foreach (string old in DirAccess.GetFilesAt(Store).Where(f => f.StartsWith(outfit + "-", StringComparison.Ordinal) && f.EndsWith(".txt", StringComparison.Ordinal))
                         .OrderByDescending(f => FileAccess.GetModifiedTime(Store + f)).Skip(Most))
            {
                DirAccess.RemoveAbsolute(Store + old);
                DirAccess.RemoveAbsolute(Store + old[..^4] + ".res");
            }
        }
    }

    private static (Mesh Man, Vector3[] Pockets)? Find(string file)
    {
        if (!FileAccess.FileExists(file + ".txt") || !FileAccess.FileExists(file + ".res")) return null;
        var n = new List<float>();
        foreach (string s in FileAccess.GetFileAsString(file + ".txt").Split(' ', StringSplitOptions.RemoveEmptyEntries))
            if (float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float f)) n.Add(f);
        if (n.Count != Fit.Places * 3 || ResourceLoader.Load(file + ".res") is not ArrayMesh man || man.GetSurfaceCount() == 0) return null;
        return (man, n.Chunk(3).Select(p => new Vector3(p[0], p[1], p[2])).ToArray());
    }

    /// <summary>Another making of the clothes or of this program gives another mark.</summary>
    private static string Mark(string source)
    {
        static string Of(string path)
        {
            using var file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
            return $"{path} {file?.GetLength()} {FileAccess.GetModifiedTime(path)}";
        }

        return $"{Of(source)} {Of("res://assets/soldiers/hand.json")} {typeof(Fitting).Module.ModuleVersionId}".Md5Text()[..12];
    }
}
