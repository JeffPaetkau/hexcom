using System;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>Goes down and stays down: his body is <see cref="Collapse"/>'s from the frame he lets go.</summary>
internal sealed class FallMotion : Motion
{
    private readonly Collapse _body;
    private readonly Basis _fingerL, _fingerR, _toesL, _toesR;
    private readonly bool _held;
    private bool _landed;

    public Collapse Body => _body;

    public FallMotion(Collapse body, PoseSolver now)
    {
        _body = body;
        _fingerL = now.Turns[Rig.HandL].Transposed() * now.Turns[Rig.FingersL]; _fingerR = now.Turns[Rig.HandR].Transposed() * now.Turns[Rig.FingersR];
        _toesL = now.Turns[Rig.FootL].Transposed() * now.Turns[Rig.ToesL]; _toesR = now.Turns[Rig.FootR].Transposed() * now.Turns[Rig.ToesR];
        _held = true;
    }

    public override bool Step(Soldier s, float dt)
    {
        Time += dt;
        _body.Go(dt);
        if (s.Lands is { } lands) while (_body.Landed.TryDequeue(out var one)) lands(one.Part, one.At, one.Speed);
        if (!_landed && (_body.Down > 0 || _body.Asleep)) { _landed = true; s.Say(SoldierCue.Fell); }
        return _body.Asleep;
    }

    /// <summary>Lets it run to its end at once.</summary>
    public void Finish(Soldier s)
    {
        _landed = true;
        for (int i = 0; i < 400 && !_body.Asleep; i++) Step(s, 0.01f);
    }

    /// <summary>His bones, in the soldier's own space.</summary>
    public void Write(Transform3D soldier, float size, PoseSolver to)
    {
        Quaternion back = soldier.Basis.Orthonormalized().GetRotationQuaternion().Inverse();
        for (int i = 0; i < Collapse.Bones.Length; i++) to.Turns[Collapse.Bones[i]] = new Basis(back * _body.TurnOf(i));
        for (int side = 0; side < 2; side++)
        {
            int clavicle = side == 0 ? Rig.ClavicleL : Rig.ClavicleR;
            to.Turns[clavicle] = to.Turns[Rig.Chest] * PoseSolver.Between(Rig.Offset(clavicle + 1), _body.Shoulder(side == 1) - Rig.Rest[clavicle]);
        }

        float slack = Mathf.SmoothStep(0, 0.35f, _body.Time);
        Finger(Rig.HandL, _fingerL, Rig.PalmL); Finger(Rig.HandR, _fingerR, Rig.PalmR);
        Toes(Rig.FootL, _toesL); Toes(Rig.FootR, _toesR);
        to.Joints[Rig.Pelvis] = back * (_body.JointOf(0) - soldier.Origin) / size;
        for (int i = 1; i < Rig.Count; i++) to.Joints[i] = to.Joints[Rig.Parents[i]] + to.Turns[Rig.Parents[i]] * Rig.Offset(i);
        if (_held) to.Fall(new Transform3D(new Basis(back * _body.Weapon.Basis.Orthonormalized().GetRotationQuaternion()), back * (_body.Weapon.Origin - soldier.Origin) / size), slack * 0.45f);

        void Finger(int hand, Basis was, Transform3D palm) => to.Turns[hand + 1] = to.Turns[hand] * new Basis(was.GetRotationQuaternion().Slerp(new Basis(palm.Basis.Y.Normalized(), Mathf.DegToRad(24)).GetRotationQuaternion(), slack));
        void Toes(int foot, Basis was) => to.Turns[foot + 1] = to.Turns[foot] * new Basis(was.GetRotationQuaternion().Slerp(Quaternion.Identity, slack));
    }
}
