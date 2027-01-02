using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Soldiers;

public partial class SoldierDemo
{
    /// <summary>
    /// <c>--falls --down FOLDER [--only 0,2]</c>: men going down, waiting, turning, taking aim and getting up again, each in another of the ways there are, from behind
    /// and from the side; and how high knees, seat, eyes and muzzle are in each.
    /// </summary>
    private async System.Threading.Tasks.Task Down()
    {
        int[] ways = _args.TryGetValue("only", out string? some) ? some.Split(',').Select(int.Parse).ToArray() : Enumerable.Range(0, Ways.HowMany(true)).ToArray();
        bool drawn = _view != null && DisplayServer.GetName() != "headless";
        const float apart = 1.5f;
        var men = ways.Select((way, i) =>
        {
            Soldier s = Soldier.Create(SoldierLook.Squad(SoldierRole.Scout));
            _stage.AddChild(s); s.ByHand = true; s.SetMood(SoldierMood.Alert); s.PlaceAt(new Vector3((i - (ways.Length - 1) / 2f) * apart, 0, 0), 0); s.LowWay = way;
            return s;
        }).ToArray();
        for (int f = 0; f < 60; f++) foreach (Soldier s in men) s.Advance(1 / 60f);
        float till = Number("till", 15); var slid = new float[men.Length]; var hands = new float[men.Length]; var stood = new Vector3?[men.Length, 2]; var popped = new float[men.Length]; var when = new int[men.Length]; var was = new Vector3[men.Length]; var went = new Vector3[men.Length];
        for (int f = 0; f < till * 60; f++)
        {
            for (int i = 0; i < men.Length; i++)
            {
                Soldier s = men[i];
                if (f == 30) _ = s.SetStance(SoldierStance.Crouched);
                if (f == 360) _ = s.Face(new Vector3(1, 0, -0.7f));
                if (f == 480) _ = s.Face(new Vector3(0, 0, -1));
                if (f == 600) s.AimAt(s.GlobalPosition + new Vector3(0, 1.1f, -20));
                if (f == 720) s.LowerWeapon();
                if (f == 800) _ = s.SetStance(SoldierStance.Standing);
                s.Advance(1 / 60f);
                hands[i] = Mathf.Max(hands[i], s.Errors().Hand);
                for (int side = 0; side < 2; side++)
                {
                    Vector3? sole = s.Sole(side);
                    if (sole is { } at && stood[i, side] is { } set) slid[i] = Mathf.Max(slid[i], new Vector2(at.X - set.X, at.Z - set.Z).Length());
                    else if (sole is { } fresh) stood[i, side] = fresh;
                    if (sole == null) stood[i, side] = null;
                }

                Vector3 hips = s.At(Rig.Pelvis, Vector3.Zero), goes = hips - was[i];
                if (f > 2 && (goes - went[i]).Length() is var pops && pops > popped[i]) (popped[i], when[i]) = (pops, f);
                (was[i], went[i]) = (hips, goes);
                if (f is 345 or 700)
                    GD.Print($"DOWN way {ways[i]} {(f == 345 ? "waits" : "aims ")}: knees L {s.At(Rig.ShinL, Vector3.Zero).Y:0.00} R {s.At(Rig.ShinR, Vector3.Zero).Y:0.00}, seat {hips.Y:0.00}, eyes {s.EyePosition.Y:0.00}, muzzle {s.MuzzlePosition.Y:0.00}, trunk {Mathf.RadToDeg((s.At(Rig.Neck, Vector3.Zero) - hips).AngleTo(Vector3.Up)):0} degrees forward, its middle {(hips.Lerp(s.At(Rig.Neck, Vector3.Zero), 0.55f) - (s.At(Rig.FootL, Vector3.Zero) + s.At(Rig.FootR, Vector3.Zero)) / 2).Z * -100:0} cm before the middle of his feet");
            }

            if (!drawn || f % 4 != 0 || f < Number("from", 0) * 60) continue;
            float half = (men.Length - 1) * apart / 2;
            foreach ((string name, Vector3 cam, Vector3 to, float fov) in new[] { ("a", new Vector3(0.35f, 1.65f, 2.3f + half * 1.0f), new Vector3(0, 0.80f, 0), 40f), ("b", men.Length == 1 ? new Vector3(3.0f, 1.1f, -0.6f) : new Vector3(half + 1.9f, 1.4f, -half * 0.55f - 1.5f), new Vector3(0.25f * half, 0.75f, 0), men.Length == 1 ? 42f : 50f) })
            {
                _camera.Fov = fov; _camera.LookAtFromPosition(cam, to);
                for (int k = 0; k < 2; k++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                System.IO.Directory.CreateDirectory(System.IO.Path.Combine(_args["down"], name));
                _view!.GetTexture().GetImage().SaveJpg(System.IO.Path.Combine(_args["down"], name, $"{f:000}.jpg"), 0.9f);
            }
        }

        for (int i = 0; i < men.Length; i++) { GD.Print($"DOWN way {ways[i]}: slides {slid[i] * 1000:0.0} mm, hands {hands[i] * 100:0.0} cm off, hips jerk {popped[i] * 100:0.0} cm at {when[i] / 60f:0.00} s"); men[i].Free(); }
    }
}
