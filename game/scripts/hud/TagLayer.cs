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
/// An enemy is one small diamond. How full it is says how near he is to knowing where we are, its colour how bad that is. Words come beside it only where there is room or reason: few enemies about, one of them pointed at,
/// aimed at or newly changed, or Ctrl held. Tags that would lie on one another are moved apart and keep a thin line to
/// their man, and they stay where they were put until that no longer works, so they do not hop about. Before a tag is moved
/// far it gives up its words: a small tag at its own man says more than a full one above somebody else.
/// </remarks>
public partial class TagLayer : HudPart
{
    /// <summary>Half the height of an enemy's sign.</summary>
    private const float R = 11f;

    private sealed class Memory
    {
        public int Seat;
        public Vector2 Off;
        public Vector2 Last;
        public bool Placed;
        public Mind? Mind;
        public Knowledge Knowledge;
        public float Changed = 99;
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

    /// <summary>His own head and shoulder, with the camera behind them.</summary>
    private readonly List<Rect2> _helmet = new();
    private readonly List<Rect2> _furniture = new();
    private float _clock;
    private bool _settled;

    /// <summary>Every place that has a tag or a panel on it, as last drawn.</summary>
    internal IReadOnlyList<Rect2> Taken => _taken;

    /// <summary>Whoever stands so near that a card would hide him.</summary>
    internal IEnumerable<Rect2> Bodies()
    {
        foreach (var (id, at) in State.Squad.Where(s => !s.Active).Select(s => (s.Id, s.At)).Concat(State.Enemies.Where(e => e.SeenByActive).Select(e => (e.Id, e.At))))
            if (See(Head(id, at), out var on) && See(Head(id, at) + Vector3.Down * 1.5f, out var foot) && foot.Y - on.Y is > 70 and var tall)
                yield return new Rect2(on.X - tall * 0.22f, on.Y - tall * 0.05f, tall * 0.44f, tall);
    }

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
        }
        for (var i = _pops.Count - 1; i >= 0; i--)
        {
            _pops[i].Age += delta;
            if (_pops[i].Age > 1.7f) _pops.RemoveAt(i);
        }
        if (_shot is not null && !Hud.PageOpen && (_since += delta) > ShotStays) _shot = null;
        return true; // the camera moves whenever it likes
    }

    public override void Settle()
    {
        foreach (var memory in _memory.Values) { memory.Changed = 99; memory.Bare = 0; }
        _settled = true;
        if (_shot is not null) _since = 0.3f;
        base.Settle();
    }

    public void Clear() { _pops.Clear(); _shot = null; }

    // ---- Who shot at whom

    /// <summary>How long a shot is marked, in seconds.</summary>
    internal const float ShotStays = 1.2f;

    internal static float ShotFades(float since) => Mathf.Clamp((ShotStays - since) / 0.35f, 0, 1);

    private Exchange? _shot;
    private float _since;

    internal Exchange? ShotShown => _shot;

    /// <param name="known">It is the shot that is marked already, and what came of it: a stray round may have found somebody else.</param>
    internal void Shot(Exchange e, bool known)
    {
        if (known && _shot is null) return;
        (_shot, _since) = (e, known ? Mathf.Min(_since, 0.3f) : 0);
    }

    /// <summary>
    /// A tick at the one who fired, away from him, and one at the other, towards him with a bar across it, in the colour of whoever fired; at the edge for one outside
    /// the picture. No line between them. Of somebody unseen only the wind it came from, as an eighth of a ring round where the round went.
    /// </summary>
    private void PaintShot()
    {
        if (_shot is not { } e) return;
        var colour = (e.ShooterOurs ? Ours : Red).Fade(ShotFades(_since));
        const float off = 15, long_ = 18;
        var from = e.ShooterAt is { } a ? Place(a) : null;
        var to = e.TargetAt is { } b ? Place(b) : null;

        if (e.ShooterAt is null && e.CameFrom is { } wind)
        {
            if (to is { Edge: true } gone) Tick(gone.On, gone.Way, colour, true);
            if (e.TargetAt is { } struck) Wind(struck, wind, colour); else WindAtEdge(wind, colour);
            return;
        }
        if (from is { } f && to is { } t && !f.Edge && !t.Edge)
        {
            var way = t.On - f.On;
            // Closer together than the ticks are long there is nothing to mark that is not seen.
            if (way.Length() < 2 * off + 8) return;
            way = way.Normalized();
            var room = Mathf.Min(long_, (t.On - f.On).Length() / 2 - off - 2);
            Tick(f.On + way * off, way, colour, false, room);
            Tick(t.On - way * (off + room), way, colour, true, room);
            return;
        }
        if (from is { } one) Lone(one, to, false);
        if (to is { } other) Lone(other, from, true);

        // The one in the picture points to where the other is outside of it.
        void Lone((Vector2 On, Vector2 Way, bool Edge) spot, (Vector2 On, Vector2 Way, bool Edge)? mate, bool struck)
        {
            if (spot.Edge) { Tick(spot.On, spot.Way, colour, struck); return; }
            if (mate is not { } m) return;
            var way = (m.On - spot.On).Normalized();
            if (struck) Tick(spot.On + way * (off + long_), -way, colour, true); else Tick(spot.On + way * off, way, colour, false);
        }
    }

    /// <summary>Where that is on the picture, or on its edge and which way from there.</summary>
    private (Vector2 On, Vector2 Way, bool Edge)? Place(Vector3 at)
    {
        if (See(at, out var on) && OnScreen(on) && !Hud.Covers(on)) return (on, Vector2.Zero, false);
        var (spot, way) = Edge(at);
        spot -= way * 18;
        // From under a panel it comes out towards the middle.
        for (var i = 0; i < 30 && Hud.Covers(spot); i++) spot += (Home.Size / 2f - spot).Normalized() * 14;
        return (spot, way, true);
    }

    private void Tick(Vector2 at, Vector2 way, Color colour, bool barred, float tall = 18)
    {
        var end = at + way * tall;
        DrawLine(at, end, new Color(Dark, 0.55f * colour.A), 4f, true);
        DrawLine(at, end, colour, 1.6f, true);
        if (!barred) return;
        var side = way.Orthogonal() * 5;
        DrawLine(end - side, end + side, new Color(Dark, 0.55f * colour.A), 4f, true);
        DrawLine(end - side, end + side, colour, 1.6f, true);
    }

    private void Wind(Vector3 round, float wind, Color colour)
    {
        static Vector3 Out(float bearing, float far) => new(Mathf.Sin(Mathf.DegToRad(bearing)) * far, 0, -Mathf.Cos(Mathf.DegToRad(bearing)) * far);
        var ground = round + Vector3.Down * 1.1f;
        var any = false;
        foreach (var far in new[] { 2.2f, 2.8f })
            for (var d = -20f; d < 20; d += 8)
                if (See(ground + Out(wind + d, far), out var p) && See(ground + Out(wind + d + 5.5f, far), out var q) && OnScreen(p) && !Hud.Covers(p) && p.DistanceTo(q) < 200)
                {
                    any = true;
                    DrawLine(p, q, new Color(Dark, 0.5f * colour.A), 4f, true);
                    DrawLine(p, q, colour, 1.8f, true);
                }
        if (any) return;
        // Not on the ground that is seen: at the edge, still by the wind alone.
        WindAtEdge(wind, colour);
    }

    /// <summary>At the edge of the picture on the side of that wind as the camera looks: ahead is up. It belongs to no place.</summary>
    private void WindAtEdge(float wind, Color colour)
    {
        var ahead = -_camera!.GlobalTransform.Basis.Z;
        var turn = Mathf.DegToRad(wind) - Mathf.Atan2(ahead.X, -ahead.Z);
        var way = new Vector2(Mathf.Sin(turn), -Mathf.Cos(turn));
        var spot = Rim(way) - way * 14;
        for (var i = 0; i < 30 && Hud.Covers(spot); i++) spot += (Home.Size / 2f - spot).Normalized() * 14;
        // The same broken strokes as on the ground: as wide as it is vague.
        var along = way.Orthogonal();
        foreach (var (back, half) in new[] { (0f, 2.5f), (9f, 1.5f) })
            for (var d = -half; d <= half; d++)
            {
                Vector2 p = spot - way * back + along * (d * 20 - 7), q = p + along * 14;
                if (_furniture.Any(panel => panel.HasPoint(p) || panel.HasPoint(q))) continue;
                DrawLine(p, q, new Color(Dark, 0.5f * colour.A), 4f, true);
                DrawLine(p, q, colour, 1.8f, true);
            }
    }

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
        return _camera is not null && BattleHud.Put(_camera, new Rect2(Vector2.Zero, Home.Size), at, out on);
    }

    private bool OnScreen(Vector2 at) => at.X > 0 && at.Y > 0 && at.X < Home.Size.X && at.Y < Home.Size.Y;

    protected override void Paint()
    {
        _camera = Hud.Lens;
        if (_camera is null) return;
        _taken.Clear();
        _furniture.Clear();
        _furniture.AddRange(Hud.Furniture());
        _taken.AddRange(_furniture);
        _helmet.Clear();
        _helmet.AddRange(Hud.Helmet(Home.Size));
        _taken.AddRange(_helmet);

        Mover = null;
        PaintRings();
        PaintQuiet();
        PaintMoments();
        PaintBeliefLines();
        PaintWatchers();
        PaintSquadLines();
        PaintAim();
        PaintMeasure();
        PaintLandings();
        PaintSquad();
        PaintEnemies();
        PaintMarkers();
        PaintShot();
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
        // With a cut of the camera, or a step round the helmet, it is another place and not a move.
        var cut = memory.Placed && memory.Last.DistanceTo(anchor) > 60;
        memory.Last = anchor;
        memory.Off = memory.Placed && !_settled && !cut ? memory.Off.Lerp(goal, 1f - Mathf.Exp(-12f * (float)GetProcessDeltaTime())) : goal;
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
        if (Slate) near += 36;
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
        // Whoever stands behind the helmet in the picture has his words beside it, on the side where the room is.
        foreach (var own in _helmet)
            if (own.Grow(6).Intersects(new Rect2(anchor.X, anchor.Y + shape.Position.Y, 1, shape.Size.Y))) anchor.X = own.GetCenter().X < Home.Size.X / 2 ? own.End.X - shape.Position.X + 6 : own.Position.X + shape.Position.X - 6;
        return anchor;
    }

    private const int Seats = 22;

    /// <summary>The places tried, two to a height: words right, words left; then further up, a little to the side.</summary>
    private static Vector2 SeatOffset(int seat) => Slate ? Beside(seat) : (seat / 2) switch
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

    /// <summary>On the slate they stand to the side of him, whichever is freer, at the end of a hair line.</summary>
    private static Vector2 Beside(int seat)
    {
        var off = (seat / 2) switch
        {
            0 => new Vector2(30, 6), 1 => new Vector2(30, -20), 2 => new Vector2(34, 34), 3 => new Vector2(36, -48), 4 => new Vector2(40, 62), 5 => new Vector2(44, -78),
            6 => new Vector2(66, 6), 7 => new Vector2(66, -34), 8 => new Vector2(48, 92), 9 => new Vector2(52, -108), _ => new Vector2(96, -14),
        };
        return seat % 2 == 1 ? off with { X = -off.X } : off;
    }

    /// <summary>The hair line from somebody to his tag: slanting, then level into the side of it that faces him.</summary>
    private void Tie(Vector2 to, Rect2 plate, Color colour)
    {
        var right = plate.GetCenter().X > to.X;
        var side = right ? plate.Position.X : plate.End.X;
        var near = new Vector2(side, plate.GetCenter().Y);
        var bend = near + new Vector2(right ? -8 : 8, 0);
        if (right ? bend.X > to.X : bend.X < to.X) { DrawLine(to, bend, colour.Fade(0.75f), 1.1f, true); DrawLine(bend, near, colour.Fade(0.75f), 1.1f, true); }
        else DrawLine(to, new Vector2(Mathf.Clamp(to.X, plate.Position.X, plate.End.X), to.Y < plate.Position.Y ? plate.Position.Y : plate.End.Y), colour.Fade(0.75f), 1.1f, true);
        DrawRect(new Rect2(right ? side : side - 1.4f, plate.Position.Y, 1.4f, plate.Size.Y), colour.Fade(0.85f));
    }

    private float Metres(Vector3 at) => (State.Squad.FirstOrDefault(s => s.Active) ?? State.Squad.FirstOrDefault()) is { } me ? SlateHand.Far(at, Head(me.Id, me.At)) : 0;

    /// <summary>On the slate: the way to the one aimed at, measured along the ground between them.</summary>
    private void PaintMeasure()
    {
        if (!Slate || State.Target is not { } t || State.Enemies.FirstOrDefault(e => e.Id == t.Id) is not { } enemy || State.Squad.FirstOrDefault(s => s.Active) is not { } me) return;
        var (from, to) = (me.Feet ?? me.At + Vector3.Down * 1.8f, enemy.Feet ?? enemy.At + Vector3.Down * 1.8f);
        var far = SlateHand.Far(from, to);
        if (far < 2) return;
        var side = ((to - from) with { Y = 0 }).Normalized().Cross(Vector3.Up) * 0.55f;
        if (See(from, out var a) && See(to, out var b)) DrawLine(a, b, Amber.Fade(0.4f), 1.1f, true);
        // Seen along the line they close up: then only as many as can be told apart, and none on the man himself.
        var last = new Vector2(-1000, 0);
        var man = See(Head(enemy.Id, enemy.At), out var top) && See(to, out var feet) ? new Rect2(top.X - 14, top.Y - 8, 28, Mathf.Max(feet.Y - top.Y, 16) + 14) : default;
        for (var m = 1; m < far; m++)
        {
            var at = from.Lerp(to, m / far) + Vector3.Up * 0.05f;
            var great = m % 5 == 0;
            if (!See(at - side * (great ? 1 : 0.4f), out var p) || !See(at + side * (great ? 1 : 0.4f), out var q) || !OnScreen(p)) continue;
            // Close behind a man's back the first metres would be a wall of strokes.
            if (p.DistanceTo(q) > 90) continue;
            var mid = (p + q) / 2;
            if (man.HasPoint(mid) || mid.DistanceTo(last) < (great ? 3 : 6)) continue;
            last = mid;
            DrawLine(p, q, Amber.Fade(great ? 0.95f : 0.5f), great ? 1.5f : 1f, true);
            if (!great || m > far - 3) continue;
            var spot = q + (q - p) * 0.4f - new Vector2(HudStyle.Width($"{m}", Body, 14) / 2, 7);
            if (!_taken.Any(t => t.Grow(8).HasPoint(spot))) this.WordsOver(spot, $"{m}", Body, 14, Amber);
        }
    }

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
            else if (matters) Pointer(head, enemy.Name, enemy.Mind is { } m ? Of(m) : Theirs, enemy.Id);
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
        var strength = e.SeenByActive || focus ? 1f : 0.86f;

        bool Fits(int at) { var anchor = new Vector2(head.X, head.Y - 30); var box = Clear(anchor, Size(at)); var spot = new Rect2(box + Size(at).Position, Size(at).Size); return !_taken.Any(t => spot.Intersects(t)); }
        Rect2 Size(int at)
        {
            var (a, b) = Describe(e, at == 1);
            var w = at == 1 ? HudStyle.Width(b != "" ? b : a, Strong, Second) : Mathf.Max(a == "" ? 0 : HudStyle.Width(a, Body, First), HudStyle.Width(b, Strong, Second));
            var h = at == 2 && a != "" ? Two : One;
            return new Rect2(-R - 4, -h / 2f, 2 * R + 8 + w + 8, h);
        }

        var (first, second) = Describe(e, level == 1);
        var colour = e.Mind is { } mind ? Of(mind) : e.Knowledge == Knowledge.Shape ? Soft : Theirs;
        if (level == 1) (first, second) = ("", second != "" ? second : first);

        var words = level == 0 ? 0f : Mathf.Max(first == "" ? 0 : HudStyle.Width(first, Body, First), HudStyle.Width(second, Strong, Second));
        var chance = target && State.Target is { Refusal: null } shot ? Percent(shot.Chance) : null;
        var chanceWide = chance is null ? 0 : HudStyle.Width(chance, Strong, 21) + 12;
        var tall = level == 2 && first != "" ? Two : One;
        var shape = level == 0 ? new Rect2(-R - 3, -R - 3, 2 * R + 6, 2 * R + 6) : new Rect2(-R - 4, -tall / 2f, 2 * R + 8 + words + chanceWide + 8, tall);

        var anchor = new Vector2(Mathf.Clamp(head.X, 24, Home.Size.X - 24), Mathf.Max(head.Y - 30, 24));
        var at = Seat(e.Id, anchor, shape, out var mirrored).Round();

        // The line down to his head. Longer when the tag had to move.
        var foot = head + new Vector2(0, -4);
        var from = at + new Vector2(0, R + 1);

        if (level > 0)
        {
            var plate = new Rect2(at + shape.Position, shape.Size);
            if (mirrored) plate.Position = new Vector2(at.X - shape.End.X, plate.Position.Y);
            DrawRect(plate, new Color(Dark, focus ? 0.8f : 0.66f));
            if (onHim && _crowd) DrawRect(new Rect2(plate.Position.X, plate.End.Y - 1, plate.Size.X, 1), colour.Fade(0.8f));
            if (Slate || Mathf.Abs(Clear(anchor, shape).X - anchor.X) > 1) Tie(foot, plate, colour.Fade(strength));
            else if (from.Y < foot.Y && plate.End.Y < foot.Y) DrawLine(new Vector2(at.X, plate.End.Y), foot, colour.Fade(0.5f * strength), 1f, true);
            var x = mirrored ? at.X - R - 6 - words : at.X + R + 6;
            if (level == 2 && first != "")
            {
                this.Words(new Vector2(x, plate.Position.Y + 2), first, Body, First, Soft.Fade(strength));
                this.Words(new Vector2(x, plate.Position.Y + 17), second, Strong, Second, colour.Fade(strength));
            }
            else this.Words(new Vector2(x, at.Y - 7), second, Strong, Second, colour.Fade(strength));
            if (chance is not null)
                this.Words(new Vector2(mirrored ? plate.Position.X + 8 : x + words + 10, at.Y - 11), chance, Strong, 21, OfChance(State.Target!.Chance));
            Left(new Vector2(plate.Position.X, plate.End.Y), plate.Size.X, e.Health, Theirs.Fade(strength));
        }
        else if (Slate || from.Y < foot.Y) DrawLine(Slate ? at + (foot - at).Normalized() * (R + 1) : from, foot, colour.Fade(0.5f * strength), 1f, true);

        Badge(at, e, memory, colour, strength, target || Hot == e.Id);
        if (level == 0) Left(at + new Vector2(-R - 2, R + 4), 2 * R + 4, e.Health, Theirs.Fade(strength));
        if (watching) this.Outline(Diamond(at, R + 4), Amber, 1.4f);
        var id = e.Id;
        var zone = mirrored ? new Rect2(at + new Vector2(-shape.End.X, shape.Position.Y), shape.Size) : new Rect2(at + shape.Position, shape.Size);
        Zone(zone, id, () => Hud.RaiseClick(id));
        // His body answers as well as his tag.
        Zone(new Rect2(head.X - 12, head.Y - 6, 24, 40), id, () => Hud.RaiseClick(id));
    }

    /// <summary>What is left of him, a hair under his sign: drawn for everybody in sight, whole or not, so that a man without one is a man not seen.</summary>
    private void Left(Vector2 at, float wide, float? health, Color colour)
    {
        if (health is not { } share) return;
        if (Slate)
        {
            // A stroke for each tenth, which can be counted.
            var count = Mathf.Min(10, Mathf.FloorToInt(wide / 5));
            this.Strokes(at + new Vector2(wide < 40 ? 0 : 5, -1), count, Mathf.CeilToInt(Mathf.Clamp(share, 0, 1) * count), colour, 5, 4, 3.2f);
            return;
        }
        DrawRect(new Rect2(at, new Vector2(wide, 2)), new Color(Dark, 0.7f * colour.A));
        DrawRect(new Rect2(at, new Vector2(wide * Mathf.Clamp(share, 0, 1), 2)), colour);
    }

    /// <summary>The sizes of the two lines of a tag, and how tall it is with one and with both.</summary>
    private const int First = 14, Second = 15;
    private const float One = 20f, Two = 35f;

    private (string First, string Second) Describe(EnemyTag e, bool brief)
    {
        // How far off he is, for a set that measures it.
        var name = Slate && e.Knowledge != Knowledge.Shape ? $"{e.Name}  {Metres(Head(e.Id, e.At)):0} m" : e.Name;
        switch (e.Knowledge)
        {
            case Knowledge.Shape: return ("", "Someone");
            case Knowledge.Hostile: return ("", name);
            case Knowledge.Doing: return (name, e.Doing ?? "Hostile");
        }
        var first = e.Doing is { } doing ? $"{name}, {doing.ToLowerInvariant()}" : name;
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

    /// <summary>The sign itself. Broken where nothing is known but that somebody is there, empty where he is known for one of theirs and his mind is not, and otherwise full, with a sign for his mind.</summary>
    private void Badge(Vector2 at, EnemyTag e, Memory memory, Color colour, float strength, bool lit)
    {
        if (e.Knowledge == Knowledge.Shape)
        {
            var shape = Diamond(at, R);
            this.Fill(Diamond(at, R + 1.5f), new Color(Dark, 0.55f * strength));
            for (var i = 0; i < 4; i++) this.Dashes(shape[i], shape[(i + 1) % 4], colour.Fade(strength), 1.2f, 2.6f, 2f);
        }
        else
        {
            if (e.Mind is { } knows) this.Hostile(at, R, HudIcons.Of(knows), colour.Fade(strength), lit);
            else
            {
                // Known for one of theirs, and nothing of what he has in mind.
                this.Fill(Diamond(at, R + 1.5f), new Color(Dark, 0.6f * strength));
                this.Outline(Diamond(at, R - 1), colour.Fade(strength), lit ? 2.2f : 1.6f);
            }
        }
        if (e.Overwatch) this.WordsMid(at + new Vector2(0, -R - 15), "overwatch", Strong, 12, Red.Fade(strength));
        // A ring that leaves the sign when what he knows changes: the one bit of motion that asks to be looked at.
        if (memory.Changed < 0.7f)
        {
            var t = memory.Changed / 0.7f;
            this.Outline(Diamond(at, R + 16 * (1 - (1 - t) * (1 - t))), colour.Fade(1 - t), 1.2f);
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
                this.Cross(spot, 4, Red);
                Under(new Rect2(spot.X + 9, spot.Y - 7, HudStyle.Width(s.Name, Strong, 14), 16), 1);
                this.Words(spot + new Vector2(9, -7), s.Name, Strong, 14, Soft);
                _taken.Add(new Rect2(spot + new Vector2(-6, -9), new Vector2(18 + HudStyle.Width(s.Name, Strong, 14), 18)));
                continue;
            }
            var many = s.By.Count;
            var hot = Hot == s.Id;
            var called = s.Name;
            // Held arcs and the core in words: one who has the core is found before anybody's name is read.
            var also = s.CarryingCore ? "core" : s.AmbushSet || s.Overwatch ? (s.AmbushSet ? "ambush" : "overwatch") + (s.WithPistol ? ", pistol" : "") : s.ShotOut ? "reaction used" : "";
            // Nothing is drawn for a man nobody can see. That is as it should be, and what should be needs no sign.
            var sign = s.Notice == Notice.Hidden ? 0f : many > 1 ? 23f : 13f;
            var mark = s.CarryingCore ? "core" : s.AmbushSet ? "ambush" : s.Overwatch ? "overwatch" : s.ShotOut ? "hold" : "";
            var wide = sign + HudStyle.Width(called, Strong, 15) + (also == "" ? 0 : 23 + HudStyle.Width(also, Body, 13));
            var shape = new Rect2(-wide / 2f - 6, -10, wide + 12, 20);
            var middle = Middle();
            if (!s.Active && !hot && !Hud.More && !RoomPlain(s.Id, middle, shape))
            {
                // His initial and his sign, close above his own head.
                called = s.Name[..1];
                also = "";
                wide = sign + HudStyle.Width(called, Strong, 15) + (mark == "" ? 0 : 19);
                shape = new Rect2(-wide / 2f - 5, -9, wide + 10, 18);
                middle = Middle();
            }
            Vector2 Middle() => new(Mathf.Clamp(on.X, 6 - shape.Position.X, Home.Size.X - 6 - shape.End.X), on.Y - 22);
            Rect2 body = default;
            if (s.Active)
            {
                var feet = See(head + Vector3.Down * 1.7f, out var foot) ? foot : on;
                var half = Mathf.Max(12f, Mathf.Abs(feet.Y - on.Y) * 0.35f);
                body = new Rect2(on.X - half, on.Y - 4, 2 * half, Mathf.Max(feet.Y - on.Y, 0) + 10);
                _taken.Add(body);
            }
            var seat = SeatPlain(s.Id, middle, shape);
            var left = Mathf.Round(seat.X - wide / 2f);
            var colour = Of(s.Notice);

            var plate = new Rect2(seat + shape.Position, shape.Size);
            if (s.Active) Mover = plate.Merge(body).Grow(5);
            if (Slate) Tie(on, plate, s.Notice >= Notice.Suspected ? colour : Ours);
            else if (!s.Active && (plate.End.Y < on.Y - 4 || Mathf.Abs(seat.X - on.X) > 12))
            {
                // It ends in a dot on his own head: in a huddle that is what says whose it is. Every line lies under every tag.
                DrawLine(new Vector2(Mathf.Clamp(on.X, plate.Position.X + 4, plate.End.X - 4), plate.End.Y), on, Ours.Fade(0.55f), 1f, true);
                DrawCircle(on, 1.8f, Ours.Fade(0.85f));
            }

            plates.Add(() =>
            {
                DrawRect(plate, new Color(Dark, s.Active || hot ? 0.8f : 0.66f));
                if (sign > 0) this.Seen(new Vector2(left + 4, seat.Y), 4, s.Notice);
                if (many > 1) this.Words(new Vector2(left + 11, seat.Y - 7), $"{many}", Strong, 13, colour);
                this.Words(new Vector2(left + sign, seat.Y - 9), called, Strong, 15, s.Active || hot ? Ink : Ours);
                if (mark != "") this.Icon(mark, new Vector2(left + sign + HudStyle.Width(called, Strong, 15) + 12, seat.Y), 14, s.CarryingCore ? Gold : s.ShotOut ? Soft : Ink);
                if (also != "") this.WordsRight(new Vector2(left + wide, seat.Y - 7), also, Body, 13, s.CarryingCore ? Gold : Soft);

                // His health once it is less than it was: a full bar over everybody says nothing.
                var share = s.HpMax > 0 ? (float)s.Hp / s.HpMax : 0;
                if (Slate) this.Strokes(new Vector2(plate.Position.X + 6, plate.End.Y - 1), 10, Mathf.CeilToInt(10 * share), OfHealth(share) == Ink ? Ours : OfHealth(share), 4.6f, 4, 3f);
                else if (share < 0.995f)
                {
                    DrawRect(new Rect2(plate.Position.X, plate.End.Y, plate.Size.X, 2), new Color(Dark, 0.7f));
                    DrawRect(new Rect2(plate.Position.X, plate.End.Y, plate.Size.X * share, 2), OfHealth(share));
                }
                if (s.Active && !Slate) this.Fill(new[] { new Vector2(seat.X - 4, plate.End.Y + 3), new Vector2(seat.X + 4, plate.End.Y + 3), new Vector2(seat.X, plate.End.Y + 8) }, Ink);
            });

            var id = s.Id;
            Zone(plate, id, () => Hud.RaiseClick(id));
            Zone(new Rect2(on.X - 12, on.Y - 6, 24, 40), id, () => Hud.RaiseClick(id));
        }
        foreach (var plate in plates) plate();
    }

    /// <summary>A tag that is centred on its place, set beside it.</summary>
    private static Rect2 OnEnd(Rect2 shape) => new(0, shape.Position.Y, shape.Size.X, shape.Size.Y + 3);

    private bool RoomPlain(string id, Vector2 anchor, Rect2 shape) => Slate ? Room(id, anchor, OnEnd(shape)) : Room(id, anchor, shape, true);

    private Vector2 SeatPlain(string id, Vector2 anchor, Rect2 shape)
    {
        if (Slate)
        {
            // Its near side is what stands off from him, on whichever side that is.
            var at = Seat(id, anchor, OnEnd(shape), out var mirrored);
            return (at + new Vector2(shape.Size.X / 2 * (mirrored ? -1 : 1), 0)).Round();
        }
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
                DrawLine(to, from, Of(s.Notice).Fade(0.55f), 1.1f, true);
            }
        }
    }

    /// <summary>From the hex pointed at to each man who could see him there: "in sight of one" is no use without which one.</summary>
    private void PaintWatchers()
    {
        if (State.Phase != HudPhase.Orders || State.Target is not null || State.Hover is not { } hex) return;
        if (!See(hex.At + Vector3.Up * 1.1f, out var from)) return;
        foreach (var id in hex.Watchers) Line(id, 0.8f, 0);
        // One who only might see him: thinner on the ground, as he is on the card.
        foreach (var one in hex.Perhaps) if (one.Id is { } id && !hex.Watchers.Contains(id)) Line(id, 0.34f, 9);

        void Line(string id, float strength, float gap)
        {
            var enemy = State.Enemies.FirstOrDefault(e => e.Id == id);
            if (enemy is not null && See(Head(id, enemy.At) + Vector3.Down * 0.15f, out var to))
            {
                if (gap == 0) DrawLine(to, from, Amber.Fade(strength), 1.4f, true);
                else this.Dashes(to, from, Amber.Fade(strength), 1.4f, 3, gap, -_clock * 16f);
            }
        }
    }

    // ---- Places

    private void PaintRings()
    {
        foreach (var m in State.Markers)
        {
            if (m.Radius <= 0.05f || m.Kind == MarkerKind.LastSeen) continue;
            var colour = Tint(m).Fade(0.55f * Mathf.Lerp(0.35f, 1f, m.Freshness));
            if (m.Kind == MarkerKind.Movement) Haze(m.At, m.Radius, colour.Fade(0.2f));
            Ring(m.At, m.Radius, colour, m.Kind == MarkerKind.Sound);
        }
    }

    /// <summary>Something moved about here: a soft patch without a middle, since nobody knows more.</summary>
    private void Haze(Vector3 at, float radius, Color colour)
    {
        for (var ring = 1; ring <= 3; ring++)
        {
            var shape = new Vector2[32];
            for (var i = 0; i < shape.Length; i++)
                if (!See(at + new Vector3(Mathf.Cos(i * Mathf.Tau / shape.Length), 0, Mathf.Sin(i * Mathf.Tau / shape.Length)) * (radius * (0.7f + 0.15f * ring)) + Vector3.Up * 0.03f, out shape[i])) return;
            this.Fill(shape, colour.Fade(0.4f));
        }
    }

    private void Ring(Vector3 at, float radius, Color colour, bool waves)
    {
        var parts = radius > 8 ? 96 : 48;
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
        MarkerKind.Sound or MarkerKind.Movement => Soft.Lerp(Ink, 0.5f),
        MarkerKind.LastSeen => Theirs,
        MarkerKind.ThinksHere => m.Right ? Red : Amber,
        MarkerKind.Relief => Red,
        MarkerKind.Objective => Gold,
        _ => Ours,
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
            var up = m.OnGround ? 0.1f : place ? 2.4f : 0.9f;
            if (!See(m.At + Vector3.Up * up, out var on) || !OnScreen(on))
            {
                if (place) Pointer(m.At, m.Label, colour, m.Id);
                continue;
            }
            var hot = Hot == m.Id || Hud.More;
            var (first, second) = Tell(m);
            var worded = place || m.Kind == MarkerKind.ThinksHere || hot || State.Markers.Count + State.Enemies.Count <= 9 || m.Age == 0;
            if (m.Kind == MarkerKind.ThinksHere && !hot && State.Target is not null) worded = false;
            if (worded && !hot && !place)
            {
                var full = Mathf.Max(HudStyle.Width(first, Strong, 14), second == "" ? 0 : HudStyle.Width(second, Body, 13));
                worded = Room("m:" + m.Id, on, new Rect2(-11, -11, 27 + full, second != "" ? 28 : 22));
            }
            var words = worded ? Mathf.Max(HudStyle.Width(first, Strong, 14), second == "" ? 0 : HudStyle.Width(second, Body, 13)) : 0;
            var shape = new Rect2(-11, -11, worded ? 27 + words : 22, second != "" && worded ? 28 : 22);
            var at = Seat("m:" + m.Id, on, shape, out var mirrored).Round();

            // Never a diamond, so that a diamond always is a living enemy. What was heard or moved has its sign on the ground already.
            var onGround = m.Kind is MarkerKind.Sound or MarkerKind.Movement;
            if (See(m.At, out var foot)) DrawLine(at + new Vector2(0, 6), foot, colour.Fade(0.45f * alpha), 1, true);
            if (!onGround) Sign(m.Kind, at, colour.Fade(alpha));
            else
            {
                DrawCircle(at, 9.5f, new Color(Dark, 0.5f * alpha), true, -1, true);
                this.Icon(m.Kind == MarkerKind.Sound ? "ear" : "steps", at, 14, colour.Lerp(Ink, 0.25f).Fade(alpha));
            }
            if (worded)
            {
                var x = mirrored ? at.X - 14 - words : at.X + 14;
                Under(new Rect2(x, at.Y - (second == "" ? 7 : 12), words, second == "" ? 15 : 29), alpha);
                this.Words(new Vector2(x, at.Y - (second == "" ? 7 : 12)), first, Strong, 14, colour.Lerp(Ink, 0.25f).Fade(alpha));
                if (second != "") this.Words(new Vector2(x, at.Y + 3), second, Body, 13, Soft.Fade(alpha));
            }
            Zone(new Rect2(at - new Vector2(10, 10), new Vector2(20, 20)), m.Id, null);
        }
    }

    /// <summary>
    /// Over the figure of a man who is not in sight: his name and how old the news is, and nothing with a frame, so that it is never taken for a living
    /// one. Where there is no room the age goes first; the name stays.
    /// </summary>
    private void PaintAbsent(MarkerView m)
    {
        if (!See(m.At + Vector3.Up * (m.Crouched ? 1.5f : 2.05f), out var on) || !OnScreen(on)) return;
        var (first, second) = Tell(m);
        var hot = Hot == m.Id || Hud.More;
        var colour = Tint(m).Lerp(Ink, 0.4f).Fade(Mathf.Lerp(0.72f, 1f, Mathf.Clamp(m.Freshness, 0, 1)));
        const float mark = 17;
        float name = HudStyle.Width(first, Strong, 14), told = mark + HudStyle.Width(second, Body, 13), wide = Mathf.Max(name, told);
        var full = new Rect2(-wide / 2f - 2, -30, wide + 4, 30);
        var both = hot || (Slate ? RoomPlain("m:" + m.Id, on, full) : Room("m:" + m.Id, on, full));
        var shape = both ? full : new Rect2(-name / 2f - 2, -16, name + 4, 16);
        var at = SeatPlain("m:" + m.Id, on, shape);
        if (Slate) Tie(on, shape with { Position = at + shape.Position }, colour.Fade(0.7f));
        else if (at.DistanceTo(on) > 14) DrawLine(new Vector2(Mathf.Clamp(on.X, at.X - 8, at.X + 8), at.Y + 1), on, colour.Fade(0.4f), 1, true);
        Under(shape with { Position = at + shape.Position }, 1);
        this.Words(new Vector2(at.X - name / 2f, at.Y + shape.Position.Y), first, Strong, 14, colour);
        if (both)
        {
            this.Icon(HudIcons.OfNews(m.News), new Vector2(at.X - told / 2f + 6.5f, at.Y - 8), 13, Soft.Fade(colour.A));
            this.Words(new Vector2(at.X - told / 2f + mark, at.Y - 15), second, Body, 13, Soft.Fade(colour.A));
        }
        // Grey, and only where the line above says when that was.
        if (both) Left(new Vector2(at.X + full.Position.X, at.Y), full.Size.X, m.Health, Faint.Fade(colour.A));
        if (See(m.At, out var foot)) Zone(new Rect2(on.X - 10, on.Y, 20, Mathf.Max(12, foot.Y - on.Y)), m.Id, null);
    }

    private static string OfPlace(MarkerKind kind) => kind switch { MarkerKind.Exit => "leave", MarkerKind.Relief => "relief", _ => "core" };

    /// <summary>A square with its sign for a place the mission knows, a cross for a place that is only believed.</summary>
    private void Sign(MarkerKind kind, Vector2 at, Color colour)
    {
        switch (kind)
        {
            case MarkerKind.ThinksHere:
                this.Cross(at, 4, colour);
                break;
            default:
                DrawRect(new Rect2(at - new Vector2(11, 11), new Vector2(22, 22)), new Color(Dark, 0.66f * colour.A));
                this.Icon(OfPlace(kind), at, 16, colour);
                break;
        }
    }

    /// <summary>How far off, and by how much that may be wrong.</summary>
    private string About(MarkerView m, string age) => !Slate ? age : $"{Metres(m.At):0} m ±{Mathf.Max(m.Radius, SlateHand.Vague):0}" + (age == "" ? "" : ", " + age);

    private (string, string) Tell(MarkerView m)
    {
        var age = m.Age switch { <= 0 => "", 1 => "a round ago", _ => $"{m.Age} rounds ago" };
        return m.Kind switch
        {
            // Not "here": he may be ten metres from it.
            MarkerKind.LastSeen when SlateHand.Blurred(m) => (m.Label, $"{m.News} {(age == "" ? "near here" : age)}, ±{m.Radius:0} m"),
            MarkerKind.LastSeen => (m.Label, age != "" ? $"{m.News} {age}" : m.News == "seen" ? "last seen here" : m.News == "fired" ? "fired from here" : $"{m.News} here"),
            MarkerKind.ThinksHere => ($"{(m.Label == "" ? "He" : m.Label)} thinks", m.Right ? "you’re here, and is right" : "you’re here"),
            MarkerKind.Sound => (m.Label == "" ? "Heard" : m.Label, About(m, age)),
            MarkerKind.Movement => (m.Label == "" ? "Movement" : m.Label, About(m, age)),
            _ => (m.Label, Slate ? $"{Metres(m.At):0} m" : ""),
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
        var colour = t.Refusal is null ? Ink : Faint;
        foreach (var (corner, dx, dy) in new[] { (box.Position, 1, 1), (new Vector2(box.End.X, box.Position.Y), -1, 1), (box.End, -1, -1), (new Vector2(box.Position.X, box.End.Y), 1, -1) })
        {
            DrawLine(corner, corner + new Vector2(arm * dx, 0), colour, 1.3f);
            DrawLine(corner, corner + new Vector2(0, arm * dy), colour, 1.3f);
        }
    }

    /// <summary>On the ground, where he will be when each answer lands; the number is its key.</summary>
    private void PaintLandings()
    {
        if (State.Phase != HudPhase.Reaction || State.Reaction is not { } r) return;
        // The labels over every line, whichever of them comes first.
        var labels = new List<Action>();
        Vector2? before = null;
        if (See(Head(r.MoverId, State.Enemies.FirstOrDefault(e => e.Id == r.MoverId)?.At ?? Vector3.Zero) + Vector3.Down * 1.7f, out var start)) before = start;
        for (var i = 0; i < r.Options.Count; i++)
        {
            var o = r.Options[i];
            if (o.LandsAt is not { } place || !See(place, out var ground)) continue;
            if (before is { } b) this.Dashes(b, ground, Amber.Fade(0.7f), 1.2f, 6, 5, -_clock * 20f);
            before = ground;
            var colour = o.Refusal is null ? Of(o.Verdict) : Faint;
            var lit = Hud.ReactionHot == o.Id || (Hud.ReactionHot is null && o.Suggested);
            var at = ground + new Vector2(0, -30);
            DrawLine(ground, at + new Vector2(0, 9), colour.Fade(0.8f), 1f, true);
            this.Fill(Diamond(ground, 3), colour);
            var note = $"{i + 1} in {Seconds(o.Lands)} s";
            var plate = new Rect2(at.X - 9, at.Y - 9, HudStyle.Width(note, Strong, 14) + 14, 18);
            labels.Add(() =>
            {
                DrawRect(plate, new Color(Dark, 0.75f));
                if (lit) this.Outline(plate, colour);
                this.Words(at + new Vector2(-2, -7), note, Strong, 14, lit ? Ink : colour);
            });
            _taken.Add(new Rect2(at - new Vector2(14, 14), new Vector2(60, 50)));
        }
        foreach (var label in labels) label();
    }

    // ---- The edge, and what rises

    /// <summary>A little dark behind words on the ground: they read on concrete as on sand, and weigh less than a man's tag.</summary>
    private void Under(Rect2 words, float alpha) => DrawRect(words.GrowIndividual(3, 1, 3, 1), new Color(Dark, (Slate ? 0.68f : 0.5f) * alpha));

    /// <summary>Where the way to a place that is not in the picture leaves the part of it that is free, and which way that is.</summary>
    private (Vector2 Spot, Vector2 Way) Edge(Vector3 at)
    {
        var local = _camera!.GlobalTransform.AffineInverse() * at;
        var way = new Vector2(local.X, -local.Y);
        if (local.Z > 0) way = new Vector2(local.X, Mathf.Abs(local.Y) + Mathf.Abs(local.Z) * 0.5f); // behind us: towards the lower edge
        if (way.LengthSquared() < 0.001f) way = Vector2.Down;
        else if (local.Z < 0 && See(at, out var on)) way = on - Home.Size / 2f;
        way = way.Normalized();
        return (Rim(way), way);
    }

    /// <summary>Where one going that way from the middle comes to the edge of what the panels leave free.</summary>
    private Vector2 Rim(Vector2 way)
    {
        var middle = Home.Size / 2f;
        var top = Slate ? BattleHud.Ceiling + 8 : 88;
        var room = new Rect2(26, top, Home.Size.X - 52, Home.Size.Y - top - (Slate ? SlateFoot.Tall + 44 : 112));
        var reach = float.MaxValue;
        if (way.X > 0.001f) reach = Mathf.Min(reach, (room.End.X - middle.X) / way.X);
        if (way.X < -0.001f) reach = Mathf.Min(reach, (room.Position.X - middle.X) / way.X);
        if (way.Y > 0.001f) reach = Mathf.Min(reach, (room.End.Y - middle.Y) / way.Y);
        if (way.Y < -0.001f) reach = Mathf.Min(reach, (room.Position.Y - middle.Y) / way.Y);
        return middle + way * reach;
    }

    private void Pointer(Vector3 at, string words, Color colour, string id)
    {
        var middle = Home.Size / 2f;
        var (spot, way) = Edge(at);
        // What lies behind him would stand on his own shoulder: it goes beside that, and the arrow still says which way.
        foreach (var own in _helmet)
            if (own.HasPoint(spot)) spot.X = own.GetCenter().X < middle.X ? own.End.X + 10 : own.Position.X - 10;

        // An arrow at the edge and the name inside of it. They step out of the way of tags together: a name by itself says nothing of where.
        var wide = HudStyle.Width(words, Strong, 13);
        Vector2 Name() => new(Mathf.Clamp(spot.X - wide / 2f - way.X * (wide / 2f + 10), 12, Home.Size.X - 12 - wide), spot.Y - 7 - way.Y * 14);
        var down = spot.Y > middle.Y ? -16 : 16;
        for (var step = 0; step < 14 && _taken.Any(t => t.Grow(10).HasPoint(spot) || t.Intersects(new Rect2(Name(), wide, 15))); step++) spot.Y += down;
        var name = Name();
        var side = way.Orthogonal() * 4.5f;
        this.Fill(new[] { spot + way * 8, spot - way * 3 + side, spot - way * 3 - side }, colour);
        Under(new Rect2(name, wide, 15), 1);
        this.Words(name, words, Strong, 13, colour);
        _taken.Add(new Rect2(name, wide, 15).Grow(2));
        _taken.Add(new Rect2(spot - new Vector2(9, 9), new Vector2(18, 18)));
        Zone(new Rect2(spot - new Vector2(15, 15), new Vector2(30, 30)), id, () => Hud.RaiseClick(id));
    }

    private void PaintPops()
    {
        foreach (var p in _pops)
        {
            if (!See(p.At, out var on)) continue;
            var (colour, size, font) = p.Kind switch
            {
                PopKind.Damage => (Ink, 20, Strong),
                PopKind.Killed => (Red, 18, Strong),
                PopKind.Heal => (Good, 18, Strong),
                PopKind.Miss => (Soft, 16, Strong),
                _ => (Amber, 15, Strong),
            };
            var rise = 1f - Mathf.Pow(1f - Mathf.Clamp(p.Age / 0.9f, 0, 1), 3);
            var alpha = Mathf.Clamp(p.Age / 0.06f, 0, 1) * (1 - Mathf.Clamp((p.Age - 1.2f) / 0.5f, 0, 1));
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
            this.WordsOver(on + new Vector2(p.Side > 0 ? 20 : -20 - p.Wide, 36 - 36 * rise + p.Low + p.Rank * 20), p.Text, font, size, colour.Fade(alpha));
        }
    }
}
