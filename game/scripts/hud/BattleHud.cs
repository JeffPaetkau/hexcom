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

    /// <summary>The name of an enemy on a card is pointed at, by his id, or null again: the camera goes there and back.</summary>
    public event Action<string?>? Glanced;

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

    /// <summary>An option was changed on the options page. The interface has already taken the new value into <see cref="Options"/>.</summary>
    public event Action<string, float>? OptionChanged;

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

    /// <summary>True when the cursor is on the interface, so the battle should not light the ground under it.</summary>
    public bool CursorOnInterface { get; private set; }

    /// <summary>For checks: what of the interface the pointer is on.</summary>
    public string UnderCursor { get; private set; } = "";

    /// <summary>True while a page (briefing, pause, debrief) covers the battle.</summary>
    public bool PageOpen => Page is not null;

    /// <summary>A page is up and in.</summary>
    internal bool Covered => Page is { Reveal: > 0.6f };

    /// <summary>Where the card on the right begins, or the screen ends.</summary>
    internal float Cards
    {
        get
        {
            if (new HudPart[] { _target, _blast, _smoke, _knife, _gas }.FirstOrDefault(p => p.Wanted) is not { } card) return Screen.X;
            // Asked before it has ever been up, it has no place yet.
            if (!card.Home.HasArea()) card.Arrange(Screen);
            return card.Home.Position.X;
        }
    }

    /// <summary>Everything is drawn behind the page that covers it, too faintly to be seen, so that it has been once.</summary>
    public bool Rehearsing { get; set; }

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
            var floor = Mathf.Min(screen.Y - Floor, _reaction.Wanted && _reaction.Home.Size.Y > 0 ? _reaction.Home.Position.Y : screen.Y);
            var right = Cards;
            return new Rect2(0, Ceiling, right, Mathf.Max(floor - Ceiling, 100));
        }
    }

    /// <summary>What the panels keep off the edges of the screen, and how far down and up from them the picture is taken.</summary>
    internal const float Edge = 16f, Ceiling = 78f, Floor = 138f;

    /// <summary>What draws the picture that has the whole screen.</summary>
    internal Camera3D? Lens => GetViewport().GetCamera3D();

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
    private readonly TeamPart _team = new();
    private readonly HeadRow _heads = new();
    private readonly ActionBar _bar = new();
    private readonly EndTurnButton _end = new();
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
    private readonly ChoicePart _choice = new();
    private readonly TurnSweep _sweep = new();
    private readonly BannerPart _banner = new();
    private readonly ExchangePart _exchange = new();
    private readonly TipPart _tips = new();
    private readonly CutLayer _cut;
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
        _parts.AddRange(new HudPart[] { _tags, _mission, _time, _log, _team, _heads, _bar, _end, _target, _blast, _smoke, _knife, _gas, _reaction, _range, _tips, _exchange, _banner, _sweep, _tip, _choice, _briefing, _debrief, _pause });
        foreach (var part in _parts)
        {
            part.Hud = this;
            AddChild(part);
        }
        AddChild(_cut = new CutLayer(this));
        _tags.Wanted = _banner.Wanted = true;
        ProcessMode = ProcessModeEnum.Always;
    }

    private HudScreen? Page => _pause.Wanted ? _pause : _debrief.Wanted ? _debrief : _briefing.Wanted ? _briefing : null;

    /// <summary>Show this now. Cheap to call whenever something changed, and once per frame does no harm.</summary>
    public void Show(HudState state)
    {
        if (state.Turn != State.Turn || state.Round != State.Round || (state.Phase == HudPhase.Reaction) != (State.Phase == HudPhase.Reaction)) _sinceTurn = 0;
        // Something else was done or looked at meanwhile, so that it is asked anew.
        if (state.Turn != State.Turn || state.Chosen != State.Chosen || state.Selected != State.Selected || state.CanAct != State.CanAct || state.Phase != State.Phase) _sure = 0;
        _sweep.Turned(State, state);
        State = state;
        foreach (var part in _parts) if (part is not HudScreen) part.Take(state);
        if (state.Phase != HudPhase.Reaction) ReactionHot = null;
        // Orders are wanted again, so that was refused, or it is another turn or another raid.
        if (state.Phase == HudPhase.Orders) (_ended, _asked) = (null, state.Round);
        if (_wished is not { } wish || state.Phase == HudPhase.Busy && !New(wish.Known)) return;
        _wished = null;
        if (state.Phase == HudPhase.Orders && state.Round == wish.Round && !New(wish.Known)) CallDeferred(nameof(EndNow));

        bool New(HashSet<string> known) => state.Enemies.Any(e => !known.Contains(e.Id));
    }

    /// <summary>End turn was asked for while the last order was still being shown: it counts once that is over, unless somebody new has come into view meanwhile.</summary>
    private (int Round, HashSet<string> Known)? _wished;

    /// <summary>The round whose turn has been ended: what is still shown of it is its end, and that is not to be asked for twice. And the one in which orders were wanted last.</summary>
    private int? _ended, _asked;

    /// <summary>Somebody can still act, and End turn was pressed once: for so many seconds more the second press does it.</summary>
    private double _sure;

    internal bool EndWished => _wished is not null;
    internal bool EndAsks => _sure > 0;

    private void EndNow()
    {
        if (State.Phase != HudPhase.Orders) return;
        (_sinceTurn, _sure, _ended) = (0, 0, State.Round);
        EndTurnPressed?.Invoke();
    }

    public void Announce(Banner banner) => _banner.Say(banner);

    /// <summary>
    /// Who shoots at whom, under the clock; banners make room below it. Another one takes its place at once. It goes two and a half
    /// seconds after its result, or after eight without one.
    /// </summary>
    public void ShowExchange(Exchange exchange) { _exchange.Say(exchange); _tags.Shot(exchange, false); _cut.Fired(); }

    /// <summary>The same exchange, its result now known.</summary>
    public void UpdateExchange(Exchange exchange) { _exchange.Tell(exchange); _tags.Shot(exchange, true); _cut.After(exchange); }

    /// <summary>
    /// The picture is cut to somewhere, and this is hidden: then a layer of its own says the least there is to say. Set it every frame as the camera has it. What it says comes from
    /// <see cref="CutTo"/> before the shot and from <see cref="ShowExchange"/> and <see cref="UpdateExchange"/> as at any other time.
    /// </summary>
    public bool InCut { set => _cut.On(value); }

    /// <summary>It is cut to this shot, which is about to be fired.</summary>
    public void CutTo(Exchange exchange) { _cut.On(true); _cut.Before(exchange); }

    /// <summary>Somebody is hurt in the picture by something else than a shot. Says nothing outside a cut.</summary>
    public void CutHurt(HudHurt hurt) => _cut.Hurt(hurt);

    /// <summary>For tests and pictures.</summary>
    /// <summary>
    /// While the camera flies to somebody who has just been seen for the first time: who sees whom, how far off and where, in words ("north-east", "at the barracks"). It takes the
    /// place of the line under a shot, between the same bars. Null takes it away, and the bars with it.
    /// </summary>
    public void Sights(string? who, string whom = "", int metres = 0, string where = "")
    {
        _cut.On(who is not null);
        if (who is not null) _cut.Sights(who, whom, metres, where);
    }

    internal CutLayer Cut => _cut;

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

    internal float MissionDepth => MissionLine.Depth(State.Mission);

    /// <summary>Words that rise from a place and fade: "-34", "Miss".</summary>
    /// <summary>For pictures: nothing goes across the screen.</summary>
    internal void StillSweep() => _sweep.Clear();

    public void Pop(Vector3 at, string text, PopKind kind) => _tags.Pop(at, text, kind);

    public void AddLog(LogLine line) => _log.Add(line);

    /// <summary>Open it, or give it new contents while it is open; then what has been chosen on it stays chosen.</summary>
    public void OpenBriefing(BriefingView view) { _briefing.Give(view); _briefing.Arrive(0.3f); }

    /// <summary>The place itself is drawn behind the page now, and the picture that stood for it can go.</summary>
    public void SceneIsUp() => _briefing.SceneUp = true;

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
    public void ClearFeedback() { _banner.Clear(); _tags.Clear(); _exchange.Clear(); _sweep.Clear(); _cut.Clear(); HideTip(); }

    public void ToggleLog() => _log.Toggle();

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

    /// <summary>For tests: what the last click was for, and everything that can be clicked now, where it is on the screen.</summary>
    internal (string Part, string Id)? Struck { get; set; }
    internal IEnumerable<(string Part, string Id, Rect2 At)> Clickable => _parts.Where(p => p.Wanted && p.Visible && (p is HudScreen || !PageOpen)).SelectMany(p => p.Zones.Where(z => z.Click is not null).Select(z => (p.GetType().Name, z.Id, new Rect2(p.Position + z.At.Position, z.At.Size))));

    /// <summary>For tests: whether a tip is up, how far down the account has been scrolled, and where its bar is.</summary>
    public bool TipShowing => _tips.Wanted;
    internal float Scrolled => _debrief.Scrolled;
    internal Rect2 ScrollBar => _debrief.ScrollBar;

    public void HoldMore(bool on) => More = on;

    /// <summary>The range of the soldier in hand is wanted on the ground. A tap of Z switches it, and holding Z shows it for as long.</summary>
    public bool Ranging { get; set; }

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
            if (part is TeamPart or HeadRow or ActionBar or EndTurnButton or TargetPanel or ThrowPanel or ReactionPanel or ClockPart or MissionLine or TipPart or RangeLegend or ExchangePart && part.Wanted && part.Home.Size.X > 0)
                yield return part.Home.Grow(4);
        if (_banner.Said.HasArea()) yield return _banner.Said.Grow(2);
        if (_log.Wanted && _log.Voice.HasArea()) yield return _log.Voice.Grow(4);
    }

    internal void RaiseAction(string id)
    {
        if (State.Phase != HudPhase.Orders) return;
        _stanceTold |= State.Actions.Any(a => a.Id == id && a.Kind is ActionKind.Crouch or ActionKind.Stand);
        ActionChosen?.Invoke(id);
    }

    internal void Refuse(string id)
    {
        // The reason is already in the line above the bar; the click makes sure it has been seen.
        foreach (var action in State.Actions)
            if (action.Id == id && action.Refusal is { } why) AddLog(new LogLine($"{action.Name}: {why}", LogKind.Warning));
    }

    internal void RaiseConfirm() { if (State.Phase == HudPhase.Orders) Confirmed?.Invoke(); }
    internal void RaiseEndTurn()
    {
        if (State.Turn != HudSide.Ours || State.Phase is not (HudPhase.Orders or HudPhase.Busy) || _sinceTurn <= 0.3) return;
        if (State.Phase == HudPhase.Busy && (_ended == State.Round || _asked != State.Round || _wished is not null)) return;
        if ((State.CanAct > 0 || State.CanLeave is not null) && _sure <= 0) { _sure = SureFor; _end.Dirty(); return; }
        if (State.Phase == HudPhase.Orders) { EndNow(); return; }
        (_sure, _wished) = (0, (State.Round, State.Enemies.Select(e => e.Id).ToHashSet()));
        _end.Dirty();
    }

    /// <summary>How long the question on the button stands, in seconds.</summary>
    private const double SureFor = 4;

    /// <summary>The press that is being dealt with is the second of a double one.</summary>
    private bool _twice;
    private (string? Id, ulong At) _last;

    /// <summary>One of ours was clicked, on his portrait or where he stands.</summary>
    internal void RaiseOwn(string id)
    {
        if (State.Phase is not (HudPhase.Orders or HudPhase.Busy) || State.Turn != HudSide.Ours) { SoldierCentred?.Invoke(id); return; }
        SoldierChosen?.Invoke(id);
        UnitClicked?.Invoke(id);
        if (_twice) SoldierCentred?.Invoke(id);
    }

    internal void RaiseHead(HeadView head)
    {
        if (State.Phase != HudPhase.Orders) return;
        if (head.Chance is not null) TargetChosen?.Invoke(head.Id); else AddLog(new LogLine($"{head.Name}: {head.WhyNot ?? "no shot"}", LogKind.Warning));
    }

    /// <summary>The head in the row the pointer is on, and the one of ours over whose figure or portrait it is: each lights the other.</summary>
    internal string? HeadHot => _heads.Hot;
    internal string? OwnHot => _tags.Hot;
    internal string? Pointed => _tags.Hot;
    internal void RaiseCancel() { if (State.Phase == HudPhase.Orders) Cancelled?.Invoke(); }
    internal void RaiseGlance(string? id) => Glanced?.Invoke(id);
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
        if (what == NotificationApplicationFocusOut) { More = Elsewhere = false; _stanceKey = 0; }
    }

    public override void _Process(double delta)
    {
        using var part = Stalls.Of("hud");
        _sinceTurn += delta;
        if (_sure > 0 && (_sure -= delta) <= 0) _end.Dirty();
        if (_barHeld != StanceHeld) { _barHeld = !_barHeld; _bar.Dirty(); }
        if (State.Phase != HudPhase.Reaction) _weighed = null;
        if (!_pinned) Cursor = GetViewport().GetMousePosition();
        Hover();
    }

    /// <summary>The mouse is turning the camera, and points at nothing meanwhile. Set it every frame.</summary>
    public bool Turning { get; set; }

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
    public bool Covers(Vector2 at) => Under(at) is { } under && under.Part != _tags && (under.Zone?.Click is not null || under.Part.Covers(at));

    // ---- Looking over to somebody a card names

    /// <summary>What the zone of a name on a card is called: this, and the id.</summary>
    internal const string Name = "name:";

    private string? _glance, _sought;
    private ulong _sinceSought;

    /// <summary>With the key held the camera is away: the card stays as it is, and nothing under the cursor means anything.</summary>
    public bool Glancing => _sought is not null;

    /// <summary>Those the card before him names, the worst first.</summary>
    private List<string> Named()
    {
        var who = new List<string>();
        if (State.Target is { } t) who.AddRange((t.Back?.Who ?? Array.Empty<string>()).Concat(t.Stir?.Who ?? Array.Empty<string>()));
        else if (State.Knife is { } k) who.AddRange(k.Stir?.Who ?? Array.Empty<string>());
        else if (State.Hover is { } h) who.AddRange(h.Risks.OrderBy(r => r.Level).SelectMany(r => r.Who).Concat(h.Perhaps.Select(p => p.Id).OfType<string>()));
        who.AddRange(State.Team.FirstOrDefault(m => m.Id == State.Chosen)?.HalfSeenBy ?? Array.Empty<string>());
        return who.Distinct().ToList();
    }

    /// <summary>To the first of them, and pressed again at once to the next.</summary>
    private void Seek()
    {
        var who = Named();
        if (who.Count == 0) return;
        var now = Time.GetTicksMsec();
        _sought = who[now - _sinceSought < 1200 && _soughtLast is { } last ? (who.IndexOf(last) + 1) % who.Count : 0];
        (_soughtLast, _sinceSought) = (_sought, now);
        Glance(_sought);
    }

    private string? _soughtLast;

    private void Glance(string? id)
    {
        if (_glance != id) RaiseGlance(_glance = id);
    }

    private void Hover()
    {
        var (under, tagged) = (Turning && !PageOpen ? null : Under(Cursor), _tags.Hot);
        foreach (var part in _parts) part.SetHot(under is { } u && u.Part == part ? u.Zone?.Id : null);
        if (tagged != _tags.Hot) { _heads.Dirty(); _team.Dirty(); }
        UnderCursor = under is { } what ? $"{what.Part.GetType().Name} {what.Zone?.Id}" : "nothing";
        CursorOnInterface = under is { } on && on.Part != _tags && (on.Zone?.Click is not null || on.Part.Covers(Cursor));
        var unit = under is { Part: TagLayer or HeadRow or TeamPart } ? under?.Zone?.Id : null;
        if (unit != _hovered) UnitHovered?.Invoke(_hovered = unit);
        if (_sought is not null && State.Phase != HudPhase.Orders) _sought = null;
        if (_sought is null) Glance(under?.Zone?.Id is { } zone && zone.StartsWith(Name) ? zone[Name.Length..] : null);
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
            // The mouse has the camera in hand: a click now was not meant for anything under it.
            case InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Right } button when Turning && !PageOpen:
                _rightAt = null;
                if (button.Pressed) Used();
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
        if (!_pinned) Cursor = button.Position;
        if (!button.Pressed) return;
        if (Under(Cursor) is not { } under) return;
        // A bare marker on the map says something and wants nothing: the click is for the ground behind it.
        if (!under.Part.Covers(Cursor) && under.Zone?.Click is null) return;
        _twice = button.DoubleClick;
        Struck = under.Zone is { } zone ? (under.Part.GetType().Name, zone.Id) : null;
        if (under.Part is not HudScreen { DeafToClicks: true }) under.Zone?.Click?.Invoke();
        _twice = false;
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
        if (click && State.Phase == HudPhase.Orders && State.Choice is null && Backable) Cancelled?.Invoke();
        // Never marked as used: the camera has to see the button come up again.
    }

    /// <summary>Something is chosen that can be backed out of.</summary>
    public bool Backable
    {
        get
        {
            if (State.Target is not null || State.Choice is not null) return true;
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
        if (key is Key.Key9 or Key.Kp9 && !e.Pressed) { StanceKeyUp(); return; }
        if (key == Key.O && !e.Pressed) { if (_sought is not null) { _sought = null; Glance(null); } return; }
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

        if (key == Key.O && State.Phase == HudPhase.Orders) { Seek(); Used(); return; }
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
            case >= Key.F1 and <= Key.F4 when (int)(key - Key.F1) < State.Team.Count:
                var (own, now) = (State.Team[(int)(key - Key.F1)], Time.GetTicksMsec());
                _twice = _last.Id == own.Id && now - _last.At < 400;
                _last = (own.Id, now);
                if (!own.Down && !own.Away) RaiseOwn(own.Id);
                _twice = false;
                Used();
                return;
            case Key.Escape when _sure > 0: _sure = 0; _end.Dirty(); Used(); return;
            case Key.Escape:
                if (State.Phase == HudPhase.Orders && Backable) Cancelled?.Invoke(); else OpenPause();
                Used();
                return;
        }
        if (State.Phase == HudPhase.Busy && key == Key.Backspace) { RaiseEndTurn(); Used(); }
        // While one of ours still walks another can be asked for by Tab as well as by his own key.
        if (State.Phase == HudPhase.Busy && key == Key.Tab) { RaiseNext(e.ShiftPressed ? -1 : 1); Used(); }
        if (State.Phase != HudPhase.Orders) return;

        switch (key)
        {
            case Key.Space or Key.Enter or Key.KpEnter:
                if (State.Selected is not null || State.Target is not null || State.Preview is not null) { RaiseConfirm(); Used(); }
                break;
            case Key.Backspace: RaiseEndTurn(); Used(); break;
            case Key.Tab: RaiseNext(e.ShiftPressed ? -1 : 1); Used(); break;
            case Key.R: Pick(ActionKind.Reload, ActionKind.Cool); break;
            case Key.G: Pick(ActionKind.Grenade); break;
            case Key.T: Pick(ActionKind.Smoke); break;
            case Key.P: Pick(ActionKind.Pistol); break;
            case Key.K: Pick(ActionKind.Knife); break;
            case Key.N: Pick(ActionKind.Gas); break;
            case Key.H: Pick(ActionKind.Pace); break;
            case Key.V: Pick(ActionKind.Overwatch); break;
            case Key.B: Pick(ActionKind.Ambush); break;
            case Key.X: Pick(ActionKind.TakeCore, ActionKind.Use, ActionKind.Door, ActionKind.Window, ActionKind.Leave); break;
            default:
                if (Digit(key) == 9 && State.Actions.Any(a => a.Kind is ActionKind.Crouch or ActionKind.Stand)) { _stanceKey = Time.GetTicksMsec(); Used(); break; }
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

    /// <summary>When the key for getting down or up went down, 0 if it is not.</summary>
    private ulong _stanceKey;

    private const ulong Held = 250;
    private bool _barHeld;

    /// <summary>He has just been told to by a click, and the pointer still lies there: what he would reach if he got up again is not what one looks for then.</summary>
    private bool _stanceTold;

    /// <summary>The button for getting down or up is pointed at, or its key held: the ground is to show what he could reach then.</summary>
    public bool WeighsStance
    {
        get
        {
            if (State.Phase != HudPhase.Orders || Page is not null) return false;
            var over = _bar.Hot is { } id && State.Actions.Any(a => a.Id == id && a.Kind is ActionKind.Crouch or ActionKind.Stand);
            if (!over) _stanceTold = false;
            return over && !_stanceTold || StanceHeld;
        }
    }

    internal bool StanceHeld => _stanceKey > 0 && Time.GetTicksMsec() - _stanceKey >= Held;

    /// <summary>A tap gives the order as it is let go; held, it only showed the ground.</summary>
    private void StanceKeyUp()
    {
        var (tapped, held) = (_stanceKey > 0, StanceHeld);
        _stanceKey = 0;
        if (tapped && !held && State.Phase == HudPhase.Orders && Page is null) Pick(ActionKind.Crouch, ActionKind.Stand);
    }

    private string? _weighed;

    /// <summary>The next answer is as if pointed at: the map shows it, and Space gives it.</summary>
    private void Weigh(ReactionView reaction, int way)
    {
        var ids = reaction.Options.Where(o => o.Refusal is null).Select(o => o.Id).Append("hold").ToList();
        var from = _weighed ?? reaction.Options.FirstOrDefault(o => o.Suggested)?.Id ?? "hold";
        _weighed = ids[(Math.Max(ids.IndexOf(from), 0) + way + ids.Count) % ids.Count];
        Hover();
    }

    /// <summary>For the tests: what can be clicked on the page that is up, and what a key has got to on it.</summary>
    internal (string[] Zones, string? Focus) PageHas => Page is { } page ? (page.Zones.Select(z => z.Id).Distinct().ToArray(), page.Focus) : (Array.Empty<string>(), null);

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
