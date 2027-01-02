using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Interface;

/// <summary>
/// The battle interface. Give it states, listen to its events; it knows no rules and keeps no count of its own.
/// </summary>
/// <remarks>
/// Add one to the scene, set <see cref="Locate"/>, call <see cref="Show"/> whenever something changed. It takes only the keys and
/// clicks it uses, before anybody else sees them, and leaves the rest: W A S D, Q, E, F, Home, Shift, the wheel and
/// both drags are the camera's, a click on the ground is the battle's, and so is a short right-click with nothing selected.
/// </remarks>
public partial class BattleHud : CanvasLayer
{
    // ---- What the player asked for. All of them are raised by mouse and keyboard alike.

    /// <summary>An action was picked from the bar, by <see cref="ActionView.Id"/>. Answer by showing a state with it selected, or do it at once.</summary>
    public event Action<string>? ActionChosen;

    /// <summary>Space or Enter outside a reaction, when something is selected, aimed at or previewed: do it.</summary>
    public event Action? Confirmed;

    /// <summary>Esc or a right-click that was not a drag, with something selected: go back to moving.</summary>
    public event Action? Cancelled;

    /// <summary>A portrait of ours was clicked, or F1 to F4 pressed: he is to have the orders, by <see cref="MemberView.Id"/>.</summary>
    public event Action<string>? SoldierChosen;

    /// <summary>The same twice at once: and the camera is to go to him.</summary>
    public event Action<string>? SoldierCentred;

    /// <summary>A head in the row was clicked: aim at him, by <see cref="HeadView.Id"/>. Only for one with a chance.</summary>
    public event Action<string>? TargetChosen;

    /// <summary>Backspace or the button, and once more if <see cref="HudState.CanAct"/> is not zero. Ignored for the first third of a second of a turn, so that a second press meant for the last one does not end it.</summary>
    public event Action? EndTurnPressed;

    /// <summary>Tab (+1) or Shift+Tab (-1), also the arrows on the target panel.</summary>
    public event Action<int>? NextTarget;

    /// <summary>A figure, a tag or a portrait was clicked, by unit id; ours or theirs.</summary>
    public event Action<string>? UnitClicked;

    /// <summary>The cursor came on to a tag or a portrait, or left it (null), so the figure can be lit.</summary>
    public event Action<string?>? UnitHovered;

    /// <summary>The answer to a reaction by <see cref="ReactionOption.Id"/>; null is "hold fire".</summary>
    public event Action<string?>? ReactionAnswered;

    /// <summary>The cursor is on an option (null: on none), so the battle can show the mover there.</summary>
    public event Action<string?>? ReactionPointedAt;

    public event Action? BriefingAccepted;

    /// <summary>A way in was chosen on the briefing, by <see cref="WayIn.Id"/>. Not raised for the one it opens with: ask <see cref="Way"/> when it is accepted.</summary>
    public event Action<string>? WayChosen;
    public event Action? RetryPressed;
    public event Action? QuitPressed;

    /// <summary>The pause menu opened (true) or closed; hold the battle's own clock while it is.</summary>
    public event Action<bool>? Paused;

    /// <summary>The screen has changed to the slate or back: what was told in colours has to be told again.</summary>
    public event Action? LookChanged;

    /// <summary>An option was changed on the options page. The interface has already taken the new value into <see cref="Options"/>.</summary>
    public event Action<string, float>? OptionChanged;

    /// <summary>A pace was clicked, by its id in <see cref="StepView.Paces"/>. The wheel is the battle's own.</summary>
    public event Action<string>? PaceChosen;

    internal void RaisePace(string id) { if (State.Phase == HudPhase.Orders) PaceChosen?.Invoke(id); }

    // ---- What the battle says.

    /// <summary>Where the top of a unit's head is now, by id, asked every frame so tags follow figures as they walk. Null falls back on the record.</summary>
    public Func<string, Vector3?>? Locate { get; set; }

    /// <summary>The lines of the options page. Empty leaves the page out of the menu.</summary>
    public IReadOnlyList<OptionView> Options { get => _options; set { _options = value; _pause.Dirty(); } }

    /// <summary>The way in that is chosen on the briefing now, and after it.</summary>
    public string? Way => _briefing.Way;

    /// <summary>What is chosen on the briefing for one of its questions.</summary>
    public float? Asked(string id) => _briefing.Asked(id);

    /// <summary>
    /// Draw a bust for a man whose picture is not there. Off, his frame stays empty until it comes, which is right for a game whose
    /// pictures arrive a moment late.
    /// </summary>
    public bool StandIns { get; set; }

    /// <summary>
    /// The battle's clock in ticks, where it is in what is being played and not where the rules have got to. Set it every frame: it runs on the screen as the
    /// time of night, and the rule under the order of play slides by as much.
    /// </summary>
    public double Clock { get; set; }

    /// <summary>Whether what our people are says anything of them. Four of the same kind are four names.</summary>
    internal bool RolesDiffer => State.Order.Where(s => s.Side == HudSide.Ours).Select(s => s.Role).Distinct().Count() > 1;

    /// <summary>True when the cursor is on the interface, so the battle should not light the ground under it.</summary>
    public bool CursorOnInterface { get; private set; }

    /// <summary>The mouse looks and does not point: what is meant is in the middle of the picture, and nothing of the interface is under it.</summary>
    public bool Caught { get => _caught; set { if (_caught == value) return; _caught = value; _dot.Visible = value; _bar.Dirty(); _end.Dirty(); Hover(); } }
    private bool _caught;
    private readonly LookDot _dot = new();

    private Vector2 Middle => GetViewport().GetVisibleRect().Size / 2f;

    /// <summary>With an arc or a throw in hand it is the ground that is pointed at: a mark on the map is looked through then.</summary>
    public bool GroundMeant { get; set; }

    /// <summary>For checks: what of the interface the pointer is on.</summary>
    public string UnderCursor { get; private set; } = "";

    /// <summary>True while a page (briefing, pause, debrief) covers the battle.</summary>
    public bool PageOpen => Page is not null;

    /// <summary>For pictures: so much time goes by for whoever is leaving the order of play, or has gone dark.</summary>
    internal void Pass(float seconds) { _strip.Pass(seconds); _quarters.Pass(seconds); }

    /// <summary>A page is up and in.</summary>
    internal bool Covered => Page is { Reveal: > 0.6f };

    /// <summary>Ctrl is held: everything known is put into words.</summary>
    public bool More { get; private set; }

    /// <summary>Shift is held: what is in his hand is to be thrown from another place, which the cursor now chooses.</summary>
    public bool Elsewhere { get; private set; }

    /// <summary>The cursor in units of the layout.</summary>
    public Vector2 Cursor { get; private set; }

    /// <summary>The screen in units of the layout: 900 high, or 1600 wide, whichever is the tighter.</summary>
    public Vector2 Screen => GetViewport().GetVisibleRect().Size;

    /// <summary>
    /// The middle of the screen that no panel covers, in the units of Camera3D.UnprojectPosition. Keep what the player must see in
    /// it: during a reaction, the man who moves and the places he will be.
    /// </summary>
    public Rect2 FreeArea
    {
        get
        {
            var screen = Screen;
            var floor = screen.Y - 20f;
            foreach (var part in _parts)
                if (part is SoldierPanel or ActionBar or EndTurnButton or ReactionPanel && part.Wanted && part.Home.Size.Y > 0)
                    floor = Mathf.Min(floor, part.Home.Position.Y);
            var right = _target.Wanted ? _target.Home.Position.X : _blast.Wanted ? _blast.Home.Position.X : _smoke.Wanted ? _smoke.Home.Position.X : _knife.Wanted ? _knife.Home.Position.X : _gas.Wanted ? _gas.Home.Position.X : screen.X;
            return new Rect2(0, Ceiling, right, Mathf.Max(floor - Ceiling, 100));
        }
    }

    /// <summary>How far down the top of the screen is taken: the order of play, and on the slate the compass under it.</summary>
    internal static float Ceiling => HudStyle.Slate ? 102f : 80f;

    /// <summary>
    /// The same for whoever stands in the middle, where the soldier's own card does not reach: from under the clock down to the row of orders, and to
    /// the left of the panel about the target. Shares of the screen.
    /// </summary>
    internal Rect2 Stage
    {
        get
        {
            var screen = Screen;
            var floor = screen.Y - 20f;
            foreach (var part in _parts)
                if (part is ActionBar or ReactionPanel && part.Wanted && part.Home.Size.Y > 0) floor = Mathf.Min(floor, part.Home.Position.Y);
            return new Rect2(0, Ceiling / screen.Y, FreeArea.End.X / screen.X, Mathf.Max(floor - Ceiling, 300) / screen.Y);
        }
    }

    /// <summary>
    /// The soldiers' pictures the screen is made of now. Set it every frame before the interface draws. Empty: there is one, of the viewport's own camera.
    /// </summary>
    public IReadOnlyList<ViewFrame> Views { get; set; } = Array.Empty<ViewFrame>();

    /// <summary>No picture has the whole screen.</summary>
    internal bool Split => Views.Count > 0 && Views.All(v => v.Whole < 1);

    /// <summary>What draws the picture that has the whole screen.</summary>
    internal Camera3D? Lens => Views.FirstOrDefault(v => v.Whole >= 1).Camera ?? GetViewport().GetCamera3D();

    /// <summary>Where a place is in a picture that lies there on the screen, whatever the size it is drawn in. False when it is behind the camera.</summary>
    internal static bool Put(Camera3D camera, Rect2 at, Vector3 place, out Vector2 on)
    {
        on = default;
        if (camera.IsPositionBehind(place)) return false;
        on = at.Position + camera.UnprojectPosition(place) / camera.GetViewport().GetVisibleRect().Size * at.Size;
        return true;
    }

    /// <summary>The reaction the cursor is on, for the map to light the same one.</summary>
    public string? ReactionHot { get; private set; }

    public HudState State { get; private set; } = new();

    private IReadOnlyList<OptionView> _options = Array.Empty<OptionView>();
    private readonly TagLayer _tags = new();
    private readonly Quarters _quarters = new();
    private readonly Study2060 _study = new();
    private readonly SlateFoot _foot = new();
    private readonly SlatePlot _plot = new();
    private readonly SlateTape _tape = new();
    private readonly SoldierPanel _soldier = new();
    private readonly ActionBar _bar = new();
    private readonly EndTurnButton _end = new();
    private readonly TurnStrip _strip = new();
    private readonly ClockPart _time = new();
    private readonly MissionLine _mission = new();
    private readonly LogPanel _log = new();
    private readonly TargetPanel _target = new();
    private readonly BlastPanel _blast = new();
    private readonly SmokePanel _smoke = new();
    private readonly KnifePanel _knife = new();
    private readonly GasPanel _gas = new();
    private readonly ReactionPanel _reaction = new();
    private readonly HexTip _tip = new();
    private readonly StepPart _step = new();
    private readonly BannerPart _banner = new();
    private readonly ExchangePart _exchange = new();
    private readonly TipPart _tips = new();
    private readonly RangeLegend _range = new();
    private readonly BriefingScreen _briefing = new();
    private readonly DebriefScreen _debrief = new();
    private readonly PauseScreen _pause = new();
    private readonly List<HudPart> _parts = new();
    private double _sinceTurn;
    private Vector2? _rightAt;
    private string? _hovered;

    public BattleHud()
    {
        Layer = 10;
        HudPart.ForgetPortraits();
        // From the back to the front.
        _parts.AddRange(new HudPart[] { _tags, _quarters, _study, _foot, _mission, _tape, _time, _strip, _plot, _log, _soldier, _bar, _end, _target, _blast, _smoke, _knife, _gas, _reaction, _range, _tips, _exchange, _banner, _tip, _step, _briefing, _debrief, _pause });
        foreach (var part in _parts)
        {
            part.Hud = this;
            AddChild(part);
        }
        AddChild(_dot);
        _tags.Wanted = _quarters.Wanted = _banner.Wanted = true;
        ProcessMode = ProcessModeEnum.Always;
    }

    private HudScreen? Page => _pause.Wanted ? _pause : _debrief.Wanted ? _debrief : _briefing.Wanted ? _briefing : null;

    /// <summary>Show this now. Cheap to call whenever something changed, and once per frame does no harm.</summary>
    public void Show(HudState state)
    {
        if (state.Phase != State.Phase || state.Soldier?.Id != State.Soldier?.Id)
        {
            var turn = state.Phase == HudPhase.Reaction || State.Phase is HudPhase.Others or HudPhase.Reaction || state.Soldier?.Id != State.Soldier?.Id;
            if (turn) _sinceTurn = 0;
        }
        State = state;
        foreach (var part in _parts) if (part is not HudScreen) part.Take(state);
        if (state.Phase != HudPhase.Reaction) ReactionHot = null;
        // He is asked again, so that was refused, or it is another turn or another raid.
        if (state.Phase == HudPhase.Orders) (_ended, _asked) = (null, (state.Soldier?.Id, state.Round));
        if (_wished is not { } wish || state.Phase == HudPhase.Busy && !New(wish.Known)) return;
        _wished = null;
        // For that turn of his and no other: he may be the last of one round and the first of the next, with nothing shown between.
        if (state.Phase == HudPhase.Orders && state.Soldier?.Id == wish.Soldier && state.Round == wish.Round && !New(wish.Known)) CallDeferred(nameof(EndNow));

        bool New(HashSet<string> known) => state.Enemies.Any(e => !known.Contains(e.Id));
    }

    /// <summary>End turn was asked for while his last order was still being shown: it counts once that is over, unless somebody new has come into view meanwhile.</summary>
    private (string? Soldier, int Round, HashSet<string> Known)? _wished;

    /// <summary>Whose turn has been ended, in which round: what is still shown of it is its end, and that is not to be asked for twice.</summary>
    private (string? Soldier, int Round)? _ended;

    /// <summary>Who was last asked for orders, and in which round. Nobody's turn can be ended before he has been asked at all: the key was meant for the man before him.</summary>
    private (string? Soldier, int Round)? _asked;

    internal bool EndWished => _wished is not null;

    private void EndNow()
    {
        if (State.Phase != HudPhase.Orders) return;
        _sinceTurn = 0;
        _ended = (State.Soldier?.Id, State.Round);
        EndTurnPressed?.Invoke();
    }

    public void Announce(Banner banner) => _banner.Say(banner);

    /// <summary>
    /// Who shoots at whom, under the turn strip; banners make room below it. Another one takes its place at once. It goes two and a half
    /// seconds after its result, or after eight without one.
    /// </summary>
    public void ShowExchange(Exchange exchange) { _exchange.Say(exchange); _tags.Shot(exchange, false); _tape.Shot(exchange, false); }

    /// <summary>The same exchange, its result now known.</summary>
    public void UpdateExchange(Exchange exchange) { _exchange.Tell(exchange); _tags.Shot(exchange, true); _tape.Shot(exchange, true); }

    /// <summary>For tests: the shot that is marked on the picture now.</summary>
    internal Exchange? ShotShown => _tags.ShotShown;

    /// <summary>How far down the banners have to stand.</summary>
    internal float ExchangeDepth => _exchange.Wanted ? _exchange.Home.Size.Y + 20f : 0;

    /// <summary>
    /// A quiet word to a first-time player, under the mission lines at the top left. It goes by itself, a new one replaces it, and it never
    /// takes a click. Two or three lines of text read best. When to say what is the caller's business.
    /// </summary>
    /// <remarks>
    /// Give it an id and call <see cref="HideTip(string)"/> with it when the player has done the thing: he needs no telling then. One shown in
    /// a reaction goes with the reaction, and any goes when a second round has begun since.
    /// </remarks>
    public void ShowTip(string title, string text, double seconds = 14, string? id = null) => _tips.Say(title, text, seconds, id);

    public void HideTip() => _tips.Wanted = false;

    /// <summary>The thing was done: take that tip away if it is the one showing. Safe to call every time the thing is done.</summary>
    public void HideTip(string id) { if (_tips.Id == id) HideTip(); }

    /// <summary>What the hover card keeps off: the man whose turn it is with his tag, then every other tag.</summary>
    internal TagLayer Tags => _tags;

    internal float LegendTakes => _range.Takes;

    internal float MissionDepth => MissionLine.Depth(State.Mission);

    /// <summary>Words that rise from a place and fade: "-34", "Miss".</summary>
    /// <summary>For the pictures: <see cref="TurnStrip.Strikes"/>.</summary>
    public bool StrikesOut(bool unfound) => _strip.Strikes(unfound);

    public void Pop(Vector3 at, string text, PopKind kind) => _tags.Pop(at, text, kind);

    public void AddLog(LogLine line) => _log.Add(line);

    /// <summary>Open it, or give it new contents while it is open; then what has been chosen on it stays chosen.</summary>
    public void OpenBriefing(BriefingView view) { _briefing.Give(view); _briefing.Arrive(0.3f); }

    /// <summary>The place itself is drawn behind the page now, and the picture that stood for it can go.</summary>
    public void SceneIsUp() => _briefing.SceneUp = true;

    /// <summary>The place from straight above, which the slate shows during the raid.</summary>
    public (string File, Rect2 Of)? Ground { set => _plot.Ground = value; }

    public void CloseBriefing() => _briefing.Close();

    public void OpenDebrief(DebriefView view) { _debrief.View = view; _debrief.Arrive(1f); }

    /// <summary>The debrief already at the other side's account.</summary>
    public void OpenAccount(DebriefView view, bool atEnd = false) { OpenDebrief(view); _debrief.Read(true); if (atEnd) _debrief.ScrollToEnd(); }

    public void CloseDebrief() => _debrief.Close();

    public void OpenPause() { _pause.Reset(); _pause.Open(); Paused?.Invoke(true); }

    /// <summary>The pause menu at one of its pages: "options", "controls" or "credits".</summary>
    public void OpenPause(string page) { OpenPause(); _pause.Goto(page); }

    public void ClosePause() { _pause.Close(); Paused?.Invoke(false); }

    /// <summary>Drop every banner, exchange, rising number and tip still waiting or showing, for a restart.</summary>
    public void ClearFeedback() { _banner.Clear(); _tags.Clear(); _tape.Clear(); _exchange.Clear(); HideTip(); }

    public void ToggleLog() { _log.Toggle(); _plot.Take(State); }

    internal bool LogOpen => _log.Open;

    /// <summary>End every slide at once, for a picture.</summary>
    public void Settle() { foreach (var part in _parts) part.Settle(); }

    /// <summary>For demonstrations and pictures: put the cursor somewhere without a hand on the mouse.</summary>
    public void PointAt(Vector2 at) { _pinned = true; Cursor = at; Hover(); }

    /// <summary>Back to the real mouse after <see cref="PointAt"/>.</summary>
    public void LetGo() => _pinned = false;

    /// <summary>The middle of a clickable place by its name, such as an action's id, for demonstrations and tests.</summary>
    /// <param name="last">The last place of that name, where there are two: a way in is on the list first and then on the map.</param>
    public Vector2 PlaceOf(string id, bool last = false)
    {
        var found = new Vector2(-1, -1);
        for (var i = _parts.Count - 1; i >= 0; i--)
            if (_parts[i].Wanted)
                foreach (var zone in _parts[i].Zones)
                    if (zone.Id == id)
                    {
                        found = _parts[i].Position + zone.At.GetCenter();
                        if (!last) return found;
                    }
        return found;
    }

    /// <summary>For tests: whether a tip is up, how far down the account has been scrolled, and where its bar is.</summary>
    public bool TipShowing => _tips.Wanted;
    internal float Scrolled => _debrief.Scrolled;
    internal Rect2 ScrollBar => _debrief.ScrollBar;

    public void HoldMore(bool on) => More = on;

    /// <summary>The range of the soldier in hand is wanted on the ground. A tap of Z switches it, and holding Z shows it for as long.</summary>
    public bool Ranging { get; set; }

    /// <summary>
    /// The picture is taken from behind his head. Helmet and shoulder then stand at the lower left and are part of what is seen, so nothing that can stand
    /// elsewhere stands on them.
    /// </summary>
    public bool Shoulder
    {
        get => _shoulder;
        set
        {
            if (_shoulder == value) return;
            _shoulder = value;
            foreach (var part in _parts) part.Dirty();
        }
    }

    private bool _shoulder;

    /// <summary>Where the helmet ends to the right, a little beyond how far it goes when he turns his head.</summary>
    internal const float PastHelmet = 504f;

    /// <summary>Behind whose head the camera is.</summary>
    public string? Wearer { get; set; }

    /// <summary>
    /// What somebody's own head and shoulders cover of a picture taken from behind them, whole or a quarter. It is measured and not taken for granted: beside a
    /// wall the camera looks over his other shoulder, and then he stands at the right.
    /// </summary>
    internal Rect2[] Helmet(Camera3D? camera, Rect2 at, string? who)
    {
        if (camera is null || who is null || (Locate?.Invoke(who) ?? State.Squad.FirstOrDefault(s => s.Id == who)?.At) is not { } top) return Array.Empty<Rect2>();
        var across = camera.GlobalBasis.X;
        return new[] { Of(-0.1f, 0.22f, 0.15f), Of(-0.36f, 0.4f, 0.27f) }.OfType<Rect2>().ToArray();

        Rect2? Of(float high, float middle, float half)
        {
            if (!Put(camera, at, top + Vector3.Up * high, out var up) || !Put(camera, at, top + Vector3.Down * middle - across * half, out var left) || !Put(camera, at, top + Vector3.Down * middle + across * half, out var right)) return null;
            return new Rect2(left.X, up.Y, right.X - left.X, Mathf.Max(1, at.End.Y - up.Y));
        }
    }

    /// <summary>The same for the whole view, and nothing with the camera above.</summary>
    internal Rect2[] Helmet(Vector2 screen) => Shoulder ? Helmet(Lens, new Rect2(Vector2.Zero, screen), Wearer ?? State.Squad.FirstOrDefault(s => s.Active)?.Id) : Array.Empty<Rect2>();

    private ulong _rangingSince;

    private void RangeKey(bool down)
    {
        const ulong tap = 350;
        if (down) (_rangingSince, Ranging) = (Ranging ? 0 : Time.GetTicksMsec(), !Ranging);
        else if (_rangingSince > 0 && Time.GetTicksMsec() - _rangingSince > tap) Ranging = false;
    }

    private bool _pinned;

    // ---- For the parts.

    /// <summary>Where the panels are, for the tags to keep clear of.</summary>
    internal IEnumerable<Rect2> Furniture()
    {
        foreach (var part in _parts)
            if (part is StepPart or SoldierPanel or ActionBar or EndTurnButton or TargetPanel or ThrowPanel or ReactionPanel or SlateFoot or SlatePlot or SlateTape or TurnStrip or ClockPart or MissionLine or TipPart or RangeLegend or ExchangePart && part.Wanted && part.Home.Size.X > 0)
                yield return part.Home.Grow(4);
        if (HudStyle.Slate && _log.Wanted && _log.Reach.HasArea()) yield return _log.Reach.Grow(4);
    }

    internal void RaiseAction(string id) { if (State.Phase == HudPhase.Orders) ActionChosen?.Invoke(id); }

    internal void Refuse(string id)
    {
        // The reason is already in the line above the bar; the click makes sure it has been seen.
        foreach (var action in State.Actions)
            if (action.Id == id && action.Refusal is { } why) AddLog(new LogLine($"{action.Name}: {why}", LogKind.Warning));
    }

    internal void RaiseConfirm() { if (State.Phase == HudPhase.Orders) Confirmed?.Invoke(); }
    internal void RaiseEndTurn()
    {
        if (State.Phase == HudPhase.Busy && State.Soldier is { } him)
        {
            if (_ended == (him.Id, State.Round) || _asked != (him.Id, State.Round)) return;
            _wished ??= (him.Id, State.Round, State.Enemies.Select(e => e.Id).ToHashSet());
            _end.Dirty();
        }
        else if (State.Phase == HudPhase.Orders && _sinceTurn > 0.3) EndNow();
    }
    internal void RaiseNext(int way) => NextTarget?.Invoke(way);
    internal void RaiseClick(string id) => UnitClicked?.Invoke(id);

    internal void RaiseReaction(string? id)
    {
        // The same guard: the prompt can come up under a key that was meant for something else.
        if (State.Phase == HudPhase.Reaction && _sinceTurn > 0.3) { _sinceTurn = 0; ReactionAnswered?.Invoke(id); }
    }

    internal void RaiseBriefingAccepted() { _briefing.Close(); BriefingAccepted?.Invoke(); }
    internal void RaiseWay(string id) => WayChosen?.Invoke(id);
    internal void RaiseRetry() { if (_pause.Wanted) ClosePause(); _debrief.Close(); RetryPressed?.Invoke(); }
    internal void RaiseQuit() => QuitPressed?.Invoke();

    internal void RaiseOption(string id, float value)
    {
        var changed = new List<OptionView>(_options);
        for (var i = 0; i < changed.Count; i++) if (changed[i].Id == id) changed[i] = changed[i] with { Value = value };
        _options = changed;
        OptionChanged?.Invoke(id, value);
    }

    // ---- Input. All in one place, so that nothing on the screen takes a click it has no use for.

    public override void _Notification(int what)
    {
        // Let go of in another window, a key is never told to have come up.
        if (what == NotificationApplicationFocusOut) More = Elsewhere = false;
    }

    public override void _Process(double delta)
    {
        using var part = Stalls.Of("hud");
        _sinceTurn += delta;
        Remember(delta);
        if (_worn != HudStyle.Slate) ChangeLook();
        if (!_pinned) Cursor = GetViewport().GetMousePosition();
        Hover();
    }

    private bool _worn = HudStyle.Slate;

    /// <summary>The other look was chosen: every part takes its place and its colours again, whatever it says.</summary>
    private void ChangeLook()
    {
        _worn = HudStyle.Slate;
        foreach (var part in _parts)
        {
            if (part is HudScreen) part.Dirty(); else part.Take(State);
            foreach (var child in part.GetChildren()) if (child is CanvasItem item) item.QueueRedraw();
        }
        LookChanged?.Invoke();
    }

    private (HudPart Part, HudZone? Zone)? Under(Vector2 at)
    {
        if (Page is { } page) return (page, page.ZoneAt(at));
        for (var i = _parts.Count - 1; i >= 0; i--)
        {
            var part = _parts[i];
            if (part is HudScreen) continue;
            if (part.ZoneAt(at) is { } zone) return (part, zone);
            if (part.Covers(at)) return (part, null);
        }
        return null;
    }

    /// <summary>A panel lies there, and not the map.</summary>
    public bool Covers(Vector2 at) => Under(at) is { } under && under.Part != _tags;

    /// <summary>The middle of what he can do, for the pointer to appear on.</summary>
    internal Vector2 MiddleOfBar => _bar.Wanted ? _bar.Position + _bar.Cells : new Vector2(Screen.X / 2f, Screen.Y - 60f);

    /// <summary>A click there is for the interface, and not for the picture behind it..</summary>
    internal bool Meets(Vector2 at) => Under(_pinned ? Cursor : at) is { } under && (under.Part.Solid || under.Zone?.Click is not null);

    private void Hover()
    {
        if (_caught) Cursor = Middle;
        var under = _caught ? null : Under(Cursor);
        foreach (var part in _parts) part.SetHot(under is { } u && u.Part == part ? u.Zone?.Id : null);
        UnderCursor = under is { } what ? $"{what.Part.GetType().Name} {what.Zone?.Id}" : "nothing";
        CursorOnInterface = under is { } on && (on.Part != _tags || on.Zone?.Click is null && !GroundMeant);
        var unit = under is { } v && v.Part is TagLayer or TurnStrip ? under?.Zone?.Id : null;
        if (_named is not null) _strip.SetHot(unit = _named);
        if (unit != _hovered) UnitHovered?.Invoke(_hovered = unit);
        var react = under is { } w && w.Part == _reaction ? w.Zone?.Id : null;
        if (_weighed is not null) _reaction.SetHot(react = _weighed);
        if (react != ReactionHot) ReactionPointedAt?.Invoke(ReactionHot = react);
    }

    public override void _Input(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseMotion motion:
                if (!_pinned) Cursor = motion.Position;
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button:
                OnLeft(button);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right } button:
                OnRight(button);
                break;
            case InputEventMouseButton wheel when PageOpen:
                if (wheel is { Pressed: true, ButtonIndex: MouseButton.WheelDown }) Page?.Wheel(1);
                if (wheel is { Pressed: true, ButtonIndex: MouseButton.WheelUp }) Page?.Wheel(-1);
                if (wheel.Pressed) Used();
                break;
            case InputEventKey key:
                OnKey(key);
                break;
        }
    }

    // Only what goes down is ever kept from the others. A page can open while a button is held, and whoever took the press, above all
    // the camera with the mouse captured, has to see it come up again.
    private void Used()
    {
        // What was asked for may have taken the whole scene away, as trying again does.
        if (IsInsideTree()) GetViewport().SetInputAsHandled();
    }

    private void OnLeft(InputEventMouseButton button)
    {
        if (_caught && !PageOpen) return;
        if (!_pinned) Cursor = button.Position;
        if (!button.Pressed) return;
        if (Under(Cursor) is not { } under) return;
        // A bare marker on the map says something and wants nothing: the click is for the ground behind it.
        if (!under.Part.Solid && under.Zone?.Click is null) return;
        if (under.Part is not HudScreen { DeafToClicks: true }) under.Zone?.Click?.Invoke();
        Used();
    }

    private void OnRight(InputEventMouseButton button)
    {
        if (PageOpen)
        {
            _rightAt = null;
            if (button.Pressed) Used();
            return;
        }
        if (button.Pressed) { _rightAt = button.Position; return; }
        var click = _rightAt is { } from && from.DistanceTo(button.Position) < 6f;
        _rightAt = null;
        if (click && State.Phase == HudPhase.Orders && Backable) Cancelled?.Invoke();
        // Never marked as used: the camera has to see the button come up again.
    }

    /// <summary>Something is chosen that can be backed out of.</summary>
    public bool Backable
    {
        get
        {
            if (State.Target is not null) return true;
            if (State.Selected is not { } id) return false;
            foreach (var action in State.Actions) if (action.Id == id) return action.Kind != ActionKind.Move;
            return true;
        }
    }

    private void OnKey(InputEventKey e)
    {
        var key = e.Keycode != Key.None ? e.Keycode : e.PhysicalKeycode;
        if (key == Key.Ctrl) { More = e.Pressed; return; }
        if (key == Key.Shift) { Elsewhere = e.Pressed; return; }
        if (key == Key.Z && !e.Pressed) { RangeKey(false); return; }
        if (!e.Pressed || e.CtrlPressed || e.AltPressed || e.MetaPressed) return;

        if (Page is { } page)
        {
            // Sliders and lists repeat while a key is held; buttons do not.
            if (e.Echo && key is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.Pageup or Key.Pagedown)) { Used(); return; }
            if (page.Deaf && key != Key.Escape && key != Key.F11) { Used(); return; }
            if (page.Key(key) || key != Key.F11) Used();
            return;
        }
        if (e.Echo) return;

        if (key == Key.L) { ToggleLog(); Used(); return; }
        if (key == Key.Z) { RangeKey(true); Used(); return; }

        if (State.Phase == HudPhase.Reaction && State.Reaction is { } reaction)
        {
            if (Digit(key) is { } n)
            {
                if (n <= reaction.Options.Count) { if (reaction.Options[n - 1].Refusal is null) RaiseReaction(reaction.Options[n - 1].Id); }
                else if (n == reaction.Options.Count + 1) RaiseReaction(null);
                Used();
            }
            else if (key == Key.Tab) { Weigh(reaction, e.ShiftPressed ? -1 : 1); Used(); }
            else if (key is Key.Space or Key.Enter or Key.KpEnter && _weighed is { } weighed) { RaiseReaction(weighed == "hold" ? null : weighed); Used(); }
            else if (key is Key.Space or Key.Enter or Key.KpEnter)
            {
                string? suggested = null;
                foreach (var option in reaction.Options) if (option.Suggested) { suggested = option.Id; break; }
                RaiseReaction(suggested);
                Used();
            }
            else if (key == Key.Escape) { RaiseReaction(null); Used(); }
            return;
        }

        switch (key)
        {
            case Key.O when State.Phase is HudPhase.Orders or HudPhase.Busy: Name(e.ShiftPressed ? -1 : 1); Used(); return;
            case Key.Escape when _named is not null: _named = null; Hover(); Used(); return;
            case Key.Escape:
                if (State.Phase == HudPhase.Orders && Backable) Cancelled?.Invoke(); else OpenPause();
                Used();
                return;
        }
        if (State.Phase == HudPhase.Busy && key == Key.Backspace) { RaiseEndTurn(); Used(); }
        if (State.Phase != HudPhase.Orders) return;

        switch (key)
        {
            case Key.Space or Key.Enter or Key.KpEnter:
                if (State.Selected is not null || State.Target is not null || State.Preview is not null) { RaiseConfirm(); Used(); }
                break;
            case Key.Backspace: RaiseEndTurn(); Used(); break;
            case Key.Tab: RaiseNext(e.ShiftPressed ? -1 : 1); Used(); break;
            case Key.H: NextPace(); Used(); break;
            case Key.R: Pick(ActionKind.Reload, ActionKind.Cool); break;
            case Key.G: Pick(ActionKind.Grenade); break;
            case Key.T: Pick(ActionKind.Smoke); break;
            case Key.C: Pick(ActionKind.Crouch, ActionKind.Stand); break;
            case Key.P: Pick(ActionKind.Pistol); break;
            case Key.K: Pick(ActionKind.Knife); break;
            case Key.N: Pick(ActionKind.Gas); break;
            case Key.V: Pick(ActionKind.Overwatch); break;
            case Key.B: Pick(ActionKind.Ambush); break;
            case Key.X: Pick(ActionKind.TakeCore, ActionKind.Use, ActionKind.Door, ActionKind.Leave); break;
            default:
                if (Digit(key) is { } n)
                {
                    // By what the action is and not by where it stands; a key whose action he does not have does nothing.
                    var label = $"{n % 10}";
                    foreach (var action in State.Actions) if (ActionBar.KeyOf(action.Kind) == label) { Choose(action); break; }
                    Used();
                }
                break;
        }
    }

    private static int? Digit(Key key) => key switch
    {
        >= Key.Key1 and <= Key.Key9 => (int)(key - Key.Key1) + 1,
        >= Key.Kp1 and <= Key.Kp9 => (int)(key - Key.Kp1) + 1,
        Key.Key0 or Key.Kp0 => 10,
        _ => null,
    };

    private void Pick(params ActionKind[] kinds)
    {
        foreach (var kind in kinds)
            foreach (var action in State.Actions)
                if (action.Kind == kind) { Choose(action); Used(); return; }
    }

    private void Choose(ActionView action)
    {
        if (action.Refusal is null) RaiseAction(action.Id); else Refuse(action.Id);
    }
}
