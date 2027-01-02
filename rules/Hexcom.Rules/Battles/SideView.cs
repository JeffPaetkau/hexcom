using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Battles;

/// <summary>A place in the turn order. The guards' shows only those they know about, the squad's everybody: see <see cref="SideView.StripComplete"/>.</summary>
/// <param name="Soldier">His id, or his <paramref name="Key"/> while he has not been found.</param>
/// <param name="Name">His name, or null for a figure not yet identified.</param>
/// <param name="Key">Lasts the whole raid, before and after he is found. It says nothing about him.</param>
public sealed record StripEntry(int Soldier, Side Side, string? Name, Role? Role, bool Acted, bool Active, int Key)
{
    /// <summary>Nobody has found him yet: all that is told is that there is one more of them, and when he acts.</summary>
    public bool Unfound => Side == Side.Hostile && Soldier == Key;
}

/// <summary>A line between a hex somebody might stand in and one known opponent.</summary>
/// <param name="OfMe">The share of somebody standing there that the opponent's eyes could reach. What is left is cover.</param>
/// <param name="ToRounds">The share his weapon could reach, light walls counting half.</param>
/// <param name="OfHim">The share of him that could be seen from there.</param>
/// <param name="Watching">Whether that lies in front of him: he is in view, or was this round. If that cannot be said, see <see cref="MayWatch"/>.</param>
/// <param name="HitChance">About what a standard shot of his would have.</param>
/// <param name="Eye">His eye, for drawing the line.</param>
/// <param name="StoppedBy">Why he could see somebody there and not hit him, or not with his first round.</param>
/// <param name="Body">The chest it goes to.</param>
public sealed record Exposure(Contact Enemy, double Metres, double OfMe, double ToRounds, double OfHim, bool Watching, double HitChance, Spot Eye, Spot Body, Stopper StoppedBy = Stopper.None)
{
    /// <summary>
    /// He may be: nobody knows which way he looks, or not any more, as with something that only moved, or somebody last seen a round ago. Never together
    /// with <see cref="Watching"/>.
    /// </summary>
    public bool MayWatch { get; init; }

    /// <summary>What somebody there would have between them, and by which side of the hex, or -1. None: this one has him flanked.</summary>
    public Cover Behind { get; init; }

    public int BehindSide { get; init; } = -1;

    /// <summary>He would look and shoot leaning out past something, and <see cref="Eye"/> is where his head would be.</summary>
    public bool Leaning { get; init; }

    /// <summary>All he would get of somebody there is the head put out to look at him, and <see cref="Body"/> is that head. Looking elsewhere it would not show.</summary>
    public bool ShowsLeaning { get; init; }

    /// <summary>Somebody there would have to lean to see him as well as that.</summary>
    public bool SeenLeaning { get; init; }
}

/// <summary>What a hex offers somebody standing or crouching in it.</summary>
/// <param name="Worst">The most of him any known opponent could see.</param>
/// <param name="Danger">The chances of being hit from every known opponent, summed: for comparing hexes.</param>
public sealed record HexReport(Hex Hex, Spot Spot, Stance Stance, bool Standable, string? Indoors, double Worst, double Danger, IReadOnlyList<Exposure> Lines);

/// <summary>
/// The battle as one side is entitled to see it. The screen and the minds both read this and nothing else. It is live: the same view
/// can be kept for the whole battle.
/// </summary>
public sealed partial class SideView
{
    private readonly Battle _battle;

    /// <summary>Whether one of this side knows for himself that another of them is down. Nobody else does until he is told.</summary>
    public bool SawFall(int soldier, int fallen) => _battle.Everyone[soldier].Side == Side && _battle.Everyone[fallen].Side == Side && _battle.SawFall(soldier, fallen);

    /// <summary>Whether one of this side has that place before his eyes.</summary>
    public bool LooksOn(int soldier, Where place) => _battle.Everyone[soldier] is var s && s.Side == Side && _battle.LooksOn(s, place);

    internal SideView(Battle battle, Side side)
    {
        _battle = battle;
        Side = side;
    }

    public Side Side { get; }

    public int Round => _battle.Round;

    public int Clock => _battle.Clock;

    /// <summary>
    /// The ground with the hexes on it, as this side knows it: a door somebody else has moved stands here as this side last knew it, until one
    /// of its own sees or hears otherwise. Everything the view works out is worked out on this.
    /// </summary>
    public Field Field => _battle.FieldOf(Side);

    public RuleBook Rules => _battle.Rules;

    /// <summary>How the raid stands. Until it is over the count of the others who are down is of those this side knows about.</summary>
    public MissionState Mission => _battle.Mission is { Over: false } m
        ? m with { Statistics = m.Statistics with { HostilesDown = Fallen.Count(), HostilesCold = Fallen.Count(s => s.OutCold) } }
        : _battle.Mission;

    private IEnumerable<Soldier> Fallen => _battle.Everyone.Where(s => s.Side == Side.Hostile && s.Down && (Side == Side.Hostile || !_battle.FallUnknown(s)));

    /// <summary>Everybody on this side, the down and the gone included.</summary>
    public IEnumerable<Soldier> Own => _battle.Everyone.Where(s => s.Side == Side && !s.Waiting);

    /// <summary>The one whose turn it is, if he is ours.</summary>
    public Soldier? Active => _battle.Active is { } a && a.Side == Side ? a : null;

    /// <summary>The window waiting for this side, if one is.</summary>
    public ReactionWindow? Window => _battle.Window is { } w && w.Asked == Side ? w : null;

    /// <summary>What has happened that this side may know, from a place in the log on. Keep <see cref="LogLength"/> as the next place.</summary>
    public IEnumerable<BattleEvent> EventsFrom(int index)
    {
        for (var i = index; i < _battle.Log.Count; i++)
            if (_battle.Log[i].KnownTo.Includes(Side)) yield return _battle.Log[i];
    }

    public int LogLength => _battle.Log.Count;

    /// <summary>What an order to the active soldier would come to. Refused if it is not this side's turn.</summary>
    public OrderPlan Plan(Order order)
        => _battle.Phase == Phase.Order && Active is null ? new OrderPlan(order, "Not our turn", 0, 0, 0, Array.Empty<Witness>()) : _battle.Plan(order);

    /// <summary>
    /// What it would come to if he looked out to one side of the way he looks: through the shut door right before him, opened a crack, or else past the corner beside him.
    /// Commit the plan's own order. <see cref="PeekPlan.Round"/> says whether there is anything to look round, and the refusal why not at all.
    /// </summary>
    public OrderPlan Peek(Hand side) => Plan(_battle.PeekBy(side));

    // ---- knowing ----

    /// <summary>What most of the others carry: a stranger is taken to have one until it is known what he is.</summary>
    public Firearm UsualWeapon => _battle.UsualWeapon(Side.Other());

    /// <summary>The side's contacts: for each opponent, what the best informed of ours holds, in view if anybody has him in view.</summary>
    public IReadOnlyList<Contact> Contacts => _battle.Contacts(Side);

    public Contact? ContactOn(int subject) => Contacts.FirstOrDefault(c => c.Subject == subject);

    /// <summary>
    /// Opponents who are no longer contacts, where they were last known to be, until somebody has seen that place empty: a faint mark, and
    /// counted in what a plan and a <see cref="Report"/> warn of. Their rung is <see cref="Rung.Unaware"/>.
    /// </summary>
    public IReadOnlyList<Contact> Remembered => _battle.Remembered(Side);

    /// <summary>Whether any of ours has that place plainly before his eyes now, as far about it as a noise from there was blurred: then the noise tells nothing any more.</summary>
    public bool HasBeforeThem(Hex place, double blur) => _battle.HasBeforeHim(Side, place, blur);

    /// <summary>The hit points an opponent had left when any of ours last had him in view. Null for somebody never recognised.</summary>
    public int? HealthSeen(int subject)
        => (ContactOn(subject) ?? Remembered.FirstOrDefault(c => c.Subject == subject)) is { Identified: true } ? _battle.HealthSeen(_battle.Everyone[subject]) : null;

    /// <summary>Whether one of ours may still fire out of turn before his own turn comes, if he has the points: see <see cref="ReactionRules.ShotsBetweenTurns"/>.</summary>
    public bool MayFireOutOfTurn(Soldier soldier) => !_battle.ShotOut(Ours(soldier.Id));

    /// <summary>What one of ours holds himself. A mind decides for a soldier from these, not from the side's.</summary>
    public IReadOnlyList<Contact> ContactsOf(int observer) => _battle.ContactsOf(Ours(observer));

    /// <summary>Every opponent who is on the ground and up has his place in <see cref="Strip"/>, found or not. Those the siren calls join it when they arrive.</summary>
    public bool StripComplete => Side == Side.Player && _battle.Rules.Turns.EveryEnemyInOrder;

    /// <summary>The turn order, as far as this side can know it.</summary>
    public IReadOnlyList<StripEntry> Strip
    {
        get
        {
            var strip = new List<StripEntry>();
            foreach (var s in _battle.TurnOrder)
            {
                if (!s.InPlay && s.Side == Side) continue;
                var active = s == _battle.Active;
                if (s.Side == Side) strip.Add(new StripEntry(s.Id, s.Side, s.Name, s.Role, s.Acted, active, _battle.OrderKey(s)));
                else if (StripComplete)
                {
                    if (!s.InPlay) continue;
                    var (met, named) = (_battle.Met(Side, s), _battle.Knew(Side, s));
                    strip.Add(new StripEntry(met ? s.Id : _battle.OrderKey(s), s.Side, named ? s.Name : null, named ? s.Role : null, s.Acted, active, _battle.OrderKey(s)));
                }
                else if (_battle.ContactOf(Side, s) is { Rung: >= Rung.Searching } c)
                    strip.Add(new StripEntry(s.Id, s.Side, c.Mind.Name, c.Mind.Role, s.Acted, active && c.InView, _battle.OrderKey(s)));
            }

            return strip;
        }
    }

    /// <summary>The gas this side knows of. Nobody goes through it on his way somewhere else.</summary>
    public IReadOnlyList<GasCloud> Gas => _battle.GasKnownTo(Side);

    /// <summary>What opponents in view are in the middle of and could be stopped at, and what those on this side are, the first to be through first.</summary>
    public IReadOnlyList<Pressing> Pressing => _battle.PressingFor(Side);

    // ---- the ground ----

    /// <summary>Where one of ours can get to with a budget (default: his points left), and what it would leave him.</summary>
    public Grounds.Reach Reach(Soldier soldier, Gait gait = Gait.Walk, int? budget = null)
    {
        Ours(soldier.Id);
        var ways = _battle.WaysOf(soldier, gait, budget ?? soldier.Ap);
        var stance = (gait == Gait.Crouched) == (soldier.Stance == Stance.Crouching) ? 0 : soldier.Stats.Costs.Turn(Rules.Prices.Stance);
        stance += _battle.HomeCost(soldier, gait);
        var reached = new Dictionary<Hex, Reached>();
        foreach (var hex in ways.Hexes)
        {
            var cost = hex == soldier.Hex ? 0 : ways.CostOf(hex) + stance;
            reached[hex] = new Reached(hex, cost, soldier.Ap - cost, _battle.Kept(soldier, Math.Max(0, soldier.Ap - cost), runs: gait == Gait.Run && hex != soldier.Hex));
        }

        return new Grounds.Reach(soldier.Hex, reached, hex => ways.PathTo(hex, soldier.Facing, hex == soldier.Hex ? 0 : stance));
    }

    /// <summary>The way out one of ours could leave by from a hex, if there is one. What an order to leave asks.</summary>
    public Place? ExitAt(Hex hex) => _battle.ExitAt(hex);

    /// <summary>What a hex offers against the known opponents and those remembered, or only against those one of ours knows of himself.</summary>
    /// <param name="facing">Which way he would look. If not said, at each of them in turn: he leans out for it, and that much of him shows.</param>
    public HexReport Report(Where hex, Stance stance, int? asKnownTo = null, double? facing = null)
    {
        var lines = new List<Exposure>();
        var spot = Field.Stand(hex);
        foreach (var contact in asKnownTo is { } who ? ContactsOf(who) : Contacts.Concat(Remembered))
        {
            var leans = facing is not { } way || Bearing.Of(hex, contact.Place) is not { } to || Rules.Noticing.Attention(Bearing.Apart(way, to)) >= 1;
            var theirs = Field.LookAt(contact.Place, contact.Stance, hex, stance, Battle.WouldLean(contact), leans);
            var ours = Field.LookAt(hex, stance, contact.Place, contact.Stance, leans, _battle.Leans(contact, hex));
            var weapon = contact.Identified ? _battle.Everyone[contact.Subject].Main : UsualWeapon;
            var metres = Field.Stand(contact.Place).DistanceTo(spot);
            var toRounds = theirs.For(weapon.Family);
            var watching = !contact.MayHaveTurned && contact.Heading is { } h && (Bearing.Of(contact.Place, hex) is not { } b || Bearing.Apart(h, b) <= Rules.Noticing.FrontArc / 2 + 0.01);
            lines.Add(new Exposure(contact, metres, theirs.Eyes, toRounds, ours.Eyes, watching,
                _battle.HisShot(contact, hex, stance, moving: false, theirs).Chance,
                Field.EyeOf(contact.Place, contact.Stance, theirs), Field.HeadOf(hex, stance, theirs) ?? Body.Chest(spot, stance), theirs.StoppedBy(weapon.Family))
                { MayWatch = contact.MayHaveTurned, Leaning = theirs.Leaning, ShowsLeaning = theirs.AtLeaning, SeenLeaning = ours.Leaning, Behind = Field.CoverAgainst(hex.Hex, Field.Stand(contact.Place).Plan, out var side), BehindSide = side });
        }

        return new HexReport(hex.Hex, spot, stance, Field.CanStand(hex.Hex), Field.BuildingAt(hex.Hex)?.Id, lines.Count == 0 ? 0 : lines.Max(l => l.OfMe), lines.Sum(l => l.HitChance), lines);
    }

    /// <summary>
    /// How a shot by one of ours would stand from a hex he might be in, at a contact where it was last known to be. Null when he knows of no
    /// such opponent. It does not ask whether he may, nor whether he will have
    /// made the man out by then (the shots in a move's plan do): a chance of 0 is no line or out of range.
    /// </summary>
    /// <param name="sidearm">With the second weapon, or not with it; null for the one in his hands. A mode belongs to one of them.</param>
    public ShotPlan? ShotFrom(Soldier soldier, Where hex, Stance stance, int target, FireMode mode, bool? sidearm = null)
        => ContactsOf(soldier.Id).FirstOrDefault(c => c.Subject == target) is { } c
            ? _battle.Shot(Field, soldier, hex, stance, _battle.Everyone[target], c.Place, c.Stance, mode, targetLeans: _battle.Leans(c, hex), with: Battle.Chosen(soldier, sidearm), off: _battle.OffHisGuard(c, soldier, 0))
            : null;

    /// <summary>
    /// What a throw by one of ours would come to from a hex he could walk to this turn, standing or crouching there: refused with the reason, "A wall is
    /// in the way", as it would be on the spot. Its cost is that of the throw alone, and what is left is what he would have after the walk and the throw.
    /// </summary>
    public OrderPlan ThrowFrom(Soldier soldier, Hex hex, Stance stance, Hex at, GrenadeKind kind = GrenadeKind.Frag)
        => _battle.PlanThrowFrom(Ours(soldier.Id), hex, stance, new ThrowOrder(at, kind));

    /// <summary>
    /// How high whoever is up can throw something to a place from where he stands, the flattest first: each of these gets it there, as far as his side knows
    /// what is in the way. Empty when none does.
    /// </summary>
    public IReadOnlyList<double> ThrowPeaks(Hex at) => _battle.ThrowPeaks(at);

    /// <summary>
    /// The place to throw something in at a door, from where whoever is up stands: at those known to be in there, otherwise well into the room, and not where
    /// it would catch one of ours if it can be helped. If it cannot be done at all, the plan says why.
    /// </summary>
    public OrderPlan BestThrowIn(string doorId, GrenadeKind kind = GrenadeKind.Gas) => _battle.BestThrowIn(doorId, kind);

    /// <summary>
    /// Points fewer one of ours will have in his next turn, because he has run further than <see cref="PaceRules.LongRun"/> since the last one began. What a move
    /// would add to that is <see cref="OrderPlan.TiresBy"/>.
    /// </summary>
    public int TiresBy(Soldier soldier) => _battle.TiresBy(Ours(soldier.Id));

    private Soldier Ours(int id)
    {
        var soldier = _battle.Everyone[id];
        return soldier.Side == Side ? soldier : throw new ArgumentException($"{id} is not one of this side's soldiers.");
    }
}
