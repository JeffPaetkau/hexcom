using System.Collections.Generic;
using Godot;
using Hexcom.Rules.Sites;

namespace Hexcom.Game;

/// <summary>
/// Draws a <see cref="Site"/>: country, buildings, props, lamps and sky. Knows no rules; whoever plays the battle tells it what opened,
/// broke or went off.
/// </summary>
public partial class SiteView : Node3D
{
    /// <summary>What the view is of.</summary>
    public Site Site { get; }

    public SiteView(Site site) => Site = site;

    /// <summary>The height of the ground at a point, or of the deck over it. For standing things on and for the camera.</summary>
    public float HeightAt(float x, float z)
    {
        foreach (var deck in Site.Decks)
        {
            var (along, across) = Plan.ToLocal(deck.Centre, deck.TurnDegrees, new Point(x, z));
            if (System.Math.Abs(along) <= deck.Width / 2 && System.Math.Abs(across) <= deck.Depth / 2) return GroundAt(x, z) + (float)deck.Height;
        }
        return GroundAt(x, z);
    }

    /// <summary>The ground alone, decks ignored.</summary>
    public float GroundAt(float x, float z) => (float)Site.Ground.Height(x, z);

    /// <summary>Lift a building's roof away to look in, or put it back. The near walls are cut down by <see cref="Cutaway"/>.</summary>
    public void ShowInterior(string buildingId, bool open) { }

    /// <summary>
    /// Every frame: which buildings are open to view, and where the camera is. Their roofs go and the walls between the camera and the rooms
    /// are cut down to knee height; the others close up again.
    /// </summary>
    public void Cutaway(IReadOnlySet<string> openBuildings, Vector3 cameraPosition) { }

    /// <summary>Open or shut a door, sliding over about half a second or at once. A speed of 2 is twice as fast.</summary>
    public void SetDoor(string id, bool open, bool animated = true, float speed = 1f) { }

    /// <summary>Break a pane: its wall's id.</summary>
    public void BreakGlass(string id) { }

    /// <summary>The core is gone from its cradle, or back.</summary>
    public void SetCoreTaken(bool taken) { }

    /// <summary>The alarm: beacons turn red and sweep, strips go red.</summary>
    public void SetAlarm(bool on) { }

    /// <summary>Light up a door that can be clicked, or null for none.</summary>
    public void HoverDoor(string? id) { }

    /// <summary>Light up a place that can be used (the core, an alarm panel), or null for none.</summary>
    public void HoverPlace(string? id) { }
}
