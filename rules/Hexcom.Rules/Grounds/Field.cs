using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Grounds;

/// <summary>
/// The hexes laid over a <see cref="Site"/>: where a soldier can stand, how he gets from one to the next, and what is in the way of a
/// look or a round. The walls stand at any angle, so the grid gives way to them: a soldier in a hex a wall runs through stands a
/// little off its centre, on the side with more of the hex, and it is the lines between those standing points that walls block.
/// That is also what keeps a narrow corridor walkable at every angle: each hex its middle runs through has somewhere in it to stand.
/// </summary>
public sealed partial class Field
{
    private const double Cell = 4;

    private readonly List<Box> _boxes = new();
    private readonly Dictionary<string, Box> _openings = new();
    private readonly List<Box>?[] _cells;
    private readonly int _cellsX, _cellsZ;
    private readonly double _minX, _minZ, _maxX, _maxZ;
    private readonly HeightGrid _heights;
    private readonly (Deck Deck, double Ux, double Uz, double Level)[] _decks;
    private readonly (Building Building, double Roof)[] _buildings;

    // The hexes in rows: column q, row r + floor(q / 2).
    private readonly int _q0, _row0, _columns, _rows;
    private readonly Standing[] _stands;
    private int _stamp;

    private struct Standing
    {
        public bool Known, Ok, OnDeck;
        public Spot Spot;
        public int Building;
    }

    public Field(Site site, MovePrices? prices = null)
    {
        Site = site;
        Prices = prices ?? MovePrices.Default;

        _minX = Math.Min(site.SouthWest.X, site.NorthEast.X);
        _maxX = Math.Max(site.SouthWest.X, site.NorthEast.X);
        _minZ = Math.Min(site.SouthWest.Z, site.NorthEast.Z);
        _maxZ = Math.Max(site.SouthWest.Z, site.NorthEast.Z);
        _heights = new HeightGrid(site.Ground, _minX - 2, _minZ - 2, _maxX + 2, _maxZ + 2);

        _decks = site.Decks.Select(d =>
        {
            var (ux, uz) = Along(d.TurnDegrees);
            return (d, ux, uz, _heights.At(d.Centre.X, d.Centre.Z) + d.Height);
        }).ToArray();
        _buildings = site.Buildings.Select(b =>
        {
            var x = b.Outline.Average(p => p.X);
            var z = b.Outline.Average(p => p.Z);
            return (b, _heights.At(x, z) + b.RoofHeight);
        }).ToArray();

        Build();

        _cellsX = (int)Math.Ceiling((_maxX - _minX) / Cell) + 1;
        _cellsZ = (int)Math.Ceiling((_maxZ - _minZ) / Cell) + 1;
        _cells = new List<Box>?[_cellsX * _cellsZ];
        foreach (var box in _boxes) File(box);

        _q0 = Hex.At(_minX, 0).Q - 1;
        _columns = Hex.At(_maxX, 0).Q + 2 - _q0;
        _row0 = (int)Math.Floor(_minZ) - 2;
        _rows = (int)Math.Ceiling(_maxZ) + 3 - _row0;
        _stands = new Standing[_columns * _rows];
        _links = new Link[]?[_columns * _rows];
        _leans = new Spot[]?[2 * _columns * _rows];
        _covers = new HexCover?[_columns * _rows];
        _steps = new NextStep[]?[_columns * _rows];
        _climbs = Climbs();
    }

    public Site Site { get; }

    public MovePrices Prices { get; }

    /// <summary>Counts every door moved, pane broken and change in the air: anything worked out from sight is stale when it changes.</summary>
    public int Version { get; private set; }

    // ---- standing ----

    public bool CanStand(Hex hex)
    {
        var i = IndexOf(hex);
        return i >= 0 && At(i, hex).Ok;
    }

    /// <summary>Where a soldier's feet are when he stands in a hex: the centre, or a little off it to keep clear of a wall.</summary>
    public Spot Stand(Hex hex)
    {
        var i = IndexOf(hex);
        if (i >= 0) return At(i, hex).Spot;

        var (x, z) = hex.Centre;
        return new Spot(x, _heights.At(x, z), z);
    }

    /// <summary>Where somebody's feet are.</summary>
    public Spot Stand(Where at) => Stand(at.Hex);

    public bool OnDeck(Hex hex)
    {
        var i = IndexOf(hex);
        return i >= 0 && At(i, hex).OnDeck;
    }

    /// <summary>The building a hex is inside, if any.</summary>
    public Building? BuildingAt(Hex hex)
    {
        var i = IndexOf(hex);
        if (i < 0) return null;
        var b = At(i, hex).Building;
        return b < 0 ? null : _buildings[b].Building;
    }

    /// <summary>Whether a lamp in the same building throws its light on a hex. The power is not asked about.</summary>
    internal bool LitIndoors(Hex hex)
    {
        if (BuildingAt(hex) is not { } room) return false;
        var at = Stand(hex).Plan;
        return Site.Lamps.Any(l => l.At.DistanceTo(at) <= l.Reach && Inside(room.Outline, l.At.X, l.At.Z));
    }

    /// <summary>Every hex a soldier can stand in.</summary>
    public IEnumerable<Hex> Standable()
    {
        for (var i = 0; i < _stands.Length; i++)
        {
            var hex = HexAt(i);
            if (At(i, hex).Ok) yield return hex;
        }
    }

    /// <summary>The nearest hex to a point that can be stood in and is not taken.</summary>
    public Hex? Nearest(Point at, Func<Hex, bool>? taken = null, bool? onDeck = null, double within = 6)
    {
        Hex? best = null;
        var least = within;
        var middle = at.Hex();
        var reach = (int)Math.Ceiling(within) + 1;

        for (var dq = -reach; dq <= reach; dq++)
        for (var dr = Math.Max(-reach, -dq - reach); dr <= Math.Min(reach, -dq + reach); dr++)
        {
            var hex = new Hex(middle.Q + dq, middle.R + dr);
            if (!CanStand(hex) || taken?.Invoke(hex) == true) continue;
            if (onDeck is { } deck && OnDeck(hex) != deck) continue;

            var away = Stand(hex).Plan.DistanceTo(at);
            if (away < least - 1e-9) (best, least) = (hex, away);
        }

        return best;
    }

    /// <summary>The height of the ground at a point, decks aside.</summary>
    public double GroundAt(double x, double z) => _heights.At(x, z);

    // ---- doors, glass and power ----

    public bool IsOpen(string doorId) => _openings.TryGetValue(doorId, out var d) && d.Gone;

    public bool IsLocked(string doorId) => _openings.TryGetValue(doorId, out var d) && d is { Gone: false, Locked: true };

    public bool IsBroken(string paneId) => IsOpen(paneId);

    /// <summary>How near a point is to a door, metres.</summary>
    public double ToDoor(string doorId, Point from) => _openings[doorId].Distance(from);

    internal IEnumerable<string> Openings => _openings.Keys;

    internal Point MiddleOf(string openingId) => _openings[openingId].Centre;

    /// <summary>
    /// The way to look to see in through an opening: at the middle of it as it appears from there, half way between its two sides. From beside the frame
    /// that is slantwise through it, and further in than its centre would be.
    /// </summary>
    internal double? IntoOpening(string openingId, Point from)
    {
        var box = _openings[openingId];
        Point a = new(box.Centre.X - box.Ux * box.HalfLength, box.Centre.Z - box.Uz * box.HalfLength), b = new(box.Centre.X + box.Ux * box.HalfLength, box.Centre.Z + box.Uz * box.HalfLength);
        if (Bearing.Of(from, a) is not { } left || Bearing.Of(from, b) is not { } right) return Bearing.Of(from, box.Centre);

        // Right in the doorway its two sides are to his left and right, and he looks straight through.
        if (Bearing.Apart(left, right) > 170) return Bearing.Of(from, Beyond(openingId, from, 2));
        var turn = Bearing.Wrap(right - left);
        return Bearing.Wrap(left + (turn > 180 ? turn - 360 : turn) / 2);
    }

    /// <summary>A point so far beyond an opening, seen from somewhere on this side of it.</summary>
    internal Point Beyond(string openingId, Point from, double metres)
    {
        var box = _openings[openingId];
        var (nx, nz) = (-box.Uz, box.Ux);
        var away = (from.X - box.Centre.X) * nx + (from.Z - box.Centre.Z) * nz > 0 ? -metres : metres;
        return new Point(box.Centre.X + nx * away, box.Centre.Z + nz * away);
    }

    /// <summary>Whether there is indoors on both sides of it.</summary>
    internal bool IsInner(string openingId)
    {
        var box = _openings[openingId];
        return new[] { -1, 1 }.All(side => _buildings.Any(b => Inside(b.Building.Outline, box.Centre.X - side * box.Uz, box.Centre.Z + side * box.Ux)));
    }

    internal bool IsPane(string openingId) => _openings[openingId].Kind == BoxKind.Wall;

    /// <summary>Open or shut a door, or break a pane: the sill under one stays, and can now be climbed over.</summary>
    internal void SetOpening(string id, bool open, bool locked = false, bool crack = false)
    {
        var box = _openings[id];
        (box.Gone, box.Locked) = (open, locked);
        box.SetAjar(crack && !open);
        if (box.Kind == BoxKind.Wall) ForgetSteps(box);
        Changed();
    }

    internal bool HasLock(string id) => _openings[id].Locked;

    /// <summary>Whether two fields over one site have a door or a pane alike.</summary>
    internal bool Agrees(Field other, string id) => _openings[id].Gone == other._openings[id].Gone && _openings[id].Locked == other._openings[id].Locked && IsCracked(id) == other.IsCracked(id);

    /// <summary>Take down everything that stands only while there is power.</summary>
    /// <summary>How often the power has gone: whoever keeps ways of his own has to work them out again.</summary>
    internal int PowerCuts { get; private set; }

    internal void CutPower()
    {
        PowerCuts++;
        foreach (var box in _boxes)
            if (box.Matter == Matter.Field) box.Gone = true;
        ForgetSteps();
        Changed();
    }

    private void ForgetSteps()
    {
        Array.Clear(_links);
        Array.Clear(_steps);
    }

    /// <summary>Only the steps that may lead through it: to find those of the whole site again takes longer than everything else in a turn.</summary>
    private void ForgetSteps(Box box)
    {
        // The longest step, with both its ends as far from the middle of their hexes as anybody stands.
        const double Near = 4;
        for (var i = 0; i < _links.Length; i++)
            if (box.Distance(HexAt(i).Point()) < Near) (_links[i], _steps[i]) = (null, null);
    }

    private void Changed()
    {
        Version++;
        _looks.Clear();
        _loose.Clear();
        Array.Clear(_leans);
        Array.Clear(_covers);
    }

    /// <summary>Whether an eye has a line to some part of a door or a pane, from its own side of it.</summary>
    internal bool SeesOpening(Spot eye, string id)
    {
        var box = _openings[id];
        double nx = -box.Uz, nz = box.Ux;
        var side = (eye.X - box.Centre.X) * nx + (eye.Z - box.Centre.Z) * nz >= 0 ? 1 : -1;
        var off = side * (box.HalfThickness + 0.12);
        foreach (var along in new[] { 0, -0.75, 0.75, -0.4, 0.4 })
        foreach (var up in new[] { 0.6, 0.25 })
        {
            double x = box.Centre.X + box.Ux * box.HalfLength * along + nx * off, z = box.Centre.Z + box.Uz * box.HalfLength * along + nz * off;
            if (Sees(eye, new Spot(x, BaseOf(box, x, z) + box.Height * up, z))) return true;
        }

        return false;
    }

    /// <summary>Whether a line passes through a door or a pane.</summary>
    internal bool Through(string id, Spot from, Spot to) => _openings[id].Crosses(from.X, from.Z, to.X, to.Z, 0, out _, out _);

    // ---- laying it out ----

    private static (double X, double Z) Along(double turnDegrees)
    {
        // A turn is clockwise from above; a thing not turned has its width along X.
        var a = turnDegrees * Math.PI / 180;
        return (Math.Cos(a), Math.Sin(a));
    }

    private void Build()
    {
        foreach (var w in Site.Walls) Run(BoxKind.Wall, w.Id, w.A, w.B, w.Thickness, w.Foot, w.Height, w.Matter, false, false);
        foreach (var d in Site.Doors) Run(BoxKind.Door, d.Id, d.A, d.B, 0.1, 0, d.Height, d.Matter, d.Open, d.Locked);

        foreach (var p in Site.Props)
        {
            var (ux, uz) = Along(p.TurnDegrees);
            var level = DeckAt(p.Centre) is var deck && deck >= 0 ? _decks[deck].Level : _heights.At(p.Centre.X, p.Centre.Z);

            // What stands on a slope goes down into the ground all round: nobody below it looks or shoots in under it.
            var low = deck >= 0 ? level : Low(p, ux, uz, level);
            Add(new Box
            {
                Kind = BoxKind.Prop, Id = p.Id, Order = _boxes.Count, Centre = p.Centre, Ux = ux, Uz = uz, HalfLength = p.Width / 2,
                HalfThickness = p.Depth / 2, Foot = 0, Height = p.Height + level - low, Matter = p.Matter, Base = low, Round = p.Round,
            });
        }
    }

    /// <summary>The lowest ground under a thing and close about it.</summary>
    private double Low(Prop p, double ux, double uz, double level)
    {
        double a = p.Width / 2 + CoverSizes.Reach, b = p.Depth / 2 + CoverSizes.Reach;
        foreach (var along in new[] { -a, 0, a })
            foreach (var across in new[] { -b, 0, b })
                level = Math.Min(level, _heights.At(p.Centre.X + along * ux - across * uz, p.Centre.Z + along * uz + across * ux));
        return level;
    }

    private void Run(BoxKind kind, string id, Point a, Point b, double thickness, double foot, double height, Matter matter, bool open, bool locked)
    {
        var length = a.DistanceTo(b);
        if (length < 1e-6) return;

        var box = new Box
        {
            Kind = kind, Id = id, Order = _boxes.Count, Centre = new Point((a.X + b.X) / 2, (a.Z + b.Z) / 2),
            Ux = (b.X - a.X) / length, Uz = (b.Z - a.Z) / length, HalfLength = length / 2, HalfThickness = thickness / 2,
            Foot = foot, Height = height, Matter = matter, Locked = locked, Gone = open,
        };
        Add(box);
        if (kind == BoxKind.Door || matter == Matter.Glass) _openings[id] = box;
    }

    private void Add(Box box) => _boxes.Add(box);

    /// <summary>In every cell it is in reach of: whoever asks what is close to a place looks in that one cell.</summary>
    private void File(Box box)
    {
        var rx = Math.Abs(box.Ux) * box.HalfLength + Math.Abs(box.Uz) * box.HalfThickness + CoverSizes.Reach;
        var rz = Math.Abs(box.Uz) * box.HalfLength + Math.Abs(box.Ux) * box.HalfThickness + CoverSizes.Reach;
        for (var i = CellX(box.Centre.X - rx); i <= CellX(box.Centre.X + rx); i++)
        for (var j = CellZ(box.Centre.Z - rz); j <= CellZ(box.Centre.Z + rz); j++)
            (_cells[i + j * _cellsX] ??= new List<Box>()).Add(box);
    }

    private int CellX(double x) => Math.Clamp((int)Math.Floor((x - _minX) / Cell), 0, _cellsX - 1);

    private int CellZ(double z) => Math.Clamp((int)Math.Floor((z - _minZ) / Cell), 0, _cellsZ - 1);

    private double BaseOf(Box box, double x, double z) => (box.Base ?? _heights.At(x, z)) + box.Foot;

    private int DeckAt(Point p)
    {
        for (var i = 0; i < _decks.Length; i++)
        {
            var (deck, ux, uz, _) = _decks[i];
            double dx = p.X - deck.Centre.X, dz = p.Z - deck.Centre.Z;
            if (Math.Abs(dx * ux + dz * uz) <= deck.Width / 2 && Math.Abs(dz * ux - dx * uz) <= deck.Depth / 2) return i;
        }

        return -1;
    }

    internal int IndexOf(Hex hex)
    {
        var column = hex.Q - _q0;
        var row = hex.R + (hex.Q >> 1) - _row0;
        return column < 0 || row < 0 || column >= _columns || row >= _rows ? -1 : column + row * _columns;
    }

    private Hex HexAt(int index)
    {
        var q = index % _columns + _q0;
        return new Hex(q, index / _columns + _row0 - (q >> 1));
    }

    private ref Standing At(int index, Hex hex)
    {
        ref var stand = ref _stands[index];
        if (!stand.Known) stand = FindStand(hex);
        return ref stand;
    }

    private Standing FindStand(Hex hex)
    {
        var centre = hex.Point();
        var deck = DeckAt(centre);
        var level = deck >= 0 ? _decks[deck].Level : _heights.At(centre.X, centre.Z);
        var stand = new Standing { Known = true, OnDeck = deck >= 0, Spot = new Spot(centre.X, level, centre.Z), Building = -1 };

        if (centre.X < _minX || centre.X > _maxX || centre.Z < _minZ || centre.Z > _maxZ) return stand;
        if (deck < 0 && _heights.GradeAt(centre.X, centre.Z) > Prices.MaxGrade) return stand;

        var near = new List<(Box Box, double Clear)>();
        foreach (var box in _cells[CellX(centre.X) + CellZ(centre.Z) * _cellsX] ?? Enumerable.Empty<Box>())
            if (box.Distance(centre) < 0.9 && Clear(box, centre, level) is { } clear) near.Add((box, clear));

        if (Best(centre, deck, near) is not { } spot) return stand;

        stand.Ok = true;
        stand.Spot = new Spot(spot.X, deck >= 0 ? level : _heights.At(spot.X, spot.Z), spot.Z);
        for (var b = 0; b < _buildings.Length && deck < 0; b++)
            if (Inside(_buildings[b].Building.Outline, spot.X, spot.Z)) stand.Building = b;
        return stand;
    }

    /// <summary>How far to keep from a box when standing at a level, or null when it is not in the way there.</summary>
    private double? Clear(Box box, Point at, double level)
    {
        // A broken pane still has its frame, and nobody stands in a doorway.
        var bottom = BaseOf(box, at.X, at.Z) - level;
        var top = bottom + box.Height;
        if (top <= Prices.StepOver || bottom >= 1.7) return null;
        return top <= Prices.VaultHeight ? Prices.LowClearance : Prices.Clearance;
    }

    private Point? Best(Point centre, int deck, List<(Box Box, double Clear)> near)
    {
        if (Free(centre)) return centre;

        // Outwards from the centre, so the spot found is the nearest there is, near enough.
        for (var ring = 1; ring <= 10; ring++)
        for (var k = 0; k < 24; k++)
        {
            var a = k * Math.PI / 12;
            var p = new Point(centre.X + ring * 0.055 * Math.Cos(a), centre.Z + ring * 0.055 * Math.Sin(a));
            if (p.Hex() == centre.Hex() && DeckAt(p) == deck && Free(p)) return p;
        }

        return null;

        bool Free(Point p)
        {
            foreach (var (box, clear) in near)
                if (box.Distance(p) < clear) return false;
            return true;
        }
    }

    private static bool Inside(IReadOnlyList<Point> outline, double x, double z)
    {
        var inside = false;
        for (int i = 0, j = outline.Count - 1; i < outline.Count; j = i++)
        {
            Point a = outline[i], b = outline[j];
            if (a.Z > z != b.Z > z && x < (b.X - a.X) * (z - a.Z) / (b.Z - a.Z) + a.X) inside = !inside;
        }

        return inside;
    }
}

/// <summary>The ground's heights on a metre grid, so that asking is cheap.</summary>
internal sealed class HeightGrid
{
    private readonly double _x0, _z0;
    private readonly int _w, _h;
    private readonly double[] _at;

    public HeightGrid(IGround ground, double x0, double z0, double x1, double z1)
    {
        (_x0, _z0) = (x0, z0);
        _w = (int)Math.Ceiling(x1 - x0) + 2;
        _h = (int)Math.Ceiling(z1 - z0) + 2;
        _at = new double[_w * _h];
        Low = double.MaxValue;
        High = double.MinValue;
        for (var j = 0; j < _h; j++)
        for (var i = 0; i < _w; i++)
        {
            var y = _at[i + j * _w] = ground.Height(x0 + i, z0 + j);
            Low = Math.Min(Low, y);
            High = Math.Max(High, y);
        }
    }

    public double Low { get; }

    public double High { get; }

    public double At(double x, double z)
    {
        double u = Math.Clamp(x - _x0, 0, _w - 1.001), v = Math.Clamp(z - _z0, 0, _h - 1.001);
        int i = (int)u, j = (int)v;
        double fu = u - i, fv = v - j;
        var k = i + j * _w;
        return (_at[k] * (1 - fu) + _at[k + 1] * fu) * (1 - fv) + (_at[k + _w] * (1 - fu) + _at[k + _w + 1] * fu) * fv;
    }

    public double GradeAt(double x, double z)
    {
        double gx = At(x + 0.5, z) - At(x - 0.5, z), gz = At(x, z + 0.5) - At(x, z - 0.5);
        return Math.Sqrt(gx * gx + gz * gz);
    }
}
