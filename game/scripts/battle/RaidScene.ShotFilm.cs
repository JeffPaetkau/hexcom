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
/// <c>--film-shots</c>: shots and what they hit, staged at this outpost with men out of its wardrobe, picture by picture into the folder of <c>--shots</c>; and what the
/// graphics card had to do for them. With <c>--fixed-fps 60</c>, so that a picture is a sixtieth of a second.
/// </summary>
public partial class RaidScene
{
    private async void FilmShots()
    {
        Directory.CreateDirectory(_asked.Shots);
        var screen = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(screen, true);
        _camera.ControlsEnabled = false;

        Vector3 On(double x, double z, float up = 0f) => new((float)x, _site.HeightAt((float)x, (float)z) + up, (float)z);
        Vector3 Main(double along, double across, float up = 0f) { var p = Plan.ToWorld(new Point(4, -14), -11, along, across); return On(p.X, p.Z, up); }
        async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        var men = new[] { false, true }.Select(enemy => new SoldierFigure(_wardrobe.All.First(l => (l.Faction == Soldiers.Faction.Enemy) == enemy))).ToArray();
        foreach (var man in men) { AddChild(man.Node); man.Show(Showing.Hidden, 0f); }

        async Task Scene(string name, Gun gun, int rounds, Vector3 feet, Vector3 to, Fx.Surface what, Vector3 normal, Vector3 look, float yaw, float pitch, float away, string? inside = null, Color? paint = null)
        {
            _effects.Clear();
            var man = men[gun is Gun.GuardRifle or Gun.EnergyRifle ? 1 : 0];
            foreach (var other in men) other.Show(other == man ? Showing.Solid : Showing.Hidden, 0f);
            _listenIn = inside;
            var cost = new List<double>();
            var usual = 0.0;
            var muzzle = Vector3.Zero;
            for (var i = -70; i <= 90; i++)
            {
                await Frame();
                _camera.Set(new Vector2(look.X, look.Z), yaw, pitch, away);
                if (i < -60) _camera.Settle();
                man.Drive(feet, Bearings.From(feet, to), 0f, false, GetProcessDeltaTime());
                if (i == -60) man.Aim(to);
                if (i is > -20 and < 0) cost.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(screen));
                if (i == 0)
                {
                    usual = cost.Order().ElementAt(cost.Count / 2);
                    cost.Clear();
                    muzzle = man.Fire(to);
                    _ = _effects.Fire(gun, muzzle, Enumerable.Range(0, rounds).Select(r => new Landing(to + new Vector3(0.06f * r, 0.09f * (r % 3), 0f), what, normal) { Paint = paint }).ToList(),
                        gun is Gun.GuardRifle or Gun.EnergyRifle ? MarkSide.Theirs : MarkSide.Ours);
                }
                if (i < 0) continue;
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                cost.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(screen));
                if ((rounds > 1 && i < 30) || i is 0 or 1 or 2 or 3 or 5 or 8 or 14 or 24 or 40 or 60 or 90) GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(_asked.Shots, $"{name}_{i:00}.jpg"), 0.93f);
            }
            GD.Print($"film {name}: card {usual:0.00} ms before it, {cost.Take(12).Max():0.00} at most in the first twelve pictures, {cost.Skip(12).Average():0.00} after");
        }

        var ops = Main(2.9, 4.9);
        var plaster = Main(-3.84, 5.0, 1.35f);
        var low = Main(-3.84, 5.0, 0.85f);
        var west = (Main(1, 0) - Main(0, 0)).Normalized();
        var south = (Main(0, 1) - Main(0, 0)).Normalized();
        var green = _site.Skin(_plan.Walls.FirstOrDefault(w => w.Id.Contains("ready-ops"))?.Id ?? "", plaster, ops)?.Paint;
        var front = Main(-4.6, 6.17, 1.3f);
        await Scene("room", Gun.Rifle, 1, ops, plaster, Fx.Surface.Concrete, west, Main(0, 4.4), 10f, 30f, 7f, "main", green);
        await Scene("room5", Gun.Rifle, 5, ops, plaster, Fx.Surface.Concrete, west, Main(1.5, 4.6), 10f, 30f, 5f, "main", green);
        await Scene("yard", Gun.GuardRifle, 4, On(2, 20), front, Fx.Surface.Concrete, south, On(2, 6), 25f, 52f, 26f);
        await Scene("muzzle", Gun.Rifle, 1, On(2, 14), front, Fx.Surface.Concrete, south, On(1.5, 12.8), 100f, 20f, 5f);
        await Scene("beam", Gun.EnergyRifle, 1, On(2, 14), front, Fx.Surface.Concrete, south, On(1, 5), 70f, 30f, 14f);
        await Scene("onwall", Gun.Rifle, 1, On(-1, 6), front, Fx.Surface.Concrete, south, front, 40f, 22f, 5f);
        await Scene("onplaster", Gun.Rifle, 1, ops, low, Fx.Surface.Concrete, west, low, 245f, 28f, 5f, "main", green);
        if (_plan.Props.FirstOrDefault(p => p.Look == "container") is { } box)
        {
            var (a, b) = (Plan.ToWorld(box.Centre, box.TurnDegrees, 0, box.Depth / 2 + 0.03), Plan.ToWorld(box.Centre, box.TurnDegrees, 0, box.Depth / 2 + 6));
            var face = On(b.X, b.Z) - On(a.X, a.Z);
            await Scene("onsteel", Gun.Rifle, 1, On(b.X, b.Z), new Vector3((float)a.X, _site.GroundAt((float)a.X, (float)a.Z) + 1.2f, (float)a.Z), Fx.Surface.Metal, (face with { Y = 0 }).Normalized(), new((float)a.X, 0, (float)a.Z),
                Bearings.From(new((float)b.X, 0, (float)b.Z), new((float)a.X, 0, (float)a.Z)) + 40f, 22f, 5f);
        }
        await Scene("onearth", Gun.Rifle, 1, On(-1, 14), On(-6, 11), Fx.Surface.Dirt, Vector3.Up, On(-6, 11), 40f, 25f, 5f);
        GetTree().Quit();
    }
}
