using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime;
using Godot;

namespace Hexcom.Game;

/// <summary>
/// For <c>--stalls</c>: a stopwatch round the parts of a frame. Frames that took too long are printed with what was in them, each part without the
/// parts inside it, and with what the runtime did meanwhile: collecting, compiling what is used for the first time, making pipelines.
/// </summary>
public static partial class Stalls
{
    private const double Long = 25;

    private sealed class Sum { public double Ms, Jit; public long Bytes; public int Times; }

    private struct Open { public string Name; public long Since, Bytes; public double Jit, InsideMs, InsideJit; public long InsideBytes; }

    private static readonly Dictionary<string, Sum> Parts = new();
    private static readonly Stack<Open> Now = new();
    private static int _thread = -1;

    public static bool On => _thread >= 0;

    /// <summary>What happened last, for the line that is printed.</summary>
    public static string Doing { get; set; } = "";

    public static void Begin(Node under)
    {
        _thread = System.Environment.CurrentManagedThreadId;
        under.AddChild(new Edge { ProcessPriority = int.MinValue, First = true });
        under.AddChild(new Edge { ProcessPriority = int.MaxValue });
    }

    /// <summary>Times what follows, until it is disposed of.</summary>
    public static Part Of(string name)
    {
        if (_thread != System.Environment.CurrentManagedThreadId) return default;
        Now.Push(new Open { Name = name, Since = System.Diagnostics.Stopwatch.GetTimestamp(), Bytes = GC.GetAllocatedBytesForCurrentThread(), Jit = Compiled() });
        return new Part(true);
    }

    private static readonly object Lines = new();
    private static ulong _told;

    /// <summary>For the way in: how long after the start of the program something was done, from any thread.</summary>
    public static void Note(string what)
    {
        if (!On) return;
        lock (Lines)
        {
            var now = Time.GetTicksMsec();
            GD.Print($"load {now / 1000.0,6:0.00} s  +{now - _told,5} ms  {(System.Environment.CurrentManagedThreadId == _thread ? "main " : "other")} {what}");
            _told = now;
        }
    }

    private static double Compiled() => JitInfo.GetCompilationTime(true).TotalMilliseconds;

    private static double Since(long then) => (System.Diagnostics.Stopwatch.GetTimestamp() - then) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

    public readonly struct Part : IDisposable
    {
        private readonly bool _open;

        internal Part(bool open) => _open = open;

        public void Dispose()
        {
            if (!_open || Now.Count == 0) return;
            var it = Now.Pop();
            double ms = Since(it.Since), jit = Compiled() - it.Jit;
            var bytes = GC.GetAllocatedBytesForCurrentThread() - it.Bytes;
            if (!Parts.TryGetValue(it.Name, out var sum)) Parts[it.Name] = sum = new Sum();
            sum.Ms += ms - it.InsideMs;
            sum.Jit += jit - it.InsideJit;
            sum.Bytes += bytes - it.InsideBytes;
            sum.Times++;
            if (Now.Count == 0) return;
            var outer = Now.Pop();
            outer.InsideMs += ms;
            outer.InsideJit += jit;
            outer.InsideBytes += bytes;
            Now.Push(outer);
        }
    }

    // ---- frame by frame ----

    private sealed partial class Edge : Node
    {
        public bool First { get; init; }

        private static long _began, _scripts, _bytes;
        private static double _scriptMs, _jit, _paused, _pipelines;
        /// <summary>Where a frame goes outside the scripts: till the drawing begins, the drawing with handing the picture over, and after that. And how long all threads together worked.</summary>
        private static long _pre, _post, _signal;
        private static bool _listens;
        private static double _busy;

        private static int _all, _over25, _over33, _over50;
        private static double _worst;
        private static readonly int[] Collected = new int[3];

        public override void _Process(double delta)
        {
            if (!First) { _scriptMs = Since(_scripts); return; }
            if (!_listens)
            {
                _listens = true;
                RenderingServer.FramePreDraw += () => _pre = System.Diagnostics.Stopwatch.GetTimestamp();
                GetTree().ProcessFrame += () => _signal = System.Diagnostics.Stopwatch.GetTimestamp();
                RenderingServer.FramePostDraw += () => _post = System.Diagnostics.Stopwatch.GetTimestamp();
            }
            if (_began != 0) Look();
            _busy = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds;
            Parts.Clear();
            _began = _scripts = System.Diagnostics.Stopwatch.GetTimestamp();
            _bytes = GC.GetAllocatedBytesForCurrentThread();
            _jit = Compiled();
            _paused = GC.GetTotalPauseDuration().TotalMilliseconds;
            _pipelines = Pipelines();
            for (var i = 0; i < 3; i++) Collected[i] = GC.CollectionCount(i);
        }

        /// <summary>What the card, and handing it its work, took of the last frame it has told of: a frame or two ago.</summary>
        private static (double Gpu, double Cpu) Card
        {
            get
            {
                var all = ((SceneTree)Engine.GetMainLoop()).Root.GetViewportRid();
                return (RenderingServer.ViewportGetMeasuredRenderTimeGpu(all), RenderingServer.ViewportGetMeasuredRenderTimeCpu(all));
            }
        }

        private static double Pipelines() => Performance.GetMonitor(Performance.Monitor.PipelineCompilationsSurface) + Performance.GetMonitor(Performance.Monitor.PipelineCompilationsDraw)
            + Performance.GetMonitor(Performance.Monitor.PipelineCompilationsMesh)
            + Performance.GetMonitor(Performance.Monitor.PipelineCompilationsCanvas) + Performance.GetMonitor(Performance.Monitor.PipelineCompilationsSpecialization);

        private static void Look()
        {
            var ms = Since(_began);
            // A player thinks between frames, a bot within one.
            var bot = Parts.Where(p => p.Key.StartsWith("bot")).Sum(p => p.Value.Ms);
            var human = ms - bot;
            _all++;
            if (human > Long) _over25++;
            if (human > 33.4) _over33++;
            if (human > 50) _over50++;
            _worst = Math.Max(_worst, human);
            if (human <= Long) return;
            var parts = Parts.Where(p => p.Value.Ms > 1).OrderByDescending(p => p.Value.Ms)
                .Select(p => $"{p.Key} {p.Value.Ms:0}{(p.Value.Times > 1 ? $" in {p.Value.Times}" : "")}{(p.Value.Jit > 1 ? $" (compiling {p.Value.Jit:0})" : "")}{(p.Value.Bytes > 1 << 20 ? $" ({p.Value.Bytes >> 20} MB)" : "")}");
            Diary.Write($"stall {human:0} ms{(bot > 1 ? $" and the bot {bot:0}" : "")} at {Time.GetTicksMsec() / 1000.0:0.0} s, {Doing}: {string.Join(", ", parts)}; scripts {_scriptMs:0}, the rest {ms - _scriptMs:0} (before drawing {ms - _scriptMs - Since(_pre):0}, drawing {Since(_pre) - Since(_post):0}, engine and window after it {Since(_post) - Since(_signal):0}, whoever waited for a frame {Since(_signal):0}; all threads worked {System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds - _busy:0}); "
                + $"compiling {Compiled() - _jit:0}, collector {GC.GetTotalPauseDuration().TotalMilliseconds - _paused:0} ({string.Join("/", Enumerable.Range(0, 3).Select(i => GC.CollectionCount(i) - Collected[i]))}), "
                + $"{(GC.GetAllocatedBytesForCurrentThread() - _bytes) / 1048576.0:0.0} MB, pipelines {Pipelines() - _pipelines:0}; gpu {Card.Gpu:0.0}, drawing {Card.Cpu:0.0}");
        }

        public override void _ExitTree()
        {
            if (First) Diary.Write($"stalls: {_all} frames without the bot's thinking; over 25 ms {_over25}, over 33 ms {_over33}, over 50 ms {_over50}, the longest {_worst:0} ms");
        }
    }
}
