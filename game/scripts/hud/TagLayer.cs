using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>
/// Everything that hangs in the world: what we know of each enemy, our own names, sounds, last sightings, beliefs,
/// numbers that rise from a hit, and pointers at the edge for what matters and is out of the picture.
/// </summary>
/// <remarks>
/// An enemy is one hexagon. What is in it says what he knows of us, how full it is says how sure he is, its colour how
/// bad that is. Words come beside it only where there is room or reason: few enemies about, one of them pointed at,
/// aimed at or newly changed, or Ctrl held. Tags that would lie on one another are moved apart and keep a thin line to
/// their man, and they stay where they were put until that no longer works, so they do not hop about. Before a tag is moved
/// far it gives up its words: a small tag at its own man says more than a full one above somebody else.
/// </remarks>
public partial class TagLayer : HudPart
{
    private const float R = 15f;

    private sealed class Memory
    {
        public int Seat;
        public Vector2 Off;
        public bool Placed;
        public Mind? Mind;
        public Knowledge Knowledge;
        public float Changed = 99;
        public Eased Fill;
        public int Unseen;
        public float Bare;
    }

    private sealed class Pop_
    {
        public Vector3 At;
        public string Text = "";
        public PopKind Kind;
        public float Age;
        public int Rank;
        public int Side;
        public float Wide, Low;
    }

    private readonly Dictionary<string, Memory> _memory = new();
    private readonly List<Pop_> _pops = new();
    private readonly List<Rect2> _taken = new();
    private readonly List<Rect2> _furniture = new();
    private float _clock;
    private bool _settled;

    /// <summary>Every place that has a tag or a panel on it, as last drawn.</summary>
    internal IReadOnlyList<Rect2> Taken => _taken;

    /// <summary>The man whose turn it is, from his tag to his feet, as last drawn.</summary>
    internal Rect2? Mover { get; private set; }

    public TagLayer() => Slide = Vector2.Zero;

    public override bool Solid => false;

    protected override bool Wants(HudState s) => true;

    public override void Arrange(Vector2 screen)
    {
        Home = new Rect2(Vector2.Zero, screen);
        Glass.Visible = false;
    }

    protected override bool Animate(float delta)
    {
        _clock += delta;
        foreach (var memory in _memory.Values)
        {
            memory.Changed += delta;
            memory.Bare -= delta;
            memory.Fill.Step(delta, 6f);
        }
        for (var i = _pops.Count - 1; i >= 0; i--)
        {
            _pops[i].Age += delta;
            if (_pops[i].Age > 1.7f) _pops.RemoveAt(i);
        }
        return true; // the camera moves whenever it likes
    }

    public override void Settle()
    {
        foreach (var memory in _memory.Values) { memory.Fill.Snap(memory.Fill.Goal); memory.Changed = 99; memory.Bare = 0; }
        _settled = true;
        base.Settle();
    }

    public void Clear() => _pops.Clear();

    public void Pop(Vector3 at, string text, PopKind kind)
    {
        var rank = 0;
        foreach (var other in _pops) if (other.At.DistanceTo(at) < 0.7f && other.Age < 0.5f) rank++;
        _pops.Add(new Pop_ { At = at, Text = text, Kind = kind, Rank = rank });
    }

    private Camera3D? _camera;
    private bool _crowd;

    private Vector3 Head(string id, Vector3 fallback) => Hud.Locate?.Invoke(id) ?? fallback;

    /// <summary>Where a place is on the screen; false when it is behind the camera.</summary>
    private bool See(Vector3 at, out Vector2 on)
    {
        on = default;
        if (_camera is null || _camera.IsPositionBehind(at)) return false;
        on = _camera.UnprojectPosition(at);
        return true;
    }

    private bool OnScreen(Vector2 at) => at.X > 0 && at.Y > 0 && at.X < Home.Size.X && at.Y < Home.Size.Y;

    protected override void Paint()
    {
        _camera = GetViewport().GetCamera3D();
        if (_camera is null) return;
        _taken.Clear();
        _furniture.Clear();
        _furniture.AddRange(Hud.Furniture());
        _taken.AddRange(_furniture);

        Mover = null;
        PaintRings();
        PaintBeliefLines();
        PaintWatchers();
        PaintSquadLines();
        PaintAim();
        PaintLandings();
        PaintSquad();
        PaintEnemies();
        PaintMarkers();
        PaintPops();
        _settled = false;
    }

    // ---- Finding room

    /// <summary>
    /// Put a tag of this size near its place without lying on another: the last seat if it still works, else the nearest that does.
    /// The size is measured from the anchor, and a mirrored seat puts the words on the other side.
    /// </summary>
    private Vector2 Seat(string id, Vector2 anchor, Rect2 shape, out bool mirrored, bool oneWay = false)
    {
        if (!_memory.TryGetValue(id, out var memory)) _memory[id] = memory = new Memory();
        memory.Unseen = 0;
        anchor = Clear(anchor, shape);
        var best = 0;
        var least = float.MaxValue;
        for (var seat = 0; seat < Seats; seat += oneWay ? 2 : 1)
        {
            var at = Rect(seat);
            var clash = 0f;
            // Words cut off by the edge of the screen are as bad as words under other words.
            var over = Mathf.Max(0, -at.Position.X) + Mathf.Max(0, at.End.X - Home.Size.X) + Mathf.Max(0, -at.Position.Y);
            foreach (var other in _taken)
            {
                var both = at.Intersection(other);
                clash += both.Size.X * both.Size.Y;
            }
            var cost = Mathf.Sqrt(clash) * 9f + over * 6f + SeatOffset(seat).Length() * 0.6f + (seat % 2) * 6f - (seat == memory.Seat && memory.Placed ? 26f : 0f);
            if (cost < least) { least = cost; best = seat; }
        }
        memory.Seat = best;
        mirrored = best % 2 == 1;
        var goal = SeatOffset(best);
        memory.Off = memory.Placed && !_settled ? memory.Off.Lerp(goal, 1f - Mathf.Exp(-12f * (float)GetProcessDeltaTime())) : goal;
        memory.Placed = true;
        _taken.Add(Rect(best).Grow(2));
        return anchor + memory.Off;

        Rect2 Rect(int seat)
        {
            var box = shape;
            if (seat % 2 == 1) box.Position = new Vector2(-shape.End.X, shape.Position.Y);
            return new Rect2(anchor + SeatOffset(seat) + box.Position, box.Size);
        }
    }

    /// <summary>
    /// Whether a tag of this size would find a place near its man without lying on anything. Once it did not, the answer stays no for a
    /// second, so that words do not flicker while men walk past one another.
    /// </summary>
    private bool Room(string id, Vector2 anchor, Rect2 shape, bool oneWay = false, float near = 30f)
    {
        if (!_memory.TryGetValue(id, out var memory)) _memory[id] = memory = new Memory();
        anchor = Clear(anchor, shape);
        for (var seat = 0; seat < Seats && memory.Bare <= 0; seat += oneWay ? 2 : 1)
        {
            if (SeatOffset(seat).Length() > near) continue;
            var box = shape;
            if (seat % 2 == 1) box.Position = new Vector2(-shape.End.X, shape.Position.Y);
            var at = new Rect2(anchor + SeatOffset(seat) + box.Position, box.Size);
            if (!_taken.Any(t => at.Intersects(t))) return true;
        }
        if (memory.Bare <= 0) memory.Bare = 1f;
        return false;
    }

    /// <summary>
    /// The nearest height at which a tag is off the panels: below the strip and the mission line, above whatever stands at
    /// the bottom. A man behind a panel keeps a tag on its edge rather than losing it.
    /// </summary>
    private Vector2 Clear(Vector2 anchor, Rect2 shape)
    {
        foreach (var panel in _furniture)
        {
            // Both sides of him, because the words may go either way.
            var reach = Mathf.Max(shape.End.X, -shape.Position.X);
            var body = new Rect2(anchor.X - Mathf.Min(reach, 24), anchor.Y + shape.Position.Y, 2 * Mathf.Min(reach, 24), shape.Size.Y);
            if (!body.Intersects(panel)) continue;
            anchor.Y = panel.GetCenter().Y < Home.Size.Y / 2f ? panel.End.Y - shape.Position.Y + 2 : panel.Position.Y - shape.End.Y - 2;
        }
        return anchor;
    }

    private const int Seats = 22;

    /// <summary>The places tried, two to a height: words right, words left; then further up, a little to the side.</summary>
    private static Vector2 SeatOffset(int seat) => (seat / 2) switch
    {
        0 => Vector2.Zero,
        1 => new Vector2(0, -22),
        2 => new Vector2(0, -40),
        3 => new Vector2(0, -60),
        4 => new Vector2(-26, -24),
        5 => new Vector2(26, -24),
        6 => new Vector2(0, -84),
        7 => new Vector2(0, 26),
        8 => new Vector2(-46, 0),
        9 => new Vector2(46, 0),
        _ => new Vector2(0, 50),
    };

    // ---- Enemies

    private void PaintEnemies()
    {
        var shown = new List<(EnemyTag Tag, Vector2 At, float Away)>();
        foreach (var enemy in State.Enemies)
        {
            var head = Head(enemy.Id, enemy.At);
            var seen = See(head, out var at);
            var matters = State.Target?.Id == enemy.Id || enemy.Mind is >= Mind.Suspicious || State.Reaction?.MoverId == enemy.Id;
            if (seen && OnScreen(at)) shown.Add((enemy, at, _camera!.GlobalPosition.DistanceTo(head)));
            else if (matters) Pointer(head, enemy.Mind is { } mind ? HudIcons.Of(mind) : "hostile", enemy.Mind is { } m ? Of(m) : Red, enemy.Id);
        }

        // The ones that matter most choose their seat first.
        var few = shown.Count <= 5;
        _crowd = shown.Count > 7;
        foreach (var (enemy, at, _) in shown.OrderByDescending(e => Weight(e.Tag)).ThenBy(e => e.Away))
            PaintEnemy(enemy, at, few);
    }

    private float Weight(EnemyTag e)
        => (State.Target?.Id == e.Id ? 100 : 0) + (Hot == e.Id ? 60 : 0) + (State.Reaction?.MoverId == e.Id ? 80 : 0) + (int)(e.Mind ?? 0) * 5 + (int)e.Knowledge;

    private void PaintEnemy(EnemyTag e, Vector2 head, bool few)
    {
        if (!_memory.TryGetValue(e.Id, out var memory)) _memory[e.Id] = memory = new Memory { Mind = e.Mind, Knowledge = e.Knowledge };
        if (memory.Mind != e.Mind || memory.Knowledge != e.Knowledge)
        {
            (memory.Mind, memory.Knowledge) = (e.Mind, e.Knowledge);
            memory.Changed = 0;
        }
        memory.Fill.Goal = e.Mind is null ? 0 : e.Mind == Mind.KnowsWhere ? 1 : Mathf.Clamp(e.Sureness, 0, 1);

        var target = State.Target?.Id == e.Id;
        var focus = target || Hot == e.Id || Hud.More || State.Reaction?.MoverId == e.Id;
        var fresh = memory.Changed < 4f;
        // In a crowd only what is new, what is certain and what is about the soldier in hand keeps its words; the rest is its badge.
        var ours = State.Soldier?.Id;
        var onHim = ours is not null && e.Mind is >= Mind.Suspicious && (e.Noticed == ours || State.Squad.Any(s => s.Id == ours && s.By.Contains(e.Id)));
        var loud = _crowd ? onHim || e.Mind == Mind.KnowsWhere : e.Mind is >= Mind.Suspicious;
        var level = focus || few ? 2 : fresh || loud ? 1 : 0;
        if (level > 0 && !focus && !(onHim && e.Mind == Mind.KnowsWhere) && !Room(e.Id, new Vector2(head.X, head.Y - 30), Size(level))) level = level == 2 && Fits(1) ? 1 : 0;
        var watching = State.Phase == HudPhase.Orders && State.Target is null && State.Hover is { } hex && hex.Watchers.Contains(e.Id);
        var strength = e.SeenByActive || focus ? 1f : 0.72f;

        bool Fits(int at) { var anchor = new Vector2(head.X, head.Y - 30); var box = Clear(anchor, Size(at)); var spot = new Rect2(box + Size(at).Position, Size(at).Size); return !_taken.Any(t => spot.Intersects(t)); }
        Rect2 Size(int at)
        {
            var (a, b) = Describe(e, at == 1);
            var w = at == 1 ? HudStyle.Width(b != "" ? b : a, Strong, 16) : Mathf.Max(a == "" ? 0 : HudStyle.Width(a, Caps, 12), HudStyle.Width(b, Strong, 16));
            var h = Mathf.Max(2 * R + 2, at == 2 && a != "" ? 36f : 26f);
            return new Rect2(-R - 1, -h / 2f, 2 * R + 6 + w + 12, h);
        }

        var (first, second) = Describe(e, level == 1);
        var colour = e.Mind is { } mind ? Of(mind) : e.Knowledge == Knowledge.Shape ? Soft : new Color(1f, 0.5f, 0.43f);
        if (level == 1) (first, second) = ("", second != "" ? second : first);

        var words = level == 0 ? 0f : Mathf.Max(first == "" ? 0 : HudStyle.Width(first, Caps, 12), HudStyle.Width(second, Strong, 16));
        var chance = target && State.Target is { Refusal: null } shot ? Percent(shot.Chance) : null;
        var chanceWide = chance is null ? 0 : HudStyle.Width(chance, Heavy, 27) + 12;
        var tall = level == 2 && first != "" ? 36f : 26f;
        var wide = level == 0 ? 0 : words + 12 + chanceWide;
        var shape = new Rect2(-R - 1, -Mathf.Max(R + 1, tall / 2f), R + 1 + (level == 0 ? R + 1 : R + 5 + wide), Mathf.Max(2 * R + 2, tall));

        var anchor = new Vector2(Mathf.Clamp(head.X, 24, Home.Size.X - 24), Mathf.Max(head.Y - 30, 24));
        var at = Seat(e.Id, anchor, shape, out var mirrored).Round();

        // The line down to his head. Longer when the tag had to move.
        var foot = head + new Vector2(0, -5);
        var from = at + new Vector2(0, R);
        if (from.Y < foot.Y) DrawLine(from, foot, colour.Fade(0.55f * strength), 1.2f, true);

        if (level > 0)
        {
            var plate = new Rect2(at.X, at.Y - tall / 2f, R + 5 + wide, tall);
            if (mirrored) plate.Position = new Vector2(at.X - plate.Size.X, plate.Position.Y);
            var sheet = mirrored ? Cut(plate, 6, 0, 0, 6) : Cut(plate, 0, 6, 6, 0);
            this.Fill(sheet, new Color(Dark, 0.76f * strength));
            if (onHim && _crowd) this.Outline(sheet, colour.Fade(0.8f));
            var x = mirrored ? at.X - R - 8 - words : at.X + R + 7;
            var y = at.Y - tall / 2f;
            if (level == 2 && first != "")
            {
                this.Words(new Vector2(x, y + 4), first, Caps, 12, Soft.Fade(strength));
                this.Words(new Vector2(x, y + 17), second, Strong, 16, colour.Fade(strength));
            }
            else this.Words(new Vector2(x, at.Y - 9), second, Strong, 16, colour.Fade(strength));
            if (chance is not null)
                this.Words(new Vector2(mirrored ? plate.Position.X + 8 : x + words + 10, at.Y - 14), chance, Heavy, 27, OfChance(State.Target!.Chance));
            if (e.Health is { } health and < 0.99f)
            {
                DrawRect(new Rect2(plate.Position.X, plate.End.Y, plate.Size.X, 3), new Color(Dark, 0.8f));
                DrawRect(new Rect2(plate.Position.X, plate.End.Y, plate.Size.X * Mathf.Clamp(health, 0, 1), 3), Red.Fade(strength));
            }
        }

        Badge(at, e, memory, colour, strength, target || Hot == e.Id);
        if (watching) this.Outline(Hexagon(at, R + 5), Amber, 2f);
        var id = e.Id;
        var zone = mirrored ? new Rect2(at + new Vector2(-shape.End.X, shape.Position.Y), shape.Size) : new Rect2(at + shape.Position, shape.Size);
        Zone(zone, id, () => Hud.RaiseClick(id));
        // His body answers as well as his tag.
        Zone(new Rect2(head.X - 12, head.Y - 6, 24, 40), id, () => Hud.RaiseClick(id));
    }

    private (string First, string Second) Describe(EnemyTag e, bool brief)
    {
        var name = e.Name.ToUpperInvariant();
        switch (e.Knowledge)
        {
            case Knowledge.Shape: return ("", "Someone");
            case Knowledge.Hostile: return ("", e.Name);
            case Knowledge.Doing: return (name, e.Doing ?? "Hostile");
        }
        var first = e.Doing is { } doing ? $"{name} · {doing.ToUpperInvariant()}" : name;
        var who = e.Noticed is { } id ? State.Squad.FirstOrDefault(s => s.Id == id)?.Name : null;
        return (first, e.Mind switch
        {
            Mind.Unaware => "No idea you’re here",
            Mind.Suspicious => "Suspicious",
            Mind.Searching => "Searching",
            Mind.Alerted => brief ? "Alert" : "Knows you’re about",
            _ => brief ? (who is null ? "On to you" : $"On to {who}") : who is null ? "Knows where you are" : $"Knows where {who} is",
        });
    }

    /// <summary>The hexagon itself: ground, fill from below, rim, and what is in it.</summary>
    private void Badge(Vector2 at, EnemyTag e, Memory memory, Color colour, float strength, bool lit)
    {
        var shape = Hexagon(at, R);
        this.Fill(Hexagon(at, R + 1.5f), new Color(Dark, 0.88f * strength));
        var fill = memory.Fill.Value;
        if (fill > 0.02f)
        {
            // Only whole steps of a sixth: the player should read "about half", not measure it.
            var level = Mathf.Ceil(fill * 6f - 0.01f) / 6f;
            var cut = new[] { new Vector2(at.X - R, at.Y + R - 2 * R * level), new Vector2(at.X + R, at.Y + R - 2 * R * level), new Vector2(at.X + R, at.Y + R), new Vector2(at.X - R, at.Y + R) };
            if (level >= 0.99f) this.Fill(shape, colour.Fade(0.9f * strength));
            else foreach (var part in Geometry2D.IntersectPolygons(shape, cut)) this.Fill(part, colour.Fade(0.5f * strength));
        }
        if (e.Knowledge == Knowledge.Shape)
        {
            for (var i = 0; i < 6; i++) this.Dashes(shape[i], shape[(i + 1) % 6], colour.Fade(strength), 1.4f, 3.5f, 3f);
        }
        else this.Outline(shape, colour.Fade(strength * (e.SeenByActive ? 1f : 0.75f)), lit ? 2.4f : 1.5f);

        var full = e.Mind == Mind.KnowsWhere;
        var icon = e.Mind is { } mind ? HudIcons.Of(mind) : e.Knowledge == Knowledge.Shape ? "question" : "hostile";
        var size = e.Mind is null ? (e.Knowledge == Knowledge.Shape ? 13f : 14f) : 20f;
        this.Icon(icon, at, size, full ? new Color(0.13f, 0.01f, 0.01f) : (fill > 0.4f ? Ink : colour).Fade(strength));

        if (e.Overwatch)
        {
            var spot = at + new Vector2(0, -R - 7);
            this.Icon("overwatch", spot, 13, Red.Fade(strength));
        }
        // A ring that leaves the badge when what he knows changes: the one bit of motion that asks to be looked at.
        if (memory.Changed < 0.7f)
        {
            var t = memory.Changed / 0.7f;
            this.Outline(Hexagon(at, R + 26 * (1 - (1 - t) * (1 - t))), colour.Fade(1 - t), 2f);
        }
    }

    // ---- Ours

    private void PaintSquad()
    {
        // The man whose turn it is first: where they stand close together it is the others' tags that make way, for his and for him.
        var plates = new List<Action>();
        foreach (var s in State.Squad.OrderByDescending(s => s.Active).ThenByDescending(s => Hot == s.Id))
        {
            var head = Head(s.Id, s.At);
            if (!See(head, out var on) || !OnScreen(on)) continue;
            if (s.Down)
            {
                var spot = on + new Vector2(0, -14);
                this.Icon("down", spot, 20, Red);
                this.WordsOver(spot + new Vector2(14, -8), s.Name, Strong, 15, Soft);
                _taken.Add(new Rect2(spot + new Vector2(-11, -11), new Vector2(29 + HudStyle.Width(s.Name, Strong, 15), 22)));
                continue;
            }
            var many = s.By.Count;
            var hot = Hot == s.Id;
            var called = s.Name;
            var name = HudStyle.Width(called, Strong, 16);
            var held = s.Overwatch || s.AmbushSet ? 18f : 0;
            // The one who has the core is found before anybody's name is read.
            var tail = held + (s.CarryingCore ? CorePlateWide + 6 : 0);
            var wide = Mathf.Max(name + tail, 44);
            var shape = new Rect2(-wide / 2f - 25, -14, wide + 32, 28);
            var middle = Middle();
            if (!s.Active && !hot && !Hud.More && !Room(s.Id, middle, shape, true))
            {
                // His initial, his sign and his health, close above his own head.
                called = s.Name[..1];
                name = HudStyle.Width(called, Strong, 16);
                wide = name + tail;
                shape = new Rect2(-wide / 2f - 23, -13, wide + 28, 26);
                middle = Middle();
            }
            Vector2 Middle() => new(Mathf.Clamp(on.X, 6 - shape.Position.X, Home.Size.X - 6 - shape.End.X), on.Y - 26);
            Rect2 body = default;
            if (s.Active)
            {
                var feet = See(head + Vector3.Down * 1.7f, out var foot) ? foot : on;
                var half = Mathf.Max(12f, Mathf.Abs(feet.Y - on.Y) * 0.35f);
                body = new Rect2(on.X - half, on.Y - 4, 2 * half, Mathf.Max(feet.Y - on.Y, 0) + 10);
                _taken.Add(body);
            }
            var seat = SeatPlain(s.Id, middle, shape);
            var left = seat.X - wide / 2f;
            var colour = Of(s.Notice);

            var plate = new Rect2(seat + shape.Position, shape.Size);
            if (s.Active) Mover = plate.Merge(body).Grow(5);
            else if (plate.End.Y < on.Y - 4 || Mathf.Abs(seat.X - on.X) > 12)
            {
                // It ends in a dot on his own head: in a huddle that is what says whose it is. Every line lies under every tag.
                DrawLine(new Vector2(Mathf.Clamp(on.X, plate.Position.X + 4, plate.End.X - 4), plate.End.Y), on, Cyan.Fade(0.6f), 1.2f, true);
                DrawCircle(on, 2.2f, Cyan.Fade(0.85f));
            }

            plates.Add(() =>
            {
                this.Fill(Cut(plate, 6, 0, 6, 0), new Color(Dark, s.Active ? 0.85f : 0.66f));
                if (s.Active || hot || s.CarryingCore) this.Outline(Cut(plate, 6, 0, 6, 0), s.CarryingCore ? Gold.Fade(0.9f) : Cyan.Fade(s.Active ? 0.75f : 0.4f));

                this.Icon(HudIcons.Of(s.Notice), new Vector2(left - 11, seat.Y - (many > 1 ? 4 : 0)), 18, colour.Fade(s.Notice == Notice.Hidden ? 0.8f : 1f));
                if (many > 1) this.WordsMid(new Vector2(left - 11, seat.Y + 2), $"{many}", Strong, 12, colour);
                this.Words(new Vector2(left, seat.Y - 12), called, Strong, 16, s.Active ? Ink : new Color(0.8f, 0.92f, 0.95f));
                if (held > 0) this.Icon(s.AmbushSet ? "ambush" : "overwatch", new Vector2(left + name + 11, seat.Y - 4), 14, Cyan);
                if (s.CarryingCore) this.CorePlate(new Rect2(left + wide - CorePlateWide, seat.Y - 12, CorePlateWide, 16));

                var share = s.HpMax > 0 ? (float)s.Hp / s.HpMax : 0;
                DrawRect(new Rect2(left, seat.Y + 7, wide, 3), new Color(1, 1, 1, 0.16f));
                DrawRect(new Rect2(left, seat.Y + 7, wide * share, 3), OfHealth(share));
                if (s.Active) this.Fill(new[] { new Vector2(seat.X - 5, plate.End.Y + 1), new Vector2(seat.X + 5, plate.End.Y + 1), new Vector2(seat.X, plate.End.Y + 7) }, Cyan);
            });

            var id = s.Id;
            Zone(plate, id, () => Hud.RaiseClick(id));
            Zone(new Rect2(on.X - 12, on.Y - 6, 24, 40), id, () => Hud.RaiseClick(id));
        }
        foreach (var plate in plates) plate();
    }

    private Vector2 SeatPlain(string id, Vector2 anchor, Rect2 shape)
    {
        // Ours are drawn one way only, so only those seats are tried.
        return Seat(id, anchor, shape, out _, true).Round();
    }

    /// <summary>From a soldier of ours pointed at, to each enemy who has noticed or may see him.</summary>
    private void PaintSquadLines()
    {
        foreach (var s in State.Squad)
        {
            if (Hot != s.Id && !Hud.More) continue;
            if (!See(Head(s.Id, s.At) + Vector3.Down * 0.4f, out var from)) continue;
            foreach (var id in s.By)
            {
                var enemy = State.Enemies.FirstOrDefault(e => e.Id == id);
                if (enemy is null || !See(Head(id, enemy.At) + Vector3.Down * 0.3f, out var to)) continue;
                DrawLine(to, from, Of(s.Notice).Fade(0.55f), 1.4f, true);
            }
        }
    }

    /// <summary>From the hex pointed at to each man who could see him there: "in sight of one" is no use without which one.</summary>
    private void PaintWatchers()
    {
        if (State.Phase != HudPhase.Orders || State.Target is not null || State.Hover is not { } hex) return;
        if (!See(hex.At + Vector3.Up * 1.1f, out var from)) return;
        foreach (var id in hex.Watchers) Line(id, 0.8f, 5);
        // One who only might see him: thinner on the ground, as he is on the card.
        foreach (var one in hex.Perhaps) if (one.Id is { } id && !hex.Watchers.Contains(id)) Line(id, 0.34f, 9);

        void Line(string id, float strength, float gap)
        {
            var enemy = State.Enemies.FirstOrDefault(e => e.Id == id);
            if (enemy is not null && See(Head(id, enemy.At) + Vector3.Down * 0.15f, out var to)) this.Dashes(to, from, Amber.Fade(strength), 1.4f, 3, gap, -_clock * 16f);
        }
    }

    // ---- Places

    private void PaintRings()
    {
        foreach (var m in State.Markers)
        {
            if (m.Radius <= 0.05f || m.Kind == MarkerKind.LastSeen) continue;
            var colour = Tint(m).Fade(0.55f * Mathf.Lerp(0.35f, 1f, m.Freshness));
            Ring(m.At, m.Radius, colour, m.Kind == MarkerKind.Sound);
        }
    }

    private void Ring(Vector3 at, float radius, Color colour, bool waves)
    {
        const int parts = 48;
        for (var ring = 0; ring < (waves ? 2 : 1); ring++)
        {
            Vector2? before = null;
            for (var i = 0; i <= parts; i++)
            {
                var angle = i * Mathf.Tau / parts;
                var spot = at + new Vector3(Mathf.Cos(angle), 0.03f, Mathf.Sin(angle)) * new Vector3(radius * (ring == 0 ? 1 : 0.55f), 1, radius * (ring == 0 ? 1 : 0.55f));
                Vector2? now = See(spot, out var on) ? on : null;
                if (now is { } b && before is { } a && (ring == 1 || i % 2 == 0)) DrawLine(a, b, colour.Fade(ring == 0 ? 1 : 0.5f), 1.3f, true);
                before = now;
            }
        }
    }

    private static Color Tint(MarkerView m) => m.Kind switch
    {
        MarkerKind.Sound or MarkerKind.Movement => new Color(0.95f, 0.9f, 0.78f),
        MarkerKind.LastSeen => new Color(1f, 0.6f, 0.52f),
        MarkerKind.ThinksHere => m.Right ? Red : Amber,
        MarkerKind.Relief => Red,
        MarkerKind.Objective => Gold,
        _ => Cyan,
    };

    private void PaintMarkers()
    {
        foreach (var m in State.Markers)
        {
            if (m.Kind == MarkerKind.LastSeen)
            {
                PaintAbsent(m);
                continue;
            }
            var colour = Tint(m);
            var alpha = Mathf.Lerp(0.45f, 1f, Mathf.Clamp(m.Freshness, 0, 1));
            var place = m.Kind is MarkerKind.Objective or MarkerKind.Exit or MarkerKind.Relief;
            var up = place ? 2.4f : 0.9f;
            if (!See(m.At + Vector3.Up * up, out var on) || !OnScreen(on))
            {
                if (place) Pointer(m.At, IconOf(m), colour, m.Id);
                continue;
            }
            var hot = Hot == m.Id || Hud.More;
            var (first, second) = Tell(m);
            var worded = place || m.Kind == MarkerKind.ThinksHere || hot || State.Markers.Count + State.Enemies.Count <= 9 || m.Age == 0;
            if (m.Kind == MarkerKind.ThinksHere && !hot && State.Target is not null) worded = false;
            if (worded && !hot && !place)
            {
                var full = Mathf.Max(HudStyle.Width(first, Strong, 14), second == "" ? 0 : HudStyle.Width(second, Body, 13));
                worded = Room("m:" + m.Id, on, new Rect2(-11, -11, 28 + full, second != "" ? 27 : 22));
            }
            var words = worded ? Mathf.Max(HudStyle.Width(first, Strong, 14), second == "" ? 0 : HudStyle.Width(second, Body, 13)) : 0;
            var shape = new Rect2(-11, -11, worded ? 22 + 6 + words : 22, second != "" && worded ? 27 : 22);
            var at = Seat("m:" + m.Id, on, shape, out var mirrored).Round();

            // Ground marks are plain signs without a frame, so that a framed hexagon always is a living enemy.
            if (See(m.At, out var foot)) DrawLine(at + new Vector2(0, 10), foot, colour.Fade(0.45f * alpha), 1, true);
            this.Fill(Diamond(at, 13.5f), new Color(Dark, 0.72f * alpha));
            this.Icon(IconOf(m), at, 16, colour.Fade(alpha));
            if (worded)
            {
                var x = mirrored ? at.X - 15 - words : at.X + 16;
                this.WordsOver(new Vector2(x, at.Y - (second == "" ? 7 : 12)), first, Strong, 14, colour.Lerp(Ink, 0.35f).Fade(alpha));
                if (second != "") this.WordsOver(new Vector2(x, at.Y + 3), second, Body, 13, Soft.Fade(alpha));
            }
            Zone(new Rect2(at - new Vector2(13, 13), new Vector2(26, 26)), m.Id, null);
        }
    }

    /// <summary>
    /// Over the figure of a man who is not in sight: his name and how old the news is, and nothing with a frame, so that it is never taken for a living
    /// one. Where there is no room the age goes first; the name stays.
    /// </summary>
    private void PaintAbsent(MarkerView m)
    {
        if (!See(m.At + Vector3.Up * 2.05f, out var on) || !OnScreen(on)) return;
        var (first, second) = Tell(m);
        var hot = Hot == m.Id || Hud.More;
        var colour = Tint(m).Lerp(Ink, 0.4f).Fade(Mathf.Lerp(0.72f, 1f, Mathf.Clamp(m.Freshness, 0, 1)));
        float name = HudStyle.Width(first, Strong, 14), wide = Mathf.Max(name, HudStyle.Width(second, Body, 13));
        var full = new Rect2(-wide / 2f - 2, -30, wide + 4, 30);
        var both = hot || Room("m:" + m.Id, on, full);
        var shape = both ? full : new Rect2(-name / 2f - 2, -16, name + 4, 16);
        var at = Seat("m:" + m.Id, on, shape, out _, true).Round();
        if (at.DistanceTo(on) > 14) DrawLine(new Vector2(Mathf.Clamp(on.X, at.X - 8, at.X + 8), at.Y + 1), on, colour.Fade(0.4f), 1, true);
        this.WordsOver(new Vector2(at.X - name / 2f, at.Y + shape.Position.Y), first, Strong, 14, colour);
        if (both) this.WordsOver(new Vector2(at.X - HudStyle.Width(second, Body, 13) / 2f, at.Y - 15), second, Body, 13, Soft.Fade(colour.A));
        if (See(m.At, out var foot)) Zone(new Rect2(on.X - 10, on.Y, 20, Mathf.Max(12, foot.Y - on.Y)), m.Id, null);
    }

    private static string IconOf(MarkerView m) => m.Kind switch
    {
        MarkerKind.Sound => m.Label.Contains("oot", StringComparison.OrdinalIgnoreCase) && m.Label.Contains("step", StringComparison.OrdinalIgnoreCase) ? "steps" : "noise",
        MarkerKind.Movement => "moving",
        MarkerKind.ThinksHere => "thinks",
        MarkerKind.Objective => "core",
        MarkerKind.Exit => "exit",
        _ => "relief",
    };

    private static (string, string) Tell(MarkerView m)
    {
        var age = m.Age switch { <= 0 => "", 1 => "a round ago", _ => $"{m.Age} rounds ago" };
        return m.Kind switch
        {
            MarkerKind.LastSeen => (m.Label, age != "" ? $"{m.News} {age}" : m.News == "seen" ? "last seen here" : m.News == "fired" ? "fired from here" : $"{m.News} here"),
            MarkerKind.ThinksHere => ($"{(m.Label == "" ? "He" : m.Label)} thinks", m.Right ? "you’re here, and is right" : "you’re here"),
            MarkerKind.Sound => (m.Label == "" ? "Heard" : m.Label, age),
            MarkerKind.Movement => (m.Label == "" ? "Movement" : m.Label, age),
            _ => (m.Label, ""),
        };
    }

    private void PaintBeliefLines()
    {
        foreach (var m in State.Markers)
        {
            if (m.Kind != MarkerKind.ThinksHere || m.Whose is not { } id) continue;
            var enemy = State.Enemies.FirstOrDefault(e => e.Id == id);
            if (enemy is null || !See(Head(id, enemy.At) + Vector3.Down * 0.2f, out var from) || !See(m.At + Vector3.Up * 0.9f, out var to)) continue;
            var lit = Hot == m.Id || Hot == id || Hud.More;
            this.Dashes(from, to, Tint(m).Fade(lit ? 0.85f : 0.32f), lit ? 1.6f : 1.2f, 7, 6, -_clock * 14f);
        }
    }

    // ---- Aiming and reacting

    /// <summary>Corner brackets round the man aimed at.</summary>
    private void PaintAim()
    {
        if (State.Target is not { } t || State.Enemies.FirstOrDefault(e => e.Id == t.Id) is not { } enemy) return;
        var head = Head(enemy.Id, enemy.At);
        if (!See(head, out var top) || !See(head + Vector3.Down * 1.8f, out var foot)) return;
        var tall = Mathf.Max(foot.Y - top.Y, 18f);
        var box = new Rect2(top.X - tall * 0.3f, top.Y - 3, tall * 0.6f, tall + 6).Grow(3);
        var arm = Mathf.Clamp(tall * 0.16f, 5, 14);
        var colour = t.Refusal is null ? Red : Faint;
        foreach (var (corner, dx, dy) in new[] { (box.Position, 1, 1), (new Vector2(box.End.X, box.Position.Y), -1, 1), (box.End, -1, -1), (new Vector2(box.Position.X, box.End.Y), 1, -1) })
        {
            DrawLine(corner, corner + new Vector2(arm * dx, 0), colour, 2);
            DrawLine(corner, corner + new Vector2(0, arm * dy), colour, 2);
        }
    }

    /// <summary>On the ground, where he will be when each answer lands; the number is its key.</summary>
    private void PaintLandings()
    {
        if (State.Phase != HudPhase.Reaction || State.Reaction is not { } r) return;
        Vector2? before = null;
        if (See(Head(r.MoverId, State.Enemies.FirstOrDefault(e => e.Id == r.MoverId)?.At ?? Vector3.Zero) + Vector3.Down * 1.7f, out var start)) before = start;
        for (var i = 0; i < r.Options.Count; i++)
        {
            var o = r.Options[i];
            if (o.LandsAt is not { } place || !See(place, out var ground)) continue;
            if (before is { } b) this.Dashes(b, ground, Amber.Fade(0.7f), 1.5f, 6, 5, -_clock * 20f);
            before = ground;
            var colour = o.Refusal is null ? Of(o.Verdict) : Faint;
            var lit = Hud.ReactionHot == o.Id || (Hud.ReactionHot is null && o.Suggested);
            var at = ground + new Vector2(0, -34);
            DrawLine(ground, at + new Vector2(0, 11), colour.Fade(0.8f), 1.5f, true);
            this.Fill(Diamond(ground, 4), colour);
            this.Fill(Hexagon(at, 13), new Color(Dark, 0.88f));
            if (lit) this.Fill(Hexagon(at, 12), colour.Fade(0.35f));
            this.Outline(Hexagon(at, 12), colour, lit ? 2.2f : 1.3f);
            this.WordsMid(at + new Vector2(0, -8), $"{i + 1}", Heavy, 16, lit ? Ink : colour);
            var note = $"{Seconds(o.Lands)} s";
            this.WordsOver(at + new Vector2(17, -8), note, Strong, 15, colour);
            _taken.Add(new Rect2(at - new Vector2(14, 14), new Vector2(60, 50)));
        }
    }

    // ---- The edge, and what rises

    private void Pointer(Vector3 at, string icon, Color colour, string id)
    {
        var local = _camera!.GlobalTransform.AffineInverse() * at;
        var way = new Vector2(local.X, -local.Y);
        if (local.Z > 0) way = new Vector2(local.X, Mathf.Abs(local.Y) + Mathf.Abs(local.Z) * 0.5f); // behind us: towards the lower edge
        if (way.LengthSquared() < 0.001f) way = Vector2.Down;
        else if (local.Z < 0 && See(at, out var on)) way = on - Home.Size / 2f;
        way = way.Normalized();

        var middle = Home.Size / 2f;
        var room = new Rect2(34, 128, Home.Size.X - 68, Home.Size.Y - 128 - 226);
        var reach = float.MaxValue;
        if (way.X > 0.001f) reach = Mathf.Min(reach, (room.End.X - middle.X) / way.X);
        if (way.X < -0.001f) reach = Mathf.Min(reach, (room.Position.X - middle.X) / way.X);
        if (way.Y > 0.001f) reach = Mathf.Min(reach, (room.End.Y - middle.Y) / way.Y);
        if (way.Y < -0.001f) reach = Mathf.Min(reach, (room.Position.Y - middle.Y) / way.Y);
        var spot = middle + way * reach;
        foreach (var other in _taken)
            if (other.Grow(12).HasPoint(spot)) spot.Y += spot.Y > middle.Y ? -30 : 30;
        _taken.Add(new Rect2(spot - new Vector2(16, 16), new Vector2(32, 32)));

        this.Fill(Hexagon(spot, 13), new Color(Dark, 0.85f));
        this.Outline(Hexagon(spot, 13), colour, 1.4f);
        this.Icon(icon, spot, 16, colour);
        var side = way.Orthogonal() * 6;
        this.Fill(new[] { spot + way * 25, spot + way * 17 + side, spot + way * 17 - side }, colour);
        Zone(new Rect2(spot - new Vector2(15, 15), new Vector2(30, 30)), id, () => Hud.RaiseClick(id));
    }

    private void PaintPops()
    {
        foreach (var p in _pops)
        {
            if (!See(p.At, out var on)) continue;
            var (colour, size, font) = p.Kind switch
            {
                PopKind.Damage => (Ink, 30, Heavy),
                PopKind.Killed => (Red, 24, Title),
                PopKind.Heal => (Good, 26, Heavy),
                PopKind.Miss => (Soft, 22, Strong),
                _ => (Amber, 18, Strong),
            };
            var rise = 1f - Mathf.Pow(1f - Mathf.Clamp(p.Age / 0.9f, 0, 1), 3);
            var alpha = Mathf.Clamp(p.Age / 0.06f, 0, 1) * (1 - Mathf.Clamp((p.Age - 1.2f) / 0.5f, 0, 1));
            // A hit lands large and settles.
            var punch = p.Kind == PopKind.Damage ? Mathf.RoundToInt(size * (1 + 0.45f * Mathf.Max(0, 1 - p.Age / 0.14f))) : size;
            // Beside his body, so that it never lies on his tag.
            // On whichever side no tag is in the way, and it keeps to that side while it rises.
            if (p.Side == 0)
            {
                var wide = HudStyle.Width(p.Text, font, size);
                float Lies(float x) => _taken.Except(_furniture).Sum(t => { var both = t.Intersection(new Rect2(on.X + x, on.Y, wide, size + 36)); return both.Size.X * both.Size.Y; });
                p.Side = Lies(-20 - wide) < Lies(20) ? -1 : 1;
                p.Wide = wide;
                p.Low = Mathf.Min(Lies(-20 - wide), Lies(20)) > 40 ? 30 : 0;
            }
            this.WordsOver(on + new Vector2(p.Side > 0 ? 20 : -20 - p.Wide, 36 - 36 * rise + p.Low + p.Rank * 28), p.Text, font, punch, colour.Fade(alpha));
        }
    }

    private static Vector2[] Diamond(Vector2 at, float r) => new[] { at + new Vector2(0, -r), at + new Vector2(r, 0), at + new Vector2(0, r), at + new Vector2(-r, 0) };
}
