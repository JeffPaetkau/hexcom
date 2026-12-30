using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Rules;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// For --ride-test: how the picture behind his head travels, frame by frame, while he is walked, tapped along and turned. It wants a screen, or --fixed-fps.
public sealed partial class HandTest
{
    private sealed record Moment(double Took, Vector3 At, float Yaw, float Pitch, float Wide, float Body, Vector3 Feet, Vector3 Stands, (float Behind, float Going, float Clock) Gathers, Vector3 Head, string Lens, int Works, (double Waited, double Worked) Rules, string? Waits);

    private readonly List<Moment> _ride = new();
    private double _tookLast = 1 / 60.0;

    /// <summary>One frame, and where the lens and his body are after it.</summary>
    private async Task Ridden(int id, int frames = 1)
    {
        for (var i = 0; i < frames; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var lens = _camera.Lens;
            var ahead = -lens.GlobalBasis.Z;
            // At this signal everything stands as the frame before left it, and so it is that one's time.
            _ride.Add(new(_tookLast, lens.GlobalPosition, Mathf.RadToDeg(Mathf.Atan2(ahead.X, -ahead.Z)), Mathf.RadToDeg(Mathf.Asin(-ahead.Y)), lens.Fov, _cast.Of(id)!.Bearing, _cast.Of(id)!.Feet, _cast.Of(id)!.Figure.Node.GlobalPosition, _cast.Of(id)!.Figure.Node is Hexcom.Game.Soldiers.Soldier man ? man.Gathers : default, _cast.Of(id)!.Figure.HeadTop, ((_camera.Holder as HeadCamera)?.Stand ?? "") + (_cast.Of(id)!.Figure as SoldierFigure)?.Given() + $" {_playback.LastPlayed} {(_referee.Busy ? "rules at work" : "")} {(_intent.Open ? "open" : "")}", _referee.Works, _referee.Took, _playback.WaitsFor(id)));
            _tookLast = GetProcessDeltaTime();
        }
    }

    /// <summary>What the picture did in all that: its speed while under way, what is felt as a jolt, and what turned, nodded and widened.</summary>
    private (double Least, float Jolt, float Yaw, float Spin) Rode(string what)
    {
        var r = _ride.ToList();
        _ride.Clear();
        if (r.Count < 10) { GD.Print($"ride: {what}: nothing"); return (0, 0, 0, 0); }
        var speed = Enumerable.Range(1, r.Count - 1).Select(i => (r[i].At - r[i - 1].At) with { Y = 0 }).Select((v, i) => v / (float)Math.Max(1e-4, r[i + 1].Took)).ToList();
        var spin = Enumerable.Range(1, r.Count - 1).Select(i => Bearings.Difference(r[i - 1].Yaw, r[i].Yaw) / (float)Math.Max(1e-4, r[i].Took)).ToList();
        // Over three frames, for a single one says more about the clock than about the picture.
        var jolt = Enumerable.Range(3, Math.Max(0, speed.Count - 3)).Select(i => (speed[i] - speed[i - 3]).Length() / (float)(r[i + 1].Took + r[i].Took + r[i - 1].Took)).ToList();
        var whirl = Enumerable.Range(3, Math.Max(0, spin.Count - 3)).Select(i => Math.Abs(spin[i] - spin[i - 3]) / (float)(r[i + 1].Took + r[i].Took + r[i - 1].Took)).ToList();
        // Under way is he from when he has come up to his usual speed until he leaves it: gathering way and slowing down is no unevenness.
        var usual = At(speed.Select(v => v.Length()).Where(v => v > 0.5f).ToList(), 0.5);
        int first = Math.Max(0, speed.FindIndex(v => v.Length() >= 0.95f * usual)), last = Math.Max(first, speed.FindLastIndex(v => v.Length() >= 0.95f * usual));
        var under = speed.Skip(first).Take(last - first + 1).Select(v => v.Length()).ToList();
        var mean = under.Average();
        var least = under.Min() / mean;
        var yaw = r.Max(m => Math.Abs(Bearings.Difference(r[0].Yaw, m.Yaw)));
        GD.Print($"ride: {what}: {r.Count} frames of {1000 * r.Average(m => m.Took):0.0} ms, longest {1000 * r.Max(m => m.Took):0}; {mean:0.00} m/s under way, least {100 * least:0} % of it, {under.Count(v => v < 0.6 * mean)} frames under 60 %; "
            + $"jolt 95% {At(jolt, 0.95):0} most {At(jolt, 1):0} m/s2; turned {yaw:0.0} deg, fastest {spin.Max(Math.Abs):0} deg/s, whirl 95% {At(whirl, 0.95):0} most {At(whirl, 1):0} deg/s2; nod {r.Max(m => m.Pitch) - r.Min(m => m.Pitch):0.0}, wider {r.Max(m => m.Wide) - r.Min(m => m.Wide):0.0}");
        if (what.StartsWith("held W")) Halts(r, usual);
        float Fast(Func<Moment, Vector3> of, int i) => ((of(r[i]) - of(r[i - 1])) with { Y = 0 }).Length() / (float)Math.Max(1e-4, r[i].Took);
        // The same of his body by itself, without what the lens adds or takes.
        var body = Enumerable.Range(first + 1, last - first + 1).Select(i => Fast(m => m.Stands, i)).ToList();
        GD.Print($"ride:   his body: {body.Average():0.00} m/s, least {100 * body.Min() / body.Average():0} %, most {100 * body.Max() / body.Average():0} %; the picture at most {100 * under.Max() / mean:0} %");
        if (OS.GetCmdlineUserArgs().Contains("--frames"))
            for (var i = 1; i < r.Count; i++) GD.Print($"ride:   {i}: feet {Fast(m => m.Feet, i):0.00}, clock {r[i].Gathers.Clock:0.00}, body {Fast(m => m.Stands, i):0.00}, going {r[i].Gathers.Going:0.00}, behind {r[i].Gathers.Behind:0.00}, lens {speed[i - 1].Length():0.00}, spin {spin[i - 1]:0}; head {Off(r[i].Head - r[i].Stands, r[i].Yaw)}, lens {Off(r[i].At - r[i].Stands, r[i].Yaw)}; {r[i].Lens}");

        static string Off(Vector3 v, float yaw) { var (s, c) = (Mathf.Sin(Mathf.DegToRad(yaw)), Mathf.Cos(Mathf.DegToRad(yaw))); return $"{v.X * s - v.Z * c:0.00} on {v.X * c + v.Z * s:0.00} right"; }
        return (least, At(jolt, 1), yaw, spin.Max(Math.Abs));

        static float At(List<float> of, double share) => of.Count == 0 ? 0 : of.OrderBy(x => x).ElementAt((int)((of.Count - 1) * share));
    }

    /// <summary>The way with the most room so many degrees off the hexes' own directions.</summary>
    private (float Bearing, int Steps) Roomy(Soldier me, float off)
    {
        var free = _referee.View.Reach(me, _intent.Pace).All.Where(x => x.Cost <= me.Ap - 14).Select(x => x.Hex).ToHashSet();
        var from = me.Hex.Centre;
        return Enumerable.Range(0, 6).SelectMany(i => new[] { i * 60 + off, i * 60 - off }).Distinct().Select(b =>
        {
            var n = 0;
            for (var d = 1f; d < 14f; d += 0.5f)
            {
                var hex = Hex.At(from.X + d * Mathf.Sin(Mathf.DegToRad(b)), from.Z - d * Mathf.Cos(Mathf.DegToRad(b)));
                if (hex != me.Hex && !free.Contains(hex)) break;
                n = me.Hex.DistanceTo(hex);
            }
            return (Mathf.PosMod(b, 360f), n);
        }).MaxBy(x => x.n);
    }

    /// <summary>Saving a picture takes longer than a frame: either it is measured or it is looked at.</summary>
    private static bool Filmed => OS.GetCmdlineUserArgs().Contains("--ride-film");

    /// <summary>Every frame of the straight ways, and of it only the piece round his head, as it is on the screen: whether cloth shimmers shows in no single picture. With --fixed-fps 60, or he is steps further by the next.</summary>
    private static bool Every => OS.GetCmdlineUserArgs().Contains("--ride-every");

    private void Cut(int id, string name)
    {
        var image = GetViewport().GetTexture().GetImage();
        var (w, h) = (image.GetWidth(), image.GetHeight());
        var side = h / 2;
        var at = _camera.Lens.UnprojectPosition(_cast.Of(id)!.Figure.HeadTop) * (w / GetViewport().GetVisibleRect().Size.X);
        image.GetRegion(new(Math.Clamp((int)at.X - side / 2, 0, w - side), Math.Clamp((int)at.Y - side / 5, 0, h - side), side, side)).SaveJpg(System.IO.Path.Combine(_folder, name + ".jpg"), 0.97f);
    }

    private async Task Next()
    {
        if (_intent.Offer is null && _intent.Open) await Press(Key.Backspace);
        await Told();
        await Frames(60);
    }

    private async Task Ride()
    {
        await Frames(60);
        foreach (var off in OS.GetCmdlineUserArgs().Contains("--angles") ? new[] { 5f, 15f, 25f } : new[] { 0f, 15f, 30f })
        {
            var me = _referee.View.Active!;
            var (bearing, room) = Roomy(me, off);
            if (Math.Abs(Bearings.Difference(bearing, (float)me.Facing)) > 1) { _intent.Give(new TurnOrder(bearing)); await Told(); await Frames(30); await Straight(me.Id); }
            await Frames(150);
            var (start, body) = (me.Hex, _cast.Of(me.Id)!);
            _ride.Clear();
            await Ridden(me.Id, 5);
            Button(Key.W, true);
            for (int rest = 0, n = 0; rest < 30 && n < 900 && _intent.Offer is null; n++)
            {
                await Ridden(me.Id);
                if (n % 40 == 20 && Filmed) await Film($"ride-{off:0}-{n / 40}");
                if (Every) Cut(me.Id, $"every-{off:0}-{n:000}");
                rest = _intent.Walking || n < 20 || Engine.GetProcessFrames() - body.MovedOn < 2 ? 0 : rest + 1;
            }
            Button(Key.W, false);
            Vector3 a = _intent.PlaceOf(start), b = _intent.PlaceOf(me.Hex);
            var (least, _, yaw, _) = Rode($"held W at {off:0} off, room {room}, {start.DistanceTo(me.Hex)} hexes, went {Bearings.From(a, b, 0):0} for {bearing:0}, faces {me.Facing:0}; {_intent.StoppedBy}");
            if (start.DistanceTo(me.Hex) > 2)
            {
                // Mostly it is 80 and more; close past another man 71. Far under that he stood still: then the rules took longer over a step than he did.
                Check($"at {off:0} degrees off the picture never falls far under its speed", least >= 0.70, $"{100 * least:0} %");
                Check("and its heading stays", yaw <= 1f, $"{yaw:0.0} degrees");
            }
            await Next();
        }

        var him = _referee.View.Active!;
        var way = Roomy(him, 0f).Bearing;
        if (Math.Abs(Bearings.Difference(way, (float)him.Facing)) > 1) { _intent.Give(new TurnOrder(way)); await Told(); await Frames(30); await Straight(him.Id); }
        await Frames(60);
        _ride.Clear();
        for (var i = 0; i < 4; i++)
        {
            Button(Key.W, true);
            await Ridden(him.Id, 3);
            Button(Key.W, false);
            await Ridden(him.Id, 70);
        }
        Rode("four single taps of W");
        await Next();

        // From the map's way of ordering: several hexes with corners.
        him = _referee.View.Active!;
        var reach = _referee.View.Reach(him, _intent.Pace);
        int Corners(System.Collections.Generic.IReadOnlyList<Hexcom.Rules.Grounds.PathStep> p) => Enumerable.Range(2, Math.Max(0, p.Count - 2)).Count(i => Math.Abs(Bearings.Difference(Bearings.From(_intent.PlaceOf(p[i - 2].Hex), _intent.PlaceOf(p[i - 1].Hex)), Bearings.From(_intent.PlaceOf(p[i - 1].Hex), _intent.PlaceOf(p[i].Hex)))) > 20);
        var paths = reach.All.Where(x => x.Cost <= him.Ap).Select(x => (x.Hex, Path: reach.PathTo(x.Hex))).Where(x => x.Path.Count is 7 or 8 && x.Path.Skip(1).All(s => s.Kind == Hexcom.Rules.Grounds.StepKind.Walk)).OrderByDescending(x => Corners(x.Path)).ToList();
        if (paths.Count > 0)
        {
            _ride.Clear();
            _intent.Give(new MoveOrder(paths[0].Hex, _intent.Pace));
            await Ridden(him.Id, 40);
            for (var n = 0; n < 700 && _playback.Walks(him.Id); n++) await Ridden(him.Id);
            await Ridden(him.Id, 30);
            Rode($"{paths[0].Path.Count - 1} hexes with {Corners(paths[0].Path)} corners, ordered at once");
        }
        await Next();

        him = _referee.View.Active!;
        var (faced, points) = (him.Facing, him.Ap);
        _ride.Clear();
        _intent.ComesRound(1);
        for (var n = 0; n < 400 && Math.Abs(Bearings.Difference((float)faced, (float)him.Facing)) < 89; n++)
        {
            await Ridden(him.Id);
            if (n % 15 == 7 && Filmed) await Film($"turn-{n / 15}");
        }
        _intent.ComesRound(0);
        await Ridden(him.Id, 60);
        Rode($"turning right for a quarter, {faced:0} to {him.Facing:0}, {points - him.Ap} points");
        await Told();
        (faced, points) = (him.Facing, him.Ap);
        _ride.Clear();
        _intent.ComesRound(-1);
        await Ridden(him.Id, 3);
        _intent.ComesRound(0);
        await Ridden(him.Id, 60);
        Rode($"turned left once, {faced:0} to {him.Facing:0}, {points - him.Ap} points");
        await Told();
        (faced, points) = (him.Facing, him.Ap);
        _ride.Clear();
        _intent.ComesRound(1);
        await Ridden(him.Id, 24);
        _intent.ComesRound(0);
        await Ridden(him.Id, 60);
        Rode($"turning left off on the way, {faced:0} to {him.Facing:0}, {points - him.Ap} points");
    }

    /// <summary>Four seconds of getting over something: how the picture goes, and with --frames his feet by the rules, his body, his head and the lens along the way.</summary>
    private async Task Over(int id)
    {
        var him = _cast.Of(id)!;
        var from = him.Figure.Node.GlobalPosition;
        var lines = new List<string>();
        _ride.Clear();
        for (var n = 0; n < 240; n++)
        {
            await Ridden(id);
            if (n == 12) Button(Key.W, false);
            if (Filmed && n % 12 == 6) await Film($"wall-{n / 12:00}");
            float Far(Vector3 p) => new Vector2(p.X - from.X, p.Z - from.Z).Length();
            Vector3 body = him.Figure.Node.GlobalPosition, head = him.Figure.HeadTop, lens = _camera.Lens.GlobalPosition;
            lines.Add($"{n}: feet {Far(him.Feet):0.00} body {Far(body):0.00}/{body.Y - from.Y:0.00} head {Far(head):0.00}/{head.Y - from.Y:0.00} lens {Far(lens):0.00}/{lens.Y - from.Y:0.00} lens-head {lens.DistanceTo(head):0.00}; {(_camera.Holder as HeadCamera)?.Stand}");
        }
        Rode("over it");
        if (OS.GetCmdlineUserArgs().Contains("--frames")) foreach (var line in lines) GD.Print("ride:   " + line);
    }
}
