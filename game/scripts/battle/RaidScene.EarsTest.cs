using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Game.Fx;

namespace Hexcom.Game.Play;

// For --sound-test file.wav --with-him: a minute in the ears of three of ours, one after the other. The first is bareheaded and runs, the second is indoors with a headset on,
// the third is badly hurt.
public partial class RaidScene
{
    private double WithHim(Action<double, string, Action> at, Func<double> now, Action<Gun, Vector3, Vector3, Fx.Surface, int, Vector3> burst,
        Func<double, double, float, Vector3> on, Func<double, double, float, Vector3> main)
    {
        const float tall = 1.67f;
        var engine = _plan.Props.First(p => p.Look == "generator");
        var hums = on(engine.Centre.X, engine.Centre.Z, 1f);
        var door = main(1.5, 6, 1.2f);
        var before = main(1.5, 10, 0f);
        // Before the shed the generators stand in, with its door open.
        var shed = _plan.Doors.First(d => d.Id == "shed-door");
        var gate = new Vector3((float)(shed.A.X + shed.B.X) / 2f, 0f, (float)(shed.A.Z + shed.B.Z) / 2f);
        var start = gate + ((gate - hums) with { Y = 0f }).Normalized() * 4f;
        start = on(start.X, start.Z, 0f);
        hums = gate;
        _site.SetDoor("shed-door", true, false);
        var half = start.Lerp(before, 8.4f / start.DistanceTo(before));
        GD.Print($"sound test: he goes {start.DistanceTo(before):0.0} m");

        var stop = half.Lerp(before, Math.Min(1f, 17f / half.DistanceTo(before)));

        // Where who is when, and the bearing his face has.
        var way = new List<(double When, Vector3 Feet)> { (0, start), (11, start), (17, half), (17.4, half), (21.4, stop), (30, stop) };
        var face = new List<(double When, float Bearing)>();
        var to = Bearings.From(start, hums);
        face.AddRange(new[] { (0.0, to), (3.5, to), (5.5, to + 90f), (7.0, to + 90f), (9.0, to + 270f), (10.4, to + 270f) });
        var ahead = Bearings.From(start, before);
        while (ahead < to + 180f) ahead += 360f;
        face.AddRange(new[] { (11.2, ahead), (21.4, ahead), (22.4, ahead) });

        Vector3 room = main(-1.8, 3.6, 0f), yard = on(3, 14, 0f);
        var looks = Bearings.From(room, main(-6, 3, 0f));

        T Between<T>(IReadOnlyList<(double When, T What)> all, double when, Func<T, T, float, T> mix)
        {
            for (var i = 1; i < all.Count; i++)
                if (when < all[i].When) return mix(all[i - 1].What, all[i].What, Mathf.SmoothStep(0f, 1f, (float)((when - all[i - 1].When) / (all[i].When - all[i - 1].When))));
            return all[^1].What;
        }
        static Vector3 Ahead(float bearing) => new(Mathf.Sin(Mathf.DegToRad(bearing)), 0f, -Mathf.Cos(Mathf.DegToRad(bearing)));

        _site.SetDoor("main-front", false, false);
        _script = () =>
        {
            var when = now();
            if (when < 31)
            {
                var feet = Between(way, when, (a, b, s) => a.Lerp(b, s));
                return new Ears(1, feet + Vector3.Up * tall, Ahead(Between(face, when, Mathf.Lerp)), null, 0f, 0f, when is > 17.4 and < 21.4 ? 4.4f : when is > 11 and < 17 ? 1.4f : 0f, when is > 26.3 and < 28.5, false);
            }
            if (when < 51.5) return new Ears(2, room + Vector3.Up * (when < 34 ? tall : 1.15f), Ahead(looks), "main", 0.5f, 0f, 0f, when is > 43.2 and < 46.2, when > 34);
            return new Ears(3, yard + Vector3.Up * tall, Ahead(Bearings.From(yard, before)), null, 0.5f, 0.75f, 0f, false, false);
        };
        void Boots(double from, double until, float stride, float pace)
        {
            var last = Between(way, from, (a, b, s) => a.Lerp(b, s));
            for (var t = from; t < until; t += 0.02)
            {
                var feet = Between(way, t, (a, b, s) => a.Lerp(b, s));
                if (feet.DistanceTo(last) < stride) continue;
                last = feet;
                at(t, "", () => _sound.Tread(_playback.Under(feet), false, pace));
            }
        }
        void Step(double when, string what, Vector3 there) => at(when, what, () => _sound.Heard(Cue.StepConcrete, there + Vector3.Up, 2f, 6f, _ => true));

        at(0, "in the yard, nobody about; the generator is before him", () => { });
        at(3.5, "he turns right, so that it is on his left, and then right round", () => { });
        at(11, "he walks", () => { });
        Boots(11, 17, 0.74f, 1.4f);
        at(17.4, "and runs", () => { });
        Boots(17.4, 21.4, 1.15f, 4.4f);
        at(21.6, "and stands, out of breath", () => { });
        at(26.3, "he takes aim", () => { });
        at(28.9, "a shot from the hill, ninety metres off", () => burst(Gun.GuardRifle, on(-50, 60, 1.4f), before + Vector3.Left * 3f, Fx.Surface.Dirt, 1, Vector3.Up));
        at(31, "with another of ours, who is indoors", () => { });
        at(34, "he gets down", () => { });
        Step(35.5, "somebody walks two rooms on, and he hears it", main(7.5, -3, 0f));
        Step(36.7, "", main(6.5, -3, 0f));
        at(38.6, "the front door opens, and there is the yard", () => { _site.SetDoor("main-front", true, false); _sound.PlayAt(Cue.DoorOpen, door); });
        at(41, "", () => GD.Print($"sound test: {_sound.State}"));
        at(42.2, "and shuts", () => { _site.SetDoor("main-front", false, false); _sound.PlayAt(Cue.DoorShut, door); });
        at(44, "he fires three rounds", () => burst(Gun.Rifle, room + new Vector3(0f, 1.1f, 0f) + Ahead(looks) * 0.8f, main(-3.9, 4.6, 1.3f), Fx.Surface.Concrete, 3, Vector3.Right));
        Step(47.6, "somebody walks in the next room", main(-7, 2.5, 0f));
        Step(48.8, "", main(-6.5, 3, 0f));
        at(51.5, "with the third, out in the yard, who is badly hurt", () => { });
        at(57.5, "a grenade, ten metres off", () => _sound.PlayAt(Cue.Grenade, yard + new Vector3(9f, 0.2f, -4f)));
        at(61.5, "he puts a new magazine in", () => _sound.PlayAt(Cue.Reload, yard + Vector3.Up * 1.2f));
        return 66;
    }
}
