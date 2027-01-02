using Godot;

namespace Hexcom.Game;

/// <summary>
/// A number that goes to where it is told as if it had weight: it sets off gently, and comes to rest without going past. Worked out exactly for the time that
/// has passed, so that it goes the same way at thirty frames a second as at a hundred.
/// </summary>
public struct Spring
{
    public float Now, To, Speed;

    public Spring(float at) => (Now, To, Speed) = (at, at, 0f);

    /// <param name="quick">How stiff it is, per second: nine tenths of the way take about four times one part of this.</param>
    public void Step(float delta, float quick)
    {
        var off = Now - To;
        var pull = (Speed + quick * off) * delta;
        var fade = Mathf.Exp(-quick * delta);
        Speed = (Speed - quick * pull) * fade;
        Now = To + (off + pull) * fade;
    }

    public void Settle() => (Now, Speed) = (To, 0f);
}
