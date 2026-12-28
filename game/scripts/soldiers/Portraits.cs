using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>Pictures as on an identity card: everybody before the same grey wall in the same flat light, looking at the camera. Each is drawn once in a little world of its own.</summary>
internal static class Portraits
{
    private static readonly Dictionary<(string, int), Task<Texture2D>> Made = new();

    public static Task<Texture2D> Of(Node near, SoldierLook look, int size)
    {
        look = look with { Raised = true };
        var key = (look.Outfit, size);
        if (!Made.TryGetValue(key, out Task<Texture2D>? task)) Made[key] = task = Draw(near.GetTree(), look, size);
        return task;
    }

    private static async Task<Texture2D> Draw(SceneTree tree, SoldierLook look, int size)
    {
        // The tree and not the caller: the picture is kept for good, and would keep the caller's whole scene with it, or never be finished if that scene went first.
        var view = new SubViewport { Size = new Vector2I(size, size), OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Msaa3D = Viewport.Msaa.Msaa4X };
        // The caller may be in the middle of being added itself.
        await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        tree.Root.AddChild(view);
        Soldier s = Soldier.Create(look);
        s.ByHand = true;
        view.AddChild(s);
        s.SetMood(SoldierMood.Relaxed);
        s.PlaceAt(Vector3.Zero, 0);
        // Everything is placed round the way he looks, which is straight at -Z.
        static Vector3 About(float degrees, float far, float up) => new(-Mathf.Sin(Mathf.DegToRad(degrees)) * far, up, -Mathf.Cos(Mathf.DegToRad(degrees)) * far);
        view.AddChild(new WorldEnvironment
        {
            Environment = new Environment
            {
                BackgroundMode = Environment.BGMode.Color, BackgroundColor = new Color(0.30f, 0.31f, 0.315f), AmbientLightSource = Environment.AmbientSource.Color,
                AmbientLightColor = new Color(0.93f, 0.96f, 1.0f), AmbientLightEnergy = 0.55f, TonemapMode = Environment.ToneMapper.Agx, AdjustmentEnabled = true, AdjustmentSaturation = 0.85f,
            },
        });
        // One broad lamp over the camera's shoulder and a weaker one to the other side of it.
        foreach ((float round, float up, float strength) in new[] { (28f, 2.9f, 1.5f), (-42f, 2.1f, 0.55f) })
        {
            var lamp = new DirectionalLight3D { LightEnergy = strength, LightColor = new Color(1, 0.98f, 0.95f) };
            view.AddChild(lamp);
            lamp.LookAtFromPosition(About(round, 2.6f, up), new Vector3(0, 1.6f, 0));
        }

        var camera = new Camera3D { Fov = 15.5f };
        view.AddChild(camera);
        // Framed on his own eyes, however tall he is or however he holds his head.
        Vector3 eyes = s.EyePosition;
        camera.LookAtFromPosition(eyes + About(9, 1.9f, 0.02f), eyes + new Vector3(0, -0.055f, 0.08f));
        camera.Current = true;
        for (int i = 0; i < 6; i++) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        await tree.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var picture = ImageTexture.CreateFromImage(view.GetTexture().GetImage());
        view.QueueFree();
        return picture;
    }
}
