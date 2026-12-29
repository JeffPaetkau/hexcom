using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Hexcom.Rules.Tests;

/// <summary>Several people build on one computer: tests give way to whatever is being worked on, and long batches to everything.</summary>
internal static class GivesWay
{
    [ModuleInitializer]
    internal static void ToWork() => Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal;

    public static void ToEverything() => Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.Idle;
}
