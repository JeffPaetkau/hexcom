using Godot;

namespace Hexcom.Game.Soldiers;

// Walking, a man keeps his head level and on what he looks at; hips and chest work beneath it. What the recorded strides do to him is taken out here from the hips up:
// they go lower where a leg would not reach, and level; what is left of the swing goes out along spine and neck. His boots know nothing of it.
public partial class Soldier
{
    private BodyShift _stride;
    private float _strides, _sunk;
    private Vector3 _headMean, _gunMean;

    /// <summary>1, or 0 with <c>--nodding</c>, for comparison: as the recordings have him.</summary>
    internal static float Steadied = System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--nodding") < 0 ? 1 : 0;

    private void Steadies(ref Pose p, float life)
    {
        float much = _strides * Steadied * (1 - p.Real) * (1 - p.Loose);
        if (much <= 0.001f || _fallen != null || _motion?.Share != null)
        {
            _sunk = Mathf.MoveToward(_sunk, 0, 0.25f * life); _headMean = _gunMean = Vector3.Zero;
            return;
        }

        Pose calm = p;
        calm.Pelvis -= _stride.Place; calm.Hip -= _stride.Hip; calm.Chest -= _stride.Chest; calm.Head -= _stride.Head;
        // He looks where he looks.
        p.Head -= _stride.Head * (0.75f * much);

        float run = _gait.Running * (1 - _crouch), hurt = Mathf.Clamp(_gait.Hurt, 0, 1);
        // Whoever is seen from outside keeps more of it, or he glides like a ghost.
        float free = (_look.Faction == Faction.Squad ? 1 : 1.5f) * (1 + 1.5f * hurt) * (1 + 0.3f * _sprint);
        Vector3 most = new Vector3(0.0115f, 0.0140f, 0.014f).Lerp(new(0.0082f, 0.012f, 0.0095f), _crouch).Lerp(new(0.0145f, 0.0270f, 0.017f), run) * free;

        (Vector3 was, Vector3 gunWas) = PoseSolver.Above(calm, calm.Pelvis.Y);
        float mean = 1 - Mathf.Exp(-life / 0.9f);
        for (int round = 0; round < 2; round++)
        {
            (Vector3 head, _) = PoseSolver.Above(p, p.Pelvis.Y);
            Vector3 off = head - was;
            if (round == 0) _headMean = _headMean == Vector3.Zero ? off * 0.5f : _headMean.Lerp(off, mean);
            Vector3 swing = off - _headMean, back = (Kept(swing, most) - swing) * much;
            if (round == 1) back = (Kept0 - swing) * much; else Kept0 = Kept(swing, most);
            // The hips take their share of it, the chest leans against the rest.
            p.Pelvis += new Vector3(back.X * 0.55f, back.Y, back.Z * 0.55f);
            p.Chest += new Vector3(-back.Z, 0, back.X) * (0.45f * Mathf.RadToDeg(1 / 0.62f));
        }

        // As low as both legs reach all through a stride, and not down and up again with each.
        float needs = Mathf.Max(0.028f * (1 - _crouch), p.Pelvis.Y - _solver.Reaches(p, Boot(0), Boot(1)) + 0.004f);
        _sunk = needs > _sunk ? Mathf.MoveToward(_sunk, needs, 0.30f * life) : Mathf.MoveToward(_sunk, needs, 0.012f * life);
        p.Pelvis.Y -= _sunk * much;

        (Vector3 _, Vector3 gun) = PoseSolver.Above(p, p.Pelvis.Y + _sunk * much);
        Vector3 of = gun - gunWas;
        _gunMean = _gunMean == Vector3.Zero ? of * 0.5f : _gunMean.Lerp(of, mean);
        Vector3 sways = of - _gunMean;
        Basis chest = Rig.Turn(p.Chest), level = Rig.Turn(calm.Chest);
        // Running he lets it go with his shoulders: a rifle that hangs still in the air before a running man is carried by nobody.
        float holds = much * (1 - p.Aiming) * (1 - 0.55f * run);
        p.Gun += chest.Inverse() * ((Kept(sways, most) - sways) * holds);
        // And it points where it pointed, all but a little.
        Quaternion now = chest.GetRotationQuaternion(), then = level.GetRotationQuaternion();
        p.GunTurn = (now.Inverse() * then.Slerp(now, 1 - 0.65f * holds) * p.GunTurn).Normalized();
    }

    private Vector3 Kept0;

    /// <summary>So much of a swing as he lets through: a small one mostly, a big one no further than that.</summary>
    private static Vector3 Kept(Vector3 swing, Vector3 most) => new(Kept(swing.X, most.X), Kept(swing.Y, most.Y), Kept(swing.Z, most.Z));

    private static float Kept(float swing, float most) => most * Mathf.Tanh(0.85f * swing / most);
}
