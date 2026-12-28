using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Game.Interface;
using Environment = Godot.Environment;

namespace Hexcom.Game.Play;

/// <summary>
/// A picture for each of our four, seen from behind his head. Whoever is up has the whole screen; as his turn ends it shrinks to its quarter, and what the
/// others do is seen in all four at once, by whoever sees it. Then the next one's grows. Each has his quarter for the whole raid.
/// </summary>
/// <remarks>
/// The whole screen is drawn by the window's own viewport, sharp and with everything that hangs on it. The quarters have viewports of their own, and
/// while there are any the window's draws no world. One that grows is therefore a quarter seen large until it is there, for less than half a second.
/// </remarks>
public sealed partial class FourViews : Node
{
    /// <summary>Seconds from a quarter to the whole screen and back.</summary>
    private const double Grows = 0.4;

    /// <summary>What is grown stays over the sharp picture for so long and fades, seconds: that one has to settle first.</summary>
    private const double Fades = 0.16;

    /// <summary>So long after something happened in a picture it is still drawn every frame, seconds.</summary>
    private const double Lively = 1.2;

    /// <summary>How long he goes on looking to where something was, seconds.</summary>
    private const double Looks = 2.2;

    /// <summary>Whoever is shot down is still seen from for so long, seconds: then there is nothing to see through him.</summary>
    private const double Dies = 0.6;

    /// <summary>The bits of what stands in the picture that belong to one view each: see <see cref="Cast.Views"/>.</summary>
    public const int FirstBit = SiteView.FirstViewBit;

    private sealed class One
    {
        public required int Id;
        public required int Place;
        public required HeadCamera Eye;
        public required SubViewport View;
        public required Camera3D Lens;
        public required TextureRect Pane;
        public double Owed = 1, Busy, Look, Gone;
        public bool Dark, Drawn, Covered;
        public int Draws;
        public uint Bit => 1u << (FirstBit + Place);
    }

    private readonly Stage _stage;
    private readonly Cast _cast;
    private readonly HeadCamera _head;
    private readonly SiteView _site;
    private readonly BattleHud _hud;
    private readonly CanvasLayer _layer = new() { Layer = -1 };
    private readonly List<One> _all = new();
    private One? _big;
    private double _grown, _fading;
    private bool _was;
    private long _count, _frames;
    private double _split;
    private double _pace = 1 / 60.0;

    public FourViews(Stage stage, Cast cast, HeadCamera head, TacticalCamera camera, SiteView site, BattleHud hud)
    {
        Name = "FourViews";
        (_stage, _cast, _head, _site, _hud) = (stage, cast, head, site, hud);
        AddChild(_layer);
        foreach (var own in stage.Own.OrderBy(o => o.Id).Take(4))
        {
            var place = _all.Count;
            var view = new SubViewport { Name = $"View {place}", RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, HandleInputLocally = false, UseTaa = true, PositionalShadowAtlasSize = 4096 };
            AddChild(view);
            var lens = new Camera3D { Fov = 50, Near = 0.05f, Far = 20000f };
            view.AddChild(lens);
            lens.MakeCurrent();
            var pane = new TextureRect { Texture = view.GetTexture(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
            _layer.AddChild(pane);
            var one = new One { Id = own.Id, Place = place, Eye = new HeadCamera(camera, site), View = view, Lens = lens, Pane = pane };
            one.Eye.Covers = inside => one.Covered = inside;
            // All that is anybody's, and of the men only those he sees.
            lens.CullMask = 0xFFFFFu & ~SiteView.ViewLayers | one.Bit;
            _all.Add(one);
        }
    }

    /// <summary>The player sees through his soldiers, so there are four; from above there is one.</summary>
    public bool Works => _started && _head.Holding && _all.Count > 0;

    /// <summary>There are several pictures on the screen now, or one on its way.</summary>
    public bool Split => Works && _was && (_big is null || _grown < 1);

    /// <summary>One grows or shrinks, or is about to: nothing new begins meanwhile and nothing can be ordered.</summary>
    public bool Changing => Works && (!_was || Wanted != _big?.Id || _big is not null && _grown < 1);

    /// <summary>Whoever of ours is asked something out of turn: he has the whole screen for it.</summary>
    public Func<int?> Asked { get; init; } = () => null;

    /// <summary>Nobody is watching.</summary>
    public bool Instant { get; init; }

    /// <summary>How large a share of its pixels each picture is worked out with.</summary>
    public Func<float> Sharpness { get; init; } = () => 1f;

    private bool _started;

    /// <summary>The window's own picture is empty: the quarters cover it.</summary>
    public bool Blanked { get; private set; }

    private Camera3D? _emptied;
    private (uint Mask, Environment? Air, float Far) _full;
    private readonly Environment _nothing = new() { BackgroundMode = Environment.BGMode.Color, BackgroundColor = Colors.Black };

    /// <summary>
    /// Empty and not switched off. Switched off for some seconds it took the card up to 0.7 s to have it again, at the very moment when the next one is up;
    /// a picture with nothing in it costs next to nothing.
    /// </summary>
    private void Blank(bool on)
    {
        if (on == Blanked) return;
        if (on)
        {
            if (GetViewport().GetCamera3D() is not { } lens) return;
            _emptied = lens;
            _full = (lens.CullMask, lens.Environment, lens.Far);
            (lens.CullMask, lens.Environment, lens.Far) = (0, _nothing, 1f);
        }
        else if (IsInstanceValid(_emptied)) (_emptied!.CullMask, _emptied.Environment, _emptied.Far) = _full;
        Blanked = on;
    }

    /// <summary>Who has or is to have the whole screen; nobody while others act.</summary>
    private int? Wanted => (Asked() ?? _stage.Active) is { } id && _all.Any(o => o.Id == id && !o.Dark) && _stage.OwnOf(id) is { InPlay: true } ? id : null;

    private One? Of(int? id) => _all.FirstOrDefault(o => o.Id == id);

    // ---- what happens ----

    /// <summary>Something there is worth seeing: in whose picture it is, that one is drawn every frame for a while.</summary>
    public void Stir(Vector3 at)
    {
        foreach (var one in _all)
            if (!one.Dark && one.Lens.GlobalPosition.DistanceTo(at) < 90f && one.Lens.IsPositionInFrustum(at)) one.Busy = Lively;
    }

    /// <summary>He looks there for a moment, or takes aim at it.</summary>
    public void Look(int own, Vector3 at, bool aims = false)
    {
        if (Of(own) is not { Dark: false } one) return;
        one.Eye.Look(at, aims);
        (one.Look, one.Busy) = (Looks, Lively);
    }

    /// <summary>Everybody told to look has it before him.</summary>
    public bool Looking => _all.All(o => o.Dark || o.Eye.Ready);

    // ---- every frame ----

    /// <param name="hurry">Times as fast.</param>
    public void Step(double delta, bool started, float hurry, float rate)
    {
        _started = started;
        _count++;
        _pace = Mathf.Lerp(_pace, delta, 0.05);
        foreach (var one in _all) Fade(one, delta);
        if (!Works)
        {
            if (_was) Leave();
            return;
        }

        var wanted = Of(Wanted);
        if (!_was)
        {
            // Come back from above, or the raid begins: there at once.
            _was = true;
            (_big, _grown, _fading) = (wanted, wanted is null ? 0 : 1, 0);
            if (wanted is null) foreach (var one in _all) Begin(one);
            else _head.Follow(_cast.Of(wanted.Id));
        }
        else if (_big is not null && _big == wanted)
        {
            if (_grown < 1 && (_grown = Instant ? 1 : Math.Min(1, _grown + delta * hurry / Grows)) >= 1)
            {
                _head.Adopt(_big.Eye);
                _fading = Instant ? 0 : Fades;
            }
        }
        // He has gone down whose eyes these were: the whole picture stays with him for a last look, and is then no longer his to shrink.
        else if (_big is not null && _grown >= 1 && _head.Looking) { }
        else if (_big is { Dark: true }) (_big, _grown) = Quarters(wanted);
        else if (_big is not null)
        {
            if (_grown >= 1)
            {
                // The one that shrinks goes on from the very place the whole picture had; the others are taken up where they are now.
                foreach (var one in _all) Begin(one);
                _big.Eye.Adopt(_head);
                _grown = 0.9999;
            }
            else if ((_grown = Instant ? 0 : _grown - delta * hurry / Grows) <= 0) (_big, _grown) = (wanted, 0);
        }
        else if (wanted is not null) (_big, _grown) = (wanted, 0);

        _head.Lent = Split ? (_big ?? Of(_head.Whom) ?? _all[0]).Eye : null;
        foreach (var one in _all) one.Eye.Speed = rate;
        Draw(delta);
        Show();
        _fading -= delta;
    }

    /// <summary>From the whole picture to the quarters at once.</summary>
    private (One?, double) Quarters(One? next)
    {
        if (_grown >= 1) foreach (var one in _all) Begin(one);
        return (next, 0);
    }

    /// <summary>Seen through afresh.</summary>
    private void Begin(One one)
    {
        if (_cast.Of(one.Id) is not { } him) return;
        one.Eye.Switch(true);
        one.Eye.Follow(him);
        one.Eye.Look(null);
        one.Eye.Settle();
        (one.Owed, one.Drawn, one.Busy, one.Look) = (1, false, 0.3, 0);
    }

    /// <summary>How long he has been out of it.</summary>
    private void Fade(One one, double delta)
    {
        one.Busy -= delta;
        if (one.Look > 0 && (one.Look -= delta) <= 0) one.Eye.Look(null);
        if (_stage.OwnOf(one.Id) is not { InPlay: false } own) { (one.Dark, one.Gone) = (false, 0); return; }
        one.Dark = own.Left || (one.Gone += delta) > Dies;
    }

    /// <summary>
    /// Which of them are drawn now. Where something happens every frame, unless it is in three or four of them; the others take turns, every second frame or
    /// third, and never fewer than twenty times a second.
    /// </summary>
    private void Draw(double delta)
    {
        var ready = _big is null || _big.Drawn;
        Blank(Split && ready);
        if (!Split) return;
        (_split, _frames) = (_split + delta, _frames + 1);

        foreach (var one in _all)
            if (!one.Dark && _cast.All.Any(a => a.Showing != Showing.Hidden && Engine.GetProcessFrames() - a.MovedOn <= 1 && (a.Id == one.Id || a.Side == Rules.Side.Hostile && Sees(one, a)))) one.Busy = Math.Max(one.Busy, 0.3);

        var lively = _all.Count(o => !o.Dark && o.Busy > 0);
        var rest = lively is 1 or 2 && _pace < 1 / 56.0 ? 3 : 2;
        var size = Size();
        // The first frame is the shrinking one's alone, over the whole screen: the others are made ready behind it.
        var behind = 0;
        foreach (var one in _all.OrderBy(o => o == _big ? 0 : 1))
        {
            one.Owed += delta;
            if (one.Dark) continue;
            var due = one == _big && _grown > 0 || !one.Drawn && ready && behind++ < 2 || one.Drawn && (one.Busy > 0 && lively <= 2 || (_count + one.Place) % rest == 0 || one.Owed > 0.047);
            if (!due || !one.Drawn && one != _big && !ready) continue;
            if (one.View.Size != size) one.View.Size = size;
            var share = Sharpness();
            one.View.Scaling3DMode = share < 0.99f ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear;
            one.View.Scaling3DScale = share;
            if (one.Eye.Carry((float)Math.Min(one.Owed, 0.1), default) is { } pose) TacticalCamera.Put(one.Lens, pose);
            one.View.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
            (one.Owed, one.Drawn) = (0, true);
            one.Draws++;
        }
    }

    private Vector2I Size() => (GetWindow().Size / 2).Max(new Vector2I(16, 16));

    private bool Sees(One one, Actor who) => who.Down || _stage.ContactOf(one.Id, who.Id) is { InView: true };

    private void Show()
    {
        var screen = GetViewport().GetVisibleRect().Size;
        var whole = Mathf.SmoothStep(0f, 1f, (float)_grown);
        var frames = new List<ViewFrame>();
        foreach (var one in _all.OrderBy(o => o == _big ? 1 : 0))
        {
            var quarter = new Rect2(one.Place % 2 * 0.5f, one.Place / 2 * 0.5f, 0.5f, 0.5f);
            var at = one != _big ? quarter : new Rect2(quarter.Position * (1 - whole), quarter.Size.Lerp(Vector2.One, whole));
            one.Pane.Visible = one.Drawn && !one.Dark && (Split && Blanked || one == _big && _fading > 0);
            one.Pane.Modulate = new Color(1, 1, 1, Split ? 1 : Mathf.Clamp((float)(_fading / Fades), 0, 1));
            (one.Pane.Position, one.Pane.Size) = (at.Position * screen, at.Size * screen);
            _layer.MoveChild(one.Pane, -1);
            frames.Add(new ViewFrame(one.Id.ToString(), at, one.Dark ? null : one.Lens, one == _big ? whole : 0f));
        }
        _hud.Views = Split ? frames : Array.Empty<ViewFrame>();

        _cast.Views = Split ? _all.Select(o => (o.Id, o.Dark ? 0u : o.Bit, o.Covered)).ToList() : null;
        _site.Eyes = Split ? _all.Where(o => !o.Dark && o.Drawn).Select(o => (o.Lens.GlobalPosition, -o.Lens.GlobalBasis.Z, o.Lens.Fov)).ToList() : null;
    }

    /// <summary>The view from above.</summary>
    private void Leave()
    {
        _was = false;
        _head.Lent = null;
        _head.Settle();
        Blank(false);
        foreach (var one in _all)
        {
            one.Pane.Visible = false;
            one.Eye.Switch(false, false);
        }
        _hud.Views = Array.Empty<ViewFrame>();
        (_cast.Views, _site.Eyes) = (null, null);
    }

    /// <summary>The window's viewport outlives the battle.</summary>
    public override void _ExitTree() => Leave();

    /// <summary>Once behind the briefing: the card makes ready what it draws a picture with when it is first asked to.</summary>
    public void Warm()
    {
        foreach (var one in _all)
        {
            one.View.Size = Size();
            one.View.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        }
    }

    /// <summary>For checks.</summary>
    public (bool Drawn, bool Dark, Transform3D Lens, uint Bit) State(int own) => Of(own) is { } one ? (one.Drawn, one.Dark, one.Lens.GlobalTransform, one.Bit) : default;

    public double Oldest => _all.Where(o => o is { Dark: false, Drawn: true }).Select(o => o.Owed).DefaultIfEmpty(0).Max();

    /// <summary>How often each quarter was drawn while there were four, times a second.</summary>
    public string Rates() => $"{_frames / Math.Max(_split, 0.001):0} frames a second with four, of the quarters {string.Join(", ", _all.Select(o => $"{o.Draws / Math.Max(_split, 0.001):0}"))}";

    public int? Whole => Works && !Split ? _big?.Id : null;
}
