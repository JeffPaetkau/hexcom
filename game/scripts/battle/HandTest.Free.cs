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
        // A busy computer: every frame takes another time, and now and then one takes very long.
        var busy = OS.GetCmdlineUserArgs().Contains("--uneven") ? new Random(5) : null;
        // At this signal everything stands as the frame before left it, and so it is that one's time.
        // Without a screen and at a fixed rate the frames go by faster than the clock. The rules think by the clock, their answers came some frames late, and it was
        // the test that faltered: so it keeps to the clock.
        var clock = System.Diagnostics.Stopwatch.StartNew();
        double played = 0;
        async Task Frame() { if (DisplayServer.GetName() == "headless" && (played += took) - clock.Elapsed.TotalSeconds is > 0.001 and var early) System.Threading.Thread.Sleep((int)(1000 * early)); if (busy is not null) System.Threading.Thread.Sleep(busy.Next(12) == 0 ? 60 : busy.Next(4, 34)); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); frames.Add((took, Drawn(id), _camera.Lens.GlobalPosition, _look.Heading ?? 0)); took = GetProcessDeltaTime();
            var head = _cast.Of(id)!.Figure.HeadTop;
            var x = _camera.Lens.IsPositionBehind(head) ? -1 : _camera.Lens.UnprojectPosition(head).X / GetViewport().GetVisibleRect().Size.X;
            (left, right) = (Math.Min(left, x), Math.Max(right, x)); }
        await Frame();
        _bobs.Clear();
        var (from, ap) = (Drawn(id), _referee.View.Active!.Ap);
        foreach (var key in keys) Button(key, true);
        double off = -1, held = 0;
        while (held < seconds && (held < 0.4 || _intent.Strolling) && _intent.Offer is null)
        {
            if (turns != 0) Turned(turns * (float)GetProcessDeltaTime());
            await Frame();
            held += frames[^1].Took;
            var top = _cast.Of(id)!.Figure.HeadTop;
            _bobs.Add(((float)held, _camera.Lens.GlobalPosition.Y, top.Y, Drawn(id).Y, _camera.Lens.UnprojectPosition(top) * (1080f / GetViewport().GetVisibleRect().Size.Y)));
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
        if (busy is not null)
        {
            var late = Enumerable.Range(2, reached - 2).Skip(skip).Select(i => Flat(frames[i].At - frames[i - 1].At) / (float)frames[i - 1].Took).ToList();
            GD.Print($"free:   uneven: by the frame before {100 * late.Min() / late.Average():0} to {100 * late.Max() / late.Average():0} %, frames {1000 * frames.Take(reached).Average(f => f.Took):0} ms on the whole");
        }
        var lens = Speeds(f => f.Lens).Skip(skip).ToList();
        if (under.Count < 5) under = lens = new List<float> { 0 };
        var (mean, rest) = (under.Average(), Flat(Drawn(id) - let));
        Bobs(off + 0.5);
        GD.Print($"free: {what}: {mean:0.00} m/s, least {100 * under.Min() / mean:0} %, most {100 * under.Max() / mean:0} %; the lens {lens.Average():0.00}, least {100 * lens.Min() / lens.Average():0} % at {frames.Take(skip + 1 + lens.IndexOf(lens.Min())).Sum(f => f.Took):0.0} s; off after {1000 * off:0} ms, "
            + $"goes on for {100 * rest:0} cm and stands after {1000 * stands:0} ms; {Flat(let - from):0.0} m for {ap - (_referee.View.Active?.Ap ?? 0)} points in {held:0.0} s, his head at {left:0.00} to {right:0.00} of the picture, longest frame {1000 * frames.Take(reached).Max(f => f.Took):0} ms; {by}");
        return (mean, under.Min() / mean, under.Max() / mean, off, rest, stands, Flat(let - from));
    }

    private readonly List<(float At, float Lens, float Head, float Body, Vector2 Seen)> _bobs = new();

    /// <summary>What goes up and down with his stride and not with the ground: each one's way from its own mean over six tenths of a second.</summary>
    private void Bobs(double after)
    {
        var all = _bobs.Where(b => b.At > after).ToList();
        if (all.Count < 40) return;
        if (OS.GetCmdlineUserArgs().Contains("--bobs")) GD.Print("bobs: " + string.Join(" ", all.Select(b => FormattableString.Invariant($"{b.At:0.000},{b.Lens:0.0000},{b.Head:0.0000},{b.Body:0.0000},{b.Seen.X:0},{b.Seen.Y:0}"))));
        float Wave(Func<(float At, float Lens, float Head, float Body, Vector2 Seen), float> of)
        {
            var off = all.Where(b => b.At > all[0].At + 0.3f && b.At < all[^1].At - 0.3f).Select(b => of(b) - all.Where(c => Math.Abs(c.At - b.At) < 0.3f).Average(of)).ToList();
            return off.Count == 0 ? 0 : off.Max() - off.Min();
        }
        _bobbed = Wave(b => b.Lens);
        GD.Print($"free:   up and down with the stride: the lens {100 * _bobbed:0.0} cm, his head {100 * Wave(b => b.Head):0.0} cm, his body {100 * Wave(b => b.Body):0.0} cm; his head in the picture {Wave(b => b.Seen.Y):0} px up and down, {Wave(b => b.Seen.X):0} px to and fro");
    }

    private float _bobbed;

    private static float Flat(Vector3 v) => new Vector2(v.X, v.Z).Length();

    /// <summary>For --under-fire: he walks out before somebody who watches, and on. When the weapon comes up, how far he gets till the shot, and where that meets him.</summary>
    private async Task UnderFire()
    {
        await Frames(90);
        var (raised, shots, late) = (0, 0, 0);
        var who = -1;
        double time = 0;
        _playback.Played += e =>
        {
            if (who < 0 || _cast.Of(who) is not { } he) return;
            switch (e)
            {
                case Reacted { Action: ReactionAction.Fire } r when !_stage.IsOurs(r.Soldier):
                    raised++;
                    GD.Print($"fire: {time:0.00} s, tick {r.At}: {r.Soldier} raises his weapon, drawn {_cast.Of(r.Soldier) is { Aiming: true }}; he walks {_intent.Walking}");
                    break;
                case ShotFired { Round: <= 1 } s when !_stage.IsOurs(s.Shooter) && s.Aimed == who:
                    Landed(s.At, s.StruckSoldier, s.End);
                    break;
                case ShotGlimpsed g:
                    Landed(g.At, g.StruckSoldier, g.End);
                    break;
                case Hurt or WentDown or MoveEnded:
                    GD.Print($"fire: {time:0.00} s, tick {e.At}: {e.GetType().Name}");
                    break;
            }
        };
        // By the rules' own log: when that shot was begun, and where he was then and is now.
        void Landed(int tick, int? struck, Rules.Grounds.Spot end)
        {
            shots++;
            var log = _referee.Battle.Log;
            var fired = log.OfType<ShotFired>().Last(x => x.At == tick);
            var start = log.OfType<Reacted>().Last(x => x.Soldier == fired.Shooter && x.At <= tick).At;
            var (then, now) = (Placed(start), Placed(tick));
            var on = Flat(now - then);
            if (on > 0.3f) late++;
            var drawn = _cast.Of(who)!.Feet;
            GD.Print($"fire: {time:0.00} s, tick {tick}: {fired.Shooter} fires {tick - start} ticks and {on:0.00} m after he began; hits {struck?.ToString() ?? "nobody"}; he is drawn {Flat(drawn - now):0.00} m from where the rules had him; walks {_intent.Walking}, strolls {_intent.Strolling}");
            Check("the shot finds him drawn where the rules had him", Flat(drawn - now) < 0.2f, $"{Flat(drawn - now):0.00} m");
            if (struck == who) Check("and what hits him hits him there", Flat(end.ToVector() - drawn) < 0.5f, $"{Flat(end.ToVector() - drawn):0.00} m");

            Vector3 Placed(int at)
            {
                var step = log.OfType<Stepped>().Last(x => x.Soldier == who && x.At <= at);
                return step.FromSpot.ToVector().Lerp(step.ToSpot.ToVector(), step.Ticks == 0 ? 1 : Mathf.Clamp((float)(at - step.At) / step.Ticks, 0, 1));
            }
        }

        var n = 0;
        for (var turn = 0; turn < 10 && _referee.Battle.Phase != Phase.Over; turn++)
        {
            var me = _referee.View.Active!;
            // The first goes where one of ours was shot at, and the rest to where there is most room.
            var bearing = turn == 0 && Scenarios.Gap is { } gap ? gap.Bearing : Roomy(me, 0).Bearing;
            _intent.SetPace(Gait.Walk);
            await Facing(me, (float)bearing);
            (who, time) = (me.Id, 0);
            var (from, asked) = (Drawn(me.Id), 0);
            GD.Print($"fire:   the card says {_hud.State.Step}");
            GD.Print($"fire: {me.Name} goes {bearing:0} with {me.Ap} points");
            Button(Key.W, true);
            double stood = 0;
            var again = 0;
            while (time < 9 && stood < 1.2)
            {
                await Frames(1);
                var took = GetProcessDeltaTime();
                time += took;
                stood = _intent.Walking || _playback.Walks(me.Id) || _intent.Offer is not null ? 0 : stood + took;
                // A shot stops him, as it should; and he who wants to go on presses once more.
                if (stood > 0.3 && again < 6 && _intent.Open && _intent.StoppedBy is "shots" or "")
                {
                    again++;
                    GD.Print($"fire: {time:0.00} s: stopped by {_intent.StoppedBy}, and W again");
                    Button(Key.W, false);
                    await Frames(2);
                    Button(Key.W, true);
                    await Frames(8);
                    time += 0.17;
                    stood = 0;
                }
                if (_intent.Offer is not null && time > 0.5)
                {
                    asked++;
                    // Whatever he says: the key stays down.
                    await Really(500);
                    await Press(Key.Space);
                    await Frames(10);
                    GD.Print($"fire: {time:0.00} s: a question was answered; he walks {_intent.Walking}, stopped by {_intent.StoppedBy}, offer {_intent.Offer is not null}");
                }
                if (OS.GetCmdlineUserArgs().Contains("--free-film") && n++ % 6 == 0)
                {
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    GetViewport().GetTexture().GetImage().SaveJpg(System.IO.Path.Combine(_folder, $"fire-{turn}-{n / 6:000}.jpg"), 0.9f);
                }
            }
            Button(Key.W, false);
            await Told();
            GD.Print($"fire: {me.Name} got {Flat(Drawn(me.Id) - from):0.0} m, {asked} questions, stopped by {_intent.StoppedBy}, {me.HitPoints} hit points");
            who = -1;
            if (_intent.Offer is null && _referee.Battle.Phase == Phase.Order) await Next();
        }
        Check($"somebody shot at him as he walked: {raised} raised, {shots} fired, {late} of them after he had gone on", shots > 0 && late > 0);
    }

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
            // He may be one who was made to run before.
            _intent.SetPace(Gait.Walk);
            await Frames(3);
            await Facing(me, Roomy(me, 0).Bearing - aside);
            var (from, looks) = (Drawn(me.Id), _look.Heading ?? 0);
            var (_, _, _, _, rest, _, went) = await Goes(me.Id, keys, 1.2, 0, name);
            var way = Bearings.From(from, Drawn(me.Id), 0);
            Check($"{name} goes {aside:0} degrees off where he looks, and stops there", went > 0.8f && Math.Abs(Bearings.Difference(looks + aside, way)) < 6 && rest <= 0.26f, $"{went:0.0} m to {way:0} for {looks + aside:0}, {100 * rest:0} cm");
            await Next();
        }

        // A question to the player on the way. In a raid it comes so seldom that this one is made up, and the rules know nothing of it.
        foreach (var let in new[] { false, true })
        {
            await Next();
            var asked = _referee.View.Active!;
            await Facing(asked, Roomy(asked, 0).Bearing);
            var hold = new ReactionOption(ReactionAction.Hold, 0, 0, 0, asked.Hex, 0, "Hold");
            Button(Key.W, true);
            await Frames(30);
            var (went, count) = (_intent.Walking, _referee.View.LogLength);
            _intent.Ask(new ReactionOffer(asked.Id, asked.Id, ReactionKind.Interrupt, 0, new[] { hold }, hold, Array.Empty<Stretch>()), 0);
            if (let) Button(Key.W, false);
            // The scene takes a question the rules do not have away again by itself, a frame or two later.
            await Frames(1);
            var waits = !_intent.Walking;
            await Frames(let ? 30 : 5);
            var at = Drawn(asked.Id);
            if (!_intent.Open && !_intent.Walking) _intent.Reopen();
            await Frames(30);
            var ended = _referee.Battle.Log.Skip(count).OfType<MoveEnded>().Any();
            Check(let ? "let go meanwhile, the walk is over after a question" : "with the key still down he walks on after a question, and it is the same walk",
                went && waits && (let ? ended && Flat(Drawn(asked.Id) - at) < 0.05f : !ended && _intent.Walking && Flat(Drawn(asked.Id) - at) > 0.3f), $"{went} {waits} ended {ended}, {Flat(Drawn(asked.Id) - at):0.00} m, {_intent.StoppedBy}");
            if (!let) Button(Key.W, false);
            await Told();
        }

        await Next();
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
