using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Interface;

// Everybody in the order of play, somebody leaving it, and four pictures at once: made up here, for looking at.
public partial class HudDemo
{
    private Action? _after;
    private CanvasLayer? _four;

    private static readonly TurnSlot[] Everybody =
    {
        Order[0], Unfound("u1"), Order[1], Order[2], Unfound("u2"), Unfound("u3"), Order[3], Order[4],
        Unfound("u4") with { StartsRound = true }, Order[6], new() { Id = "officer", Name = "Officer", Side = HudSide.Theirs, Mind = Mind.KnowsWhere }, Unfound("u5"), Unfound("u6"), Order[7],
    };

    private static TurnSlot Unfound(string id) => new() { Id = id, Name = "Unknown", Side = HudSide.Theirs, Unfound = true };

    private HudState Falls(HudState state, string who, float after)
    {
        state = state with { Order = Everybody, UnknownsMayAct = false };
        var then = state with { Order = Everybody.Select(s => s.Id == who ? s with { Down = true } : s).ToArray() };
        _after = () => { _hud.Show(then); _hud.Pass(after); };
        return state;
    }

    private void Single()
    {
        _after = null;
        _hud.Views = Array.Empty<ViewFrame>();
        _four?.QueueFree();
        _four = null;
        _hud.Shoulder = false;
        _camera.Current = true;
    }

    /// <summary>From behind one of them, with a ring where he would step.</summary>
    private HudState Steps(HudState state, string moment)
    {
        _hud.Shoulder = true;
        var camera = new Camera3D { Fov = 55, Far = 300 };
        _four = new CanvasLayer();
        AddChild(_four);
        _four.AddChild(camera);
        var (head, toward) = (_heads["kade"] + Vector3.Up * 0.25f, new Vector3(-7, 0.6f, -6));
        var ahead = ((toward - head) with { Y = 0 }).Normalized();
        camera.LookAtFromPosition(head - ahead * 1.3f + ahead.Cross(Vector3.Up) * 0.45f, toward, Vector3.Up);
        _hud.Views = new[] { new ViewFrame("kade", new Rect2(0, 0, 1, 1), camera, 1) };
        camera.Current = true;
        var at = (_heads["kade"] with { Y = 0.02f }) + ahead * 1.6f;
        Path(at, at + ahead * 0.01f);
        var step = new StepView { At = at, Cost = 7, Heard = 6, Paces = new[] { ("Crouched", "crouch"), ("Walk", "walk"), ("Run", "run") }, Pace = "Walk" };
        return state with
        {
            Order = Everybody, UnknownsMayAct = false,
            Step = moment switch
            {
                "step-seen" => step with { Cost = 17, Why = "uphill", Heard = 12, Pace = "Run", Danger = "Sentry 1 would see him", Sure = true },
                "step-asks" => step with { Cost = 14, Asks = "W again: climb over", Danger = "Sentry 1 might see him" },
                "step-none" => step with { Cost = null, Refusal = "A wall is in the way" }, _ => step,
            },
        };
    }

    private HudState Four(HudState state, string moment)
    {
        var screen = _hud.Screen;
        _four = new CanvasLayer { Layer = 1 };
        AddChild(_four);
        var whole = moment == "four-grow" ? 0.55f : 0f;
        var frames = new List<ViewFrame>();
        foreach (var (id, i, toward) in new[] { ("reyes", 0, new Vector3(4, 1, -9)), ("kade", 1, new Vector3(-7, 1, -6)), ("ito", 2, new Vector3(5, 1, -4)), ("voss", 3, new Vector3(0, 1, -7)) }.OrderBy(v => v.Item2 == 1))
        {
            var quarter = new Rect2(i % 2 * 0.5f, i / 2 * 0.5f, 0.5f, 0.5f);
            var grown = id == "kade" ? whole : 0;
            var at = new Rect2(quarter.Position.Lerp(Vector2.Zero, grown), quarter.Size.Lerp(Vector2.One, grown));
            var down = moment == "four-down" && id == "ito";
            Camera3D? camera = null;
            if (!down)
            {
                var port = new SubViewport { Size = new Vector2I(960, 540), RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
                _four.AddChild(port);
                var head = _heads[id] + Vector3.Up * 0.25f;
                var back = (head - toward) with { Y = 0 };
                camera = new Camera3D { Fov = 55, Far = 300, Current = true };
                port.AddChild(camera);
                camera.LookAtFromPosition(head + back.Normalized() * 1.3f + back.Normalized().Cross(Vector3.Up) * -0.4f, toward, Vector3.Up);
                _four.AddChild(new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Texture = port.GetTexture(), Position = at.Position * screen, Size = at.Size * screen });
            }
            frames.Add(new ViewFrame(id, at, camera, grown));
        }
        _hud.Views = frames;
        if (moment == "four-down") _after = () => _hud.Pass(1);
        return state with
        {
            Phase = whole > 0 ? HudPhase.Busy : HudPhase.Others, Order = whole > 0 ? Everybody.Skip(3).Concat(Everybody.Take(3)).ToArray() : Everybody.Skip(2).Concat(Everybody.Take(2)).ToArray(), UnknownsMayAct = false,
            Quarters = new QuarterView[]
            {
                new() { Id = "reyes", Name = "Reyes", Hp = 38, HpMax = 70, State = "overwatch", Sees = new[] { "r2", "gate2" }, Notices = "Sentry 2 moves" },
                new() { Id = "kade", Name = "Kade", Hp = 60, HpMax = 60, State = "crouching", Sees = new[] { "gate1" } },
                new() { Id = "ito", Name = "Ito", Hp = 18, HpMax = 80, State = "under fire", Grave = true, Sees = new[] { "gate2" }, Signal = moment == "four-down" ? Signal.Down : Signal.Live },
                new() { Id = "voss", Name = "Voss", Hp = 60, HpMax = 60, State = "ambush", Notices = "steps, close by", ByEar = true, Signal = moment == "four-down" ? Signal.Out : Signal.Live },
            },
        };
    }
}
