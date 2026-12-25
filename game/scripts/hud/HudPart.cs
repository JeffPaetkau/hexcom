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
    private bool _dirty = true;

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

    public bool Covers(Vector2 at) => Solid && Visible && Wanted && new Rect2(Position, Size).HasPoint(at);

    /// <summary>Come in again from nothing.</summary>
    protected void Restart() => _reveal.Value = 0;

    /// <summary>Skip every slide, for a picture.</summary>
    public virtual void Settle() { _reveal.Snap(_reveal.Goal); Dirty(); }

    public override void _Process(double delta)
    {
        var step = Mathf.Min((float)delta, 0.05f);
        var moving = _reveal.Step(step, 18f);
        Visible = _reveal.Value > 0.01f;
        if (!Visible) return;

        moving |= Animate(step);
        if (moving || _dirty)
        {
            _dirty = false;
            Arrange(Hud.Screen);
            Position = Home.Position + Slide * (1f - _reveal.Value);
            Size = Home.Size;
            Modulate = new Color(1, 1, 1, _reveal.Value * Strength);
            QueueRedraw();
        }
    }

    /// <summary>Time all parts together have spent drawing, for the demo to report.</summary>
    public static double Spent { get; set; }

    public override void _Draw()
    {
        var began = Time.GetTicksUsec();
        Zones.Clear();
        Paint();
        Spent += (Time.GetTicksUsec() - began) / 1000.0;
    }

    protected void Zone(Rect2 at, string id, Action? click) => Zones.Add(new HudZone(at, id, click));

    /// <summary>A portrait in a cut frame. Without one the frame is empty, or holds a drawn bust when that is asked for; a mere shape always has its own.</summary>
    protected void Portrait(Rect2 at, Texture2D? picture, string role, bool theirs, bool shape, Color edge, float cut, float dim = 1f)
    {
        var frame = Cut(at, 0, cut, 0, cut);
        this.Fill(frame, new Color(theirs ? new Color(0.17f, 0.075f, 0.06f) : new Color(0.055f, 0.13f, 0.16f), 0.92f * dim));
        if (picture is not null)
        {
            var uv = new Vector2[frame.Length];
            var size = picture.GetSize();
            // Fill the frame and cut what is over, keeping the top, where the face is.
            var scale = Mathf.Max(at.Size.X / size.X, at.Size.Y / size.Y);
            var shown = at.Size / scale;
            var from = new Vector2((size.X - shown.X) / 2f, (size.Y - shown.Y) * 0.2f);
            for (var i = 0; i < frame.Length; i++) uv[i] = (from + (frame[i] - at.Position) / scale) / size;
            DrawPolygon(frame, new[] { new Color(1, 1, 1, dim) }, uv, picture);
        }
        else if (shape || Hud.StandIns)
        {
            var side = Mathf.Min(at.Size.X * 1.06f, at.Size.Y * 0.98f);
            var tone = shape ? Soft : theirs ? new Color(1f, 0.66f, 0.56f) : new Color(0.62f, 0.87f, 0.94f);
            this.Icon(shape ? "bust-shape" : HudIcons.Bust(role, theirs), new Vector2(at.GetCenter().X, at.End.Y - side / 2f), side, tone.Fade(0.9f * dim));
        }
        this.Outline(frame, edge);
    }

    /// <summary>A small tablet: icon and word on a dark ground. Returns its width.</summary>
    protected float Chip(Vector2 at, string icon, string words, Color colour, float height = 22f)
    {
        var width = 26f + HudStyle.Width(words.ToUpperInvariant(), Caps, 12) + 8f;
        var box = Cut(new Rect2(at, width, height), 0, 6, 0, 6);
        this.Fill(box, new Color(Dark, 0.86f));
        this.Fill(box, new Color(colour, 0.13f));
        this.Outline(box, colour.Fade(0.5f));
        this.Icon(icon, at + new Vector2(14f, height / 2f), 14f, colour);
        this.Label(at + new Vector2(26f, (height - 12f) / 2f), words, colour);
        return width;
    }
}
