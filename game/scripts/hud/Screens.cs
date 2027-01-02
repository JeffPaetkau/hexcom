using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>A page over the whole screen: the briefing, the pause menu, the debrief. It takes all the input while it is up.</summary>
public abstract partial class HudScreen : HudPart
{
    /// <summary>The laid out width in units; the page is centred on wider screens.</summary>
    protected const float Wide = 1440f;
    protected Vector2 Origin;
    protected readonly List<string> Stops = new();

    /// <summary>The button the keys are on, so that arrows and Enter do all the mouse does.</summary>
    protected internal string? Focus;

    protected HudScreen() => Slide = Vector2.Zero;

    protected override bool Wants(HudState s) => Wanted;

    private ulong _deafUntil, _arrived;

    /// <summary>
    /// A page that comes by itself takes no keys for a moment: the one that lands on it was meant for the battle, and would send it
    /// away unread. Clicks count again sooner, since they have to be aimed.
    /// </summary>
    internal bool Deaf => Time.GetTicksMsec() < _deafUntil;
    internal bool DeafToClicks => Deaf && Time.GetTicksMsec() < _arrived + 350;

    /// <summary>Open without having been asked for by the player; deaf for so many seconds, unless it was up already.</summary>
    internal void Arrive(float deaf)
    {
        if (!Wanted) { _arrived = Time.GetTicksMsec(); _deafUntil = _arrived + (ulong)(deaf * 1000); }
        Open();
    }

    public virtual void Open() { Wanted = true; Focus = null; Dirty(); }
    public void Close() { Wanted = false; Dirty(); }

    public override void Arrange(Vector2 screen)
    {
        Home = new Rect2(Vector2.Zero, screen);
        Origin = new Vector2(Mathf.Round((screen.X - Wide) / 2f), Mathf.Round((screen.Y - 900f) / 2f));
        Glass.Place(new Rect2(Vector2.Zero, screen));
        Glass.Edge = new Color(0, 0, 0, 0);
        Glass.Tint = new Color(0.045f, 0.049f, 0.05f, 0.93f);
    }

    /// <summary>A key while this page is up; true if it was used.</summary>
    public virtual bool Key(Key key)
    {
        if (Stops.Count == 0) return false;
        var at = Focus is null ? -1 : Stops.IndexOf(Focus);
        switch (key)
        {
            case Godot.Key.Up or Godot.Key.W: Focus = Stops[at <= 0 ? Stops.Count - 1 : at - 1]; Dirty(); return true;
            case Godot.Key.Down or Godot.Key.S or Godot.Key.Tab: Focus = Stops[(at + 1) % Stops.Count]; Dirty(); return true;
            case Godot.Key.Enter or Godot.Key.KpEnter or Godot.Key.Space when Focus is { } id:
                Zones.LastOrDefault(z => z.Id == id)?.Click?.Invoke();
                return true;
        }
        return false;
    }

    /// <summary>The wheel, a notch down (+1) or up (-1).</summary>
    public virtual void Wheel(int way) { }

    protected bool Lit(string id) => Hot == id || (Hot is null && Focus == id);

    protected void Button(Rect2 at, string id, string words, string? key, bool main, Action click)
    {
        var lit = Lit(id);
        var shape = at;
        this.Fill(shape, new Color(1, 1, 1, main ? lit ? 0.2f : 0.12f : lit ? 0.1f : 0.03f));
        this.Outline(shape, lit ? Ink : main ? Soft : Hair);
        this.Words(at.Position + new Vector2(16, at.Size.Y / 2f - 9), words, Strong, 18, lit || main ? Ink : Soft);
        if (key is not null) this.WordsRight(new Vector2(at.End.X - 16, at.Position.Y + at.Size.Y / 2f - 7), key, Body, 14, main ? Soft : Faint);
        Zone(at, id, click);
        if (!Stops.Contains(id)) Stops.Add(id);
    }

    protected float Heading(Vector2 at, string words, float width)
    {
        this.Words(at, words, Body, 15, Soft);
        DrawRect(new Rect2(at.X, at.Y + 20, width, 1), Hair);
        return 32;
    }

    protected override void Paint() { Stops.Clear(); Page(); }

    protected abstract void Page();
}

/// <summary>Before the mission: what for, who goes, who is there, and a plan with the ways in.</summary>
public partial class BriefingScreen : HudScreen
{
    private BriefingView? _view;
    private readonly List<OptionView> _choices = new();

    private float _clock;

    public BriefingView? View => _view;

    public float? Asked(string id) => _choices.FirstOrDefault(c => c.Id == id)?.Value;

    /// <summary>The way in that is chosen, by id.</summary>
    public string? Way { get; private set; }

    /// <summary>New contents. Portraits arrive while it is being read, and that must not undo what has been chosen.</summary>
    public void Give(BriefingView view)
    {
        var again = Wanted && _view?.Title == view.Title;
        if (!again || view.WaysIn.All(w => w.Id != Way)) Way = view.WaysIn.Any(w => w.Id is not null && w.Id == view.Way) ? view.Way : view.WaysIn.FirstOrDefault(w => w.Id is not null)?.Id;
        var before = again ? _choices.ToList() : new List<OptionView>();
        _view = view;
        _choices.Clear();
        foreach (var c in view.Choices) _choices.Add(before.FirstOrDefault(b => b.Id == c.Id) is { } was ? c with { Value = was.Value } : c);
        _same = again;
    }

    private bool _same;

    public override void Open()
    {
        var focus = _same ? Focus : null;
        base.Open();
        Focus = focus;
        _same = false;
    }

    private void Choose(string id)
    {
        if (id == Way) return;
        Way = id;
        Hud.RaiseWay(id);
        Dirty();
    }

    /// <summary>To the next way in, down or up the list. It stops at the ends, as the other choices do.</summary>
    private bool Step(int by)
    {
        var ways = View?.WaysIn.Where(w => w.Id is not null).ToList();
        if (ways is not { Count: > 0 }) return false;
        Choose(ways[Mathf.Clamp(ways.FindIndex(w => w.Id == Way) + by, 0, ways.Count - 1)].Id!);
        return true;
    }

    // The dashes creep towards the objective, which says which way the route is walked.
    protected override bool Animate(float delta)
    {
        _clock += delta;
        var had = _above.Picture;
        // What only comes up or goes lies on sheets under the page, and the page is not drawn again for it.
        if (_above.Step(View?.Plan?.Photo?.File, delta)) _photo.QueueRedraw();
        if (_behind.Step(View?.Behind, delta)) _still.QueueRedraw();
        if (SceneUp && _scene < 1) _scene = Mathf.Min(1, _scene + delta / 1.5f);
        _still.SelfModulate = new Color(1, 1, 1, 1 - _scene);
        _still.Visible = _scene < 1;
        // They alone move while the page is read, and the page is the dearest thing there is to draw: so they are on a sheet of their own.
        _walk.Clock = _clock;
        if (_walk.Pieces.Count > 0) _walk.QueueRedraw();
        return _above.Picture != had;
    }

    private readonly Walk _walk = new();
    private readonly Sheet _still = new(), _photo = new();

    public BriefingScreen()
    {
        AddChild(_still);
        AddChild(_photo);
        AddChild(_walk);
    }

    /// <summary>Something large and plain under the page, which the page says how to draw.</summary>
    private sealed partial class Sheet : Control
    {
        public Action<Sheet>? Draws;

        public Sheet() => (MouseFilter, ShowBehindParent) = (MouseFilterEnum.Ignore, true);

        public override void _Draw() => Draws?.Invoke(this);
    }

    /// <summary>The chosen way on the plan. It lies above the page, and so it leaves out what stands on it there: letters, marks and names.</summary>
    private sealed partial class Walk : Control
    {
        private const float Dash = 9f, Gap = 7f;

        public readonly List<(Vector2 A, Vector2 B, float From)> Pieces = new();
        public float Clock;

        public Walk() => MouseFilter = MouseFilterEnum.Ignore;

        public void Set(IReadOnlyList<Vector2> line, float shortBy, IReadOnlyList<Rect2> under)
        {
            const float step = 1.5f;
            Pieces.Clear();
            var total = -shortBy;
            for (var i = 1; i < line.Count; i++) total += line[i].DistanceTo(line[i - 1]);
            var from = 0f;
            for (var i = 1; i < line.Count; i++)
            {
                var (a, b) = (line[i - 1], line[i]);
                var length = a.DistanceTo(b);
                var end = Mathf.Min(length, total - from);
                float? open = null;
                for (var d = 0f; ; d = Mathf.Min(d + step, end))
                {
                    if (end <= 0) break;
                    var at = a.MoveToward(b, d);
                    var free = !under.Any(r => r.HasPoint(at));
                    if (free) open ??= d;
                    if (open is { } began && (!free || d >= end))
                    {
                        if (d > began) Pieces.Add((a.MoveToward(b, began), at, from + began));
                        open = null;
                    }
                    if (d >= end) break;
                }
                from += length;
            }
            QueueRedraw();
        }

        public override void _Draw()
        {
            using var part = Stalls.Of("hud.Walk");
            var began = Time.GetTicksUsec();
            foreach (var (colour, width) in new[] { (new Color(Dark, 0.75f), 4.5f), (Amber, 2.2f) })
                foreach (var (a, b, from) in Pieces) this.Dashes(a, b, colour, width, Dash, Gap, Mathf.PosMod(from - Clock * 14f, Dash + Gap));
            Spent += (Time.GetTicksUsec() - began) / 1000.0;
        }
    }

    public override void Settle() { _above.Step(View?.Plan?.Photo?.File, 9); _behind.Step(View?.Behind, 9); base.Settle(); }

    /// <summary>The place itself is drawn behind the page.</summary>
    public bool SceneUp { get; set; }

    private float _scene;
    private readonly Late _above = new(), _behind = new();

    /// <summary>A picture fetched on the engine's own threads, which comes up when it is there: the page waits for none.</summary>
    private sealed class Late
    {
        private string? _file;
        private bool _asked;
        public Texture2D? Picture { get; private set; }
        public float Up { get; private set; }

        /// <summary>True while there is something new to draw.</summary>
        public bool Step(string? file, float delta)
        {
            if (file != _file)
            {
                (_file, Picture, Up) = (file, null, 0);
                // Without the picture the page is what it was before there was one.
                _asked = file is not null && ResourceLoader.Exists(file) && ResourceLoader.LoadThreadedRequest(file) == Error.Ok;
            }
            if (Picture is null && _asked && ResourceLoader.LoadThreadedGetStatus(_file) == ResourceLoader.ThreadLoadStatus.Loaded) Picture = ResourceLoader.LoadThreadedGet(_file) as Texture2D;
            if (Picture is null || Up >= 1) return false;
            Up = Mathf.Min(1, Up + delta / 0.6f);
            return true;
        }
    }

    public override void Arrange(Vector2 screen)
    {
        base.Arrange(screen);
        // Where it is, is half of what the page tells: the place is seen through it, and only what is read stands on something darker.
        Glass.Tint = new Color(0.03f, 0.03f, 0.03f, 0.5f);
    }

    /// <summary>In the hand of the slate.</summary>

    private const float MapW = 900f, MapH = 610f, MapEdge = 14f, MapFoot = 44f;

    /// <summary>What of the ground the picture from above has to show, to fill the frame round a plan of so much.</summary>
    internal static Rect2 OnPhoto(Rect2 plan)
    {
        var scale = Mathf.Min((MapW - 2 * MapEdge) / plan.Size.X, (MapH - MapFoot - 2 * MapEdge) / plan.Size.Y);
        var size = new Vector2(MapW, MapH - MapFoot) / scale * 1.02f;
        return new Rect2(plan.GetCenter() - size / 2, size);
    }

    private void Turn(int which, int way)
    {
        var c = _choices[which];
        var count = c.Kind == OptionKind.Toggle ? 2 : Math.Max(1, c.Choices?.Count ?? 1);
        // It stops at the ends: from Hard one more press must not land on Easy.
        var value = Mathf.Clamp(Mathf.RoundToInt(c.Value) + way, 0, count - 1);
        if (value == Mathf.RoundToInt(c.Value)) return;
        _choices[which] = c with { Value = value };
        Hud.RaiseOption(c.Id, value);
        Dirty();
    }

    private void PaintChoice(int which, Rect2 at)
    {
        var c = _choices[which];
        var id = "c:" + c.Id;
        var names = c.Kind == OptionKind.Toggle ? new[] { "Off", "On" } : c.Choices ?? Array.Empty<string>();
        var now = Mathf.RoundToInt(c.Value);
        this.Words(at.Position + new Vector2(0, -2), c.Name, Body, 15, Lit(id) ? Ink : Soft);
        Stops.Add(id);
        var x = at.Position.X;
        var y = at.Position.Y + 18;
        for (var i = 0; i < names.Count; i++)
        {
            var wide = Mathf.Max(HudStyle.Width(names[i], Strong, 16) + 22, 60);
            var cell = new Rect2(x, y, wide, 27);
            var spot = id + i;
            var lit = Hot == spot;
            var shape = cell;
            this.Fill(shape, new Color(1, 1, 1, i == now ? 0.16f : lit ? 0.08f : 0.02f));
            this.Outline(shape, i == now ? Soft : Hair);
            this.WordsMid(new Vector2(cell.GetCenter().X, y + 5), names[i], Strong, 16, i == now ? Ink : Soft);
            var step = i - now;
            Zone(cell, spot, () => Turn(which, step));
            x += wide - 1;
        }
        if (c.Said is { } said) this.Paragraph(new Vector2(at.Position.X + 1, y + 33), said, Body, 15, at.Size.X, Soft, 1.2f);
    }

    public override bool Key(Key key)
    {
        if (key is Godot.Key.Space or Godot.Key.Enter or Godot.Key.KpEnter && Focus != "menu") { Hud.RaiseBriefingAccepted(); return true; }
        if (key is Godot.Key.O or Godot.Key.Escape) { Hud.OpenPause(); return true; }
        // The letters before anything else: A and D would mean left and right on another page.
        if (View?.WaysIn.FirstOrDefault(w => w.Id is not null && w.Mark.Length == 1 && w.Mark[0] == (char)key) is { Id: { } way }) { Choose(way); return true; }
        if (key is Godot.Key.Up or Godot.Key.W && Step(-1)) return true;
        if (key is Godot.Key.Down or Godot.Key.S && Step(1)) return true;
        if (key is Godot.Key.Left or Godot.Key.Right && _choices.Count > 0)
        {
            var at = Focus is { } id && id.StartsWith("c:") ? _choices.FindIndex(c => c.Id == id[2..]) : 0;
            Turn(Mathf.Max(at, 0), key == Godot.Key.Right ? 1 : -1);
            return true;
        }
        return base.Key(key);
    }

    protected override void Page()
    {
        if (View is not { } v) return;
        var o = Origin;
        const float leftW = 480f;

        _still.Draws = on =>
        {
            if (_behind.Picture is not { } still) return;
            var size = still.GetSize();
            var shown = Home.Size / Mathf.Max(Home.Size.X / size.X, Home.Size.Y / size.Y);
            on.DrawRect(new Rect2(Vector2.Zero, Home.Size), new Color(0.02f, 0.02f, 0.02f));
            on.DrawTextureRectRegion(still, new Rect2(Vector2.Zero, Home.Size), new Rect2((size - shown) / 2, shown), new Color(0.4f, 0.4f, 0.4f, _behind.Up));
        };
        _still.QueueRedraw();
        this.Fill(new Rect2(o + new Vector2(-26, 34), new Vector2(leftW + 52, 832)), new Color(Dark, 0.55f));

        this.Words(o + new Vector2(0, 52), $"{(v.Kind == "" ? "Mission" : v.Kind)} {v.Title}", Strong, 34, Ink);
        this.Paragraph(o + new Vector2(0, 94), v.Place, Body, 17, leftW, Soft);

        var y = 134f;
        y += this.Paragraph(o + new Vector2(0, y), v.Situation, Body, 18, leftW, Ink, 1.34f) + 26;

        y += Heading(o + new Vector2(0, y), "To do", leftW);
        for (var i = 0; i < v.Objectives.Count; i++)
        {
            this.Words(o + new Vector2(0, y), $"{i + 1}", Body, 17, Soft);
            y += this.Paragraph(o + new Vector2(20, y), v.Objectives[i], Body, 17, leftW - 20, Ink) + 7;
        }
        y += 20;
        var choosing = v.WaysIn.Any(w => w.Id is not null);
        y += Heading(o + new Vector2(0, y), choosing ? "Choose the way in" : "Ways in", leftW);
        foreach (var way in v.WaysIn)
        {
            var tall = 21 + Break(way.Note, Body, 16, leftW - 40).Count * 16 * 1.22f;
            var on = way.Id is not null && way.Id == Way;
            var id = "way:" + way.Id;
            var lit = way.Id is not null && Hot == id;
            if (way.Id is { } chosen)
            {
                var row = new Rect2(o + new Vector2(-10, y - 5), new Vector2(leftW + 10, tall + 7));
                var shape = row;
                if (on || lit) this.Fill(shape, on ? Amber.Fade(0.13f) : new Color(1, 1, 1, 0.045f));
                if (on || lit) this.Outline(shape, on ? Amber.Fade(0.75f) : Hair);
                Zone(row, id, () => Choose(chosen));
            }
            Mark(o + new Vector2(10, y + 10), way.Mark, on, lit, !choosing);
            this.Words(o + new Vector2(32, y), way.Name, Strong, 17, on || lit || !choosing ? Ink : Soft.Lerp(Ink, 0.4f));
            if (way.Grade is { } grade) PaintGrade(new Vector2(o.X + leftW - 14, o.Y + y + 3), grade, way.GradeWord, on || lit);
            this.Paragraph(o + new Vector2(32, y + 21), way.Note, Body, 16, leftW - 40, on ? Soft.Lerp(Ink, 0.5f) : Soft, 1.22f);
            y += tall + 10;
        }
        if (v.Opposition.Count > 0)
        {
            y += 20;
            y += Heading(o + new Vector2(0, y), "Who is there, as far as we know", leftW);
            foreach (var line in v.Opposition)
            {
                this.Words(o + new Vector2(0, y), line, Body, 17, Soft);
                y += 22;
            }
        }

        const float mapX = 540f, mapY = 56f, mapW = MapW, mapH = MapH;
        var frame = new Rect2(o + new Vector2(mapX, mapY), new Vector2(mapW, mapH));
        _photo.Draws = on => on.Fill(frame, new Color(0.02f, 0.022f, 0.023f, 0.6f));
        _photo.QueueRedraw();
        var going = v.WaysIn.FirstOrDefault(w => w.Id is not null && w.Id == Way);
        var foot = going is { Bargain: not "" } ? MapFoot : 0;
        _walk.Pieces.Clear();
        _walk.QueueRedraw();
        if (v.Plan is { } plan) PaintPlan(plan, frame.GrowIndividual(0, 0, 0, -foot), frame.Grow(-MapEdge).GrowIndividual(0, 0, 0, -foot), v.WaysIn, going);
        if (foot > 0)
        {
            // What the chosen way gives and costs, along the bottom of the map it is drawn on.
            var strip = new Rect2(frame.Position.X, frame.End.Y - foot, frame.Size.X, foot);
            DrawRect(new Rect2(strip.Position, strip.Size.X, 1), Hair);
            Mark(strip.Position + new Vector2(36, foot / 2), going!.Mark, true, false, false);
            var x = strip.Position.X + 58;
            x += this.Words(new Vector2(x, strip.Position.Y + 12), going.Name, Strong, 17, Ink) + 14;
            var far = "";
            if (going.Route is { Count: > 1 } route)
            {
                var metres = 0f;
                for (var i = 1; i < route.Count; i++) metres += route[i].DistanceTo(route[i - 1]);
                far = $"{Mathf.RoundToInt(metres / 5) * 5} m on foot";
                this.WordsRight(new Vector2(strip.End.X - 18, strip.Position.Y + 13), far, Body, 16, Soft);
            }
            this.Words(new Vector2(x, strip.Position.Y + 13), Fit(going.Bargain, Body, 16, strip.End.X - 36 - HudStyle.Width(far, Body, 16) - x), Body, 16, Soft.Lerp(Ink, 0.5f));
        }
        this.Outline(frame, Hair);

        PaintSquad(v.Squad, new Rect2(o + new Vector2(mapX, mapY + mapH + 14), new Vector2(mapW, 84)));

        for (var i = 0; i < _choices.Count; i++)
        {
            var share = (mapW - 210 - 142 - 16) / _choices.Count;
            PaintChoice(i, new Rect2(o + new Vector2(mapX + i * share, 782), new Vector2(share - 20, 80)));
        }
        Button(new Rect2(o + new Vector2(mapX + mapW - 210, 796), new Vector2(210, 48)), "go", "Begin", "Space", true, () => Hud.RaiseBriefingAccepted());
        Button(new Rect2(o + new Vector2(mapX + mapW - 210 - 142, 796), new Vector2(132, 48)), "menu", "Options", "O", false, () => Hud.OpenPause());
    }

    /// <summary>
    /// Who goes, under the plan. What is the same for all of them is said once for all and not on every card: cards that all read alike look as if
    /// there were something to find on them.
    /// </summary>
    private void PaintSquad(IReadOnlyList<SquadMember> squad, Rect2 at)
    {
        if (squad.Count == 0) return;
        var role = squad.All(s => s.Role == squad[0].Role);
        var weapon = squad.All(s => s.Weapon == squad[0].Weapon);
        var kit = squad.All(s => s.Kit == squad[0].Kit) ? squad[0].Kit : "";
        var each = (at.Size.X - (squad.Count - 1) * 12) / squad.Count;
        var tall = at.Size.Y;
        if (role || weapon)
        {
            var all = string.Join(", ", new[] { role ? $"{Number(squad.Count)} {squad[0].Role.ToLowerInvariant()}s" : "", weapon ? $"all with the {squad[0].Weapon.ToLowerInvariant()}" : "", kit }.Where(w => w != ""));
            this.Words(at.Position, char.ToUpperInvariant(all[0]) + all[1..], Body, 16, Soft);
            at.Position += new Vector2(0, 24);
            tall -= 24;
        }
        for (var i = 0; i < squad.Count; i++)
        {
            var s = squad[i];
            var spot = at.Position + new Vector2(i * (each + 12), 0);
            Portrait(new Rect2(spot, new Vector2(tall * 0.86f, tall)), s.Portrait, s.Role, colour: true);
            var x = spot.X + tall * 0.86f + 12;
            var room = each - tall * 0.86f - 12;
            var lines = new[] { role ? s.Note : s.Role, weapon ? "" : s.Weapon }.Where(w => w != "").ToList();
            var y = spot.Y + (tall - 20 - lines.Count * 19) / 2f;
            this.Words(new Vector2(x, y), Fit(s.Name, Strong, 18, room), Strong, 18, Ink);
            for (var k = 0; k < lines.Count; k++) this.Words(new Vector2(x, y + 22 + k * 19), Fit(lines[k], Body, 15, room), Body, 15, Soft);
        }
    }

    private static string Number(int n) => n switch { 2 => "two", 3 => "three", 4 => "four", 5 => "five", 6 => "six", _ => $"{n}" };

    /// <summary>How hard a way is, set from its right end: three bars, as many of them full, and the word before them.</summary>
    private void PaintGrade(Vector2 end, int grade, string? word, bool bright)
    {
        var colour = grade switch { <= 1 => Good, 2 => Amber, _ => Orange };
        const float wide = 6f, step = 8f, tall = 10f, lean = 0f;
        for (var i = 0; i < 3; i++)
        {
            var x = end.X - (3 - i) * step;
            var bar = new[] { new Vector2(x + lean, end.Y), new Vector2(x + lean + wide, end.Y), new Vector2(x + wide, end.Y + tall), new Vector2(x, end.Y + tall) };
            this.Fill(bar, i < grade ? colour : new Color(1, 1, 1, 0.13f));
        }
        if (word is not null) this.WordsRight(new Vector2(end.X - 3 * step - 8, end.Y - 2), word, Body, 15, bright ? Ink : Soft);
    }

    /// <summary>The letter of a way in, in a box: full when it is the chosen one, on the list and on the map alike.</summary>
    private void Mark(Vector2 at, string letter, bool on, bool lit, bool plain, float size = 9f)
    {
        var box = new Rect2(at - new Vector2(size, size), new Vector2(2 * size, 2 * size));
        this.Fill(box, on ? Amber : new Color(0.03f, 0.034f, 0.036f, 0.95f));
        this.Outline(box, on ? Amber : lit || plain ? Ink : Soft.Fade(0.8f));
        this.WordsMid(at - new Vector2(0, 7.5f), letter, Strong, 15, on ? Dark : Ink);
    }

    /// <summary>Dashes along the whole of a line that turns, so that they do not start afresh at each corner.</summary>
    private void Trail(IReadOnlyList<Vector2> line, float shortBy, Color colour, float width, float phase)
    {
        const float dash = 9f, gap = 7f;
        var total = -shortBy;
        for (var i = 1; i < line.Count; i++) total += line[i].DistanceTo(line[i - 1]);
        var from = 0f;
        for (var i = 1; i < line.Count; i++)
        {
            var length = line[i].DistanceTo(line[i - 1]);
            var end = Mathf.Min(length, total - from);
            if (end <= 0) break;
            this.Dashes(line[i - 1], line[i - 1] + (line[i] - line[i - 1]) / length * end, colour, width, dash, gap, Mathf.PosMod(from - phase, dash + gap));
            from += length;
        }
    }

    /// <summary>The place drawn as a surveyor would: quiet ground, buildings lighter, fences as ticks, marks on top.</summary>
    private void PaintPlan(PlanMap plan, Rect2 frame, Rect2 room, IReadOnlyList<WayIn> ways, WayIn? going)
    {
        var scale = Mathf.Min(room.Size.X / plan.Bounds.Size.X, room.Size.Y / plan.Bounds.Size.Y);
        var offset = room.GetCenter() - plan.Bounds.GetCenter() * scale;
        Vector2 On(Vector2 world) => offset + world * scale;
        bool In(Vector2 at) => room.Grow(1).HasPoint(at);

        var photo = _above.Picture is not null && _above.Up > 0;
        if (photo && plan.Photo is { } from_)
        {
            // Taken down until lines and letters stand on it, and no further.
            var all = new Rect2(On(from_.Of.Position), from_.Of.Size * scale);
            var part = all.Intersection(frame);
            var dots = _above.Picture!.GetSize() / all.Size;
            var ground = _photo.Draws;
            _photo.Draws = on =>
            {
                ground?.Invoke(on);
                if (_above.Picture is { } picture) on.DrawTextureRectRegion(picture, part, new Rect2((part.Position - all.Position) * dots, part.Size * dots), new Color(0.74f, 0.74f, 0.74f, _above.Up));
            };
        }

        // A ten metre grid, so distances can be judged.
        for (var x = Mathf.Ceil(plan.Bounds.Position.X / 10) * 10; x <= plan.Bounds.End.X; x += 10)
            DrawRect(new Rect2(On(new Vector2(x, 0)).X, room.Position.Y, 1, room.Size.Y), new Color(1, 1, 1, 0.03f));
        for (var z = Mathf.Ceil(plan.Bounds.Position.Y / 10) * 10; z <= plan.Bounds.End.Y; z += 10)
            DrawRect(new Rect2(room.Position.X, On(new Vector2(0, z)).Y, room.Size.X, 1), new Color(1, 1, 1, 0.03f));

        foreach (var shape in plan.Shapes)
        {
            var points = shape.Points.Select(On).ToArray();
            if (points.Length < 2) continue;
            var (fill, line, width) = shape.Kind switch
            {
                PlanKind.Building => (new Color(0.65f, 0.65f, 0.64f, 0.24f), new Color(0.89f, 0.88f, 0.87f, 0.9f), 1.8f),
                PlanKind.Room => (new Color(0, 0, 0, 0), new Color(0.89f, 0.88f, 0.87f, 0.35f), 1f),
                PlanKind.Wall => (new Color(0.75f, 0.75f, 0.74f, 0.5f), new Color(0.89f, 0.88f, 0.87f, 0.75f), 2.2f),
                PlanKind.Fence => (new Color(0, 0, 0, 0), new Color(0.76f, 0.76f, 0.75f, 0.6f), 1.2f),
                PlanKind.Road => (new Color(1, 1, 1, 0.045f), new Color(1, 1, 1, 0.07f), 1f),
                PlanKind.Pad => (new Color(1, 1, 1, 0.04f), new Color(0.76f, 0.76f, 0.75f, 0.5f), 1.2f),
                PlanKind.Water => (new Color(0.26f, 0.25f, 0.24f, 0.4f), new Color(0.52f, 0.52f, 0.51f, 0.3f), 1f),
                PlanKind.Prop => (new Color(0.75f, 0.75f, 0.74f, 0.16f), new Color(0.76f, 0.76f, 0.75f, 0.35f), 1f),
                _ => (new Color(1, 1, 1, 0.02f), new Color(1, 1, 1, 0.06f), 1f),
            };
            if (photo)
            {
                // The picture shows what is there; the lines only say where it ends.
                if (shape.Kind is not (PlanKind.Building or PlanKind.Wall or PlanKind.Fence)) continue;
                fill = new Color(0, 0, 0, 0);
                (line, width) = (line.Fade(shape.Kind == PlanKind.Building ? 0.75f : 0.6f), shape.Kind == PlanKind.Fence ? 0.9f : 1.1f);
            }
            if (shape.Closed && points.Length >= 3) { this.Fill(points, fill); this.Outline(points, line, width); }
            else
            {
                DrawPolyline(points, line, width, true);
                if (shape.Kind == PlanKind.Fence)
                    for (var i = 1; i < points.Length; i++)
                    {
                        var along = points[i] - points[i - 1];
                        var length = along.Length();
                        var across = along.Orthogonal().Normalized() * 3.5f;
                        for (var d = 6f; d < length; d += 12) DrawLine(points[i - 1] + along / length * d - across, points[i - 1] + along / length * d + across, line, 1, true);
                    }
            }
        }

        // The way that is pointed at comes up faintly beside the chosen one, so that two can be held against each other.
        var taken = new List<Rect2>();
        var standing = new List<Rect2>();
        IReadOnlyList<Vector2>? chosenLine = null;
        Vector2? start = null;
        foreach (var way in ways)
        {
            var on = way == going;
            if (way.Route is not { Count: > 1 } route || way.Id is null || !on && Hot != "way:" + way.Id) continue;
            var line = route.Select(On).ToList();
            var goal = plan.Marks.FirstOrDefault(m => m.Kind == PlanMarkKind.Objective);
            if (goal is not null && On(goal.At).DistanceTo(line[^1]) > 4) line.Add(On(goal.At));
            if (on)
            {
                chosenLine = line;
                start = line[0];
                for (var i = 1; i < line.Count; i++)
                    for (var d = 0f; d < line[i].DistanceTo(line[i - 1]); d += 10) taken.Add(new Rect2(line[i - 1].MoveToward(line[i], d) - new Vector2(5, 5), new Vector2(10, 10)));
            }
            if (on) continue;
            Trail(line, 20, Ink.Fade(0.5f), 1.2f, 0);
            DrawCircle(line[0], 3, Ink.Fade(0.5f));
        }

        // Names after everything else, each at the first side of its thing where it lies on nothing.
        if (start is { } from) taken.Add(new Rect2(from - new Vector2(12, 12), new Vector2(24, 24)));
        // A site may have many places to start; the ones the chosen way hides must not push the names about.
        foreach (var mark in plan.Marks) if (start is null || mark.Kind != PlanMarkKind.Start) taken.Add(new Rect2(On(mark.At) - new Vector2(14, 14), new Vector2(28, 28)));
        var solid = plan.Shapes.Where(s => s.Kind == PlanKind.Building).Select(s => Around(s.Points.Select(On))).ToList();

        void Name(Rect2 thing, string words, Font font, int size, Color colour, bool besideFirst)
        {
            var wide = HudStyle.Width(words, font, size);
            var c = thing.GetCenter();
            var above = new Rect2(c.X - wide / 2f, thing.Position.Y - size - 5, wide, size + 2);
            var below = new Rect2(c.X - wide / 2f, thing.End.Y + 4, wide, size + 2);
            var right = new Rect2(thing.End.X + 6, c.Y - size / 2f - 1, wide, size + 2);
            var left = new Rect2(thing.Position.X - 6 - wide, c.Y - size / 2f - 1, wide, size + 2);
            var tries = besideFirst ? new[] { right, left, below, above } : new[] { above, below, right, left };
            var best = tries[0];
            var least = float.MaxValue;
            foreach (var at in tries)
            {
                float cost = room.Encloses(at) ? 0 : 5000;
                foreach (var other in taken) cost += at.Intersection(other).Area * 3;
                foreach (var other in solid) cost += at.Intersection(other).Area;
                if (cost < least) { least = cost; best = at; }
                if (cost <= 0) break;
            }
            taken.Add(best);
            standing.Add(best.Grow(2));
            this.WordsOver(best.Position, words, font, size, colour);
        }

        foreach (var shape in plan.Shapes)
            if (shape.Label is { } label && shape.Points.Count > 1)
                Name(Around(shape.Points.Select(On)), label, photo ? Strong : Body, 14, photo ? Ink : Soft, false);

        foreach (var mark in plan.Marks)
        {
            var at = On(mark.At);
            if (!In(at)) continue;
            switch (mark.Kind)
            {
                case PlanMarkKind.WayIn:
                    standing.Add(new Rect2(at - new Vector2(12, 12), new Vector2(24, 24)));
                    var way = ways.FirstOrDefault(w => w.Mark == mark.Label);
                    var id = "way:" + way?.Id;
                    var chosen = way is not null && way == going;
                    Mark(at, mark.Label, chosen, way?.Id is not null && Hot == id, going is null, chosen ? 10 : 9);
                    if (way?.Id is { } pick) Zone(new Rect2(at - new Vector2(20, 20), new Vector2(40, 40)), id, () => Choose(pick));
                    break;
                case PlanMarkKind.Start when start is not null: break;
                case PlanMarkKind.Objective:
                    this.Fill(new Rect2(at - new Vector2(8, 8), new Vector2(16, 16)), new Color(Dark, 0.9f));
                    this.Outline(new Rect2(at - new Vector2(6.5f, 6.5f), new Vector2(13, 13)), Gold, 1.4f);
                    this.Fill(new Rect2(at - new Vector2(2, 2), new Vector2(4, 4)), Gold);
                    if (mark.Label != "") Name(new Rect2(at - new Vector2(14, 14), new Vector2(28, 28)), mark.Label, Strong, 16, Gold, true);
                    break;
                case PlanMarkKind.Enemy:
                    this.Degree(at, 5, 0, Theirs);
                    if (mark.Label != "") Name(new Rect2(at - new Vector2(6, 6), new Vector2(12, 12)), mark.Label, Body, 14, Theirs, true);
                    break;
                default:
                    this.Outline(new Rect2(at - new Vector2(5, 5), new Vector2(10, 10)), Ink, 1.3f);
                    if (mark.Label != "") Name(new Rect2(at - new Vector2(9, 9), new Vector2(18, 18)), mark.Label, Strong, 15, Ink, true);
                    break;
            }
        }

        if (start is { } flag)
        {
            DrawCircle(flag, 6, new Color(Dark, 0.9f));
            DrawCircle(flag, 4, Amber, true, -1, true);
            Name(new Rect2(flag - new Vector2(11, 11), new Vector2(22, 22)), plan.Marks.FirstOrDefault(m => m.Kind == PlanMarkKind.Start)?.Label ?? "Start", Strong, 15, Ink, true);
            standing.Add(new Rect2(flag - new Vector2(7, 7), new Vector2(14, 14)));
        }
        if (chosenLine is not null) _walk.Set(chosenLine, 20, standing);

        static Rect2 Around(IEnumerable<Vector2> points)
        {
            var all = points.ToList();
            var box = new Rect2(all[0], Vector2.Zero);
            foreach (var p in all) box = box.Expand(p);
            return box;
        }

        // Ten metres and north, small, in the corner a map has them in.
        var ten = 10 * scale;
        var bar = new Vector2(room.End.X - ten - 8, room.Position.Y + 8);
        DrawRect(new Rect2(bar, ten, 1), Soft); DrawRect(new Rect2(bar, 1, 6), Soft); DrawRect(new Rect2(bar + new Vector2(ten, 0), new Vector2(1, 6)), Soft);
        this.WordsMid(bar + new Vector2(ten / 2, 6), "10 m", Body, 13, Soft);
    }
}

/// <summary>After it: how it went, in one word, then in numbers, then by man.</summary>
public partial class DebriefScreen : HudScreen
{
    private readonly AccountView _account = new();
    private DebriefView? _view;
    private bool _reading;

    public DebriefScreen() => AddChild(_account);

    public DebriefView? View
    {
        get => _view;
        set
        {
            _view = value;
            _reading = false;
            _account.Fill(value?.Account ?? Array.Empty<AccountRound>(), new Vector2(Wide - 240, 566));
        }
    }

    /// <summary>To the other side's account of it, or back.</summary>
    public void Read(bool on) { _reading = on && _view is { Account.Count: > 0 }; Focus = null; Dirty(); }

    internal float Scrolled => _account.At;
    internal Rect2 ScrollBar => _account.BarPlace;

    public override void Wheel(int way) { if (_reading) _account.Move(way * 90); }

    protected override bool Animate(float delta)
    {
        _account.Visible = _reading;
        _account.Position = Origin + new Vector2(120, 206);
        if (_reading) _account.Tick(delta, Hud.Cursor);
        return false;
    }

    public override void Settle() { _account.Settle(); base.Settle(); }

    public void ScrollToEnd() => _account.ToEnd(true);

    private bool ReadKey(Key key)
    {
        switch (key)
        {
            case Godot.Key.Escape or Godot.Key.K or Godot.Key.Enter or Godot.Key.KpEnter: Read(false); return true;
            case Godot.Key.Up or Godot.Key.W: _account.Move(-70); return true;
            case Godot.Key.Down or Godot.Key.S: _account.Move(70); return true;
            case Godot.Key.Pageup: _account.Leaf(-1); return true;
            case Godot.Key.Pagedown or Godot.Key.Space: _account.Leaf(1); return true;
            case Godot.Key.Home: _account.ToEnd(false); return true;
            case Godot.Key.End: _account.ToEnd(true); return true;
        }
        return false;
    }

    private void PaintAccount()
    {
        var o = Origin + new Vector2(120, 0);
        this.Words(o + new Vector2(0, 116), "What they knew", Strong, 34, Ink);
        this.WordsRight(o + new Vector2(Wide - 240, 142), "round by round", Body, 18, Soft);
        Zone(_account.BarPlace, "bar", () => _account.Hold());
        Button(new Rect2(o + new Vector2(0, 796), new Vector2(200, 46)), "back", "Back", "Esc", true, () => Read(false));
        var x = o.X + 224;
        foreach (var (key, does) in new[] { ("Up, Down", "scroll"), ("PgUp, PgDn", "a page") })
        {
            x += this.Key(new Vector2(x, o.Y + 813), key, Faint, 18) + 7;
            x += this.Words(new Vector2(x, o.Y + 814), does, Body, 16, Soft) + 18;
        }
    }

    public override bool Key(Key key)
    {
        if (_reading) return ReadKey(key);
        if (key == Godot.Key.K && _view is { Account.Count: > 0 }) { Read(true); return true; }
        // Not Space, which hurries the battle along and is tapped without looking.
        if (key == Godot.Key.R || (key is Godot.Key.Enter or Godot.Key.KpEnter && Focus is null)) { Hud.RaiseRetry(); return true; }
        return base.Key(key);
    }

    protected override void Page()
    {
        if (View is not { } v) return;
        if (_reading) { PaintAccount(); return; }
        var o = Origin + new Vector2(120, 0);
        const float width = Wide - 240;
        var (colour, word) = v.Outcome switch
        {
            Outcome.Won => (Ink, "Mission done"),
            Outcome.Lost => (Red, "Mission lost"),
            _ => (Amber, "Mission abandoned"),
        };
        this.Words(o + new Vector2(0, 112), word, Body, 17, colour);
        this.Words(o + new Vector2(0, 134), v.Verdict, Strong, 38, Ink);
        this.Paragraph(o + new Vector2(0, 186), v.Summary, Body, 18, 900, Soft);

        var y = 268f;
        var count = Mathf.Max(1, v.Statistics.Count);
        var each = width / Mathf.Max(count, 4);
        for (var i = 0; i < v.Statistics.Count; i++)
        {
            var at = o + new Vector2(i * each, y);
            DrawRect(new Rect2(at, 1, 58), Hair);
            this.Words(at + new Vector2(14, 0), v.Statistics[i].Value, Strong, 28, Ink);
            this.Words(at + new Vector2(14, 36), v.Statistics[i].Label, Body, 15, Soft);
        }

        y = 372;
        this.Words(o + new Vector2(0, y - 2), "The squad", Body, 15, Soft);
        string[] heads = { "Shots", "Hits", "Put down" };
        for (var i = 0; i < 3; i++) this.WordsRight(o + new Vector2(width - 20 - (2 - i) * 120, y - 2), heads[i], Body, 15, Soft);
        y += 22;
        // Four of the same kind are four names.
        var alike = v.Squad.All(s => s.Role == v.Squad[0].Role);
        foreach (var s in v.Squad)
        {
            var at = o + new Vector2(0, y);
            DrawRect(new Rect2(at, width, 1), Hair);
            Portrait(new Rect2(at + new Vector2(0, 7), new Vector2(56, 64)), s.Portrait, s.Role, s.Alive ? 1 : 0.45f);
            this.Words(at + new Vector2(72, alike ? 28 : 18), s.Name, Strong, 20, s.Alive ? Ink : Soft);
            if (!alike) this.Words(at + new Vector2(72, 42), s.Role, Body, 15, Soft);
            var share = s.HpMax > 0 ? (float)s.Hp / s.HpMax : 0;
            if (s.Alive)
            {
                DrawRect(new Rect2(at + new Vector2(300, 40), new Vector2(240, 3)), new Color(1, 1, 1, 0.1f));
                DrawRect(new Rect2(at + new Vector2(300, 40), new Vector2(240 * share, 3)), OfHealth(share));
                this.Words(at + new Vector2(300, 17), s.Hp == s.HpMax ? "Unhurt" : $"{s.Hp} of {s.HpMax} HP", Body, 17, OfHealth(share));
            }
            else
            {
                this.Words(at + new Vector2(300, 28), "Lost", Strong, 18, Red);
            }
            int[] figures = { s.Shots, s.Hits, s.Downed };
            for (var i = 0; i < 3; i++) this.WordsRight(at + new Vector2(width - 20 - (2 - i) * 120, 28), $"{figures[i]}", Strong, 20, figures[i] > 0 ? Ink : Faint);
            y += 86;
        }

        y += 14;
        Button(new Rect2(o + new Vector2(0, y), new Vector2(200, 46)), "retry", "Try again", "R", true, () => Hud.RaiseRetry());
        var x = 212f;
        if (v.Account.Count > 0)
        {
            Button(new Rect2(o + new Vector2(x, y), new Vector2(220, 46)), "account", "What they knew", "K", false, () => Read(true));
            x += 232;
        }
        Button(new Rect2(o + new Vector2(x, y), new Vector2(130, 46)), "quit", "Quit", null, false, () => Hud.RaiseQuit());
    }
}

/// <summary>Esc: go on, options, the keys, start again, leave, and who made what we did not.</summary>
public partial class PauseScreen : HudScreen
{
    private string _page = "";
    private bool _sure; // "Restart" asks once, because the battle would be gone

    public void Reset() { _page = ""; _sure = false; }

    public void Goto(string page) { _page = page; _sure = false; Focus = null; Dirty(); }

    public string Showing => _page;

    public override bool Key(Key key)
    {
        if (key == Godot.Key.Escape)
        {
            if (_page != "") Goto(""); else Hud.ClosePause();
            return true;
        }
        if (_page == "options" && Focus is { } id && id.StartsWith("o:") && key is Godot.Key.Left or Godot.Key.Right or Godot.Key.A or Godot.Key.D)
        {
            Nudge(Focus![2..], key is Godot.Key.Right or Godot.Key.D ? 1 : -1);
            return true;
        }
        return base.Key(key);
    }

    protected override void Page()
    {
        var o = Origin + new Vector2(120, 0);
        this.Words(o + new Vector2(0, 200), "Paused", Strong, 34, Ink);
        var y = 268f;
        void Item(string id, string words, string? key, Action click)
        {
            Button(new Rect2(o + new Vector2(0, y), new Vector2(240, 44)), id, words, key, id == "resume" || _page == id || (id == "controls" && _page == ""), click);
            y += 50;
        }
        Item("resume", "Resume", "Esc", () => Hud.ClosePause());
        if (Hud.Options.Count > 0) Item("options", "Options", null, () => Goto(_page == "options" ? "" : "options"));
        Item("controls", "Controls", null, () => Goto(_page == "controls" ? "" : "controls"));
        Item("restart", _sure ? "Sure? Start over" : "Restart", null, () => { if (_sure) Hud.RaiseRetry(); else { _sure = true; Dirty(); } });
        Item("quit", "Quit", null, () => Hud.RaiseQuit());
        Item("credits", "Credits", null, () => Goto(_page == "credits" ? "" : "credits"));

        if (_page == "options") PaintOptions(o + new Vector2(400, 196));
        else if (_page == "credits") PaintCredits(o + new Vector2(400, 196));
        else PaintControls(o + new Vector2(400, 196));
    }

    /// <summary>What was made by others. The first three ask to be named; the rest is given freely and named all the same.</summary>
    private static readonly (string What, string[] Lines)[] Credits =
    {
        ("Movement", new[]
        {
            "100STYLE. Ian Mason, Sebastian Starke, Taku Komura: Real-Time Style Modelling of Human Locomotion via",
            "Feature-Wise Transformations and Local Motion Phases (2022). ianxmason.com/100style",
            "Licence: CC BY 4.0, creativecommons.org/licenses/by/4.0. Changed: cut into single strides, starts and stops,",
            "scaled to our skeleton, averages taken out.",
            "",
            "Carnegie Mellon University Motion Capture Database. The data used in this project was obtained from",
            "mocap.cs.cmu.edu. The database was created with funding from NSF EIA-0196217. BVH files by Bruce Hahne.",
        }),
        ("Lettering", new[] { "Sofia Sans Condensed. © 2019 The Sofia Sans Project Authors. SIL Open Font License 1.1." }),
        ("Engine", new[] { "Godot Engine. © 2014 to present Godot Engine contributors, © 2007 to 2014 Juan Linietsky, Ariel Manzur. MIT licence." }),
        ("Morgan's head", new[] { "Shape fitted with ICT-FaceKit. © USC Institute for Creative Technologies. MIT licence." }),
        ("Pictures, models and sound", new[]
        {
            "Poly Haven, ambientCG, MakeHuman and its community, Nisu, and the recordists of opengameart.org and freesound.org.",
            "All CC0, public domain.",
        }),
    };

    private void PaintCredits(Vector2 at)
    {
        const float width = 800f;
        Heading(at, "Credits", width);
        var y = at.Y + 44;
        foreach (var (what, lines) in Credits)
        {
            this.Words(new Vector2(at.X + 14, y), what, Strong, 17, Ink);
            y += 26;
            foreach (var line in lines)
            {
                if (line != "") this.Words(new Vector2(at.X + 14, y), line, Body, 16, Soft);
                y += line == "" ? 10 : 22;
            }
            y += 16;
        }
    }

    private void PaintOptions(Vector2 at)
    {
        const float width = 800f;
        Heading(at, "Options", width);
        var y = at.Y + 36;
        foreach (var option in Hud.Options)
        {
            var id = "o:" + option.Id;
            var row = new Rect2(at.X, y, width, 48);
            if (Lit(id)) this.Fill(row, new Color(1, 1, 1, 0.06f));
            this.Words(new Vector2(at.X + 14, y + (option.Said is null ? 14 : 6)), option.Name, Strong, 17, Ink);
            if (option.Said is { } detail) this.Words(new Vector2(at.X + 14, y + 27), Fit(detail, Body, 14, 420), Body, 14, Faint);
            Zone(row, id, () => Nudge(option.Id, 1));
            if (!Stops.Contains(id)) Stops.Add(id);
            var right = at.X + width - 14;
            var mid = y + 24;
            switch (option.Kind)
            {
                case OptionKind.Toggle:
                    var on = option.Value > 0.5f;
                    var box = new Rect2(right - 52, mid - 11, 52, 22);
                    this.Fill(box, new Color(1, 1, 1, on ? 0.2f : 0.05f));
                    this.Outline(box, on ? Soft : Faint);
                    this.Fill(new Rect2(on ? box.End.X - 25 : box.Position.X + 3, mid - 8, 22, 16), on ? Ink : Faint);
                    this.WordsRight(new Vector2(right - 62, mid - 8), on ? "On" : "Off", Body, 17, on ? Ink : Faint);
                    break;
                case OptionKind.Slider:
                    var bar = new Rect2(right - 260, mid - 1.5f, 200, 3);
                    DrawRect(bar, new Color(1, 1, 1, 0.12f));
                    DrawRect(new Rect2(bar.Position, bar.Size.X * option.Value, 3), Soft);
                    this.Fill(new Rect2(bar.Position.X + bar.Size.X * option.Value - 3, mid - 8, 6, 16), Ink);
                    this.WordsRight(new Vector2(right, mid - 8), $"{Mathf.RoundToInt(option.Value * 100)}", Strong, 18, Ink);
                    var grab = new Rect2(bar.Position.X - 10, mid - 16, bar.Size.X + 20, 32);
                    Zone(grab, id, () => Set(option.Id, Mathf.Clamp((Hud.Cursor.X - bar.Position.X) / bar.Size.X, 0, 1)));
                    break;
                default:
                    var index = Mathf.RoundToInt(option.Value);
                    var words = option.Choices is { } choices && index >= 0 && index < choices.Count ? choices[index] : "";
                    this.WordsMid(new Vector2(right - 130, mid - 9), words, Strong, 18, Ink);
                    this.Icon("left", new Vector2(right - 250, mid), 18, Soft);
                    this.Icon("right", new Vector2(right - 10, mid), 18, Soft);
                    Zone(new Rect2(right - 268, mid - 18, 36, 36), id, () => Nudge(option.Id, -1));
                    break;
            }
            DrawRect(new Rect2(at.X, y + 50, width, 1), Hair.Fade(0.6f));
            y += 53;
        }
    }

    private void Nudge(string id, int way)
    {
        foreach (var option in Hud.Options)
        {
            if (option.Id != id) continue;
            Set(id, option.Kind switch
            {
                OptionKind.Toggle => option.Value > 0.5f ? 0 : 1,
                OptionKind.Slider => Mathf.Clamp(Mathf.Round(option.Value * 10 + way) / 10f, 0, 1),
                _ => Mathf.PosMod(Mathf.RoundToInt(option.Value) + way, Math.Max(1, option.Choices?.Count ?? 1)),
            });
            return;
        }
    }

    private void Set(string id, float value) { Hud.RaiseOption(id, value); Dirty(); }

    private static readonly (string Group, (string Keys, string Does)[] Lines)[] Controls =
    {
        ("Squad", new[]
        {
            ("F1 – F4", "Choose one; twice: go to him. Or click him"),
            ("Bksp", "End the turn for all"),
        }),
        ("Orders", new[]
        {
            ("Right click", "Go there, use it; or back out"),
            ("Click", "Choose him, aim, shoot, throw"),
            ("1  2  3", "The weapon’s ways to fire"),
            ("P  K", "Silenced pistol, knife"),
            ("4  5", "Overwatch, ambush"),
            ("6  7  N", "Grenade, smoke, gas; at a shut door in there, again: ordinary throw"),
            ("Shift", "Hold: throw it from another place"),
            ("8  9  0", "Reload, crouch or stand up, call it in"),
            ("H", "Walk or run; crouching he sneaks"),
            ("X", "Door, core, switch, way out"),
            ("Space", "Do it"),
            ("Esc", "Back out"),
            ("Tab", "Next soldier; aiming, next target"),
        }),
        ("A question", new[]
        {
            ("Space", "Take the suggested answer"),
            ("1 – 9", "Take another"),
            ("Tab", "Look at the next one first"),
            ("Esc", "Hold fire"),
        }),
        ("Looking", new[]
        {
            ("W A S D", "Move the view, as at the screen's edge"),
            ("Q  E", "Turn it"),
            ("PgUp PgDn", "Tilt it: flatter, steeper"),
            ("Alt", "Hold, and the mouse turns and tilts it; or the middle button"),
            ("Wheel", "Nearer, further"),
            ("Home", "Back to him, and the usual tilt"),
            ("C  F", "Roofs off, roofs on"),
            ("Space", "Hold to hurry what others do"),
            ("Ctrl", "Hold to show everything known"),
            ("Z", "How far he can shoot and see: tap or hold"),
            ("O", "Hold to look over to whom the card names; again for the next"),
            ("L", "What happened"),
        }),
        ("The same by letter", new[]
        {
            ("V  B", "Overwatch, ambush"), ("G  T", "Grenade, smoke"), ("R", "Reload"),
        }),
    };

    private void PaintControls(Vector2 at)
    {
        var x = at.X;
        var y = at.Y;
        for (var g = 0; g < Controls.Length; g++)
        {
            var (group, lines) = Controls[g];
            // The second column is as full as the page is high.
            if (g is 2 or 4) { x = at.X + 420 * (g / 2); y = at.Y; }
            Heading(new Vector2(x, y), group, g < 4 ? 380 : 300);
            y += 34;
            foreach (var (keys, does) in lines)
            {
                this.Words(new Vector2(x, y + 3), keys, Strong, 17, Soft);
                var from = x + 124;
                this.Paragraph(new Vector2(from, y + 3), does, Body, 17, x + 380 - from, Ink, 1.2f);
                y += Break(does, Body, 17, x + 380 - from).Count > 1 ? 50 : 32;
            }
            y += 22;
        }
    }
}
