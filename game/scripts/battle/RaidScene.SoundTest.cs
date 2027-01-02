using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Game.Fx;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.Play;

/// <summary>
/// <c>--sound-test file.wav</c>: the sounds of a raid in a minute and a half, at this outpost and through the same calls as in a battle, written to a file. Nobody can listen
/// to a run at night, and a file can be measured as well as heard. It runs without a window, or with one and <c>--write-movie</c> if the picture is wanted too:
/// tools/sound/test.sh does either.
/// </summary>
public partial class RaidScene
{
    /// <summary>For the test: the building listened to from within, though nobody is in it.</summary>
    private string? _listenIn;

    /// <summary>With <c>--near</c>: the same few things from further and further off, through the lens of an action shot, and once from above.</summary>
    private double NearBy(Action<double, string, Action> at, Action<Gun, Vector3, Vector3, Fx.Surface, int, Vector3> burst, Func<double, double, float, Vector3> on, Func<double, double, float, Vector3> main)
    {
        var lens = new Stood();
        _camera.Holder = lens;
        LensPose Look(Vector3 from, Vector3 to) => new(from, Mathf.Atan2(to.X - from.X, from.Z - to.Z), 0f, 40f, 0.08f);
        var when = 1.0;
        void Hear(string what, LensPose? from, Action act)
        {
            at(when - 0.6, "", () => lens.At = from);
            at(when, what, act);
            when += 3.0;
        }
        Vector3 gun = on(-4, 12, 1.4f), goal = on(-34, 12, 1.2f);
        foreach (var metres in new[] { 2, 5, 10, 20, 40 })
        {
            var from = on(-4, 12 + metres, 1.6f);
            Hear($"rifle {metres} m", Look(from, gun), () => burst(Gun.Rifle, gun, goal, Fx.Surface.Body, 1, Vector3.Right));
            Hear($"grenade {metres} m", Look(from, gun), () => _ = _effects.Explode(gun with { Y = gun.Y - 1.4f }, 4f));
        }
        Hear("rifle above", null, () => { _camera.Set(new Vector2(gun.X, gun.Z)); burst(Gun.Rifle, gun, goal, Fx.Surface.Body, 1, Vector3.Right); });
        Hear("grenade above", null, () => _ = _effects.Explode(gun with { Y = gun.Y - 1.4f }, 4f));
        foreach (var metres in new[] { 2, 8 })
        {
            Hear($"rifle corridor {metres} m", Look(main(6 - metres, 0, 1.6f), main(6, 0, 1.6f)), () => burst(Gun.Rifle, main(6, 0.2, 1.4f), main(-9, 0, 1.3f), Fx.Surface.Concrete, 1, Vector3.Right));
            Hear($"burst corridor {metres} m", Look(main(6 - metres, 0, 1.6f), main(6, 0, 1.6f)), () => burst(Gun.Rifle, main(6, 0.2, 1.4f), main(-9, 0, 1.3f), Fx.Surface.Concrete, 5, Vector3.Right));
        }
        Hear("hit 3 m, shot from 22", Look(on(-4, 15, 1.6f), on(-4, 12, 1.4f)), () => burst(Gun.GuardRifle, on(18, 12, 1.4f), on(-4, 12, 1.3f), Fx.Surface.Body, 1, Vector3.Right));
        return when;
    }

    private async void TestSound(string path)
    {
        var record = new AudioEffectRecord { Format = AudioStreamWav.FormatEnum.Format16Bits };
        AudioServer.AddBusEffect(0, record);
        // Without a display there is no film to keep the frames and the sound in step, and the silent driver runs slower than it should. Then its own count of what it
        // has played is the clock, and the game is slowed to that.
        var film = DisplayServer.GetName() != "headless";
        var counted = new AudioEffectCapture();
        if (!film) AudioServer.AddBusEffect(0, counted);
        double Played() => (counted.GetPushedFrames() + counted.GetDiscardedFrames()) / (double)AudioServer.GetMixRate();
        var (began, ran) = (0.0, 0.0);

        Vector3 On(double x, double z, float up = 0f) => new((float)x, _site.HeightAt((float)x, (float)z) + up, (float)z);
        // The command block's own axes: east along its corridor, south to its front.
        Vector3 Main(double along, double across, float up = 0f)
        {
            var (sin, cos) = Math.SinCos(-11 * Math.PI / 180);
            return On(4 + along * cos - across * sin, -14 + along * sin + across * cos, up);
        }
        void Look(Vector3 at) => _camera.Set(new Vector2(at.X, at.Z));
        void Burst(Gun gun, Vector3 from, Vector3 to, Fx.Surface what, int rounds, Vector3 normal)
            => _ = _effects.Fire(gun, from, Enumerable.Range(0, rounds).Select(i => new Landing(to + new Vector3(i * 0.2f, i * 0.12f, 0f), what, normal)).ToList());
        var now = 0.0;
        void Say(string what) => GD.Print($"sound test {now:0.00} s: {what}");
        async Task Until(double at)
        {
            while (now < at)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                _still = 0;                                          // nobody plays, and that is no stall
                if (film) { now += GetProcessDeltaTime(); continue; }
                counted.ClearBuffer();
                ran += GetProcessDeltaTime();
                now = Played() - began;
                Engine.TimeScale = Math.Clamp(Engine.TimeScale + (now - ran) * 0.02, 0.5, 1.2);
            }
        }

        var due = new List<(double At, string What, Action Do)>();
        void At(double at, string what, Action act) => due.Add((at, what, act));
        void Walk(double at, string what, Vector3 from, Vector3 to, int steps, double every, bool low = false)
        {
            for (var i = 0; i < steps; i++)
            {
                var foot = from.Lerp(to, i / (steps - 1f));
                At(at + i * every + GD.RandRange(-0.03, 0.03), i == 0 ? what : "", () => _sound.Step(_playback.Under(foot), foot + Vector3.Up * 0.1f, low));
            }
        }

        var length = 95.0;
        if (_asked.WithHim)
        {
            length = WithHim(At, () => now, Burst, On, Main);
            await Play();
            return;
        }

        if (OS.GetCmdlineUserArgs().Contains("--near"))
        {
            length = NearBy(At, Burst, On, Main);
            await Play();
            return;
        }

        var yard = On(2, 3);
        var front = Main(-4, 6.2, 1.2f);
        Look(yard);
        At(4.5, "a sheet of roofing", () => _sound.PlayAt(Cue.Sheet, On(-19, -17, 3f)));
        At(6.5, "a radio in the gatehouse", () => _sound.PlayAt(Cue.RadioTheirs, On(-2.6, 21.9, 1f)));
        Walk(8, "one of ours crouching over the yard", On(-6, 8), On(-1, 5), 7, 0.62, true);
        Walk(12.5, "and walking", On(-1, 5), On(5, 0), 8, 0.48);
        At(16.6, "an order given", () => _sound.Play(Cue.Tick));
        At(17.2, "the front door", () => _sound.PlayAt(Cue.DoorOpen, Main(-8.5, 6, 1f)));
        At(19.5, "one shot from the hill, ninety metres off", () => Burst(Gun.GuardRifle, On(-50, 60, 1.4f), On(3, 3), Fx.Surface.Dirt, 1, Vector3.Up));
        At(22, "our rifle, three rounds into the front wall", () => Burst(Gun.Rifle, On(-1, 6, 1.4f), front, Fx.Surface.Concrete, 3, Vector3.Back));
        At(24.5, "theirs answers from inside, two rounds", () => Burst(Gun.GuardRifle, Main(-3.5, 4, 1.4f), On(-1, 7), Fx.Surface.Dirt, 2, Vector3.Up));
        At(26.5, "a single round past the head and on to steel", () => { _sound.PlayAt(Cue.RoundPassing, yard + Vector3.Up * 1.6f); Burst(Gun.GuardRifle, Main(4, 8, 1.4f), On(-12, 12, 1f), Fx.Surface.Metal, 1, Vector3.Up); });
        At(28.5, "one of them is hit", () => Burst(Gun.Rifle, On(-1, 6, 1.4f), Main(2, 8, 1.1f), Fx.Surface.Body, 2, Vector3.Back));
        At(28.75, "and cries out", () => _sound.PlayAt(Cue.Hurt, Main(2, 8, 1.2f)));
        At(29.6, "and falls", () => { _sound.PlayAt(Cue.HurtLast, Main(2, 8, 1.2f)); _sound.Fall(Part.Knees, Fx.Surface.Concrete, Main(2, 8)); });
        At(30.6, "a magazine changed", () => _sound.PlayAt(Cue.Reload, On(-1, 6, 1.2f)));
        At(33.2, "a grenade", () => _ = _effects.Grenade(On(-1, 6, 1.6f), On(9, -1), 4f));
        At(37.2, "a shout across the yard", () => _sound.PlayAt(Cue.Shout, Main(6, 9, 1.4f)));
        At(39, "the alarm", () => { _sound.PlayAt(Cue.AlarmPanel, Main(1, 4, 1.2f)); _sound.Start("siren", Loop.AlarmSiren, Main(-11, -6, 4.2f)); });
        At(42.5, "", () => _sound.Stop("siren", 3.5f));
        At(45.5, "indoors: steps in the corridor", () => { Look(Main(0, 0)); _listenIn = "main"; });
        Walk(45.7, "", Main(-6, 0), Main(0, 0), 7, 0.4);
        At(49, "two rounds in the corridor, into plaster", () => Burst(Gun.Rifle, Main(0, 0, 1.4f), Main(10, 0, 1.3f), Fx.Surface.Concrete, 2, Vector3.Left));
        At(51.5, "three rounds outside, heard from in here", () => Burst(Gun.Rifle, On(-1, 8, 1.4f), On(-12, 12, 1f), Fx.Surface.Dirt, 3, Vector3.Up));
        At(54, "out in the yard again, the heaviest of theirs", () => { Look(yard); _listenIn = null; Burst(Gun.EnergyRifle, On(6, 4, 1.4f), front, Fx.Surface.Concrete, 2, Vector3.Back); });
        At(56, "a window", () => _effects.BreakGlass(Main(-3.8, 6, 1.6f), Vector3.Back, 2f, 1.2f, Vector3.Forward));
        At(58, "a body of smoke let off", () => _sound.PlayAt(Cue.SmokePop, On(3, 3)));
        At(61.5, "a round off the wall", () => _sound.PlayAt(Cue.Ricochet, front));
        At(62.3, "a grenade a hundred and twenty metres off", () => _sound.PlayAt(Cue.Grenade, On(-70, 100)));
        At(66.5, "the guards' net", () => _sound.PlayAt(Cue.RadioTheirs, On(5, 5, 1.2f)));
        At(70, "somebody shifts his feet", () => _sound.PlayAt(Cue.Webbing, On(1, 4, 1f)));

        // What is done so that nobody hears it, with nothing else going on.
        At(72.5, "a silenced pistol, twice", () => Burst(Gun.QuietPistol, On(1, 6, 1.4f), Main(2, 7, 1.2f), Fx.Surface.Body, 1, Vector3.Back));
        At(73.5, "", () => Burst(Gun.QuietPistol, On(1, 6, 1.4f), Main(2, 7, 1.2f), Fx.Surface.Body, 1, Vector3.Back));
        At(75.5, "a knife, and he had no idea", () => _sound.PlayAt(Cue.Knife, On(2, 5, 1.2f)));
        At(76.9, "he is let down", () => _sound.PlayAt(Cue.LaidDown, On(2, 5, 0.3f)));
        At(79.5, "a knife, and he had", () => _sound.PlayAt(Cue.Struggle, On(3, 4, 1.2f)));
        At(82.5, "gas", () => _sound.PlayAt(Cue.GasPop, On(6, 1, 0.2f)));
        At(84, "and somebody in it", () => _sound.PlayAt(Cue.Cough, On(6, 2, 1.5f)));
        At(85.6, "and another", () => _sound.PlayAt(Cue.Cough, On(5, 0, 1.5f)));
        At(88.5, "down on his back, on earth", () => _sound.Fall(Part.Trunk, Fx.Surface.Dirt, On(1, 4)));
        At(90.5, "over an arm, on concrete", () => _sound.Fall(Part.Limb, Fx.Surface.Concrete, On(3, 4)));
        At(92.5, "his rifle first and then his knees, on steel", () => _sound.Fall(Part.Gun, Fx.Surface.Metal, On(4, 2)));

        await Play();
        return;

        async Task Play()
        {
            // Once for nothing, or the first of each is late.
            if (_asked.WithHim)
            {
                // Nobody looks, so nothing need be drawn or moved.
                GetViewport().Disable3D = true;
                GetWindow().Size = new Vector2I(160, 90);
                (_hud.Visible, _cast.ProcessMode) = (false, ProcessModeEnum.Disabled);
                await Until(1.0);
                Burst(Gun.Rifle, On(-1, 6, 1.4f), Main(-4, 6.2, 1.2f), Fx.Surface.Concrete, 3, Vector3.Back);
                _sound.PlayAt(Cue.Grenade, On(9, -1));
            }
            await Until(_asked.WithHim ? 4.5 : 1.0);
            record.SetRecordingActive(true);
            (now, ran, began) = (0, 0, Played());
            foreach (var (at, what, act) in due.OrderBy(d => d.At).ToList())
            {
                await Until(at);
                if (what.Length > 0) Say(what);
                act();
            }
            await Until(length);
            record.SetRecordingActive(false);
            var error = record.GetRecording().SaveToWav(path);
            Say($"written to {path}: {error}");
            GetTree().Quit(error == Error.Ok ? 0 : 1);
        }
    }
}
