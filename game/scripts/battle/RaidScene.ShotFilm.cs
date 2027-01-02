using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Game.Fx;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.Play;

/// <summary>
/// <c>--film-shots</c>: every effect once from two to six metres, as an action shot shows it, in the sun and in the corridor: staged at this outpost with men out of its
/// wardrobe, picture by picture into the folder of <c>--shots</c>; and what the graphics card had to do for it. With <c>--fixed-fps 60</c>, so that a picture is a
/// sixtieth of a second. <c>--only muzzle,blast</c> films those whose names begin so.
/// </summary>
public partial class RaidScene
{
    /// <summary>A lens that stands where it was put.</summary>
    private sealed class Stood : ILensHolder
    {
        public LensPose? At { get; set; }
        public bool Holding => At is not null;
        public LensPose? Carry(float delta, LensPose free) => At;
    }

    private async void FilmShots()
    {
        Directory.CreateDirectory(_asked.Shots);
        var screen = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(screen, true);
        _camera.ControlsEnabled = false;
        var lens = new Stood();
        _camera.Holder = lens;
        var args = OS.GetCmdlineUserArgs();
        var only = Array.IndexOf(args, "--only") is >= 0 and var o && o + 1 < args.Length ? args[o + 1].Split(',') : null;

        Vector3 On(double x, double z, float up = 0f) => new((float)x, _site.HeightAt((float)x, (float)z) + up, (float)z);
        Vector3 Main(double along, double across, float up = 0f) { var p = Plan.ToWorld(new Point(4, -14), -11, along, across); return On(p.X, p.Z, up); }
        async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        static Vector3 Flat(Vector3 way) => (way with { Y = 0f }).Normalized();

        int[] brief = { 0, 1, 2, 4, 8, 16, 30, 60 }, slow = { 1, 4, 9, 20, 45, 90, 180, 300 };

        // Who stands where and looks at what; what happens at picture 0; and from where it is seen.
        async Task Scene(string name, Vector3 eye, Vector3 look, float wide, int[] keep, Action<SoldierFigure[]> act, params (bool Enemy, Vector3 Feet, Vector3 At, bool Aims, bool Low)[] people)
        {
            if (only is not null && !only.Any(name.StartsWith)) return;
            _effects.Clear();
            _effects.ClearAllSmoke();
            var men = people.Select(p => new SoldierFigure(_wardrobe.All.First(l => (l.Faction == Soldiers.Faction.Enemy) == p.Enemy))).ToArray();
            foreach (var man in men) { AddChild(man.Node); man.Show(Showing.Solid, 0f); }
            var way = look - eye;
            lens.At = new LensPose(eye, Mathf.Atan2(way.X, -way.Z), Mathf.Atan2(-way.Y, new Vector2(way.X, way.Z).Length()), wide, 0.08f);
            var cost = new List<double>();
            var usual = 0.0;
            for (var i = -70; i <= keep[^1]; i++)
            {
                await Frame();
                _still = 0;
                for (var k = 0; k < men.Length; k++)
                {
                    men[k].Drive(people[k].Feet, Bearings.From(people[k].Feet, people[k].At), 0f, people[k].Low, GetProcessDeltaTime());
                    if (i == -60 && people[k].Aims) men[k].Aim(people[k].At);
                }
                if (i is > -20 and < 0) cost.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(screen));
                if (i == 0)
                {
                    usual = cost.Order().ElementAt(cost.Count / 2);
                    cost.Clear();
                    act(men);
                }
                if (i < 0) continue;
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                cost.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(screen));
                if (keep.Contains(i)) GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(_asked.Shots, $"{name}_{i:000}.jpg"), 0.93f);
            }
            GD.Print($"film {name}: card {usual:0.00} ms before it, {cost.Max():0.00} at most, {cost.Average():0.00} on average, {cost.Take(120).Average():0.00} in the first two seconds");
            foreach (var man in men) man.Node.QueueFree();
        }

        Action<SoldierFigure[]> Shoots(Gun gun, int rounds, Vector3 to, Fx.Surface what, Vector3 normal, Color? paint = null, bool hits = false) => men =>
        {
            var muzzle = men[0].Fire(to);
            _ = _effects.Fire(gun, muzzle, Enumerable.Range(0, rounds).Select(r => new Landing(to + new Vector3(0.05f * (r % 2), 0.07f * (r % 3), 0f), what, normal) { Paint = paint }).ToList(),
                gun is Gun.GuardRifle or Gun.EnergyRifle ? MarkSide.Theirs : MarkSide.Ours);
            if (hits) men[1].Hit(muzzle, to, 6);
        };

        var up = Vector3.Up;
        var (east, south) = ((Main(1, 0) - Main(0, 0)).Normalized(), (Main(0, 1) - Main(0, 0)).Normalized());
        var front = Main(-4.6, 6.17, 1.3f);
        var gunner = On(2, 14);
        Vector3 ahead = Flat(front - gunner), beside = ahead.Cross(up);
        Vector3 inside = Main(5, 0.2), wall = Main(-3, -0.88, 1.35f);
        var green = _site.Skin(_plan.Walls.FirstOrDefault(w => w.Id.Contains("corridor-north"))?.Id ?? "", wall, inside)?.Paint;

        // What leaves the muzzle, and what goes by.
        await Scene("muzzle-sun", gunner + ahead * 2f + beside * 1.5f + up * 1.55f, gunner + ahead * 0.45f + up * 1.42f, 40f, brief, Shoots(Gun.Rifle, 4, front, Fx.Surface.Concrete, south), (false, gunner, front, true, false));
        await Scene("muzzle-room", inside - east * 2.3f - south * 0.6f + up * 1.55f, inside - east * 0.45f + up * 1.42f, 40f, brief, Shoots(Gun.Rifle, 4, Main(-9, 0, 1.3f), Fx.Surface.Concrete, east, green), (false, inside, Main(-9, 0, 1.3f), true, false));
        await Scene("shoulder-sun", gunner - ahead * 1.5f + beside * 0.6f + up * 1.95f, front, 32f, brief, Shoots(Gun.Rifle, 5, front, Fx.Surface.Concrete, south), (false, gunner, front, true, false));
        await Scene("beam-sun", gunner + ahead * 3f + beside * 2.2f + up * 1.5f, gunner + ahead * 1.2f + up * 1.42f, 55f, brief, Shoots(Gun.EnergyRifle, 2, front, Fx.Surface.Concrete, south), (true, gunner, front, true, false));
        await Scene("beam-room", Main(-4.6, 0.45, 1.6f), Main(-2.5, -0.5, 1.35f), 50f, brief, Shoots(Gun.EnergyRifle, 2, wall, Fx.Surface.Concrete, south, green), (true, inside, wall, true, false));

        // What it does where it lands.
        await Scene("concrete-sun", front + south * 2.2f - east * 1.3f + up * 0.3f, front, 36f, brief, Shoots(Gun.Rifle, 3, front, Fx.Surface.Concrete, south), (false, gunner, front, true, false));
        await Scene("concrete-room", Main(-5.2, 0.5, 1.6f), wall, 36f, brief, Shoots(Gun.Rifle, 3, wall, Fx.Surface.Concrete, south, green), (false, inside, wall, true, false));
        if (_plan.Props.FirstOrDefault(p => p.Look == "container") is { } box)
        {
            var (a, b) = (Plan.ToWorld(box.Centre, box.TurnDegrees, 0, box.Depth / 2 + 0.03), Plan.ToWorld(box.Centre, box.TurnDegrees, 0, box.Depth / 2 + 6));
            Vector3 steel = On(b.X, b.Z) is var far ? new((float)a.X, _site.GroundAt((float)a.X, (float)a.Z) + 1.3f, (float)a.Z) : default, face = Flat(far - steel);
            await Scene("iron-sun", steel + face * 2.1f + face.Cross(up) * 1.5f + up * 0.2f, steel, 36f, brief, Shoots(Gun.Rifle, 3, steel, Fx.Surface.Metal, face, _site.Skin(box.Id, steel, far)?.Paint), (false, far, steel, true, false));
        }
        await Scene("sand-sun", On(-6, 11) + new Vector3(1.6f, 0.9f, 2f), On(-6, 11, 0.25f), 36f, brief, Shoots(Gun.Rifle, 3, On(-6, 11), Fx.Surface.Dirt, up), (false, On(1, 14), On(-6, 11), true, false));
        var pane = Main(-1.8, 6, 1.6f);
        await Scene("glass-sun", pane + south * 2.6f - east * 1.6f, pane, 46f, brief, _ => _effects.BreakGlass(pane, south, 2.6f, 1.1f, -south));

        // What it does to somebody.
        Vector3 him = On(-1, 8), chest = him + up * 1.25f;
        await Scene("cloth-sun", chest + Flat(gunner - him).Rotated(up, 0.9f) * 2.6f + up * 0.3f, chest, 36f, brief, Shoots(Gun.Rifle, 2, chest + Flat(gunner - him) * 0.16f, Fx.Surface.Body, Flat(gunner - him), hits: true), (false, gunner, chest, true, false), (true, him, gunner, true, false));
        var inner = Main(-3, 0);
        await Scene("cloth-room", Main(-0.6, -0.55, 1.6f), inner + up * 1.25f, 36f, brief, Shoots(Gun.Rifle, 2, inner + up * 1.25f + east * 0.16f, Fx.Surface.Body, east, hits: true), (false, inside, inner + up * 1.25f, true, false), (true, inner, inside, true, false));
        await Scene("plate-room", Main(-0.6, -0.55, 1.6f), inner + up * 1.25f, 36f, brief, Shoots(Gun.Rifle, 2, inner + up * 1.25f + east * 0.18f, Fx.Surface.Armour, east, hits: true), (false, inside, inner + up * 1.25f, true, false), (true, inner, inside, true, false));

        // What the light of a muzzle costs, if it stayed: on and off by turns.
        if (only?.Contains("light") == true)
        {
            var eye = inside - east * 2.3f - south * 0.6f + up * 1.55f;
            lens.At = new LensPose(eye, Mathf.Atan2(east.X, -east.Z), 0.05f, 40f, 0.08f);
            var flash = new OmniLight3D { Position = inside - east * 0.7f + up * 1.4f, OmniRange = 6.1f, OmniAttenuation = 1.3f, LightEnergy = 3f, LightVolumetricFogEnergy = 0f };
            AddChild(flash);
            List<double> with = new(), without = new();
            for (var i = 0; i < 900; i++)
            {
                await Frame();
                _still = 0;
                flash.Visible = i / 15 % 2 == 0;
                if (i > 100 && i % 15 > 4) (flash.Visible ? with : without).Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(screen));
            }
            GD.Print($"film light: {with.Order().ElementAt(with.Count / 2):0.00} ms with it, {without.Order().ElementAt(without.Count / 2):0.00} without");
        }

        // What hangs in the air.
        bool Hall(float x, float z) => Plan.ToWorld(new Point(4, -14), -11, 0, 0) is var c && new Vector2(x - (float)c.X, z - (float)c.Z) is var d && Math.Abs(d.Dot(new(south.X, south.Z))) < 0.9f && Math.Abs(d.Dot(new(east.X, east.Z)) + 3f) < 4f;
        await Scene("smoke-sun", him + new Vector3(3.4f, 1.6f, 4f), him + up * 1.1f, 46f, slow, _ => _effects.SetSmoke("film", him, 3f, 2.6f, (x, z) => new Vector2(x - him.X, z - him.Z).Length() < 3f), (true, him + new Vector3(1.9f, 0f, 1.2f), gunner, true, false));
        await Scene("smoke-room", Main(3.2, -0.3, 1.6f), inner + up * 1.2f, 46f, slow, _ => _effects.SetSmoke("film", inner, 3f, 2.6f, Hall), (true, Main(-1, 0.3), inside, true, false));
        await Scene("gas-room", Main(1.6, -0.3, 1.6f), inner + up * 0.9f, 46f, slow, _ => _effects.SetSmoke("film", inner, 3f, 2.6f, Hall, gas: true), (true, Main(-1.5, 0.3), inside, true, false));
        await Scene("blast-room", Main(2.6, -0.3, 1.6f), Main(-1.6, 0, 1.1f), 46f, slow, men => { _ = _effects.Explode(inner, 4f); men[0].Hit(inner, null, 8); }, (true, Main(-1, 0.35), inside, false, true));
        await Scene("blast-end", Main(7.5, 0.3, 1.6f), Main(0, 0, 1.2f), 46f, slow, men => { _ = _effects.Explode(inner, 4f); men[0].Hit(inner, null, 8); }, (true, Main(3.5, -0.3), inner, false, false));
        await Scene("blast-ready", Main(-5, 5.3, 1.7f), Main(-8.5, 2.6, 1f), 50f, slow, men => { _ = _effects.Explode(Main(-8.6, 2), 4f); men[0].Hit(Main(-8.6, 2), null, 8); }, (true, Main(-7.2, 2.6), Main(-5, 5), false, true));
        await Scene("blast-sun", him + new Vector3(2.6f, 1.5f, 4.4f), him + up * 1f, 46f, slow, men => { _ = _effects.Explode(him + new Vector3(-1.6f, 0f, -1.4f) is var at ? On(at.X, at.Z) : him, 4f); men[0].Hit(at, null, 8); }, (true, him, gunner, true, false));
        GetTree().Quit();
    }
}
