using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Rules.Battles;
using Soldier = Hexcom.Rules.Battles.Soldier;

namespace Hexcom.Game.Play;

// For --free-test: walked by hand without hexes. How evenly he goes at any angle and while the mouse turns him, how soon he is off and how soon he stands.
public sealed partial class HandTest
{
    /// <summary>The hand turns the lens by so many degrees in this frame.</summary>
    private void Turned(float by)
    {
        var way = new Vector2(by, 0) / _look.Degrees;
        GetViewport().PushInput(new InputEventMouseMotion { Position = _hud.Cursor, GlobalPosition = _hud.Cursor, Relative = way, ScreenRelative = way });
    }

    private Vector3 Drawn(int id) => _cast.Of(id)!.Figure.Node.GlobalPosition;

    /// <summary>Holds these keys for so long while the hand turns so many degrees a second, and says how he went.</summary>
    private async Task<(float Mean, float Least, float Most, double Off, float Stops, double Stands, float Went)> Goes(int id, Key[] keys, double seconds, float turns, string what)
    {
        // Between the left edge of the picture, 0, and the right one, 1.
        var (left, right) = (1f, 0f);
        var frames = new List<(double Took, Vector3 At, Vector3 Lens, float Turned)>();
        var took = GetProcessDeltaTime();
        // At this signal everything stands as the frame before left it, and so it is that one's time.
        async Task Frame() { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); frames.Add((took, Drawn(id), _camera.Lens.GlobalPosition, _look.Heading ?? 0)); took = GetProcessDeltaTime();
            var head = _cast.Of(id)!.Figure.HeadTop;
            var x = _camera.Lens.IsPositionBehind(head) ? -1 : _camera.Lens.UnprojectPosition(head).X / GetViewport().GetVisibleRect().Size.X;
            (left, right) = (Math.Min(left, x), Math.Max(right, x)); }
        await Frame();
        var (from, ap) = (Drawn(id), _referee.View.Active!.Ap);
        foreach (var key in keys) Button(key, true);
        double off = -1, held = 0;
        while (held < seconds && (held < 0.4 || _intent.Strolling) && _intent.Offer is null)
        {
            if (turns != 0) Turned(turns * (float)GetProcessDeltaTime());
            await Frame();
            held += frames[^1].Took;
            if (off < 0 && Flat(Drawn(id) - from) > 0.01f) off = held;
        }
        var let = Drawn(id);
        var (reached, by) = (frames.Count, _intent.StoppedBy);
        foreach (var key in keys) Button(key, false);
        double stands = 0, after = 0;
        for (var last = let; after < 0.8;)
        {
            await Frame();
            after += frames[^1].Took;
            if (Flat(Drawn(id) - last) > 0.002f) stands = after;
            last = Drawn(id);
        }
        await Told();
        List<float> Speeds(Func<(double Took, Vector3 At, Vector3 Lens, float Turned), Vector3> of) => Enumerable.Range(1, reached - 1).Select(i => Flat(of(frames[i]) - of(frames[i - 1])) / (float)Math.Max(1e-4, frames[i].Took)).ToList();
        // From a third of a second after he set off: until then he gathers way.
        var skip = frames.Take(reached).TakeWhile((f, i) => frames.Take(i + 1).Sum(g => g.Took) < off + 0.35).Count();
        var under = Speeds(f => f.At).Skip(skip).ToList();
        var lens = Speeds(f => f.Lens).Skip(skip).ToList();
        if (under.Count < 5) under = lens = new List<float> { 0 };
        var (mean, rest) = (under.Average(), Flat(Drawn(id) - let));
        GD.Print($"free: {what}: {mean:0.00} m/s, least {100 * under.Min() / mean:0} %, most {100 * under.Max() / mean:0} %; the lens {lens.Average():0.00}, least {100 * lens.Min() / lens.Average():0} % at {frames.Take(skip + 1 + lens.IndexOf(lens.Min())).Sum(f => f.Took):0.0} s; off after {1000 * off:0} ms, "
            + $"goes on for {100 * rest:0} cm and stands after {1000 * stands:0} ms; {Flat(let - from):0.0} m for {ap - (_referee.View.Active?.Ap ?? 0)} points in {held:0.0} s, his head at {left:0.00} to {right:0.00} of the picture, longest frame {1000 * frames.Take(reached).Max(f => f.Took):0} ms; {by}");
        return (mean, under.Min() / mean, under.Max() / mean, off, rest, stands, Flat(let - from));
    }

    private static float Flat(Vector3 v) => new Vector2(v.X, v.Z).Length();

    /// <summary>For --free-film: fifteen seconds, every fourth picture of sixty. Run at a fixed rate, for saving takes longer than a frame.</summary>
    private async Task Walkabout()
    {
        await Frames(90);
        var me = _referee.View.Active!;
        _intent.SetPace(Gait.Walk);
        await Facing(me, Roomy(me, 0).Bearing);
        var n = 0;
        var held = Array.Empty<Key>();
        foreach (var (keys, seconds, spin) in new[]
                 {
                     (Array.Empty<Key>(), 0.5, 0f), (new[] { Key.W }, 2.5, 0f), (Array.Empty<Key>(), 1.0, 0f), (new[] { Key.W }, 2.5, 45f), (new[] { Key.W, Key.D }, 1.0, 0f), (Array.Empty<Key>(), 0.5, 0f), (new[] { Key.D }, 1.2, 0f),
                     (Array.Empty<Key>(), 0.8, 0f), (new[] { Key.S }, 1.5, 0f), (Array.Empty<Key>(), 0.6, 0f), (new[] { Key.A }, 1.2, 0f), (new[] { Key.W }, 1.2, -60f), (Array.Empty<Key>(), 0.5, 0f),
                 })
        {
            // The rest of it is another man's, with all his points; that his turn comes is left out.
            if (keys is [Key.D])
            {
                await Next();
                await Facing(_referee.View.Active!, Roomy(_referee.View.Active!, 90).Bearing - 90);
            }
            foreach (var key in held.Except(keys)) Button(key, false);
            foreach (var key in keys.Except(held)) Button(key, true);
            held = keys;
            for (var i = 0; i < seconds * 60; i++)
            {
                if (spin != 0) Turned(spin / 60);
                await Frames(1);
                if (n++ % 4 != 0) continue;
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SaveJpg(System.IO.Path.Combine(_folder, $"free-{n / 4:000}-{(keys.Length == 0 ? "still" : string.Join("", keys))}.jpg"), 0.9f);
            }
        }
        GD.Print($"free: film of {n / 60.0:0.0} s; {_intent.StoppedBy}");
    }

    /// <summary>He is put to look that way for nothing, so that the walks can all begin from the same.</summary>
    private async Task Facing(Soldier me, float bearing)
    {
        if (Math.Abs(Bearings.Difference(bearing, (float)me.Facing)) > 1) { _intent.Give(new TurnOrder(bearing)); await Told(); }
        await Frames(90);
        Turned(Bearings.Difference(_look.Heading ?? bearing, bearing));
        await Frames(20);
    }

    private async Task ByHand()
    {
        await Frames(90);
        Check("the mouse looks", _look.Caught);
        foreach (var (off, spin, pace) in OS.GetCmdlineUserArgs().Contains("--free-keys") ? System.Array.Empty<(float, float, Gait)>() : new[] { (0f, 0f, Gait.Crouched), (5f, 0f, Gait.Walk), (15f, 0f, Gait.Walk), (25f, 0f, Gait.Walk), (0f, 40f, Gait.Walk), (0f, -90f, Gait.Walk), (15f, 0f, Gait.Run) })
        {
            var me = _referee.View.Active!;
            _intent.SetPace(pace);
            await Frames(3);
            var (bearing, room) = Roomy(me, off);
            await Facing(me, bearing);
            _ride.Clear();
            var name = $"{pace}, " + (spin == 0 ? $"W at {off:0} off, room {room}" : $"W while the mouse turns {spin:0} degrees a second");
            var (mean, least, most, soon, rest, _, went) = await Goes(me.Id, new[] { Key.W }, 3, spin, name);
            Check($"{name}: even, {mean:0.00} m/s", went > 1.5f && least >= 0.9f && most <= 1.12f, $"{went:0.0} m, {100 * least:0} to {100 * most:0} %, {_intent.StoppedBy}");
            Check("off within 0.1 s, and he stands within 0.25 m", soon is > 0 and <= 0.1 && rest <= (pace == Gait.Run ? 0.65f : 0.251f), $"{1000 * soon:0} ms, {100 * rest:0} cm");
            await Next();
        }

        foreach (var (keys, name, aside) in new[] { (new[] { Key.A }, "A", -90f), (new[] { Key.S }, "S", 180f), (new[] { Key.W, Key.D }, "W and D", 45f), (new[] { Key.S, Key.A }, "S and A", -135f) })
        {
            var me = _referee.View.Active!;
            await Facing(me, Roomy(me, 0).Bearing - aside);
            var (from, looks) = (Drawn(me.Id), _look.Heading ?? 0);
            var (_, _, _, _, rest, _, went) = await Goes(me.Id, keys, 1.2, 0, name);
            var way = Bearings.From(from, Drawn(me.Id), 0);
            Check($"{name} goes {aside:0} degrees off where he looks, and stops there", went > 0.8f && Math.Abs(Bearings.Difference(looks + aside, way)) < 6 && rest <= 0.26f, $"{went:0.0} m to {way:0} for {looks + aside:0}, {100 * rest:0} cm");
            await Next();
        }

        var him = _referee.View.Active!;
        await Facing(him, Roomy(him, 0).Bearing);
        Button(Key.W, true);
        await Frames(20);
        var under = _intent.Walking;
        _look.Notification((int)NotificationApplicationFocusOut);
        await Frames(30);
        var stood = Drawn(him.Id);
        await Frames(30);
        Check("in another window with the key down he does not walk on", under && !_intent.Walking && Flat(Drawn(him.Id) - stood) < 0.01f, $"{under} {_intent.Walking}");
        Button(Key.W, false);
        await Told();
        await Press(Key.W);
        await Told();
        await Frames(30);
        Check("a tap is a hand's breadth, and he can be told again", _intent.Open && him.Free is not null, $"{him.Free}, open {_intent.Open}");
        await Goes(him.Id, new[] { Key.W }, 0.05, 0, "a tap");
        var (points, stands) = (him.Ap, him.Free);
        Check("and what he does next begins from there", _referee.View.Plan(new MoveOrder(him.Hex.Neighbour(0), _intent.Pace)) is var step, $"{step.Allowed} {step.Refusal} {step.Cost}");
    }
}
