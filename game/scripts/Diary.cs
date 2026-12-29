using System.Collections.Concurrent;
using System.Threading;
using Godot;

namespace Hexcom.Game;

/// <summary>
/// What is written to the log while the game is played. Writing waits for the disk, now and then for a whole second, and whoever does it in the middle of a
/// frame holds the picture up for as long. So one thread writes, in the order it was told, and nobody waits for it.
/// </summary>
public static class Diary
{
    private static readonly BlockingCollection<string> Lines = new();
    private static int _owed;

    static Diary() => new Thread(() =>
    {
        foreach (var line in Lines.GetConsumingEnumerable())
        {
            GD.Print(line);
            Interlocked.Decrement(ref _owed);
        }
    }) { IsBackground = true, Name = "diary" }.Start();

    public static void Write(string line)
    {
        Interlocked.Increment(ref _owed);
        Lines.Add(line);
    }

    /// <summary>Before the game goes: the last lines are the ones somebody asks for. Not for longer than a moment, whatever the disk does.</summary>
    public static void Finish(int most = 2000)
    {
        for (var waited = 0; Volatile.Read(ref _owed) > 0 && waited < most; waited += 5) Thread.Sleep(5);
    }
}
