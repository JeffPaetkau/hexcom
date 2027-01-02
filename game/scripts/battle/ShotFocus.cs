using Godot;

namespace Hexcom.Game.Play;

/// <summary>
/// How a lens is set for an action shot: sharp on one man, and soft before and behind him. For the director to put on his camera for the length of a shot and take off again; from above
/// everything stays sharp, for there the whole field is to be read.
/// </summary>
/// <param name="Distance">From the lens to what is to be sharp, metres.</param>
/// <param name="Deep">How much before and behind it is still sharp: about a man's shoulders, or as far as his enemy if both are to be seen.</param>
/// <param name="Amount">How soft the rest gets. 0.06 is a long lens, 0.12 a picture of somebody; more looks like a toy.</param>
public readonly record struct ShotFocus(float Distance, float Deep = 1.2f, float Amount = 0.08f)
{
    /// <summary>Over the shoulder of one at the other: he who is shot at is sharp, the shoulder soft.</summary>
    public static ShotFocus On(Vector3 lens, Vector3 man, float deep = 1.2f) => new(lens.DistanceTo(man), deep);

    /// <summary>Both from here to there.</summary>
    public static ShotFocus Both(Vector3 lens, Vector3 near, Vector3 far)
    {
        float a = lens.DistanceTo(near), b = lens.DistanceTo(far);
        return new((a + b) / 2, Mathf.Abs(a - b) + 1.2f);
    }

    public void Set(Camera3D camera)
    {
        float from = Mathf.Max(0.05f, Distance - Deep / 2), to = Distance + Deep / 2;
        RenderingServer.CameraAttributesSetDofBlurQuality(RenderingServer.DofBlurQuality.Low, true);
        RenderingServer.CameraAttributesSetDofBlurBokehShape(RenderingServer.DofBokehShape.Circle);
        camera.Attributes = new CameraAttributesPractical
        {
            DofBlurNearEnabled = from > 0.5f, DofBlurNearDistance = from, DofBlurNearTransition = from * 0.6f,
            DofBlurFarEnabled = true, DofBlurFarDistance = to, DofBlurFarTransition = Mathf.Max(3, to * 0.9f), DofBlurAmount = Amount,
        };
    }

    /// <summary>Everything sharp again.</summary>
    public static void Clear(Camera3D camera) => camera.Attributes = null;
}
