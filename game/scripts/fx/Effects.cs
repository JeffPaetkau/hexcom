using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Hexcom.Game.Fx;

/// <summary>
/// Shots, impacts, explosions and weather of a fight. Knows no rules. Everything is pooled and puts itself away; the methods that return a
/// task finish when the thing has landed, not when the last smoke has gone.
/// </summary>
public partial class Effects : Node3D
{
    /// <summary>How fast effects run: 1 is real time, 2 twice as fast.</summary>
    public float Speed { get; set; } = 1f;

    /// <summary>If set, effects play their own sounds in step with the picture.</summary>
    public Sound? Sound { get; set; }

    public Shake Shake => Shake.None;

    /// <summary>How much of normal speed the battle should run at right now: 1, or less for the instant after a heavy hit.</summary>
    public float TimeScale => 1f;

    /// <summary>One trigger pull: a round per landing, spaced as the weapon fires. Done when the last has landed.</summary>
    public Task Fire(Gun gun, Vector3 muzzle, IReadOnlyList<Landing> rounds) => Task.CompletedTask;
    public void Impact(Surface surface, Vector3 at, Vector3 normal, Gun gun = Gun.Rifle) { }
    public void BreakGlass(Vector3 centre, Vector3 normal, float width, float height, Vector3 push) { }
    public void FlareField(Vector3 at, Vector3 normal) { }

    /// <summary>A thrown grenade from the hand to the ground and its explosion. Done at the bang.</summary>
    public Task Grenade(Vector3 from, Vector3 to, float blast) => Task.CompletedTask;
    public Task Explode(Vector3 at, float blast) => Task.CompletedTask;
    public void BarrelSmoke(Node3D barrel, float heat = 1f) { }
    public void SetAlarm(string id, Vector3 at, bool on) { }
    public void SetCore(string id, Vector3 at, bool on) { }

    /// <summary>The ring of dust under an arriving drop ship. Lasts <paramref name="seconds"/>.</summary>
    public Task DropShipDust(Vector3 at, float seconds = 6f) => Task.CompletedTask;
    public void Dust(Vector3 at, float amount = 1f) { }
}
