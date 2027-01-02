using System;
using System.Collections.Generic;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>A place on a part that answers the mouse.</summary>
/// <param name="Id">Its name within the part, for lighting it.</param>
/// <param name="Click">What a click does, or null for a place that only shows something.</param>
public sealed record HudZone(Rect2 At, string Id, Action? Click);

/// <summary>A number that goes to its goal over a moment instead of jumping.</summary>
public struct Eased
{
    public float Value;
    public float Goal;

    /// <summary>Move on by a frame; true while still on the way.</summary>
    public bool Step(float delta, float quickness = 14f)
    {
        if (Mathf.Abs(Goal - Value) < 0.001f * Mathf.Max(1f, Mathf.Abs(Goal))) { Value = Goal; return false; }
        Value = Mathf.Lerp(Value, Goal, 1f - Mathf.Exp(-quickness * delta));
        return true;
    }

    public void Snap(float to) => Value = Goal = to;
}

/// <summary>
/// One part of the interface: draws itself from the state, slides in and out, and says which places on it can be clicked.
/// The mouse is handled in one place, <see cref="BattleHud"/>, so no part takes clicks that belong to the battlefield.
/// </summary>
public abstract partial class HudPart : Control
{
    protected readonly HudGlass Glass = new();
    protected HudState State = new();
    private Eased _reveal;
    private bool _dirty = true, _behind;

    protected HudPart()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddChild(Glass);
        Visible = false;
    }

    public BattleHud Hud { get; set; } = null!;

    /// <summary>Whether the part should be on the screen; it slides rather than blinks.</summary>
    public bool Wanted { get => _reveal.Goal > 0.5f; set => _reveal.Goal = value ? 1f : 0f; }

    /// <summary>How far in it is, 0 to 1.</summary>
    public float Reveal => _reveal.Value;

    /// <summary>Where it comes from, in units off its place.</summary>
    protected Vector2 Slide = new(0, 14);

    /// <summary>Its place when fully in.</summary>
    public Rect2 Home { get; protected set; }

    public List<HudZone> Zones { get; } = new();

    /// <summary>The zone the cursor is on, or null.</summary>
    public string? Hot { get; private set; }

    /// <summary>False for a part drawn straight on the battlefield, where a click between its zones belongs to the battlefield.</summary>
    public virtual bool Solid => true;

    /// <summary>How opaque it is when fully in; lowered while the player cannot use it.</summary>
    protected float Strength = 1f;

    public void Take(HudState state)
    {
        State = state;
        Wanted = Wants(state);
        Dirty();
    }

    protected abstract bool Wants(HudState state);

    /// <summary>Set <see cref="Home"/> for a screen of this size, in units.</summary>
    public abstract void Arrange(Vector2 screen);

    protected abstract void Paint();

    /// <summary>Anything that moves by itself; return true while it does.</summary>
    protected virtual bool Animate(float delta) => false;

    public void Dirty() => _dirty = true;

    public void SetHot(string? id)
    {
        if (Hot == id) return;
        Hot = id;
        Dirty();
    }

    public HudZone? ZoneAt(Vector2 at)
    {
        if (!Visible || !Wanted) return null;
        for (var i = Zones.Count - 1; i >= 0; i--)
            if (Zones[i].At.HasPoint(at - Position)) return Zones[i];
        return null;
    }

    public virtual bool Covers(Vector2 at) => Solid && Visible && Wanted && new Rect2(Position, Size).HasPoint(at);

    /// <summary>Come in again from nothing.</summary>
    protected void Restart() => _reveal.Value = 0;

    /// <summary>Skip every slide, for a picture.</summary>
    public virtual void Settle() { _reveal.Snap(_reveal.Goal); Dirty(); }

    public override void _Process(double delta)
    {
        using var part = Stalls.Of("hud.part");
        var step = Mathf.Min((float)delta, 0.05f);
        var moving = _reveal.Step(step, 18f);
        // Nothing of the battle shows through a page, and nothing on it grows old behind one.
        var behind = Hud.Covered && this is not HudScreen;
        _dirty |= behind != _behind;
        _behind = behind;
        Visible = _reveal.Value > 0.01f && (!behind || Hud.Rehearsing);
        if (!Visible) return;

        // A page on its way out is painted no more: the first frames of a battle have enough to do.
        var leaves = this is HudScreen && !Wanted;
        var changed = !leaves && Animate(step);
        if (moving || changed || _dirty)
        {
            // A page comes in by growing less transparent, and for that it need not be drawn again.
            changed |= _dirty || this is not HudScreen;
            _dirty = false;
            Arrange(Hud.Screen);
            Position = Home.Position + Slide * (1f - _reveal.Value);
            Size = Home.Size;
            Modulate = new Color(1, 1, 1, behind ? 0.003f : _reveal.Value * Strength);
            if (changed && !leaves) QueueRedraw();
        }
    }

    /// <summary>Time all parts together have spent drawing, for the demo to report.</summary>
    public static double Spent { get; set; }

    /// <summary>How many parts have been drawn since the demo last asked.</summary>
    public static int Draws { get; set; }

    public override void _Draw()
    {
        using var part = Stalls.Of(Stalls.On ? $"hud.{GetType().Name}" : "");
        var began = Time.GetTicksUsec();
        Draws++;
        Zones.Clear();
        Paint();
        Spent += (Time.GetTicksUsec() - began) / 1000.0;
    }

    /// <summary>A line that names somebody: pointed at, the camera goes over to him. Light behind it says so.</summary>
    protected void Named(Rect2 at, System.Collections.Generic.IReadOnlyList<string> who)
    {
        if (who.Count == 0) return;
        if (Hot == BattleHud.Name + who[0]) DrawRect(at, new Color(1, 1, 1, 0.08f));
        Zone(at, BattleHud.Name + who[0], () => { });
    }

    protected void Zone(Rect2 at, string id, Action? click) => Zones.Add(new HudZone(at, id, click));

    private static readonly Dictionary<ulong, Texture2D> Plain = new();

    /// <summary>A raid makes its portraits anew, so what was made of the last one's is of no more use.</summary>
    internal static void ForgetPortraits() => Plain.Clear();

    /// <summary>The same picture with most of its colour gone, as in a file on somebody.</summary>
    private static Texture2D OnFile(Texture2D picture)
    {
        if (Plain.TryGetValue(picture.GetInstanceId(), out var made)) return made;
        if (picture.GetImage() is not { } image) return picture;
        if (image.IsCompressed()) image.Decompress();
        image.AdjustBcs(0.92f, 1.06f, 0.22f);
        return Plain[picture.GetInstanceId()] = ImageTexture.CreateFromImage(image);
    }

    /// <summary>A small photograph. Without one the place is empty, or holds a drawn bust when that is asked for.</summary>
    protected void Portrait(Rect2 at, Texture2D? picture, string role, float dim = 1f, bool colour = false)
    {
        DrawRect(at, new Color(0.13f, 0.135f, 0.135f, dim));
        if (picture is not null)
        {
            var file = colour ? picture : OnFile(picture);
            var size = file.GetSize();
            // Fill the frame and cut what is over, keeping the top, where the face is.
            var shown = at.Size / Mathf.Max(at.Size.X / size.X, at.Size.Y / size.Y);
            DrawTextureRectRegion(file, at, new Rect2((size.X - shown.X) / 2f, (size.Y - shown.Y) * 0.2f, shown), new Color(1, 1, 1, dim));
        }
        else if (Hud.StandIns)
        {
            var side = Mathf.Min(at.Size.X * 1.06f, at.Size.Y * 0.98f);
            this.Icon(HudIcons.Bust(role, false), new Vector2(at.GetCenter().X, at.End.Y - side / 2f), side, Soft.Fade(0.8f * dim));
        }
    }

    /// <summary>The two buttons at the foot of a panel on the right: what it is about, if that can be done, and back. Each with the key that does the same.</summary>
    protected void Feet(string id, string? words, string price, Color colour, Action? click)
    {
        const float back = 76f, tall = 44f;
        var y = Home.Size.Y - 8 - tall;
        if (words is not null) Button(new Rect2(8, y, Home.Size.X - 16 - back - 6, tall), id, words, price, "Space", colour, click);
        Button(new Rect2(Home.Size.X - 8 - back, y, back, tall), "back", "Back", "", "Esc", Soft, () => Hud.RaiseCancel());
    }

    private void Button(Rect2 at, string id, string words, string price, string key, Color colour, Action? click)
    {
        var hot = Hot == id;
        DrawRect(at, new Color(1, 1, 1, hot ? 0.2f : price == "" ? 0.05f : 0.12f));
        this.Outline(at, colour.Fade(hot ? 1f : 0.45f));
        var mid = at.GetCenter().Y;
        if (price == "")
        {
            this.WordsMid(new Vector2(at.GetCenter().X, at.Position.Y + 5), words, Strong, 16, colour);
            this.WordsMid(new Vector2(at.GetCenter().X, at.Position.Y + 25), key, Body, 13, Faint);
        }
        else
        {
            var size = HudStyle.Width(words, Strong, 22) > 90 ? 18 : 22;
            this.Words(new Vector2(at.Position.X + 12, mid - size / 2f - 1), words, Strong, size, colour);
            this.WordsRight(new Vector2(at.End.X - 10, mid - 17), price, Strong, 16, Ink);
            this.WordsRight(new Vector2(at.End.X - 10, mid + 2), key, Body, 13, Faint);
        }
        Zone(at, id, click);
    }
}
