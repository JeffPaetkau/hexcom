using System;
using System.Collections.Generic;

namespace Hexcom.Rules.Sites;

/// <summary>
/// The outpost the raid is on: a relay station on a levelled shelf in dry upland, 112 by 90 metres with the country round it.
/// </summary>
/// <remarks>
/// <para>
/// <b>The plan.</b> North is up. The main building stands across the north of the yard with its back to a low rear wall; barracks west,
/// generator shed north-west, landing pad east, gate south with its gatehouse, watch tower in the south-east corner. The squad starts near
/// whichever way in it chose, in dead ground (<see cref="Place.Group"/> of a <see cref="PlaceKind.Start"/>: gate, gap, rear or pad). It may
/// leave by the south-west, the north-west or the north-east. Nothing shares an axis with anything else.
/// </para>
/// <para>
/// <b>Who looks where, and what he does not see.</b>
/// The <i>tower</i> faces south-south-west: the road, the field before the gate, most of the front yard. The landing pad is behind him, the
/// stacked containers beside him put the main building's porch in dead ground, and the barracks hide the gap in the fence from him altogether.
/// The <i>gate sentry</i> faces down the road and the <i>gatehouse</i> covers his right; between them the front is watched from the wash to the
/// tower. The <i>pad watch</i> faces east, over the blast walls, with the shuttle at his back. The <i>door guard</i> looks down the yard to the
/// gate. The <i>core guard</i> watches the core room's south door and not its east one. The <i>patrol</i> goes round inside the fence, about
/// 170 metres, eight turns or so with its pauses: the gap and the rear are looked at only as it passes. Nobody has the north.
/// </para>
/// <para>
/// <b>Ways in.</b> From start to core, in movement points at a walk: the rear wall about 265, the gap 290, the pad 325, the gate 365.
/// <i>The front gate</i>: the longest, and paved; rocks, blocks and a dead hauler to creep up behind, and three pairs of eyes. A fight here wakes the barracks,
/// but the containers and the gatehouse keep it from the pad.
/// <i>The landing pad</i>: down a gully that hides a crouching man as far as the end of the energy fence, and then no fence at all, only waist-high blast walls with gaps, and twenty metres of bare concrete under one watcher; then the
/// shuttle and the containers hide you as far as the porch door.
/// <i>The gap in the fence</i>: up out of the wash and in nobody's view, but it opens between the generator, whose noise covers
/// you, and the barracks windows, with three men behind them. The west door is twenty-five metres on, from crate to pipes to tank.
/// <i>The rear wall</i>: from the rocks behind it, vault a wall 1.2 metres high into a strip that only the patrol
/// visits, and the store's back door is two rooms from the core.
/// <i>The relief</i> comes up the road from the south and needs a turn and a half to the yard, over two to the pad: it presses whoever is at the
/// front, and leaves the pad time to get clear.
/// </para>
/// <para>
/// <b>Fighting in it.</b> The main building, the container row and the barracks cut the ground into four: front yard, west lane, rear strip and
/// pad, joined at corners rather than open to each other. Low cover runs in lines across the yard at eight-metre steps, so a team that comes up it
/// is under cover from the south door but open to a flank from the west lane or the container gap, and so is one that defends it.
/// </para>
/// </remarks>
public static class Outpost
{
    private const double RoofTop = 3.2, DoorTop = 2.4, Sill = 1.0, GlassTop = 2.1;

    public static Site Build()
    {
        var b = new Builder();
        Perimeter(b);
        Main(b);
        Barracks(b);
        Shed(b);
        Gatehouse(b);
        Tower(b);
        Yard(b);
        PadSide(b);
        Country(b);
        Watchers(b);
        Lights(b);
        return new Site("Relay station Kestrel", new OutpostGround(), b.Walls, b.Doors, b.Props, b.Decks, b.Climbs, b.Buildings, b.Places, b.Lamps,
            new Point(-54, 45), new Point(58, -45));
    }

    // Perimeter -------------------------------------------------------------------------------------------------------------------

    private const double FenceHeight = 2.8, RearHeight = 1.2, BlastHeight = 1.1;

    private static void Perimeter(Builder b)
    {
        b.Fence("fence-front-west", Matter.Mesh, FenceHeight, 0.1, new(1.5, 26), new(-12, 23.6), new(-31, 17.5), new(-33, 3), new(-30.7, -9.6));
        // Two metres of it are down here: the gap.
        b.Fence("fence-north-west", Matter.Mesh, FenceHeight, 0.1, new(-30.2, -11.8), new(-27, -25));

        b.Fence("fence-front-east", Matter.Field, FenceHeight, 0.12, new(8, 25.3), new(22, 23.6), new(31.5, 18.5), new(33, 8.5));
        b.Fence("fence-north-east", Matter.Field, FenceHeight, 0.12, new(33.2, -18.6), new(29, -29.5));

        b.Fence("wall-rear", Matter.Solid, RearHeight, 0.4, new(29, -29.5), new(4, -32), new(-15, -30), new(-27, -25));

        b.Fence("blast-south", Matter.Solid, BlastHeight, 0.4, new(39.5, 9.4), new(45.8, 5.6));
        b.Fence("blast-east", Matter.Solid, BlastHeight, 0.4, new(48.6, 1.6), new(50.6, -5.6));
        b.Fence("blast-north", Matter.Solid, BlastHeight, 0.4, new(49.4, -9.8), new(45.2, -16));

        b.Doors.Add(new Door("gate", new(1.5, 26), new(8, 25.3), 2.6, Matter.Light, Open: true));
    }

    // Buildings -------------------------------------------------------------------------------------------------------------------

    private static readonly Frame MainFrame = new(new Point(4, -14), -11);
    private static readonly Frame BarracksFrame = new(new Point(-21, 1), 17);
    private static readonly Frame ShedFrame = new(new Point(-19, -17), -24);
    private static readonly Frame GatehouseFrame = new(new Point(-2.6, 21.9), 6);
    private static readonly Frame TowerFrame = new(new Point(24.6, 16.6), 24);

    /// <summary>
    /// Twenty-two metres by twelve with the south-east corner cut away for a porch. A corridor runs end to end; store, core room and the officer
    /// north of it, ready room and operations south. No door faces the core room's from across a room, so the core is not seen from outside.
    /// </summary>
    private static void Main(Builder b)
    {
        const string id = "main";
        var f = MainFrame;
        b.Building(id, "Command block", f, RoofTop + 0.2, (-11, -6), (11, -6), (11, 1), (4, 1), (4, 6), (-11, 6));

        b.Outer(id, "north", f, (-11, -6), (11, -6), Opening.Door("main-rear", 3.5), Opening.Window("main-win-officer-north", 18.2, 2.4));
        b.Outer(id, "east", f, (11, -6), (11, 1), Opening.Window("main-win-officer-east", 2.4, 2.0));
        b.Outer(id, "porch-north", f, (11, 1), (4, 1), Opening.Door("main-porch", 4.6));
        b.Outer(id, "porch-west", f, (4, 1), (4, 6), Opening.Window("main-win-ops-east", 2.4, 1.8));
        b.Outer(id, "south", f, (4, 6), (-11, 6), Opening.Door("main-front", 2.5), Opening.Window("main-win-ops", 5.8, 2.8), Opening.Window("main-win-ready", 11.8, 2.4));
        b.Outer(id, "west", f, (-11, 6), (-11, -6), Opening.Window("main-win-ready-west", 2.4, 1.8), Opening.Door("main-west", 6));

        b.Inner(id, "corridor-north", f, (-11, -1), (11, -1), Opening.Door("main-store", 3.5), Opening.Door("main-core", 11), Opening.Door("main-officer", 19));
        b.Inner(id, "corridor-south", f, (-11, 1), (4, 1), Opening.Arch(3), Opening.Arch(9));
        b.Inner(id, "store-core", f, (-4, -6), (-4, -1));
        b.Inner(id, "core-officer", f, (4, -6), (4, -1), Opening.Door("main-core-side", 2.5));
        b.Inner(id, "ready-ops", f, (-4, 1), (-4, 6), Opening.Arch(2.5));

        // Core room.
        b.Prop(f, "core", "core", 0, -4.5, 1.1, 1.1, 1.3);
        b.Prop(f, "core-rack-west", "rack", -2.7, -3.9, 0.8, 2.6, 2.1);
        b.Prop(f, "core-rack-east", "rack", 2.5, -5.4, 2.2, 0.7, 2.1);
        b.Prop(f, "core-console", "console", 1.45, -2.55, 1.5, 0.5, 1.0, -42, Matter.Light);
        // Officer.
        b.Prop(f, "officer-desk", "desk", 8.7, -3.5, 1.8, 0.8, 0.8, 90, Matter.Light);
        b.Prop(f, "officer-cabinet", "cabinet", 5.0, -5.55, 1.5, 0.5, 2.0, 0, Matter.Light);
        // Store.
        b.Prop(f, "store-shelf", "shelf", -10.45, -3.6, 0.6, 3.2, 2.1, 0, Matter.Light);
        b.Prop(f, "store-crate-a", "crate", -5.0, -5.0, 1.3, 1.3, 1.1, 4, Matter.Light);
        b.Prop(f, "store-crate-b", "crate", -4.9, -3.2, 1.0, 1.4, 1.0, -6, Matter.Light);
        // Ready room.
        b.Prop(f, "ready-table", "table", -7.4, 3.9, 2.0, 1.0, 0.8, 0, Matter.Light);
        b.Prop(f, "ready-lockers", "lockers", -5.5, 1.45, 2.2, 0.6, 2.0, 0, Matter.Light);
        b.Prop(f, "ready-couch", "couch", -10.35, 3.6, 0.85, 1.9, 0.8, 0, Matter.Light);
        // Operations.
        b.Prop(f, "ops-table", "holotable", 0.5, 3.4, 2.1, 1.3, 0.95);
        b.Prop(f, "ops-consoles", "console", 1.7, 1.45, 3.0, 0.6, 1.1, 180, Matter.Light);
        // Against the walls outside.
        b.Prop(f, "main-cooler-a", "cooler", -1.6, -7.0, 2.4, 1.0, 1.1);
        b.Prop(f, "main-cooler-b", "cooler", 2.2, -7.0, 2.4, 1.0, 1.1);
        // Hard against the wall: with half a metre between them a man crouching there stood in both.
        b.Prop(f, "porch-crate", "crate", 9.9, 1.84, 1.2, 1.2, 1.1, 2, Matter.Light);
    }

    /// <summary>Bunks at the blind west end, the mess at the east, where the door is. Its north door is ten strides from the gap in the fence.</summary>
    private static void Barracks(Builder b)
    {
        const string id = "barracks";
        var f = BarracksFrame;
        b.Building(id, "Barracks", f, RoofTop, (-6.5, -3.75), (6.5, -3.75), (6.5, 3.75), (-6.5, 3.75));

        b.Outer(id, "north", f, (-6.5, -3.75), (6.5, -3.75), Opening.Door("barracks-north", 4), Opening.Window("barracks-win-mess-north", 10.5, 2.0));
        b.Outer(id, "east", f, (6.5, -3.75), (6.5, 3.75), Opening.Door("barracks-front", 3.75));
        b.Outer(id, "south", f, (6.5, 3.75), (-6.5, 3.75), Opening.Window("barracks-win-mess-south", 2.5, 2.0), Opening.Window("barracks-win-bunks", 9.6, 1.8));
        b.Outer(id, "west", f, (-6.5, 3.75), (-6.5, -3.75));
        b.Inner(id, "partition", f, (1.5, -3.75), (1.5, 3.75), Opening.Arch(5.4));

        b.Prop(f, "bunk-a", "bunk", -5.75, -2.45, 0.95, 2.0, 1.7, 0, Matter.Light);
        b.Prop(f, "bunk-b", "bunk", -5.75, 0.0, 0.95, 2.0, 1.7, 0, Matter.Light);
        b.Prop(f, "bunk-c", "bunk", -5.75, 2.45, 0.95, 2.0, 1.7, 0, Matter.Light);
        b.Prop(f, "bunk-d", "bunk", 0.8, -2.45, 0.95, 2.0, 1.7, 0, Matter.Light);
        b.Prop(f, "barracks-lockers", "lockers", -0.6, 3.3, 2.0, 0.55, 2.0, 180, Matter.Light);
        b.Prop(f, "mess-table", "table", 3.9, -1.2, 1.9, 0.9, 0.8, 0, Matter.Light);
        b.Prop(f, "mess-counter", "counter", 4.0, -3.25, 2.4, 0.6, 0.95, 0, Matter.Light);
    }

    /// <summary>Power and talk. The generators outside are loud; the switchgear inside is what the energy fence hangs on.</summary>
    private static void Shed(Builder b)
    {
        const string id = "shed";
        var f = ShedFrame;
        b.Building(id, "Generator and comms", f, RoofTop - 0.2, (-3.3, -2.3), (3.3, -2.3), (3.3, 2.3), (-3.3, 2.3));
        b.Outer(id, "north", f, (-3.3, -2.3), (3.3, -2.3));
        b.Outer(id, "east", f, (3.3, -2.3), (3.3, 2.3), Opening.Window("shed-win", 2.3, 1.4));
        b.Outer(id, "south", f, (3.3, 2.3), (-3.3, 2.3), Opening.Door("shed-door", 2.2));
        b.Outer(id, "west", f, (-3.3, 2.3), (-3.3, -2.3));

        b.Prop(f, "switchgear", "switchgear", -2.55, -0.2, 0.8, 2.8, 2.0);
        b.Prop(f, "comms-rack", "rack", 1.4, -1.75, 2.4, 0.7, 2.1);
        b.Prop(f, "generator-a", "generator", -5.6, -1.2, 1.7, 3.0, 1.7);
        b.Prop(f, "generator-b", "generator", -5.2, 2.6, 1.7, 2.4, 1.7);
        b.Prop(f, "dish", "dish", 5.0, -0.4, 1.4, 1.4, 2.2);
    }

    private static void Gatehouse(Builder b)
    {
        const string id = "gatehouse";
        var f = GatehouseFrame;
        b.Building(id, "Gatehouse", f, RoofTop - 0.3, (-2.2, -1.8), (2.2, -1.8), (2.2, 1.8), (-2.2, 1.8));
        b.Outer(id, "north", f, (-2.2, -1.8), (2.2, -1.8), Opening.Door("gatehouse-door", 2.9));
        b.Outer(id, "east", f, (2.2, -1.8), (2.2, 1.8), Opening.Window("gatehouse-win-east", 1.8, 2.0));
        b.Outer(id, "south", f, (2.2, 1.8), (-2.2, 1.8), Opening.Window("gatehouse-win-south", 2.2, 2.8));
        b.Outer(id, "west", f, (-2.2, 1.8), (-2.2, -1.8), Opening.Window("gatehouse-win-west", 1.8, 1.6));
        b.Prop(f, "gatehouse-desk", "console", -0.4, 1.25, 2.4, 0.6, 0.95, 180, Matter.Light);
    }

    private const double DeckHeight = 5.6;

    private static void Tower(Builder b)
    {
        var f = TowerFrame;
        const double half = 1.75, foot = DeckHeight, top = 1.05;
        b.Decks.Add(new Deck("tower", f.Origin, half * 2, half * 2, DeckHeight, f.Turn));
        b.Climbs.Add(new Climb("tower-ladder", f.At(0, -half - 0.6), f.At(0, -half + 0.6)));

        // A plate parapet all round but for the ladder: hides a crouching man and turns a beam.
        b.Run("tower-parapet-south", f, (half, half), (-half, half), top, Matter.Light, 0.12, null, foot);
        b.Run("tower-parapet-west", f, (-half, half), (-half, -half), top, Matter.Light, 0.12, null, foot);
        b.Run("tower-parapet-east", f, (half, -half), (half, half), top, Matter.Light, 0.12, null, foot);
        b.Run("tower-parapet-north-west", f, (-half, -half), (-0.5, -half), top, Matter.Light, 0.12, null, foot);
        b.Run("tower-parapet-north-east", f, (0.5, -half), (half, -half), top, Matter.Light, 0.12, null, foot);
    }

    // Cover ------------------------------------------------------------------------------------------------------------------------

    private static void Yard(Builder b)
    {
        // The front yard, in lines from the gate up to the door. First line: the chicane.
        b.Prop("chicane-a", "barrier", new(2.9, 20.2), 2.6, 0.6, 1.0, 12);
        b.Prop("chicane-b", "barrier", new(7.7, 16.6), 2.6, 0.6, 1.0, 5);
        // Second line: barriers, across the middle. What is taller than a man stands round the edge of the yard, not in it, so that from the gate one
        // looks right across to the command block, over cover that comes to the waist: the carrier end to end with the freight, the rover by the gatehouse.
        b.Prop("carrier", "carrier", new(18.4, 13.4), 6.2, 2.8, 2.3, 78);
        b.Prop("yard-barrier-e", "barrier", new(12.4, 12.2), 2.6, 0.6, 1.0, 40);
        b.Prop("yard-barrier-a", "barrier", new(-2.0, 14.0), 2.6, 0.6, 1.0, -14);
        b.Prop("yard-barrier-b", "barrier", new(1.6, 13.1), 2.6, 0.6, 1.0, -14);
        b.Prop("rover", "rover", new(-6.9, 21.3), 4.4, 2.1, 1.8, 85);
        // Third line: stores set down in the middle of the yard.
        b.Prop("yard-crate-a", "crate", new(3.2, 6.6), 1.5, 1.5, 1.1, 12, Matter.Light);
        b.Prop("yard-crate-b", "crate", new(5.1, 5.9), 1.3, 2.2, 1.1, 20, Matter.Light);
        b.Prop("yard-crate-c", "crate", new(3.8, 8.3), 1.2, 1.2, 1.0, -9, Matter.Light);
        b.Prop("yard-barrier-c", "barrier", new(-5.6, 5.6), 2.6, 0.6, 1.0, 38);
        b.Prop("yard-barrier-d", "barrier", new(11.4, 4.6), 2.6, 0.6, 1.0, -20);
        // Fourth: before the main building.
        b.Prop(MainFrame, "door-barrier-a", "barrier", -2.6, 9.0, 2.6, 0.6, 1.0, 4);
        b.Prop(MainFrame, "door-barrier-b", "barrier", 5.4, 9.4, 2.6, 0.6, 1.0, -6);

        // West: past the barracks from the gap to the side door.
        b.Prop("gap-crate", "crate", new(-26.4, -6.6), 1.5, 1.5, 1.1, 24, Matter.Light);
        b.Prop("fuel-silo", "tank-round", new(-19.5, -5.0), 2.6, 2.6, 3.2);
        b.Prop("lane-drum", "drum", new(-19.6, -9.8), 1.5, 1.0, 1.1, 48, Matter.Light);
        b.Prop("lane-pipes", "pipes", new(-12.6, -9.2), 4.2, 1.2, 1.0, 28);
        b.Prop("water-tank", "tank-round", new(-12.5, -17.5), 2.6, 2.6, 2.8);
        b.Prop("lane-barrier", "barrier", new(-11.4, -3.6), 2.6, 0.6, 1.0, 72);
        // South-west corner, behind the barracks.
        b.Prop("container-west", "container", new(-18.6, 12.4), 6.1, 2.44, 2.6, 12);
        b.Prop("corner-crate-a", "crate", new(-26.6, 11.2), 1.5, 1.5, 1.1, 33, Matter.Light);
        b.Prop("corner-crate-b", "crate", new(-24.8, 11.9), 1.2, 1.2, 1.0, 21, Matter.Light);

        // The rear strip.
        b.Prop("rear-crate-a", "crate", new(9.6, -27.2), 1.7, 1.2, 1.1, 16, Matter.Light);
        b.Prop("rear-crate-b", "crate", new(-4.6, -26.6), 1.4, 1.4, 1.0, -8, Matter.Light);
        b.Prop("rear-drums", "drums", new(19.0, -23.6), 1.7, 0.9, 1.0, 40);
        // Along the wall, not across the strip.
        b.Prop("rear-tank", "tank-long", new(23.6, -27.8), 4.8, 1.9, 2.2, -6);
    }

    private static void PadSide(Builder b)
    {
        // Between the yard and the pad: one stack, and freight set down in the open beside it that is seen and shot over. The other containers stand along
        // the fence and along the command block, end on to whoever looks from the yard to the pad.
        b.Prop("freight-a", "crate", new(20.8, -4.6), 1.7, 1.3, 1.1, 81, Matter.Light);
        b.Prop("freight-b", "crate", new(20.2, -1.2), 1.5, 1.5, 1.1, 70, Matter.Light);
        b.Prop("container-north", "container", new(30.4, 13.6), 6.1, 2.44, 2.6, 99);
        b.Prop("container-stack", "container-stack", new(20.6, 6.8), 6.1, 2.44, 5.2, 78);
        b.Prop("container-far", "container", new(17.4, -19.0), 6.1, 2.44, 2.6, 79);

        // End on to the gully and to the yard: broadside it shut off the whole pad.
        b.Prop("shuttle", "shuttle", new(35.6, -5.8), 11.4, 3.4, 3.4, 121);
        b.Prop("pad-crate-a", "crate", new(29.2, 1.8), 1.5, 1.5, 1.1, 40, Matter.Light);
        b.Prop("pad-crate-b", "crate", new(30.6, 3.4), 1.3, 2.0, 1.1, 28, Matter.Light);
        b.Prop("pad-crate-c", "crate", new(43.0, -13.2), 2.4, 1.3, 1.1, 12, Matter.Light);
        b.Prop("pad-loader", "loader", new(32.6, -14.2), 2.6, 1.4, 1.9, -18);
        b.Prop("pad-barrier", "barrier", new(27.6, -9.6), 2.6, 0.6, 1.0, 84);

        b.Prop("tower-barrier", "barrier", new(18.6, 19.6), 2.6, 0.6, 1.0, 12);
        b.Prop("tower-crate", "crate", new(27.6, 10.6), 1.5, 1.5, 1.1, 15, Matter.Light);
    }

    /// <summary>The approaches: rock and wreckage, in lines a careful man can join up.</summary>
    private static void Country(Builder b)
    {
        // To the gate.
        b.Prop("dead-hauler", "wreck", new(-9.2, 30.2), 5.6, 2.4, 2.2, 95);
        b.Prop("road-block-a", "block", new(0.6, 31.2), 1.7, 0.8, 1.0, 14);
        b.Prop("road-block-b", "block", new(12.6, 31.0), 1.7, 0.8, 1.0, -28);
        b.Prop("road-block-c", "block", new(-3.4, 34.6), 1.7, 0.8, 1.0, 24);
        b.Prop("road-block-d", "block", new(18.4, 34.0), 1.7, 0.8, 1.0, -40);
        Rock("rock-front-a", -20.2, 30.6, 4.2, 2.8, 2.2, 28);
        // Two more with a way out between them: without these there is no dead ground near the gate to start in.
        Rock("rock-front-c", -15.5, 36.0, 5.6, 3.0, 2.7, 30);
        Rock("rock-front-d", -15.5, 30.0, 5.6, 3.0, 2.7, 60);
        Rock("rock-front-b", -27.4, 25.6, 2.5, 2.0, 1.1, -14);
        // By the start, and up the wash to the gap.
        Rock("rock-start-a", -37.6, 29.6, 4.6, 2.8, 2.4, 52);
        Rock("rock-start-b", -38.6, 19.0, 2.6, 2.0, 1.1, 10);
        Rock("rock-west-a", -38.4, 5.6, 3.2, 2.2, 2.0, 74);
        Rock("rock-west-b", -36.6, -6.6, 2.4, 1.8, 1.1, -30);
        Rock("rock-west-d", -36.2, -27.6, 3.8, 2.4, 2.2, 104);
        Rock("rock-west-c", -37.2, -16.4, 3.4, 2.4, 2.1, 18);
        // Behind.
        Rock("rock-rear-a", -25.6, -30.6, 3.4, 2.2, 1.9, -26);
        Rock("rock-rear-b", -8.6, -35.2, 2.6, 1.7, 1.1, 8);
        Rock("rock-rear-c", 11.0, -36.8, 2.8, 2.0, 1.1, 35);
        Rock("rock-rear-d", 24.0, -36.4, 4.8, 3.2, 2.6, -12);
        // East and south-east.
        Rock("rock-east-a", 48.2, -25.6, 3.8, 3.0, 2.2, 44);
        // Along the gully, where somebody could otherwise look down the length of it. The biggest, at the bend, comes only to the waist: it stands
        // before the whole pad, and a man in the gully is hidden without it. The others stay tall, for they are also what a squad gets behind that leaves this way.
        Rock("rock-gully-a", 32.5, -30.5, 4.2, 2.8, 2.3, 60);
        // Freight, not a rock: it stands on the painted edge of the pad.
        b.Prop("pad-crate-gully", "crate-tall", new(37.0, -17.0), 2.8, 2.4, 2.3, 60, Matter.Solid);
        Rock("rock-gully-c", 44.7, -21.3, 4.8, 3.0, 1.2, 120);
        Rock("rock-gully-d", 38.5, -26.0, 4.2, 2.8, 2.3, 120);
        Rock("rock-gully-e", 35.5, -21.5, 3.4, 2.2, 2.2, 60);
        Rock("rock-gully-f", 45.6, -34.0, 3.4, 2.2, 2.2, 60);
        Rock("rock-east-b", 54.6, -13.0, 2.8, 2.0, 1.2, 70);
        Rock("rock-east-c", 53.0, 12.4, 4.2, 2.8, 2.3, -38);
        Rock("rock-east-d", 40.6, 18.8, 2.6, 2.0, 1.1, 22);
        Rock("rock-road-a", 34.6, 32.0, 4.2, 3.0, 1.2, 6);
        Rock("rock-road-b", 22.6, 31.6, 2.3, 1.7, 1.1, -34);

        void Rock(string id, double x, double z, double width, double depth, double height, double turn)
            => b.Prop(id, "rock", new(x, z), width, depth, height, turn);
    }

    // People -----------------------------------------------------------------------------------------------------------------------

    private static void Watchers(Builder b)
    {
        void At(string id, PlaceKind kind, double x, double z, double facing, string name, double radius = 1, string? group = null)
            => b.Places.Add(new Place(id, kind, new Point(x, z), radius, Wrap(facing), group, name));

        // Four places to a way in, for the way the player picks at the briefing. Each lot is in ground no post can see into, whichever way he
        // turns, nor the patrol on its first legs on any night, and a turn and a half's walk from the way in: 20 to 26 metres.
        // The gap comes first: whoever is not told a way takes the first.
        Start("gap", 60, "Down in the wash", (-42.4, -29.5), (-38.1, -30.0), (-39.0, -31.5), (-37.2, -32.0));
        Start("gate", 60, "Behind the rocks by the road", (-19.0, 34.0), (-20.8, 32.4), (-17.3, 38.0), (-15.6, 38.1));
        Start("rear", 80, "In the rocks behind the rear wall", (-29.4, -37.0), (-28.6, -35.5), (-27.7, -37.0), (-30.3, -35.5));
        Start("pad", 215, "At the head of the gully, north-east of the pad", (51.7, -35.4), (53.3, -36.6), (50.2, -34.2), (54.5, -37.6));
        At("exit-south-west", PlaceKind.Exit, -50.5, 38, 230, "Back the way we came", 8);
        At("exit-north-west", PlaceKind.Exit, -49, -37, 310, "Up the wash", 8);
        At("exit-north-east", PlaceKind.Exit, 54, -25.5, 80, "Down the east slope", 8);
        At("relief", PlaceKind.Relief, 24.2, 42.4, 307, "The south road", 3);

        Local(MainFrame, "core-stand", PlaceKind.Objective, 0, -3.4, 0, "The data core", 1.5);

        At("post-gate", PlaceKind.Post, 9.4, 27.4, 188, "Gate sentry");
        Local(GatehouseFrame, "post-gatehouse", PlaceKind.Post, 0.2, 0.2, 200, "Gatehouse");
        Local(TowerFrame, "post-tower", PlaceKind.Post, 0, 0.3, 180, "Tower watch");
        At("post-pad", PlaceKind.Post, 45, -2.6, 92, "Pad watch");
        Local(MainFrame, "post-door", PlaceKind.Post, 3.2, 7.2, 190, "Door guard");
        Local(MainFrame, "post-officer", PlaceKind.Post, 9.8, -3.5, 270, "The officer");
        Local(MainFrame, "post-core", PlaceKind.Post, 2.35, -3.35, 224, "Core guard");

        // Round inside the fence, clockwise from the gate.
        (double X, double Z, double Facing)[] round =
        {
            (5.6, 22.6, 180), (-9.0, 19.6, 200), (-26.0, 15.4, 230), (-30.6, 2.6, 270), (-27.6, -10.6, 275),
            (-20.4, -23.6, 330), (-1.4, -28.4, 350), (17.4, -27.2, 20), (27.4, -5.8, 95), (15.4, 1.6, 200),
        };
        for (var i = 0; i < round.Length; i++) At($"patrol-{i + 1}", PlaceKind.Patrol, round[i].X, round[i].Z, round[i].Facing, $"Round, stop {i + 1}", group: "round");

        Local(BarracksFrame, "rest-table-a", PlaceKind.Rest, 3.4, -0.3, 0, "At the mess table");
        Local(BarracksFrame, "rest-table-b", PlaceKind.Rest, 5.35, -1.5, 270, "At the mess table");
        Local(BarracksFrame, "rest-bunk", PlaceKind.Rest, -4.6, 0.0, 90, "By his bunk");
        Local(BarracksFrame, "rest-lockers", PlaceKind.Rest, -0.6, 2.45, 180, "At the lockers");

        Local(GatehouseFrame, "alarm-gatehouse", PlaceKind.Alarm, -1.0, -2.6, 180, "Gatehouse alarm");
        Local(MainFrame, "alarm-main", PlaceKind.Alarm, 3.3, 5.0, 90, "Operations alarm");
        Local(BarracksFrame, "alarm-barracks", PlaceKind.Alarm, 7.2, 1.9, 270, "Barracks alarm");
        Local(ShedFrame, "alarm-shed", PlaceKind.Alarm, 3.9, 1.6, 270, "Shed alarm");

        Local(ShedFrame, "power-shed", PlaceKind.Power, -1.55, -0.2, 270, "Generator switch");

        void Start(string way, double facing, string name, params (double X, double Z)[] four)
        {
            for (var i = 0; i < four.Length; i++) At($"start-{way}-{i + 1}", PlaceKind.Start, four[i].X, four[i].Z, facing, name, group: way);
        }

        void Local(Frame f, string id, PlaceKind kind, double u, double v, double facing, string name, double radius = 1)
        {
            var p = f.At(u, v);
            At(id, kind, p.X, p.Z, facing + f.Turn, name, radius);
        }
    }

    private static double Wrap(double degrees) => ((degrees % 360) + 360) % 360;

    private static void Lights(Builder b)
    {
        void Lamp(string id, Point at, double height, double reach, string colour) => b.Lamps.Add(new Lamp(id, at, height, reach, colour));

        // Masts first, then what hangs on walls, then what glows indoors.
        Lamp("mast-gate", new(-0.6, 26.9), 5.2, 15, "warm");
        Lamp("mast-yard", new(9.6, 8.8), 6.4, 17, "warm");
        Lamp("mast-west", new(-15.2, -12.6), 5.4, 14, "warm");
        Lamp("mast-pad-a", new(28.6, -15.8), 6.4, 16, "cyan");
        Lamp("mast-pad-b", new(37.0, 8.4), 6.4, 16, "cyan");
        Lamp("mast-rear", new(6.0, -30.4), 4.6, 12, "warm");
        Lamp("tower", TowerFrame.At(0, 0), DeckHeight + 2.5, 8, "red");
        Lamp("main-front", MainFrame.At(1.5, 6.3), 2.9, 7, "warm");
        Lamp("main-porch", MainFrame.At(6.4, 1.3), 2.9, 7, "cyan");
        Lamp("main-west", MainFrame.At(-11.3, 0), 2.9, 6, "warm");
        Lamp("main-rear", MainFrame.At(-7.5, -6.3), 2.9, 5, "cyan");
        Lamp("barracks-front", BarracksFrame.At(6.8, 0), 2.8, 6, "warm");
        Lamp("barracks-north", BarracksFrame.At(-2.5, -4.05), 2.8, 5, "warm");
        Lamp("shed-door", ShedFrame.At(1.1, 2.6), 2.7, 5, "cyan");
        Lamp("gatehouse", GatehouseFrame.At(0.7, -2.1), 2.7, 5, "warm");
        Lamp("in-core", MainFrame.At(0, -3.5), 2.8, 6, "cyan");
        Lamp("in-corridor", MainFrame.At(-3, 0), 2.8, 8, "white");
        Lamp("in-corridor-east", MainFrame.At(7, 0), 2.8, 6, "white");
        Lamp("in-ops", MainFrame.At(0, 3.5), 2.8, 6, "cyan");
        Lamp("in-ready", MainFrame.At(-7.5, 3.5), 2.8, 6, "warm");
        Lamp("in-officer", MainFrame.At(7.5, -3.5), 2.8, 6, "warm");
        Lamp("in-store", MainFrame.At(-7.5, -3.5), 2.8, 6, "white");
        Lamp("in-mess", BarracksFrame.At(4, 0), 2.7, 6, "warm");
        Lamp("in-bunks", BarracksFrame.At(-2.5, 0), 2.7, 6, "warm");
        Lamp("in-shed", ShedFrame.At(0, 0), 2.6, 5, "cyan");
        Lamp("in-gatehouse", GatehouseFrame.At(0, 0), 2.6, 4, "warm");
    }

    // Tools ------------------------------------------------------------------------------------------------------------------------

    /// <summary>A building's own axes: u to its right and v towards its front, metres from its middle.</summary>
    private readonly record struct Frame(Point Origin, double Turn)
    {
        public Point At(double u, double v) => Plan.ToWorld(Origin, Turn, u, v);
    }

    private enum Hole { Door, Window, Arch }

    /// <summary>A way through a wall, so far along it from its first end to the middle of the hole.</summary>
    private readonly record struct Opening(Hole Kind, string? Id, double At, double Width)
    {
        public static Opening Door(string id, double at, double width = 1.4) => new(Hole.Door, id, at, width);
        public static Opening Window(string id, double at, double width) => new(Hole.Window, id, at, width);
        public static Opening Arch(double at, double width = 1.4) => new(Hole.Arch, null, at, width);
    }

    private sealed class Builder
    {
        public readonly List<Wall> Walls = new();
        public readonly List<Door> Doors = new();
        public readonly List<Prop> Props = new();
        public readonly List<Deck> Decks = new();
        public readonly List<Climb> Climbs = new();
        public readonly List<Building> Buildings = new();
        public readonly List<Place> Places = new();
        public readonly List<Lamp> Lamps = new();

        public void Prop(string id, string look, Point at, double width, double depth, double height, double turn = 0, Matter matter = Matter.Solid)
            => Props.Add(new Prop(id, look, at, width, depth, height, turn, matter) { Round = look == "tank-round" });

        public void Prop(Frame f, string id, string look, double u, double v, double width, double depth, double height, double turn = 0, Matter matter = Matter.Solid)
            => Prop(id, look, f.At(u, v), width, depth, height, turn + f.Turn, matter);

        public void Building(string id, string name, Frame f, double roof, params (double U, double V)[] outline)
            => Buildings.Add(new Building(id, name, Array.ConvertAll(outline, p => f.At(p.U, p.V)), roof));

        /// <summary>One wall after another along a line of points.</summary>
        public void Fence(string id, Matter matter, double height, double thickness, params Point[] points)
        {
            for (var i = 0; i + 1 < points.Length; i++) Walls.Add(new Wall(points.Length == 2 ? id : $"{id}-{i + 1}", points[i], points[i + 1], height, matter, thickness));
        }

        public void Outer(string building, string side, Frame f, (double, double) a, (double, double) b, params Opening[] openings)
            => Run($"{building}-{side}", f, a, b, RoofTop, Matter.Solid, 0.3, building, 0, openings);

        public void Inner(string building, string side, Frame f, (double, double) a, (double, double) b, params Opening[] openings)
            => Run($"{building}-{side}", f, a, b, RoofTop, Matter.Light, 0.16, building, 0, openings);

        /// <summary>A straight wall with holes in it: the stretches between, a lintel over each hole, and a sill and glass where it is a window.</summary>
        public void Run(string id, Frame f, (double U, double V) a, (double U, double V) b, double height, Matter matter, double thickness, string? building,
            double foot = 0, params Opening[] openings)
        {
            var length = Math.Sqrt((b.U - a.U) * (b.U - a.U) + (b.V - a.V) * (b.V - a.V));
            Point On(double d) => f.At(a.U + (b.U - a.U) * d / length, a.V + (b.V - a.V) * d / length);

            Array.Sort(openings, (x, y) => x.At.CompareTo(y.At));
            var from = 0.0;
            var piece = 0;
            foreach (var hole in openings)
            {
                double left = hole.At - hole.Width / 2, right = hole.At + hole.Width / 2;
                Piece(from, left);
                from = right;
                Point p = On(left), q = On(right);
                var over = hole.Id ?? $"{id}-arch-{piece}";
                if (hole.Kind == Hole.Window)
                {
                    Walls.Add(new Wall($"{over}-sill", p, q, Sill, matter, thickness, 0, building));
                    Walls.Add(new Wall(over, p, q, GlassTop - Sill, Matter.Glass, 0.08, Sill, building));
                    Walls.Add(new Wall($"{over}-lintel", p, q, height - GlassTop, matter, thickness, GlassTop, building));
                }
                else
                {
                    if (hole.Kind == Hole.Door) Doors.Add(new Door(hole.Id!, p, q, DoorTop, Matter.Solid, Building: building));
                    Walls.Add(new Wall($"{over}-lintel", p, q, height - DoorTop, matter, thickness, DoorTop, building));
                }
            }
            Piece(from, length);

            void Piece(double start, double end)
            {
                if (end - start < 0.02) return;
                piece++;
                Walls.Add(new Wall(openings.Length == 0 ? id : $"{id}-{piece}", On(start), On(end), height, matter, thickness, foot, building));
            }
        }
    }
}
