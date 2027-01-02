using System.Linq;
using Godot;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// --cut-test --scenario shot, drawn: what hands can do while the picture is cut to a shot, which is nothing but to end it.
public sealed partial class HandTest
{
    private async System.Threading.Tasks.Task Cuts()
    {
        await Ours();
        var action = _playback.Action!;
        for (var round = 0; round < 2; round++)
        {
            if (_intent.Targets().Count == 0) { GD.Print("hand: nobody to shoot at"); return; }
            await Press(Key.Key1);
            if (_intent.Mode != Mode.Aim) { GD.Print("hand: no more points for a shot"); return; }
            // Aiming turns it so that both are in the picture.
            await Frames(90);
            var (focus, yaw) = (_camera.Focus, _camera.Own.Yaw);
            var (log, cuts) = (_referee.Battle.Log.OfType<ShotFired>().Count(), action.Cuts);
            await Press(Key.Space);
            for (var i = 0; i < 90 && !action.Holding; i++) await Frames(1);
            await Frames(2);
            Check("the shot is cut to", action.Holding && action.Cuts == cuts + 1 && !_hud.Visible, $"{action.Cuts - cuts} cuts, {action.Blocked} without a place, the interface {(_hud.Visible ? "there" : "away")}");
            if (!action.Holding) return;
            await Frames(20);
            var (orders, mode, who) = (_referee.View.LogLength, _intent.Mode, _intent.Chosen);
            if (round == 0)
            {
                await Press(Key.Backspace);
                await Press(Key.Key4);
                Check("keys do nothing there", action.Holding && _intent.Mode == mode && _intent.Chosen == who && _referee.View.LogLength >= orders, $"{_intent.Mode}, holding {action.Holding}");
                await Click(new Vector2(400f, 400f));
                Check("a click ends it and gives no order", !action.Holding && _intent.Chosen == who, $"holding {action.Holding}");
            }
            else
            {
                var began = Time.GetTicksMsec();
                while (action.Holding && Time.GetTicksMsec() - began < 8000) await Frames(1);
                Check("and left alone it ends by itself", Time.GetTicksMsec() - began < 5000, $"{(Time.GetTicksMsec() - began) / 1000.0:0.0} s");
            }
            await Told();
            Check("then the interface is there, and his turn goes on", _hud.Visible && _intent.Open && _referee.Battle.Log.OfType<ShotFired>().Count() > log, $"{_intent.Mode}");
            Check("and the camera is as it was turned", Mathf.Abs(Mathf.AngleDifference(yaw, _camera.Own.Yaw)) < 0.02f && _camera.Lens.GlobalPosition.DistanceTo(_camera.Own.At) < 0.05f, $"{yaw:0.00} {_camera.Own.Yaw:0.00}, {Flat(new Vector3(focus.X - _camera.Focus.X, 0, focus.Z - _camera.Focus.Z)):0.0} m on");
        }
    }
}
