using System;
using Godot;
using Hexcom.Game.Interface;

namespace Hexcom.Game.Play;

/// <summary>
/// The mouse looks for him: on our own turn, with the camera behind his head, the pointer is put away and the hand moves the lens. Whatever wants the pointer
/// gets it back by itself: a page, a question, the end, others who act, another window, and Alt for the bar (Look.Alt.cs).
/// </summary>
public sealed partial class Look : Node
{
    /// <summary>Degrees for each pixel of the hand's way, with the slider in the middle.</summary>
    private const float PerPixel = 0.075f;

    /// <summary>How far down he looks at first, degrees: his next step is in the picture, and the horizon.</summary>
    private const float Treads = 14f;

    private readonly Intent _intent;
    private readonly HeadCamera _head;
    private readonly Cast _cast;
    private readonly BattleHud _hud;
    private readonly bool _real;
    private readonly Regard _regard = new();
    private Vector2 _moved;
    private bool _took;
    private float _turnedAway, _settles;
    private int? _whom, _watched;

    /// <param name="real">The pointer is a person's, and is put away. Nothing that runs by itself may ever take it: the desk it lies on is somebody's.</param>
    public Look(Intent intent, HeadCamera head, Cast cast, BattleHud hud, bool real)
    {
        (_intent, _head, _cast, _hud, _real) = (intent, head, cast, hud, real);
        Listen(true);
    }

    /// <summary>How far the lens goes for the same way of the hand, 0 to 1.</summary>
    public float Quickness { get; set; } = 0.5f;

    /// <summary>For each pixel, as the slider has it.</summary>
    public float Degrees => PerPixel * Mathf.Lerp(0.35f, 2.6f, Quickness * Quickness + 0.12f);

    /// <summary>The hand looks, and there is no pointer.</summary>
    public bool Caught { get; private set; }

    /// <summary>Where he looks by the hand, degrees, or null while his body says it.</summary>
    public float? Heading { get; private set; }

    /// <summary>The hand has gone away from the one he aims at: the lens is not held on him any more.</summary>
    public bool Strayed { get; private set; }

    /// <summary>For the tests: as if another window had been clicked.</summary>
    public bool Elsewhere { get; set; }

    public override void _Input(InputEvent @event)
    {
        if (Alt(@event)) { GetViewport().SetInputAsHandled(); return; }
        if (Caught && @event is InputEventMouseMotion motion) _moved += motion.ScreenRelative == Vector2.Zero ? motion.Relative : motion.ScreenRelative;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut || what == NotificationWMWindowFocusOut)
        {
            // Let go of in another window, a key is never told to have come up.
            Forget();
            Release();
            _intent?.LetGo();
        }
    }

    public override void _ExitTree() { Listen(false); Release(); }

    /// <param name="his">The turn is one of ours, the battle goes on and nothing lies over it.</param>
    public void Step(float delta, bool his)
    {
        var looks = his && _head.Holding && _intent.Active is { } id && _head.Whom == id && _cast.Of(id) is { Down: false };
        if (!looks || _intent.Offer is not null || _hud.PageOpen) _kept = false;
        var catches = looks && _intent.Offer is null && !_hud.PageOpen && !Points && !Elsewhere && (!_real || GetWindow().HasFocus());
        var asked = Caught && !catches && looks && Points;
        if (catches != Caught) (_moved, Caught) = (Vector2.Zero, catches);
        _hud.Caught = Caught;
        // Only what was taken here is given back: from above the camera takes the pointer for a moment too.
        if (_real && Caught && !_took) (Input.MouseMode, _took) = (Input.MouseModeEnum.Captured, true);
        else if (!Caught) Release();
        if (asked) Offered();

        if (!looks)
        {
            (Heading, _head.Heading, _head.Tilting, _intent.Heading, _intent.Urge, _whom, Strayed) = (null, null, null, null, 0, null, false);
            return;
        }
        var him = _cast.Of(_intent.Active!.Value)!;
        var hand = _moved * Degrees;
        _moved = Vector2.Zero;
        hand.X += ToTheGap(delta, hand.X);

        // Told to aim at somebody he looks there by himself, until the hand goes elsewhere.
        var aims = _intent.Mode == Mode.Aim ? _intent.Target : null;
        if (aims != _watched || aims is null)
        {
            if (!(Strayed && aims is not null && _intent.HoverUnit == aims)) (Strayed, _turnedAway) = (false, 0);
            _watched = aims;
        }
        _turnedAway = Mathf.MoveToward(_turnedAway + hand.Length(), 0, 4f * delta);
        if (aims is not null && _turnedAway > 2.5f) Strayed = true;
        _intent.OnMark = aims is not null && !Strayed;

        // His turn has only begun, and the lens is still on its way to where he faces: it may finish that, unless the hand is quicker.
        if (_whom != him.Id) _settles = 0.8f;
        var arrives = _settles > 0 && hand == Vector2.Zero && aims is null && Mathf.Abs(Bearings.Difference(_head.Line.Bearing, him.Bearing)) > 1f;
        if (arrives) _settles -= delta;
        // Sent a whole way he turns at every corner of it, and the lens goes with him as it does while others act: held to his neck it would be dragged round.
        var sent = !_intent.Stepping && Engine.GetProcessFrames() - him.MovedOn < 3;
        if (sent) _settles = 0.8f;
        if (_whom != him.Id || arrives || sent || aims is not null && !Strayed)
        {
            _whom = him.Id;
            var (bearing, tilt) = _head.Line;
            _regard.Take(bearing, tilt);
            if (aims is not null) _settles = 0;
            (_head.Heading, _head.Tilting) = (null, null);
            (Heading, _intent.Heading, _intent.Urge) = (_regard.Bearing, _regard.Bearing, 0);
            return;
        }
        var size = GetViewport().GetVisibleRect().Size;
        _regard.Free = Regard.FreeFor(Mathf.RadToDeg(2f * Mathf.Atan(Mathf.Tan(Mathf.DegToRad(HeadCamera.FieldOfView / 2f)) * size.X / size.Y)));
        // With him it begins looking at the ground before his feet, unless the hand is quicker.
        if ((_settles -= delta) > 0 && hand == Vector2.Zero) _regard.Hand(0, Mathf.Clamp(Treads - _regard.Tilt, -25f * delta, 25f * delta));
        else if (hand != Vector2.Zero) _settles = 0;
        // With something to throw in his hand up and down is how far, and the lens keeps to where that comes down.
        if (_intent.Throws) _intent.Reaches(-hand.Y);
        _regard.Hand(hand.X, _intent.Throws ? ToTheLanding(delta) : hand.Y);
        _regard.Carried(_intent.TurnsByKey);
        _regard.Step(delta, him.Bearing, _intent.Faces ?? him.Wanted, _intent.MayTurn);
        (Heading, _head.Heading, _head.Tilting) = (_regard.Bearing, _regard.Bearing, _regard.Tilt);
        (_intent.Heading, _intent.Urge) = (_regard.Bearing, _regard.Way);
    }

    /// <summary>With his eye to a gap he looks straight in at first, wherever he looked before. The hand may take over at any time.</summary>
    private float ToTheGap(float delta, float hand)
    {
        if (_intent.LooksIn is not { } at) { _inFor = 0.35f; return 0; }
        var off = Bearings.Difference(_regard.Bearing, at);
        if (hand != 0 || _inFor <= 0 || Mathf.Abs(off) < 0.3f) { _intent.LooksIn = null; return 0; }
        var by = off * Mathf.Min(1, delta / _inFor);
        _inFor -= delta;
        return by;
    }

    private float _inFor;

    /// <summary>So far under the middle of the picture it comes down, degrees: above it there is the room for the arc, and below the row of orders.</summary>
    private const float Under = 9f;

    private float ToTheLanding(float delta)
    {
        if (_intent.Landing is not { } at || GetViewport().GetCamera3D() is not { } lens) return 0;
        var by = lens.GlobalPosition - at;
        var wants = Mathf.RadToDeg(Mathf.Atan2(by.Y, Mathf.Max(1f, new Vector2(by.X, by.Z).Length()))) - Under;
        return (wants - _regard.Tilt) * (1 - Mathf.Exp(-delta / 0.12f));
    }

    private void Release()
    {
        Caught = _hud.Caught = false;
        if (!_took) return;
        _took = false;
        Input.MouseMode = Input.MouseModeEnum.Visible;
    }
}
