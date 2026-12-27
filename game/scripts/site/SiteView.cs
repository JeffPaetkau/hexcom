using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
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
    public const uint MovingLayer = 1, IndoorLayer = 2, OutdoorLayer = 4;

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
    private readonly SiteBuildings _buildings;
    private readonly Dictionary<string, DoorView> _doors;
    private readonly HashSet<string> _open = new();
    private readonly Dictionary<string, List<Light3D>> _indoors = new();
    private readonly List<Node3D> _beacons = new();
    private Node3D _core = null!;
    private MeshInstance3D _ring = null!;
    private Vector3? _camera;
    private float _alarm, _alarmTo;
    private string? _hovered;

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

        Stalls.Note("paints");

        _buildings = new SiteBuildings(site, _paints, this);
        _buildings.Build(Homely);
        _doors = _buildings.Doors;

        Stalls.Note("buildings");
        var yard = new Kit();
        foreach (var prop in site.Props)
        {
            var home = site.Buildings.FirstOrDefault(b => Plan.Inside(b.Outline, prop.Centre));
            var on = home is null ? HeightAt((float)prop.Centre.X, (float)prop.Centre.Z) : 0.03f;
            Parts.Draw(home is null ? yard : _buildings.Rooms[home.Id], prop, on);
        }
        Stalls.Note("props");
        AlarmPanels(yard);

        var works = new SiteWorks(site, _paints, yard, this);
        works.Build();
        if (GetNodeOrNull<Node3D>("fence_field") is { } field) _live.Add(field);
        if (works.Gate is { } gate) _doors[site.Doors.First(d => d.Building is null).Id] = gate;
        AddLamps(yard);
        if (site.Props.FirstOrDefault(p => p.Look == "dish") is { } stand)
        {
            var mast = new Relay(_paints, (float)stand.Height);
            AddChild(mast);
            mast.Position = new Vector3((float)stand.Centre.X, HeightAt((float)stand.Centre.X, (float)stand.Centre.Z), (float)stand.Centre.Z);
        }

        Stalls.Note("works and lamps");
        Add(yard.Node("yard", _paints.Outside, _paints.Decals, OutdoorLayer));
        foreach (var (id, room) in _buildings.Rooms) Add(room.Node($"room_{id}", _paints.Inside, _paints.DecalsInside, IndoorLayer));

        Stalls.Note("yard and rooms");
        _core = BuildCore();
        AddChild(_core);
        _ring = BuildRing();
        AddChild(_ring);
        BuildSky();
        Stalls.Note("sky");
        SiteGround.Build(this, site, _paints, (strewn ?? System.Threading.Tasks.Task.FromResult(SiteGround.Strew(site))).Result);
        Stalls.Note("ground");
    }

    private void Add(Node? node)
    {
        if (node is not null) AddChild(node);
    }

    // Asking -------------------------------------------------------------------------------------------------------------------------

    /// <summary>The height of the ground at a point, or of the deck over it. For standing things on and for the camera.</summary>
    public float HeightAt(float x, float z)
    {
        foreach (var deck in Site.Decks)
        {
            var (along, across) = Plan.ToLocal(deck.Centre, deck.TurnDegrees, new Point(x, z));
            if (Math.Abs(along) <= deck.Width / 2 && Math.Abs(across) <= deck.Depth / 2) return GroundAt(x, z) + (float)deck.Height;
        }
        return GroundAt(x, z);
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
    public void Cutaway(IReadOnlySet<string> openBuildings, Vector3 cameraPosition)
    {
        _open.Clear();
        _open.UnionWith(openBuildings);
        _camera = cameraPosition;
    }

    /// <summary>Open or shut a door, sliding over about half a second or at once. A speed of 2 is twice as fast.</summary>
    public void SetDoor(string id, bool open, bool animated = true, float speed = 1f)
    {
        if (!_doors.TryGetValue(id, out var door)) return;
        door.OpenTo = open ? 1 : 0;
        door.Speed = (id == "gate" ? 0.45f : 2.2f) * speed;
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

    /// <summary>Whether it is drawn standing open, or on its way there.</summary>
    public bool DoorOpen(string id) => _doors.TryGetValue(id, out var door) && door.OpenTo > 0;

    /// <summary>Break a pane: its wall's id.</summary>
    public void BreakGlass(string id)
    {
        if (!_buildings.Panes.Remove(id, out var pane)) return;
        var whole = pane.Mesh;
        pane.Mesh = SiteBuildings.Shards(whole, id.Length * 7919);
        var box = whole.GetAabb();
        var burst = new GpuParticles3D
        {
            Amount = 90, OneShot = true, Explosiveness = 0.96f, Lifetime = 1.1, Position = box.GetCenter(), Emitting = true, FixedFps = 60,
            VisibilityAabb = new Aabb(new Vector3(-5, -4, -5), new Vector3(10, 8, 10)),
            ProcessMaterial = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box, EmissionBoxExtents = box.Size / 2 + Vector3.One * 0.02f,
                Spread = 180, InitialVelocityMin = 0.6f, InitialVelocityMax = 2.8f, Gravity = new Vector3(0, -9.8f, 0), AngularVelocityMin = -500, AngularVelocityMax = 500,
                ParticleFlagRotateY = true, ScaleMin = 0.4f, ScaleMax = 1.4f,
            },
            DrawPass1 = new PrismMesh { Size = new Vector3(0.07f, 0.09f, 0.006f), Material = new StandardMaterial3D { AlbedoColor = new Color(0.65f, 0.8f, 0.85f, 0.7f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.05f, Metallic = 0.2f } },
        };
        AddChild(burst);
        burst.Finished += burst.QueueFree;
    }

    /// <summary>The core is gone from its cradle, or back.</summary>
    public void SetCoreTaken(bool taken) => _core.Visible = !taken;

    /// <summary>The alarm: beacons turn red and sweep, strips go red.</summary>
    public void SetAlarm(bool on) => _alarmTo = on ? 1 : 0;

    /// <summary>The generators: off, the energy fence is down, lamps and strips are dead, and rooms have only what day comes in at the windows.</summary>
    public void SetPower(bool on) => _powerTo = on ? 1 : 0;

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
        foreach (var door in _doors.Values)
        {
            if (door.Open == door.OpenTo) continue;
            door.Open = Mathf.MoveToward(door.Open, door.OpenTo, delta * door.Speed);
            door.Settle();
        }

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
                var dead = shown < 0.3f && light.Name.ToString().StartsWith("in-");
                light.LightEnergy = dead ? energy * 0.75f : energy * shown;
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
            var moved = Mathf.MoveToward(cut, to, delta * 14f);
            var shown = moved >= 3.8f ? SiteBuildings.Whole : moved;
            var fade = Mathf.MoveToward(section.Fade, section.FadeTo, delta * 5f);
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
        // A room is lit when it is looked into from above, and when the eye is in it. From close by outside it is seen lit through its doors, but then its lamps,
        // which throw no shadows, must not light whoever stands beyond its walls.
        foreach (var (id, lamps) in _indoors)
        {
            var home = Site.Buildings.First(b => b.Id == id);
            var low = eye.Y < home.RoofHeight + GroundAt(eye.X, eye.Z);
            var within = _open.Contains(id) || low && Plan.Inside(home.Outline, new Point(eye.X, eye.Z));
            var seen = within || low && home.Outline.Average(p => p.X) is var mx && home.Outline.Average(p => p.Z) is var mz && new Point(mx, mz).DistanceTo(new Point(eye.X, eye.Z)) < 34;
            foreach (var lamp in lamps)
            {
                // Every lamp is paid for in every pixel it reaches. The daylight at a window reaches three strides: of one further off than a room is long nothing is seen.
                var lit = seen && (_open.Contains(id) || lamp is OmniLight3D || within && lamp.GlobalPosition.DistanceSquaredTo(eye) < 81);
                if (lamp.Visible != lit) lamp.Visible = lit;
                var mask = _dark && lamp.Name.ToString().StartsWith("in-") ? MovingLayer : within ? MovingLayer | IndoorLayer : IndoorLayer;
                if (seen && lamp.LightCullMask != mask) lamp.LightCullMask = mask;
            }
        }
    }

    private float Cut(Section section, Vector3 eye)
    {
        // A corner never stands on alone when a wall that meets in it has gone.
        if (section.Follows.Count > 0) return section.Follows.Min(side => Cut(side, eye));
        if (section.Outwards.Count == 0) return CutInner;
        var to = eye - section.On;
        to.Y = 0;
        to = to.Normalized();
        return section.Outwards.Any(n => n.Dot(to) > 0.12f) ? CutOuter : SiteBuildings.Whole;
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
        foreach (var wall in Site.Walls.Where(w => w.Building is not null && w.Foot == 0 && w.Height > 2 && w.A.DistanceTo(w.B) > 1.1))
        {
            var home = Site.Buildings.First(b => b.Id == wall.Building);
            var kit = _buildings.Rooms[home.Id];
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
                    if (pick < 4 && _buildings.Boards.Any(b => new Vector2(b.X - (float)x, b.Z - (float)z).Length() < 1.1f)) pick = 11;
                    var tilt = 24 * ((float)rng.NextDouble() - 0.5f);
                    if (pick == 1)
                    {
                        // Where the air comes in: a round mouth with a fan behind it.
                        hook.Push(new Transform3D(new Basis(Vector3.Right, Vector3.Back, Vector3.Down), new Vector3(0, 2.18f, -0.012f)));
                        Parts.FanFace(hook, 0.17f, new Finish(Stuff.Dark, new Color(0.46f, 0.46f, 0.44f), 0.7f), pick + (int)(m * 7));
                        hook.Pop();
                    }
                    else if (pick == 0)
                    {
                        // Coats on hooks.
                        hook.Box(new Vector3(0, 1.72f, 0.01f), new Vector3(0.7f, 0.06f, 0.02f), new Finish(Stuff.Dark, new Color(0.36f, 0.36f, 0.35f), 0.7f), 0.006f);
                        for (var i = 0; i < 3; i++) if (rng.NextDouble() < 0.7) Parts.Coat(hook, new Vector3(-0.24f + 0.24f * i, 1.70f, 0.015f), (Paints.Blanket with { Tint = i % 2 == 0 ? new Color(0.365f, 0.365f, 0.325f) : new Color(0.300f, 0.325f, 0.335f) }).Darker(0.7f + 0.3f * (float)rng.NextDouble()), rng);
                    }
                    else if (pick == 2)
                    {
                        hook.Drum(new Vector3(0, 0.85f, 0.09f), 0.07f, 0.42f, Paints.Red, 12, 0.02f);
                        hook.Decal(Marks.Notice, new Vector3(0, 1.62f, 0), Vector3.Back, Vector3.Up, 0.2f, 0.2f);
                    }
                    else if (pick == 3) for (var i = 0; i < 4; i++) hook.Decal(Marks.Paper(i), new Vector3(-0.3f + 0.2f * i, 1.45f + 0.12f * (i % 2), 0), Vector3.Back, new Vector3(0.1f * (i - 1.5f), 1, 0), 0.19f, 0.27f);
                    else if (clear && pick < 7)
                    {
                        // Tubs with lids, one on another.
                        var card = new Finish(Stuff.Dark, new Color(0.43f, 0.425f, 0.395f), 0.85f);
                        for (var i = 0; i < 1 + rng.Next(3); i++) { kit.Push(new Vector3(i == 2 ? 0.02f : -0.2f + 0.42f * i, i == 2 ? 0.27f : 0, 0.22f), tilt * (1 - i * 0.6f)); var tone = card.Darker(0.85f + 0.25f * (float)rng.NextDouble()); var tall = i == 2 ? 0.16f : 0.26f; kit.Taper(Vector3.Zero, new Vector2(0.31f, 0.25f), new Vector2(0.35f, 0.29f), tall - 0.03f, tone, 0.02f); kit.Block(new Vector3(0, tall - 0.035f, 0), new Vector3(0.38f, 0.035f, 0.32f), tone.Darker(0.8f), 0.012f); kit.Pop(); }
                    }
                    else if (clear && pick == 7) { kit.Scan("crate-tote", new Vector3(0, 0, 0.23f), null, tilt); kit.Scan("ammo", new Vector3(0.42f, 0, 0.18f), null, 90 + tilt); }
                    else if (clear && pick == 8) { kit.Scan("jerrycan", new Vector3(0, 0, 0.16f), null, tilt); kit.Drum(new Vector3(0.36f, 0, 0.2f), 0.14f, 0.30f, Paints.Galvanised, 14, 0.01f); }
                    else if (clear && pick == 9) Parts.Case(kit, new Vector3(0, 0, 0.24f), new Vector3(0.62f, 0.36f, 0.34f), tilt * 0.4f, new Finish(Stuff.Dark, new Color(0.385f, 0.400f, 0.390f), 0.72f));
                    else if (clear) for (var i = 0; i < 2; i++) { kit.Block(new Vector3(-0.08f + 0.14f * i, 0, 0.20f), new Vector3(0.09f, 0.08f, 0.27f), Paints.Rubber, 0.025f); kit.Block(new Vector3(-0.08f + 0.14f * i, 0.07f, 0.12f), new Vector3(0.09f, 0.19f, 0.11f), Paints.Rubber, 0.025f); }
                    hook.Hung = null;
                    hook.Pop();
                    // Dirt gathers in the angle, and paper blows into it.
                    kit.Decal(Marks.Scorch, new Vector3(0, 0.002f, 0.30f), Vector3.Up, Vector3.Forward, 1.5f, 0.7f, new Color(1, 1, 1, 0.45f), 0, 0.005f);
                    if (rng.NextDouble() < 0.3) kit.Decal(Marks.Paper(rng.Next(3)), new Vector3(0.3f, 0.002f, 0.55f + 0.7f * (float)rng.NextDouble()), Vector3.Up, new Vector3((float)rng.NextDouble() - 0.5f, 0, 1), 0.21f, 0.29f, new Color(0.72f, 0.70f, 0.64f), 0, 0.008f);
                    kit.Pop();
                }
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
                    Name = lamp.Id, Position = at - Vector3.Up * 0.3f, LightColor = hue.Lerp(new Color(1f, 0.90f, 0.77f), 0.55f), LightEnergy = 3.6f, OmniRange = reach * (lamp.Id.Contains("corridor") ? 0.85f : 1.10f), OmniAttenuation = 1.1f,
                    LightCullMask = MovingLayer | IndoorLayer, Visible = false, LightSpecular = 0.6f,
                };
                AddChild(light);
                light.SetMeta("hue", light.LightColor);
                _powered.Add((light, light.LightEnergy));
                if (!_indoors.TryGetValue(home, out var list)) _indoors[home] = list = new List<Light3D>();
                list.Add(light);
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
                LightCullMask = MovingLayer | OutdoorLayer, LightSpecular = 0.12f,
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
                Name = "day-" + glass.Id, LightColor = new Color(0.86f, 0.93f, 1f), LightEnergy = 1.5f + 0.7f * wide, SpotRange = 5.2f, SpotAngle = 62f, SpotAngleAttenuation = 0.7f, SpotAttenuation = 1.3f,
                LightCullMask = MovingLayer | IndoorLayer, LightSpecular = 0.2f, Visible = false,
            };
            AddChild(day);
            day.LookAtFromPosition(middle - n * 0.25f + Vector3.Up * 0.35f, middle + n * 2f - Vector3.Up * 1.1f, Vector3.Up);
            if (!_indoors.TryGetValue(home.Id, out var list)) _indoors[home.Id] = list = new List<Light3D>();
            list.Add(day);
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
        node.AddChild(kit.Node("core_cell", _paints.Inside, _paints.DecalsInside, IndoorLayer)!);
        node.AddChild(new OmniLight3D { Position = Vector3.Up * 0.35f, LightColor = new Color(0.80f, 0.93f, 1f), LightEnergy = 0.8f, OmniRange = 2.6f, LightCullMask = MovingLayer | IndoorLayer });
        return node;
    }

    private static MeshInstance3D BuildRing() => new()
    {
        Name = "ring", Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        Mesh = new TorusMesh { InnerRadius = 0.44f, OuterRadius = 0.52f, Rings = 40, RingSegments = 6 },
        MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(0.4f, 0.95f, 1f), EmissionEnabled = true, Emission = new Color(0.3f, 0.9f, 1f), EmissionEnergyMultiplier = 1.5f },
    };

    private const float SunEnergy = 3.7f, SkyEnergy = 0.55f;

    private void BuildSky()
    {
        // Well down in the west-south-west, behind thin cloud: shadows twice as long as what casts them, soft at the edge and never black.
        const float bearing = 246f, height = 22f;
        float b = Mathf.DegToRad(bearing), h = Mathf.DegToRad(height);
        var to = new Vector3(Mathf.Sin(b) * Mathf.Cos(h), Mathf.Sin(h), -Mathf.Cos(b) * Mathf.Cos(h));

        Sun = new DirectionalLight3D
        {
            Name = "sun", LightColor = new Color(1f, 0.915f, 0.80f), LightEnergy = SunEnergy, ShadowEnabled = true, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits,
            DirectionalShadowMaxDistance = 130f, DirectionalShadowSplit1 = 0.35f, ShadowBias = 0.04f, ShadowNormalBias = 1.2f, ShadowBlur = 3.0f, LightAngularDistance = 0f,
            DirectionalShadowBlendSplits = false, LightSpecular = 0.8f, SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly,
        };
        AddChild(Sun);
        Sun.LookAtFromPosition(to * 50, Vector3.Zero, Vector3.Up);

        // The photographed sky was brightest at 216 degrees; it is turned until that is where the sun stands.
        var sky = new PanoramaSkyMaterial { Panorama = GD.Load<Texture2D>(SkyLight.File) };

        Air = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            SkyRotation = new Vector3(0, -Mathf.DegToRad(bearing - 216.2f), 0),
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
            AdjustmentEnabled = true, AdjustmentContrast = 1.06f, AdjustmentSaturation = 1.0f,
        };
        // Dusk shadows are long and soft-edged anyway; the cheap filter over a smaller map looks the same from where a commander sits.
        RenderingServer.DirectionalSoftShadowFilterSetQuality(RenderingServer.ShadowQuality.SoftLow);
        RenderingServer.PositionalSoftShadowFilterSetQuality(RenderingServer.ShadowQuality.SoftVeryLow);
        RenderingServer.DirectionalShadowAtlasSetSize(4096, true);
        AddChild(new WorldEnvironment { Name = "air", Environment = Air });
    }
}
