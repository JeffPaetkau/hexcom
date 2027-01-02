using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Game.Play;
using Hexcom.Game.SiteParts;
using Hexcom.Rules.Sites;

namespace Hexcom.Game;

/// <summary>
/// Draws a <see cref="Site"/>: country, buildings, props, lamps and sky. Knows no rules; whoever plays the battle tells it what opened,
/// broke or went off.
/// </summary>
/// <remarks>
/// Everything is built in the constructor, so it can be told things at once. The scenery is about a hundred meshes in half a dozen materials.
/// Light is one sun with shadows, three lamp posts with shadows, and small lamps without. Rooms are on a render layer of their own so that
/// indoor lamps, which cast no shadows, do not shine out through the walls; soldiers on layer 1 are lit by both.
/// </remarks>
public partial class SiteView : Node3D
{
    /// <summary>Render layers. Soldiers and anything else that comes and goes stay on Godot's default, layer 1.</summary>
    public const uint PlainLayer = 1, IndoorLayer = 2, OutdoorLayer = 4;

    /// <summary>Four bits for whoever is in the picture of only some of our four, and whatever moves about: people are lit by every lamp, whichever they have.</summary>
    public const int FirstViewBit = 8;
    public const uint ViewLayers = 0xFu << FirstViewBit;

    /// <summary>
    /// Whoever is in none of the four pictures, and everybody else besides. The lamps have it and no picture does: with no layer at all in common the engine
    /// forgets to part a lamp from him, says so as the raid is put away, and does not draw the lamp's shadows anew when he moves.
    /// </summary>
    public const uint NobodysLayer = 1u << (FirstViewBit + 4);
    public const uint MovingLayer = PlainLayer | ViewLayers | NobodysLayer;

    /// <summary>What the view is of.</summary>
    public Site Site { get; }

    public DirectionalLight3D Sun { get; private set; } = null!;
    public Godot.Environment Air { get; private set; } = null!;

    /// <summary>How much of a wall is left standing when it is cut to look past it, metres: outer walls, and partitions.</summary>
    public float CutOuter { get; set; } = 0.5f;
    public float CutInner { get; set; } = 1.0f;

    /// <summary>
    /// How much of a door's leaves is left when its wall is cut: more than of any wall, so that a shut door stands up between its posts and one slid open shows
    /// beside them, and less than a man, who has to be seen behind it.
    /// </summary>
    public float CutLeaf { get; set; } = 1.35f;

    private readonly Paints _paints = new();

    /// <summary>What walls and things within doors are painted with: for the demo, to try what it costs.</summary>
    public IEnumerable<ShaderMaterial> Within => new[] { _paints.Inside, _paints.WallInside };
    /// <summary>The start of the names of lights to leave out, for the same.</summary>
    public string? Mute { get; set; }
    private readonly SiteBuildings _buildings;
    private readonly Dictionary<string, DoorView> _doors;
    private readonly HashSet<string> _open = new(), _low = new();
    /// <summary>A light within doors: the room it is in, and how far it has come up since that was last looked into.</summary>
    private sealed class RoomLight
    {
        public required Light3D Light { get; init; }
        public required int Room { get; init; }
        public required float Full { get; init; }

        /// <summary>Whether anybody sees it burn, and whether one of them is in its building: worked out every frame.</summary>
        public bool Wanted, Within;

        /// <summary>Daylight from a window, which burns whether there is power or not.</summary>
        public bool Day { get; init; }
        public float Shown;
    }

    private readonly Dictionary<string, List<RoomLight>> _indoors = new();
    private readonly RoomAir _air;

    /// <summary>
    /// Frames until the air of the rooms is lit. Switched on with the first of them the engine never learns of the sun's shadows for it, and there is a haze of
    /// sunlight in every room for as long as it stays on.
    /// </summary>
    private int _airDue = 20;
    private readonly RoomPlan _plan;
    private readonly RoomGlow _glow;
    private float _lamps = 1;
    private IReadOnlySet<int>? _seen;
    private readonly List<Node3D> _beacons = new();
    private Node3D _core = null!;
    private MeshInstance3D _ring = null!;
    private Vector3? _camera;

    /// <summary>Where each picture is seen from, which way and how wide from top to bottom, when there are several. Null for the one that the viewport's camera has.</summary>
    public IReadOnlyList<(Vector3 At, Vector3 Ahead, float Fov)>? Eyes { get; set; }
    private float _alarm, _alarmTo;
    private string? _hovered;

    /// <summary>How high what stands in a house stands.</summary>
    public const float Floor = 0.031f;

    /// <summary>Everything that goes dark when the generators stop, and how bright each lamp is while they run.</summary>
    private readonly List<(Light3D Light, float Energy)> _powered = new();
    private readonly List<Node3D> _live = new();
    private float _power = 1, _powerTo = 1;
    private bool _dark;

    /// <param name="strewn">What lies about on the ground, if somebody has begun to work it out already.</param>
    internal SiteView(Site site, System.Threading.Tasks.Task<Action<Node3D, Paints>>? strewn = null)
    {
        Site = site;
        Name = "Site";
        // Nothing but sums, both of them: worked out while the paints are fetched and the walls put up.
        strewn ??= System.Threading.Tasks.Task.Run(() => SiteGround.Strew(site));
        var plan = System.Threading.Tasks.Task.Run(() => new RoomPlan(site));
        var tones = GD.Load<Texture2D>("res://assets/site/ground_tone.png").GetImage();
        var bounce = System.Threading.Tasks.Task.Run(() => Bounce.Work(site, ToSun, tones));

        Stalls.Note("paints");

        _plan = plan.Result;
        _glow = new RoomGlow(site, _plan);
        Stalls.Note("plan of the rooms");
        _buildings = new SiteBuildings(site, _paints, this);
        _buildings.Build(Homely);
        foreach (var sheet in _plan.Sheets) AddChild(RoomPlan.Floor(sheet, _paints.FloorOf(SiteBuildings.FloorPaint(sheet.Building)), 0.031f));
        _doors = _buildings.Doors;

        Stalls.Note("buildings");
        var yard = new Kit();
        foreach (var prop in site.Props)
        {
            var home = site.Buildings.FirstOrDefault(b => Plan.Inside(b.Outline, prop.Centre));
            var on = HeightAt((float)prop.Centre.X, (float)prop.Centre.Z);
            if (prop.Height >= Hides && prop.Look != "core") AddThing(prop, on, home is not null);
            else Parts.Draw(home is null ? yard : _buildings.Rooms[home.Id], prop, on);
        }
        Stalls.Note("props");
        AlarmPanels(yard);

        var works = new SiteWorks(site, _paints, yard, this);
        works.Build();
        if (GetNodeOrNull<Node3D>("fence_field") is { } field) _live.Add(field);
        if (works.Gate is { } gate) _doors[site.Doors.First(d => d.Building is null).Id] = gate;
        AddLamps(yard);
        AddChild(_air = new RoomAir(site, _plan, ToSun, GroundAt));
        AddChild(new Drift());
        if (site.Props.FirstOrDefault(p => p.Look == "dish") is { } stand)
        {
            var mast = new Relay(_paints, (float)stand.Height);
            AddChild(mast);
            var sock = new Windsock(_paints) { Position = new Vector3(0, 5.2f, 0) };
            mast.AddChild(sock);
            mast.Position = new Vector3((float)stand.Centre.X, HeightAt((float)stand.Centre.X, (float)stand.Centre.Z), (float)stand.Centre.Z);
            AddMast(stand, mast);
            AddSock(stand, mast, sock);
        }

        Stalls.Note("works and lamps");
        foreach (var ((x, z), part) in yard.Squares(16)) Add(part.Node($"yard_{x}_{z}", _paints.Outside, _paints.Decals, OutdoorLayer, welded: true));
        foreach (var (id, room) in _buildings.Rooms) Add(room.Node($"room_{id}", _paints.Inside, _paints.DecalsInside, IndoorLayer, welded: true));

        Stalls.Note("yard and rooms");
        _core = BuildCore();
        AddChild(_core);
        _ring = BuildRing();
        AddChild(_ring);
        BuildSky();
        Bounce.Tell(bounce.Result, ToSun, Sun.LightColor, SunEnergy, SkyEnergy);
        _glow.Tell();
        Tries.Asked(this);
        _shownLast = this;
        Stalls.Note("sky");
        SiteGround.Build(this, site, _paints, strewn.Result);
        Stalls.Note("ground");
        NoteOutdoors();
        Stalls.Note("what is out of doors");
    }

    /// <summary>Whose light the shaders have: with "try again" the next site is there before this one has gone.</summary>
    private static SiteView? _shownLast;

    public override void _Notification(int what)
    {
        if (what != NotificationPredelete || _shownLast != this) return;
        _shownLast = null;
        Bounce.Forget();
    }

    private void Add(Node? node)
    {
        if (node is not null) AddChild(node);
    }

    // Asking -------------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// The height at a point of whatever is drawn there to stand on: the ground, the floor of a house, the sill of its door, a deck. Everything that stands or
    /// lies anywhere is set on this, people and furniture and what falls down.
    /// </summary>
    public float HeightAt(float x, float z)
    {
        foreach (var deck in Site.Decks)
        {
            var (along, across) = Plan.ToLocal(deck.Centre, deck.TurnDegrees, new Point(x, z));
            if (Math.Abs(along) <= deck.Width / 2 && Math.Abs(across) <= deck.Depth / 2) return GroundAt(x, z) + (float)deck.Height;
        }
        return FloorOrGround(x, z);
    }

    /// <summary>The ground, or the floor of the house there; decks ignored.</summary>
    public float FloorOrGround(float x, float z) => Mathf.Max(GroundAt(x, z), FloorAt(new Vector2(x, z)));

    private sealed record House(Rect2 Round, Vector2[] Outline, (Vector2 Middle, Vector2 Way, float Half)[] Doors);
    private House[]? _houses;

    /// <summary>
    /// The floor of a house, which is laid on the ground and that much higher, and the sills of its doors, which are a little higher still: whoever goes over one
    /// comes up to it and down again within a boot's length. Far down where there is none.
    /// </summary>
    private float FloorAt(Vector2 at)
    {
        _houses ??= Site.Buildings.Select(b =>
        {
            var outline = b.Outline.Select(p => p.ToVector()).ToArray();
            var round = new Rect2(outline[0], Vector2.Zero);
            foreach (var corner in outline) round = round.Expand(corner);
            return new House(round.Grow(0.4f), outline, Site.Doors.Where(d => d.Building == b.Id).Select(d => (Middle: (d.A.ToVector() + d.B.ToVector()) / 2, Way: d.B.ToVector() - d.A.ToVector())).Select(d => (d.Middle, d.Way.Normalized(), d.Way.Length() / 2)).ToArray());
        }).ToArray();
        var high = -1000f;
        foreach (var house in _houses)
        {
            if (!house.Round.HasPoint(at)) continue;
            var inside = Geometry2D.IsPointInPolygon(at, house.Outline);
            if (inside) high = Mathf.Max(high, Floor);
            foreach (var (middle, way, half) in house.Doors)
            {
                var off = at - middle;
                if (Mathf.Abs(off.Dot(way)) > half + 0.1f) continue;
                var near = 1 - Mathf.SmoothStep(SillDeep, SillDeep + 0.20f, Mathf.Abs(off.Cross(way)));
                if (near > 0) high = Mathf.Max(high, inside ? Mathf.Lerp(Floor, Sill, near) : Sill * near);
            }
        }
        return high;
    }

    /// <summary>The top of a door's sill, and how far it reaches from the middle of the wall.</summary>
    private const float Sill = 0.048f, SillDeep = 0.13f;

    /// <summary>The paint of a wall where something hits it, on the side it comes from, and whether it is a steel skin there; null for a wall of no building. A door is a steel leaf.</summary>
    public (Color Paint, bool Sheet)? Skin(string id, Vector3 at, Vector3 from)
    {
        var door = Site.Doors.FirstOrDefault(d => d.Id == id);
        if ((door?.Building ?? Site.Walls.FirstOrDefault(w => w.Id == id)?.Building) is not { } name || Site.Buildings.FirstOrDefault(b => b.Id == name) is not { } building) return null;
        var near = at + ((from - at) with { Y = 0f }).Normalized() * 0.4f;
        var skin = SiteBuildings.Skin(name, Plan.Inside(building.Outline, new Point(near.X, near.Z)), at.Y - GroundAt(at.X, at.Z));
        return door is null ? skin : (SiteBuildings.Leaf(name), true);
    }

    /// <summary>The ground alone, decks ignored.</summary>
    public float GroundAt(float x, float z) => (float)Site.Ground.Height(x, z);

    /// <summary>Where a ray from the camera first comes down on the ground or on a deck, or null. Walls and props are not in its way.</summary>
    public Vector3? Pick(Vector3 from, Vector3 direction, float limit = 400f)
    {
        direction = direction.Normalized();
        float before = 0, step = 0.5f;
        if (from.Y < GroundAt(from.X, from.Z)) return null;
        for (var t = step; t < limit; t += step)
        {
            var p = from + direction * t;
            if (p.Y <= HeightAt(p.X, p.Z))
            {
                for (var i = 0; i < 14; i++)
                {
                    var mid = (before + t) / 2;
                    var q = from + direction * mid;
                    if (q.Y <= HeightAt(q.X, q.Z)) t = mid;
                    else before = mid;
                }
                p = from + direction * t;
                return p with { Y = HeightAt(p.X, p.Z) };
            }
            before = t;
            step = Mathf.Clamp((p.Y - 6f) * 0.5f, 0.35f, 8f);
        }
        return null;
    }

    // Telling ------------------------------------------------------------------------------------------------------------------------

    /// <summary>Lift a building's roof away to look in, or put it back; the near walls are cut down for wherever the camera is.</summary>
    public void ShowInterior(string buildingId, bool open)
    {
        if (open) _open.Add(buildingId);
        else _open.Remove(buildingId);
    }

    /// <summary>
    /// Every frame: which buildings are open to view, and where the camera is. Their roofs go and the walls between the camera and the rooms
    /// are cut down; the others close up again. Not needed if <see cref="ShowInterior"/> is used: the view then follows the current camera.
    /// </summary>
    /// <param name="low">Those with somebody behind them: of these the walls on the far side go too.</param>
    public void Cutaway(IReadOnlySet<string> openBuildings, Vector3 cameraPosition, IReadOnlySet<string>? low = null)
    {
        _low.Clear();
        if (low is not null) _low.UnionWith(low);
        _open.Clear();
        _open.UnionWith(openBuildings);
        _camera = cameraPosition;
    }

    /// <summary>Roofs and walls are where they are to be in this frame, and do not go there by and by.</summary>
    public bool AtOnce { get; set; }

    /// <summary>Whether its roof is off, or on its way.</summary>
    public bool Opened(string building) => _open.Contains(building);

    /// <summary>Open or shut a door, sliding over about half a second or at once. A speed of 2 is twice as fast.</summary>
    /// <param name="crack">Not open, but so far that one can look through between the leaves.</param>
    public void SetDoor(string id, bool open, bool animated = true, float speed = 1f, bool crack = false)
    {
        if (!_doors.TryGetValue(id, out var door)) return;
        // Slowly, whoever does not want to be heard.
        var quiet = crack || door.Cracked && !open;
        door.Cracked = crack && !open;
        door.OpenTo = open ? 1 : crack ? door.Crack : 0;
        door.Speed = (id == "gate" ? 0.45f : quiet ? 0.7f : 2.2f) * speed;
        if (animated) return;
        door.Open = door.OpenTo;
        door.Settle();
    }

    /// <summary>
    /// Whether a door is barred, as far as the squad knows. It begins as the plan has it, and a door that is seen to open is barred no longer: that is minded here.
    /// </summary>
    public void SetLock(string id, bool locked)
    {
        if (_doors.TryGetValue(id, out var door) && door.Bar is { } bar) bar.Visible = locked && door.OpenTo == 0;
    }

    /// <summary>
    /// Where somebody at a door puts his hand on it: on the leaf on his side, at the pull by its edge or as near to that as he reaches, and along with the leaf from there.
    /// Null for a gate, and for a door he cannot reach.
    /// </summary>
    /// <param name="high">How high over the floor his hand goes.</param>
    public (Func<Vector3> At, Vector3 Into)? LeafFor(string id, Vector3 from, float high)
    {
        if (!_doors.TryGetValue(id, out var door) || Site.Doors.FirstOrDefault(d => d.Id == id) is not { Building: not null } plan) return null;
        Vector2 a = plan.A.ToVector(), b = plan.B.ToVector(), middle = (a + b) / 2;
        Vector3 along = door.Slide.Normalized(), centre = new(middle.X, FloorOrGround(middle.X, middle.Y), middle.Y), off = (from - centre) with { Y = 0 };
        var into = along.Cross(Vector3.Up);
        if (into.Dot(off) > 0) into = -into;
        float half = a.DistanceTo(b) / 2, aside = off.Dot(along), away = Mathf.Abs(off.Dot(into));
        // Before the middle of it he takes the one at his left hand.
        var side = Mathf.Abs(aside) > 0.12f ? Mathf.Sign(aside) : Mathf.Sign(into.Cross(Vector3.Up).Dot(along)) * -1;
        aside *= side;
        var reach = Mathf.Sqrt(Mathf.Max(0, 0.96f * 0.96f - away * away));
        if (aside - reach > half - 0.08f) return null;
        // Beside the frame his arm goes round it and not through it; of a leaf slid home there is only the edge to take hold of.
        float gone() => door.Left.Position.Length();
        var home = gone() > 0.5f * door.Slide.Length();
        float nearest = Mathf.Max(0.05f, aside - reach), furthest = Mathf.Max(nearest, half - (home ? 0.04f : aside > half ? 0.12f : 0.06f));
        var on = Mathf.Clamp(home ? gone() + 0.03f : 0.11f, nearest, furthest) - gone();
        return (() => centre + along * (side * Mathf.Clamp(on + gone(), nearest, furthest)) - into * 0.075f + Vector3.Up * high, into);
    }

    /// <summary>Whether it is drawn standing open, or on its way there. A crack is not open.</summary>
    public bool DoorOpen(string id) => _doors.TryGetValue(id, out var door) && door is { OpenTo: > 0, Cracked: false };

    public bool DoorCracked(string id) => _doors.TryGetValue(id, out var door) && door.Cracked;

    /// <summary>Whether a pane is still in its frame.</summary>
    public bool GlassWhole(string id) => _buildings.Panes.ContainsKey(id);

    /// <summary>Break a pane: its wall's id.</summary>
    public void BreakGlass(string id)
    {
        if (!_buildings.Panes.Remove(id, out var pane)) return;
        var whole = pane.Mesh;
        pane.Mesh = SiteBuildings.Shards(whole, id.Length * 7919);
        _broken[id] = (pane, whole, new());
    }

    private readonly Dictionary<string, (MeshInstance3D Pane, Mesh Whole, List<(Vector3, float)> Swept)> _broken = new();

    public bool IsSmashed(string id) => _broken.ContainsKey(id);

    /// <summary>What still stands in the lower edge of a broken window is cleared there, so far on either side: before anybody puts his hands on it.</summary>
    public void SweepSill(string id, Vector3 at, float wide)
    {
        if (!_broken.TryGetValue(id, out var b)) return;
        b.Swept.Add((b.Pane.GlobalTransform.AffineInverse() * at, wide));
        b.Pane.Mesh = SiteBuildings.Shards(b.Whole, id.Length * 7919, b.Swept);
    }

    /// <summary>Whether light is seen in the air of the rooms.</summary>
    public bool AirLit
    {
        get => Air.VolumetricFogEnabled;
        set => (Air.VolumetricFogEnabled, _air.Visible) = (value, value);
    }

    /// <summary>The core is gone from its cradle, or back.</summary>
    public void SetCoreTaken(bool taken) => _core.Visible = !taken;

    /// <summary>It as a thing by itself, its middle at the origin: in somebody's hands or on his back.</summary>
    public Node3D? CoreThing()
    {
        if (_coreCell is null) return null;
        var (held, cell) = (new Node3D { Name = "core" }, (Node3D)_coreCell.Duplicate());
        held.AddChild(cell);
        cell.Position = Vector3.Down * CoreMiddle;
        return held;
    }

    private Node3D? _coreCell;

    /// <summary>How high above its foot the middle of the core is.</summary>
    public const float CoreMiddle = 0.29f * CoreSize, CoreSize = 0.62f;

    /// <summary>Where it stands; null once it has been taken, or where there is none.</summary>
    public Vector3? CoreAt => _core.Visible && _core.GetChildCount() > 0 ? _core.GlobalPosition : null;

    /// <summary>The lamps dip and flicker, and come back.</summary>
    public void Falter() { if (_powerTo > 0) _power = 0.1f; }

    /// <summary>The alarm: beacons turn red and sweep, strips go red.</summary>
    public void SetAlarm(bool on) => _alarmTo = on ? 1 : 0;

    /// <summary>The generators: off, the energy fence is down, lamps and strips are dead, and rooms have only what day comes in at the windows.</summary>
    public void SetPower(bool on) => _powerTo = on ? 1 : 0;

    /// <summary>The lamps within doors near a place, burning or not: for what hangs in the air there.</summary>
    public IEnumerable<OmniLight3D> LampsBy(Vector3 at) => _indoors.Values.SelectMany(l => l).Select(l => l.Light).OfType<OmniLight3D>().Where(l => l.GlobalPosition.DistanceSquaredTo(at) < 196f);

    /// <summary>Light up a door that can be clicked, or null for none.</summary>
    public void HoverDoor(string? id)
    {
        if (id == _hovered) return;
        if (_hovered is not null && _doors.TryGetValue(_hovered, out var old)) foreach (var leaf in old.Leaves) leaf.SetInstanceShaderParameter("hover", 0f);
        _hovered = id;
        if (id is not null && _doors.TryGetValue(id, out var door)) foreach (var leaf in door.Leaves) leaf.SetInstanceShaderParameter("hover", 1f);
    }

    /// <summary>Ring a place that can be used (the core, an alarm panel), or null for none.</summary>
    public void HoverPlace(string? id)
    {
        var place = id is null ? null : Site.Places.FirstOrDefault(p => p.Id == id);
        _ring.Visible = place is not null;
        if (place is null) return;
        _ring.Position = new Vector3((float)place.At.X, HeightAt((float)place.At.X, (float)place.At.Z) + 0.06f, (float)place.At.Z);
    }

    // Every frame --------------------------------------------------------------------------------------------------------------------

    public override void _Process(double delta) => Advance((float)delta);

    /// <summary>Arrive at once at whatever was asked for: for pictures.</summary>
    public void Settle() => Advance(100f);

    private void Advance(float delta)
    {
        Thin(delta);
        var swung = false;
        foreach (var door in _doors.Values)
        {
            if (door.Open == door.OpenTo) continue;
            swung = true;
            door.Open = Mathf.MoveToward(door.Open, door.OpenTo, delta * door.Speed);
            door.Settle();
        }

        _glow.Carry(swung ? _doors.Where(d => d.Value.OpenTo > 0.3f).Select(d => d.Key) : null, _powerTo > 0, Sun.LightEnergy / SunEnergy);

        if (_alarm != _alarmTo)
        {
            _alarm = Mathf.MoveToward(_alarm, _alarmTo, delta * 3f);
            _paints.Alarm(_alarm);
        }
        if (_power != _powerTo)
        {
            // Lamps die in stutters, not in a fade.
            _power = Mathf.MoveToward(_power, _powerTo, delta * 1.4f);
            var shown = _power is 0 or 1 ? _power : _power * (0.4f + 0.6f * (int)(_power * 23) % 2);
            _paints.Power(shown);
            _dark = shown < 0.3f;
            foreach (var (light, energy) in _powered)
            {
                // A dead lamp in a room goes on lighting people, coldly and them alone: the room may be dark, but who is in it has to be made out.
                var room = light.Name.ToString().StartsWith("in-");
                var dead = shown < 0.3f && room;
                if (room) _lamps = dead ? 0.75f : shown;
                else light.LightEnergy = energy * shown;
                light.LightColor = dead ? new Color(0.80f, 0.90f, 1f) : light.GetMeta("hue").AsColor();
            }
            foreach (var node in _live) node.Visible = shown > 0.3f;
        }
        foreach (var beacon in _beacons)
        {
            beacon.Visible = _alarm > 0.05f;
            beacon.RotateY(delta * 4.2f);
        }

        var eye = _camera ?? GetViewport()?.GetCamera3D()?.GlobalPosition ?? Vector3.Up * 50;
        foreach (var section in _buildings.Sections)
        {
            var open = _open.Contains(section.Building);
            if (section.Roof) section.FadeTo = open ? 1 : 0;
            else section.CutTo = !open ? SiteBuildings.Whole : Cut(section, eye);

            // Walls sink and rise through their own height; above that there is nothing to see.
            float cut = Mathf.Min(section.Cut, 3.8f), to = Mathf.Min(section.CutTo, 3.8f);
            var moved = AtOnce ? to : Mathf.MoveToward(cut, to, delta * 14f);
            var shown = moved >= 3.8f ? SiteBuildings.Whole : moved;
            var fade = AtOnce ? section.FadeTo : Mathf.MoveToward(section.Fade, section.FadeTo, delta * 5f);
            if (shown == section.Cut && fade == section.Fade) continue;
            (section.Cut, section.Fade) = (shown, fade);
            foreach (var leaf in section.Leaves) leaf.SetInstanceShaderParameter("cut_at", Mathf.Max(shown, CutLeaf));
            foreach (var part in section.Parts)
            {
                part.SetInstanceShaderParameter("cut_at", shown);
                part.SetInstanceShaderParameter("fade", fade);
                if (section.Roof) part.Visible = fade < 0.99f;
            }
        }
        var off = _buildings.Sections.Where(s => s.Roof).Select(s => s.Fade).DefaultIfEmpty(0).Max();
        if (off != _roofOff) RenderingServer.GlobalShaderParameterSet("roof_off", _roofOff = off);
        LightRooms(Eyes is { Count: > 0 } eyes ? eyes : new[] { (eye, Vector3.Zero, 0f) }, delta);
        HideOutdoors(eye);
    }

    /// <summary>What grows and lies about outside, patch by patch, and all the rest that is out of doors.</summary>
    private readonly List<(GeometryInstance3D Node, Vector3 Middle, float Round)> _patches = new();
    private readonly List<GeometryInstance3D> _abroad = new();
    private bool _hiding, _shut;
    private float _roofOff = -1;
    private const float ShadowsTo = 130f;

    private void NoteOutdoors()
    {
        var roofs = _buildings.Sections.Where(s => s.Roof).SelectMany(s => s.Parts).ToHashSet();
        foreach (var node in GetChildren().OfType<GeometryInstance3D>())
        {
            var name = node.Name.ToString();
            if (node.CastShadow == GeometryInstance3D.ShadowCastingSetting.ShadowsOnly || !node.Visible || _live.Contains(node) || roofs.Contains(node)) continue;
            if (node is MultiMeshInstance3D many)
            {
                var box = many.Multimesh.CustomAabb;
                _patches.Add((many, box.GetCenter(), new Vector2(box.Size.X, box.Size.Z).Length() / 2));
            }
            else if (node.Layers == OutdoorLayer && !name.EndsWith("_out") || name.StartsWith("ground")) _abroad.Add(node);
        }
    }

    /// <summary>
    /// From within a house only as much of the country is drawn as its windows and open doors show, for the walls that hide the rest are found out only when it
    /// has all been worked through. What throws a shadow is left alone while any of it is seen: the shadow may be in view when the thing is not.
    /// </summary>
    private void HideOutdoors(Vector3 eye)
    {
        var here = new Point(eye.X, eye.Z);
        var within = Eyes is not { Count: > 1 } && _seen is not null && _plan.At(here) != RoomPlan.Outside && !Site.Buildings.Any(b => _open.Contains(b.Id));
        if (!within) ShadowsUpTo(Furthest());
        if (!within && !_hiding) return;
        if (_hiding != within)
        {
            // At a window nobody sees whether what is further off than fifty metres has a shadow.
            if (within) ShadowsUpTo(50);
        }
        _hiding = within;
        foreach (var (node, middle, round) in _patches)
        {
            var show = !within || _plan.Shows(here, new Point(middle.X, middle.Z), round);
            if (node.Visible != show) node.Visible = show;
        }
        var shut = within && !_plan.LooksOut;
        if (shut == _shut) return;
        _shut = shut;
        foreach (var node in _abroad) node.Visible = !shut;
    }

    private float _shadowsTo = ShadowsTo;

    /// <summary>
    /// Shadows are drawn as far as the picture goes and no further. From above that is some fifty metres, and for so much one map will do, finer than two that go to the horizon.
    /// It goes by steps, and to a shorter one only when there is room to spare, so that they do not swim while the camera moves.
    /// </summary>
    private void ShadowsUpTo(float far)
    {
        var step = Steps.First(s => s >= Mathf.Min(far, ShadowsTo));
        if (step == _shadowsTo || step < _shadowsTo && far > step * 0.92f) return;
        _shadowsTo = step;
        Sun.DirectionalShadowMode = step > OneMap ? DirectionalLight3D.ShadowMode.Parallel2Splits : DirectionalLight3D.ShadowMode.Orthogonal;
        Sun.DirectionalShadowMaxDistance = step;
    }

    private static readonly float[] Steps = { 50, 70, 95, ShadowsTo };
    private const float OneMap = 70;

    /// <summary>How deep in the picture the furthest ground is, or the whole reach if the horizon is in it.</summary>
    private float Furthest()
    {
        if (Eyes is { Count: > 1 } || GetViewport()?.GetCamera3D() is not { } camera) return ShadowsTo;
        var size = GetViewport().GetVisibleRect().Size;
        var (from, ahead, far) = (camera.GlobalPosition, -camera.GlobalBasis.Z, 0f);
        foreach (var x in new[] { 0f, size.X })
        {
            var ray = camera.ProjectRayNormal(new Vector2(x, 0));
            if (ray.Y > -0.05f) return ShadowsTo;
            // The wash is the lowest there is.
            far = Mathf.Max(far, (from.Y + 2.5f) / -ray.Y * ray.Dot(ahead));
        }
        return far + 2;
    }

    /// <summary>
    /// A room is lit when its building is open to view from above, and when an eye at a man's height is in it or looks into it, through whatever stands open or
    /// is of glass. From outside it is seen lit, but then its lamps, which throw no shadows, must not light whoever stands beyond its walls.
    /// </summary>
    private void LightRooms(IReadOnlyList<(Vector3 At, Vector3 Ahead, float Fov)> eyes, float delta)
    {
        foreach (var (id, lights) in _indoors) foreach (var lit in lights) (lit.Wanted, lit.Within) = (_open.Contains(id), _open.Contains(id));
        _air.Forget();
        foreach (var (eye, way, fov) in eyes) LookIn(eye, way, fov);
        _air.Show(DoorOpen);
        if (_airDue > 0 && --_airDue == 0) Air.VolumetricFogEnabled = true;
        foreach (var (_, lights) in _indoors)
            foreach (var lit in lights)
            {
                var light = lit.Light;
                // It comes up as a door opens, not at one blow.
                lit.Shown = Mathf.MoveToward(lit.Shown, lit.Wanted ? 1 : 0, delta * 6f);
                var on = lit.Shown > 0 && (Mute is null || !light.Name.ToString().StartsWith(Mute));
                if (light.Visible != on) light.Visible = on;
                if (!on) continue;
                var energy = lit.Full * lit.Shown * (lit.Day ? 1 : _lamps);
                if (light.LightEnergy != energy) light.LightEnergy = energy;
                var mask = _dark && !lit.Day ? MovingLayer : lit.Within ? MovingLayer | IndoorLayer : IndoorLayer;
                if (light.LightCullMask == mask) continue;
                // Out of the world for that moment: the engine parts it from those it shone on by the mask it has, and with another it would miss some.
                light.Visible = false;
                light.LightCullMask = mask;
                light.Visible = true;
            }
    }

    /// <summary>Which lamps are wanted for one who looks from there.</summary>
    /// <param name="way">Which way, or nothing to ask the viewport's own camera.</param>
    private void LookIn(Vector3 eye, Vector3 way, float fov)
    {
        var here = new Point(eye.X, eye.Z);
        var ground = GroundAt(eye.X, eye.Z);
        var seen = _seen = eye.Y < ground + 4.5f ? _plan.SeenFrom(here, id => _doors.TryGetValue(id, out var door) && door.Open > 0.02f) : null;
        // Which way it looks, and half of how wide, with something to spare: what is lit only behind one's back is not lit.
        double to = 0, half = Math.PI;
        if (way == Vector3.Zero && GetViewport()?.GetCamera3D() is { } camera) (way, fov) = (-camera.GlobalBasis.Z, camera.Fov);
        if (seen is not null && way != Vector3.Zero)
        {
            var size = GetViewport().GetVisibleRect().Size;
            to = Math.Atan2(way.Z, way.X);
            half = Math.Abs(way.Y) > 0.7f ? Math.PI : Math.Atan(Math.Tan(Mathf.DegToRad(fov) / 2) * size.X / Math.Max(1, size.Y)) + 0.20;
        }
        var own = _plan.At(here);
        if (seen is not null) _air.Want(room => _plan.Within(room, to, half));
        foreach (var (id, lights) in _indoors)
        {
            var home = Site.Buildings.First(b => b.Id == id);
            var within = _open.Contains(id) || eye.Y < home.RoofHeight + ground && Plan.Inside(home.Outline, here);
            foreach (var lit in lights)
            {
                lit.Within |= within;
                // The daylight at a window reaches three strides, and with the lamps on it is hardly noticed from the next room.
                lit.Wanted |= seen is not null && _plan.Within(lit.Room, to, half) && (!lit.Day || within && (lit.Room == own || _dark));
            }
        }
    }

    private float Cut(Section section, Vector3 eye)
    {
        // A corner never stands on alone when a wall that meets in it has gone.
        if (section.Follows.Count > 0) return section.Follows.Min(side => Cut(side, eye));
        if (section.Outwards.Count == 0) return CutInner;
        if (_low.Contains(section.Building)) return CutOuter;
        var to = eye - section.On;
        to.Y = 0;
        to = to.Normalized();
        // Once down it stays so until the camera is well round to the other side.
        var past = section.CutTo == CutOuter ? 0.02f : 0.14f;
        return section.Outwards.Any(n => n.Dot(to) > past) ? CutOuter : SiteBuildings.Whole;
    }

    // Building -----------------------------------------------------------------------------------------------------------------------

    /// <summary>Things of no use as cover that say people live here. Papers on the walls are in the walls (SiteBuildings.Pins).</summary>
    private void Homely()
    {
        foreach (var prop in Site.Props.Where(p => p.Look == "table"))
        {
            if (Site.Buildings.FirstOrDefault(b => Plan.Inside(b.Outline, prop.Centre)) is not { } home) continue;
            var kit = _buildings.Rooms[home.Id];
            kit.Push(new Vector3((float)prop.Centre.X, 0.03f, (float)prop.Centre.Z), (float)prop.TurnDegrees);
            float w = (float)prop.Width + 0.9f, d = (float)prop.Depth + 0.9f;
            kit.Block(Vector3.Zero, new Vector3(w, 0.014f, d), Paints.Canvas.Darker(0.62f), 0.004f);
            kit.Block(new Vector3(0, 0.012f, 0), new Vector3(w - 0.24f, 0.004f, d - 0.24f), Paints.Blanket.Darker(0.72f), 0);
            kit.Pop();
        }

        // And everything that ends up along a wall in ten years. Shin high or hung up, so that none of it is taken for cover.
        var rng = new Random(41);
        var hung = WallGear.Hang(Site, wall => _buildings.Walls[wall.Id].Inside, _buildings.Boards);
        List<Point> left = new(), fans = new(), coats = new();
        foreach (var wall in Site.Walls.Where(w => w.Building is not null && w.Foot == 0 && w.Height > 2 && w.A.DistanceTo(w.B) > 1.1))
        {
            var home = Site.Buildings.First(b => b.Id == wall.Building);
            var kit = _buildings.Rooms[home.Id];
            var long_ = wall.Id.Contains("corridor");
            double l = wall.A.DistanceTo(wall.B), dx = (wall.B.X - wall.A.X) / l, dz = (wall.B.Z - wall.A.Z) / l;
            foreach (var side in new[] { -1.0, 1.0 })
                for (var m = 0.45 + 0.4 * rng.NextDouble(); m < l - 0.4; m += 0.75 + 0.9 * rng.NextDouble())
                {
                    double off = side * (wall.Thickness / 2 + 0.03), x = wall.A.X + dx * m - dz * off, z = wall.A.Z + dz * m + dx * off;
                    var stand = new Point(x - dz * side * 0.22, z + dx * side * 0.22);
                    if (!Plan.Inside(home.Outline, stand)) continue;
                    if (Site.Doors.Any(d => Plan.DistanceTo(d.A, d.B, stand) < 0.85)) continue;
                    var clear = Site.Props.All(p => { var (a, c) = Plan.ToLocal(p.Centre, p.TurnDegrees, stand); return Math.Abs(a) > p.Width / 2 + 0.25 || Math.Abs(c) > p.Depth / 2 + 0.25; });
                    // Local axes: z out of the wall into the room.
                    Vector3 n = new((float)(-dz * side), 0, (float)(dx * side));
                    var on = new Transform3D(new Basis(Vector3.Up.Cross(n), Vector3.Up, n), new Vector3((float)x, 0.03f, (float)z));
                    kit.Push(on);
                    // What hangs is part of the wall, and goes when the wall is cut down.
                    var hook = _buildings.Walls[wall.Id].Inside;
                    hook.Push(on);
                    hook.Hung = 1;
                    var pick = rng.Next(12);
                    // Where men sleep and eat there is a row of hooks by every way in.
                    if (home.Id == "barracks" && clear && m > 0.6 && m < l - 0.6 && !coats.Any(p => p.DistanceTo(stand) < 4.5)) pick = 0;
                    if (pick < 4 && _buildings.Boards.Any(b => new Vector2(b.X - (float)x, b.Z - (float)z).Length() < 1.1f)) pick = 11;
                    var tilt = 24 * ((float)rng.NextDouble() - 0.5f);
                    // What the station has on its wall was there before the coats.
                    if (pick < 4 && hung.Any(g => new Vector2(g.X - (float)x, g.Z - (float)z).Length() < (pick is 0 or 3 ? 0.95f : 0.75f))) pick = 11;
                    if (pick == 3 && (m < 0.8 || m > l - 0.8) || pick < 3 && (m < 0.55 || m > l - 0.55)) pick = 11;
                    // Extinguishers hang where the fire point is. A room has one fan and one row of hooks; a second of either is the same one again.
                    if (pick == 2 || pick == 1 && fans.Any(p => p.DistanceTo(stand) < 5) || pick == 0 && coats.Any(p => p.DistanceTo(stand) < 4.5)) pick = 11;
                    if (pick == 1) fans.Add(stand);
                    if (pick == 0) coats.Add(stand);
                    if (pick == 1)
                    {
                        // Where the air comes in: a round mouth with a fan behind it.
                        hook.Push(new Transform3D(new Basis(Vector3.Right, Vector3.Back, Vector3.Down), new Vector3(0, 2.18f, -0.012f)));
                        Parts.FanFace(hook, 0.17f, new Finish(Stuff.Dark, new Color(0.46f, 0.46f, 0.44f), 0.7f), pick + (int)(m * 7));
                        hook.Pop();
                        // It has blown its dirt on the wall round it for years, and dripped.
                        hook.Blot(new Vector3(0.03f, 2.14f, 0), Vector3.Back, Vector3.Up, 0.95f, 0.85f, new Color(0.23f, 0.21f, 0.18f, 0.55f), 0.017f);
                        hook.Decal(Marks.Runs, new Vector3(-0.03f, 1.62f, 0), Vector3.Back, Vector3.Up, 0.34f, 0.85f, new Color(1, 1, 1, 0.85f), 0, 0.019f);
                    }
                    else if (pick == 0)
                    {
                        // Coats on hooks, and where they and whoever takes them down have rubbed the wall.
                        hook.Blot(new Vector3(0, 1.30f, 0), Vector3.Back, Vector3.Up, 1.05f, 1.15f, new Color(0.25f, 0.23f, 0.20f, 0.42f), 0.017f);
                        hook.Box(new Vector3(0, 1.72f, 0.01f), new Vector3(0.7f, 0.06f, 0.02f), new Finish(Stuff.Dark, new Color(0.36f, 0.36f, 0.35f), 0.7f), 0.006f);
                        for (var i = 0; i < 3; i++) if (rng.NextDouble() < 0.7) Parts.Coat(hook, new Vector3(-0.25f + 0.25f * i, 1.70f, 0.015f), (Paints.Blanket with { Tint = i % 2 == 0 ? new Color(0.365f, 0.365f, 0.325f) : new Color(0.300f, 0.325f, 0.335f) }).Darker(0.7f + 0.3f * (float)rng.NextDouble()), rng);
                    }
                    else if (pick == 3) for (int i = 0, n2 = 1 + rng.Next(4); i < n2; i++) hook.Decal(Marks.Paper(i + (int)(m * 5)), new Vector3(-0.3f + 0.2f * i, 1.50f + 0.20f * ((float)rng.NextDouble() - 0.5f), 0), Vector3.Back, new Vector3(0.16f * ((float)rng.NextDouble() - 0.5f), 1, 0), 0.19f, 0.27f, new Color(0.90f, 0.88f, 0.82f));
                    else if (clear && !left.Any(p => p.DistanceTo(stand) < (long_ ? 3.4 : 2.1))) { left.Add(stand); var which = left.Count + (int)(m * 5); Leavings(kit, hook, which % 8 == 5 && _buildings.Boards.Any(b => new Vector2(b.X - (float)x, b.Z - (float)z).Length() < 1.3f) ? which + 1 : which, rng); }
                    hook.Hung = null;
                    hook.Pop();
                    // Paper blows into the angle.
                    if (rng.NextDouble() < (long_ ? 0.07 : 0.18)) kit.Decal(Marks.Paper(rng.Next(3)), new Vector3(0.3f, 0.002f, 0.30f + 0.6f * (float)rng.NextDouble()), Vector3.Up, new Vector3((float)rng.NextDouble() - 0.5f, 0, 1), 0.21f, 0.29f, new Color(0.72f, 0.70f, 0.64f), 0, 0.008f);
                    kit.Pop();
                }
        }
    }

    /// <summary>
    /// One thing that somebody put down and meant to come back for. It stands askew, its lid is off, something has fallen out of it; none of it is over a knee high,
    /// so that nobody takes it for cover. Axes: z out from the wall.
    /// </summary>
    private static void Leavings(Kit kit, Kit wall, int which, Random rng)
    {
        float Any(float much) => much * 2 * ((float)rng.NextDouble() - 0.5f);
        var tub = new Finish(Stuff.Dark, new Color(0.43f, 0.425f, 0.395f), 0.85f).Darker(0.82f + 0.25f * (float)rng.NextDouble());
        var cloth = Paints.Blanket.Darker(0.85f);
        void Shadow(float x, float z, float w, float d) => kit.Blot(new Vector3(x, 0.001f, z), Vector3.Up, Vector3.Forward, w, d, new Color(0.10f, 0.095f, 0.09f, 0.75f), 0.004f);
        void Boot(float x, float z, float turn, bool fallen)
        {
            kit.Push(new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(turn)) * (fallen ? new Basis(Vector3.Back, 1.45f) : Basis.Identity), new Vector3(x, fallen ? 0.05f : 0, z)));
            kit.Block(new Vector3(0, 0, 0.04f), new Vector3(0.095f, 0.03f, 0.28f), Paints.Rubber, 0.012f);
            kit.Block(new Vector3(0, 0.025f, 0.075f), new Vector3(0.088f, 0.065f, 0.19f), Paints.Black.Darker(1.25f), 0.032f);
            kit.Taper(new Vector3(0, 0.03f, -0.035f), new Vector2(0.088f, 0.125f), new Vector2(0.105f, 0.13f), 0.23f, Paints.Black.Darker(1.15f), 0.03f, new Vector2(0, -0.01f));
            kit.Pop();
        }
        // A tub without its lid: four sides, a floor, and whatever is still in it.
        void Tub(Vector3 at, float turn, bool full)
        {
            kit.Push(at, turn);
            foreach (var s in new[] { -1f, 1f })
            {
                kit.Box(new Vector3(s * 0.175f, 0.13f, 0), new Vector3(0.016f, 0.26f, 0.29f), tub, 0.005f);
                kit.Box(new Vector3(0, 0.13f, s * 0.140f), new Vector3(0.35f, 0.26f, 0.016f), tub, 0.005f);
                kit.Box(new Vector3(0, 0.25f, s * 0.153f), new Vector3(0.39f, 0.024f, 0.022f), tub.Darker(0.88f), 0.006f);
                kit.Box(new Vector3(s * 0.188f, 0.25f, 0), new Vector3(0.022f, 0.024f, 0.30f), tub.Darker(0.88f), 0.006f);
            }
            kit.Block(Vector3.Zero, new Vector3(0.34f, 0.02f, 0.27f), tub.Darker(0.55f), 0);
            if (full)
            {
                kit.Box(new Vector3(-0.05f, 0.17f, 0.01f), new Vector3(0.21f, 0.10f, 0.20f), cloth, 0.045f);
                kit.Push(new Transform3D(new Basis(Vector3.Right, 0.5f) * new Basis(Vector3.Back, 0.3f), new Vector3(0.09f, 0.10f, 0)));
                kit.Drum(Vector3.Zero, 0.032f, 0.25f, Paints.Galvanised, 10, 0.006f);
                kit.Pop();
            }
            kit.Pop();
        }
        void Lid(Transform3D on)
        {
            kit.Push(on);
            kit.Box(Vector3.Zero, new Vector3(0.39f, 0.028f, 0.32f), tub.Darker(0.82f), 0.010f);
            kit.Box(new Vector3(0, 0.014f, 0), new Vector3(0.26f, 0.012f, 0.19f), tub.Darker(0.92f), 0.005f);
            kit.Pop();
        }
        switch (which % 8)
        {
            case 0:
                Shadow(0, 0.25f, 0.75f, 0.62f);
                Tub(new Vector3(0, 0, 0.26f), 17 + Any(14), true);
                Lid(new Transform3D(new Basis(Vector3.Right, 1.28f) * new Basis(Vector3.Up, 0.12f), new Vector3(0.44f, 0.155f, 0.075f)));
                break;
            case 1:
                Boot(-0.09f, 0.20f, Any(12), false);
                Boot(0.07f, 0.27f, 35 + Any(20), true);
                break;
            case 2:
            {
                // Cable, thrown down in a coil, its end run out across the floor.
                Shadow(0, 0.30f, 0.80f, 0.70f);
                var path = new List<Vector3>();
                for (var i = 0; i < 44; i++) { var a = i * 0.62f; var r = 0.185f + 0.016f * Mathf.Sin(i * 1.9f); path.Add(new Vector3(Mathf.Cos(a) * r, 0.014f + 0.0028f * i % 0.085f, 0.29f + Mathf.Sin(a) * r)); }
                path.Add(new Vector3(0.36f, 0.014f, 0.36f));
                path.Add(new Vector3(0.62f, 0.012f, 0.26f));
                path.Add(new Vector3(0.86f, 0.012f, 0.40f));
                kit.Pipe(path, 0.013f, Paints.Rubber, 0.05f, 5);
                kit.Bar(path[^1], path[^1] + new Vector3(0.09f, 0.004f, 0.03f), 0.021f, Paints.Bone.Darker(0.7f), 8);
                break;
            }
            case 3:
                Shadow(0, 0.26f, 0.85f, 0.65f);
                Parts.Case(kit, new Vector3(0, 0, 0.27f), new Vector3(0.62f, 0.30f, 0.36f), -21 + Any(10), new Finish(Stuff.Dark, new Color(0.385f, 0.400f, 0.390f), 0.72f));
                kit.Push(new Transform3D(new Basis(Vector3.Up, 0.7f), new Vector3(0.04f, 0.305f, 0.25f)));
                kit.Block(Vector3.Zero, new Vector3(0.30f, 0.05f, 0.22f), cloth.Darker(1.1f), 0.022f);
                kit.Pop();
                break;
            case 4:
                Shadow(0, 0.24f, 0.55f, 0.55f);
                kit.Scan("jerrycan", new Vector3(-0.08f, 0, 0.19f), null, 31 + Any(12));
                break;
            case 5:
            {
                // A broom, where it was leant.
                wall.Hung = 0.6f;
                wall.Bar(new Vector3(0.04f, 0.09f, 0.27f), new Vector3(0.17f, 1.42f, 0.035f), 0.013f, new Finish(Stuff.Dark, new Color(0.46f, 0.42f, 0.34f), 0.7f), 7);
                wall.Hung = null;
                kit.Push(new Transform3D(new Basis(Vector3.Up, 0.25f), new Vector3(0.04f, 0, 0.27f)));
                kit.Block(new Vector3(0, 0.05f, 0), new Vector3(0.36f, 0.045f, 0.06f), Paints.Slate, 0.012f);
                kit.Taper(Vector3.Zero, new Vector2(0.39f, 0.085f), new Vector2(0.35f, 0.05f), 0.055f, Paints.Black.Darker(1.5f), 0.01f);
                kit.Pop();
                kit.Blot(new Vector3(-0.10f, 0.001f, 0.36f), Vector3.Up, Vector3.Forward, 0.55f, 0.42f, new Color(0.47f, 0.43f, 0.36f, 0.5f), 0.005f);
                break;
            }
            case 6:
                // A kitbag, slumped against the wall.
                Shadow(0, 0.22f, 0.90f, 0.60f);
                kit.Push(new Transform3D(new Basis(Vector3.Up, 0.22f) * new Basis(Vector3.Back, Mathf.Pi / 2), new Vector3(0.33f, 0.155f, 0.21f)));
                kit.Lathe(new Vector2[] { new(0.02f, 0), new(0.115f, 0.015f), new(0.150f, 0.07f), new(0.155f, 0.26f), new(0.138f, 0.42f), new(0.150f, 0.54f), new(0.095f, 0.635f), new(0.045f, 0.655f), new(0.070f, 0.70f), new(0, 0.695f) }, Paints.Canvas.Darker(0.80f), 14);
                kit.Pop();
                break;
            default:
                Shadow(-0.05f, 0.27f, 0.75f, 0.65f);
                Tub(new Vector3(-0.05f, 0, 0.25f), -9 + Any(8), false);
                kit.Push(new Transform3D(new Basis(Vector3.Up, 0.9f) * new Basis(Vector3.Right, 0.18f), new Vector3(-0.02f, 0.285f, 0.25f)));
                kit.Block(Vector3.Zero, new Vector3(0.39f, 0.028f, 0.32f), tub.Darker(0.82f), 0.010f);
                kit.Pop();
                kit.Drum(new Vector3(0.31f, 0, 0.38f), 0.034f, 0.105f, Paints.Bone.Darker(0.8f), 12, 0.006f);
                break;
        }
    }

    private void AlarmPanels(Kit yard)
    {
        foreach (var place in Site.Places.Where(p => p.Kind == PlaceKind.Alarm))
        {
            var a = place.FacingDegrees * Math.PI / 180;
            var dir = new Vector3((float)Math.Sin(a), 0, -(float)Math.Cos(a));
            var at = new Vector3((float)place.At.X, 0, (float)place.At.Z);
            for (var i = 0; i < 40; i++)
            {
                var p = new Point(at.X, at.Z);
                if (Site.Walls.Any(w => w.Foot == 0 && w.Building is not null && Plan.DistanceTo(w.A, w.B, p) < w.Thickness / 2 + 0.07)) break;
                at += dir * 0.03f;
            }
            var home = Site.Buildings.FirstOrDefault(b => Plan.Inside(b.Outline, place.At));
            var kit = home is null ? yard : _buildings.Rooms[home.Id];
            kit.Push(at, (float)place.FacingDegrees);
            kit.Box(new Vector3(0, 1.35f, 0.02f), new Vector3(0.24f, 0.32f, 0.10f), Paints.Red, 0.012f);
            kit.Box(new Vector3(0, 1.31f, 0.075f), new Vector3(0.11f, 0.11f, 0.02f), Paints.Bone, 0.006f);
            kit.Drum(new Vector3(0, 1.31f, 0.08f), 0.03f, 0.02f, Paints.Black, 10, 0.004f);
            kit.Drum(new Vector3(0, 1.62f, 0.04f), 0.045f, 0.09f, Paints.RedLight with { Lit = Lit.Blink }, 10, 0.012f);
            kit.Decal(Marks.Notice, new Vector3(0, 1.86f, 0.032f), Vector3.Back, Vector3.Up, 0.24f, 0.24f);
            kit.Box(new Vector3(0, 1.86f, 0.026f), new Vector3(0.26f, 0.26f, 0.006f), Paints.Steel, 0.001f);
            // On a post of its own before the wall, with its cable coming up out of the floor: the wall may be cut away to look into the house, and it stays.
            kit.Box(new Vector3(0, 1.01f, 0.0f), new Vector3(0.07f, 2.02f, 0.05f), Paints.Galvanised, 0.004f);
            kit.Box(new Vector3(0, 0.012f, 0.03f), new Vector3(0.20f, 0.024f, 0.16f), Paints.Galvanised, 0.004f);
            kit.Pipe(new[] { new Vector3(0.055f, 0.0f, 0.01f), new Vector3(0.055f, 1.2f, 0.01f) }, 0.012f, Paints.Rubber, 0.1f, 5);
            kit.Pop();
        }
    }

    private void AddLamps(Kit yard)
    {
        foreach (var lamp in Site.Lamps)
        {
            var hue = Paints.LampColour(lamp.Colour);
            float x = (float)lamp.At.X, z = (float)lamp.At.Z, reach = (float)lamp.Reach;
            var at = new Vector3(x, GroundAt(x, z) + (float)lamp.Height, z);

            if (lamp.Id.StartsWith("in-"))
            {
                var home = Site.Buildings.First(b => Plan.Inside(b.Outline, lamp.At)).Id;
                var light = new OmniLight3D
                {
                    Name = lamp.Id, Position = at - Vector3.Up * 0.3f, LightColor = hue.Lerp(new Color(1f, 0.90f, 0.77f), 0.55f), LightEnergy = 9.0f, OmniRange = reach * (lamp.Id.Contains("corridor") ? 0.85f : 1.10f), OmniAttenuation = 1.1f,
                    LightCullMask = MovingLayer | IndoorLayer, Visible = false, LightSpecular = 0.6f, LightVolumetricFogEnergy = RoomAir.InLamp,
                };
                AddChild(light);
                light.SetMeta("hue", light.LightColor);
                // As far as the furthest corner of its own room and hardly further: it goes through walls.
                light.OmniRange = (float)_plan.Reach(lamp.At) * 1.25f + 0.3f;
                if (lamp.Id.Contains("corridor")) light.OmniRange = Mathf.Min(light.OmniRange, 7.5f);
                _powered.Add((light, light.LightEnergy));
                if (!_indoors.TryGetValue(home, out var list)) _indoors[home] = list = new List<RoomLight>();
                list.Add(new RoomLight { Light = light, Room = _plan.At(lamp.At), Full = light.LightEnergy });
                continue;
            }

            if (lamp.Id.StartsWith("mast"))
            {
                // By day a flood lamp lights nothing: only its lens is seen to be on.
                continue;
            }
            if (lamp.Colour == "red") continue;
            // Hung an arm's length off the wall it belongs to, or all that is seen of it is one white spot there.
            var wall = Site.Walls.Where(w => w.Building is not null).OrderBy(w => Plan.DistanceTo(w.A, w.B, lamp.At)).First();
            var along = new Vector3((float)(wall.B.X - wall.A.X), 0, (float)(wall.B.Z - wall.A.Z)).Normalized();
            var off = at - new Vector3((float)wall.A.X, at.Y, (float)wall.A.Z);
            off -= along * off.Dot(along);
            if (off.Length() is > 0.01f and < 0.8f) at += off.Normalized() * (0.8f - off.Length());
            Shine(new OmniLight3D
            {
                Name = lamp.Id, Position = at, LightColor = hue, LightEnergy = 0.7f, OmniRange = Mathf.Min(reach, 5f), OmniAttenuation = 1.2f,
                LightCullMask = MovingLayer | OutdoorLayer, LightSpecular = 0.12f, LightVolumetricFogEnergy = 0,
            });
        }

        // Day at the windows: skylight falls in and is gone three strides from the glass. With the lamps on it is hardly noticed; with them off it is all there is.
        foreach (var glass in Site.Walls.Where(w => w.Matter == Matter.Glass && w.Building is not null))
        {
            var home = Site.Buildings.First(b => b.Id == glass.Building);
            var middle = new Vector3((float)(glass.A.X + glass.B.X) / 2, (float)(glass.Foot + glass.Top) / 2, (float)(glass.A.Z + glass.B.Z) / 2);
            var n = new Vector3((float)(glass.B.Z - glass.A.Z), 0, (float)(glass.A.X - glass.B.X)).Normalized();
            if (!Plan.Inside(home.Outline, new Point(middle.X + n.X * 0.5, middle.Z + n.Z * 0.5))) n = -n;
            var wide = (float)glass.A.DistanceTo(glass.B);
            var day = new SpotLight3D
            {
                Name = "day-" + glass.Id, LightColor = new Color(0.86f, 0.93f, 1f), LightEnergy = 1.5f + 0.7f * wide, SpotRange = 4.4f, SpotAngle = 62f, SpotAngleAttenuation = 0.7f, SpotAttenuation = 1.3f,
                LightCullMask = MovingLayer | IndoorLayer, LightSpecular = 0.2f, Visible = false, LightVolumetricFogEnergy = RoomAir.InDay,
            };
            AddChild(day);
            day.LookAtFromPosition(middle - n * 0.25f + Vector3.Up * 0.35f, middle + n * 2f - Vector3.Up * 1.1f, Vector3.Up);
            if (!_indoors.TryGetValue(home.Id, out var list)) _indoors[home.Id] = list = new List<RoomLight>();
            list.Add(new RoomLight { Light = day, Room = _plan.At(new Point(middle.X + n.X * 0.5, middle.Z + n.Z * 0.5)), Full = day.LightEnergy, Day = true });
        }

        foreach (var (at, reach) in new[] { (Lamp("tower"), 26f), (Lamp("main-front") + new Vector3(0, 1.6f, 0), 22f), (Lamp("gatehouse") + new Vector3(0, 1.0f, 0), 18f) })
        {
            var turn = new Node3D { Name = "beacon", Position = at, Visible = false };
            foreach (var side in new[] { 0f, 180f })
                turn.AddChild(new SpotLight3D { RotationDegrees = new Vector3(-16, side, 0), LightColor = new Color(1f, 0.10f, 0.05f), LightEnergy = 5f, SpotRange = reach * 0.6f, SpotAngle = 26f, SpotAttenuation = 0.7f, LightCullMask = MovingLayer | OutdoorLayer });
            AddChild(turn);
            _beacons.Add(turn);
        }

        void Shine(Light3D light)
        {
            AddChild(light);
            light.SetMeta("hue", light.LightColor);
            _powered.Add((light, light.LightEnergy));
        }

        Vector3 Lamp(string id)
        {
            var l = Site.Lamps.First(q => q.Id == id);
            return new Vector3((float)l.At.X, (float)l.Height, (float)l.At.Z);
        }
    }

    private Node3D BuildCore()
    {
        var node = new Node3D { Name = "core" };
        if (Site.Props.FirstOrDefault(p => p.Look == "core") is not { } cradle) return node;
        node.Position = new Vector3((float)cradle.Centre.X, 0.72f, (float)cradle.Centre.Z);
        var kit = new Kit();
        Parts.Core(kit);
        node.AddChild(_coreCell = kit.Node("core_cell", _paints.Inside, _paints.DecalsInside, IndoorLayer)!);
        // No bigger than a man can carry on his back: it is the same one he walks off with.
        _coreCell!.Scale = Vector3.One * CoreSize;
        node.AddChild(new OmniLight3D { Position = Vector3.Up * 0.35f, LightColor = new Color(0.80f, 0.93f, 1f), LightEnergy = 0.8f, OmniRange = 2.6f, LightCullMask = MovingLayer | IndoorLayer });
        return node;
    }

    private static MeshInstance3D BuildRing() => new()
    {
        Name = "ring", Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        Mesh = new TorusMesh { InnerRadius = 0.44f, OuterRadius = 0.52f, Rings = 40, RingSegments = 6 },
        MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(0.4f, 0.95f, 1f), EmissionEnabled = true, Emission = new Color(0.3f, 0.9f, 1f), EmissionEnergyMultiplier = 1.5f },
    };

    internal const float SunEnergy = 3.7f, SkyEnergy = 0.55f;

    // Well down in the west-south-west, behind thin cloud: shadows twice as long as what casts them, soft at the edge and never black.
    private const float SunBearing = 246f, SunHeight = 22f;

    /// <summary>The way to the sun.</summary>
    public static Vector3 ToSun { get; } = new Vector3(Mathf.Sin(Mathf.DegToRad(SunBearing)) * Mathf.Cos(Mathf.DegToRad(SunHeight)), Mathf.Sin(Mathf.DegToRad(SunHeight)), -Mathf.Cos(Mathf.DegToRad(SunBearing)) * Mathf.Cos(Mathf.DegToRad(SunHeight)));

    private void BuildSky()
    {
        Sun = new DirectionalLight3D
        {
            Name = "sun", LightColor = new Color(1f, 0.915f, 0.80f), LightEnergy = SunEnergy, ShadowEnabled = true, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits,
            DirectionalShadowMaxDistance = ShadowsTo, DirectionalShadowSplit1 = 0.35f, ShadowBias = 0.04f, ShadowNormalBias = 1.2f, ShadowBlur = 1.0f, LightAngularDistance = 0.7f,
            DirectionalShadowBlendSplits = false, LightSpecular = 0.8f, SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly, LightVolumetricFogEnergy = RoomAir.InSun,
        };
        AddChild(Sun);
        Sun.LookAtFromPosition(ToSun * 50, Vector3.Zero, Vector3.Up);

        // The photographed sky was brightest at 216 degrees; it is turned until that is where the sun stands.
        var sky = new PanoramaSkyMaterial { Panorama = GD.Load<Texture2D>(SkyLight.File) };

        Air = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            SkyRotation = new Vector3(0, -Mathf.DegToRad(SunBearing - 216.2f), 0),
            Sky = new Sky { SkyMaterial = sky, ProcessMode = Sky.ProcessModeEnum.Quality, RadianceSize = Sky.RadianceSizeEnum.Size256 },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightEnergy = SkyEnergy,
            AmbientLightSkyContribution = 1f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Agx,
            TonemapExposure = 0.70f, TonemapAgxContrast = 1.55f,
            GlowEnabled = false,
            // No ambient occlusion pass: what stands on the ground is seated by a baked map (SiteGround.Contact), and the pass cost 1.5 ms to add nothing seen.
            SsaoEnabled = false,
            FogEnabled = true, FogMode = Godot.Environment.FogModeEnum.Exponential, FogDensity = 0.0012f, FogLightColor = new Color(0.70f, 0.715f, 0.73f), FogAerialPerspective = 0.5f, FogSkyAffect = 0f, FogSunScatter = 0.12f,
            // A little more of it low down, for the far side of the yard in a shot from a man's height; from above it is not seen. Dust in the open as volumetric fog greyed the whole yard and drew no shafts.
            FogHeight = 5f, FogHeightDensity = 0.006f,
            // For the air of the rooms (RoomAir), and nowhere else: none of it in the open. It costs the same whatever it is asked to show, 0.3 ms at 4K and 0.9 in four views.
            VolumetricFogDensity = 0, VolumetricFogAnisotropy = 0.4f, VolumetricFogLength = 32f, VolumetricFogAmbientInject = 0, VolumetricFogGIInject = 0, VolumetricFogSkyAffect = 0,
            AdjustmentEnabled = true, AdjustmentContrast = 1.06f, AdjustmentSaturation = 1.0f,
        };
        // The sun is a disc and not a point: a shadow is sharp at a man's boots and soft where his head falls. From above that is what tells how he stands and how high a thing is, and it
        // costs half a millisecond at 4K; blurred alike all over (3.0) it was cheaper, and everybody had a smudge.
        RenderingServer.DirectionalSoftShadowFilterSetQuality(RenderingServer.ShadowQuality.SoftLow);
        RenderingServer.PositionalSoftShadowFilterSetQuality(RenderingServer.ShadowQuality.SoftVeryLow);
        RenderingServer.DirectionalShadowAtlasSetSize(4096, true);
        AddChild(new WorldEnvironment { Name = "air", Environment = Air });
    }
}
