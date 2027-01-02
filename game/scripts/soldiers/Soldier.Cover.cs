using System;
using Godot;

namespace Hexcom.Game.Soldiers;

// Cover: how he keeps himself behind something where he stands, how he comes out of it to shoot and goes back, and what he does there while nothing happens.
public partial class Soldier
{
    private Cover? _cover;

    /// <summary>What he has taken cover by, if anything.</summary>
    public Cover? InCover => _cover;

    /// <summary>He makes use of this where he stands, or will when he gets there. Null: he stands as anywhere. Said again it changes nothing.</summary>
    public void TakeCover(Cover? cover) => _cover = cover;

    /// <summary>Under fire: he keeps as low as what he has before him lets him.</summary>
    public bool Suppressed { get; set; }

    /// <summary>Seconds until he has to be out and on his target, at a speed of one; null: in his own time.</summary>
    public float? ShootsIn { get; set; }

    /// <summary>His weapon is on the target and he is where he had to go for it.</summary>
    public bool OnTarget => LeanedOut || _target != null && !Leaning && _lean == null && !_gait.Active && _motion == null && _queue.Count == 0 && _pose.Aiming > 0.97f && Mathf.Abs(Mathf.AngleDifference(Yaw, WantsYaw)) < 0.05f;
}
