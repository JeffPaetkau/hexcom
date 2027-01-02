using System;
using System.Collections.Concurrent;
using System.Diagnostics.Tracing;
using System.IO;
using System.Linq;

namespace Hexcom.Game;

public static partial class Stalls
{
    private static Compiler? _compiler;

    /// <summary>With <c>--compiled FILE</c>: by name everything the runtime compiled on the main thread, with the second it was called for, so that what nobody compiled beforehand can be found.</summary>
    public static void TellCompiled(string file) => _compiler ??= new Compiler(file);

    private sealed class Compiler : EventListener
    {
        private readonly string _file;
        private readonly DateTime _began = System.Diagnostics.Process.GetCurrentProcess().StartTime.ToUniversalTime();
        private readonly ConcurrentQueue<string> _lines = new();
        private readonly System.Threading.Timer _pen;
        private long _main = -1;

        public Compiler(string file)
        {
            _file = file;
            File.WriteAllText(file, "");
            _pen = new(_ => Write(), null, 1000, 1000);
            // The first thing compiled from here on the main thread says which one that is.
            foreach (var source in EventSource.GetSources().Where(s => s.Name == "Microsoft-Windows-DotNETRuntime")) EnableEvents(source, EventLevel.Verbose, (EventKeywords)0x10);
            _main = CurrentThread();
        }

        [System.Runtime.InteropServices.DllImport("kernel32")] private static extern uint GetCurrentThreadId();

        private static long CurrentThread() => OperatingSystem.IsWindows() ? GetCurrentThreadId() : -1;

        private void Write()
        {
            lock (_lines) { var all = new System.Text.StringBuilder(); while (_lines.TryDequeue(out var l)) all.AppendLine(l); if (all.Length > 0) File.AppendAllText(_file, all.ToString()); }
        }

        protected override void OnEventWritten(EventWrittenEventArgs e)
        {
            if (e.EventName?.StartsWith("MethodLoadVerbose") != true || e.Payload is not { Count: > 8 } p || e.OSThreadId != _main) return;
            _lines.Enqueue($"{(e.TimeStamp - _began).TotalSeconds:0.000} {p[6]}.{p[7]} {p[8]}");
        }
    }
}
