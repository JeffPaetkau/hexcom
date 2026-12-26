using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>Head-and-shoulders pictures, each drawn once in a little world of its own.</summary>
internal static class Portraits
{
    private static readonly Dictionary<(Faction, SoldierRole, int, bool, int), Task<Texture2D>> Made = new();

    public static Task<Texture2D> Of(Node near, SoldierLook look, int size)
    {
        var key = (look.Faction, look.Role, look.Role == SoldierRole.Trooper ? Mathf.PosMod(look.Variant, 3) : 0, Morgan.Plays(look), size);
        if (!Made.TryGetValue(key, out Task<Texture2D>? task)) Made[key] = task = Draw(near.GetTree(), look, size);
        return task;
    }

    /// <summary>How each sits for his picture, so that no two look alike at the size of a thumb: how far round the camera stands (degrees, to his
    /// right), how high (m, against his eyes), how the picture leans, how much it takes in, and where the main light comes from (degrees).</summary>
    private static (float Round, float High, float Lean, float Fov, float Light) Sitting(SoldierRole role) => role switch
    {
        SoldierRole.Scout => (-30, 0.02f, 0, 23, 40),
        SoldierRole.Gunner => (8, -0.22f, 0, 25, -50),
        SoldierRole.Marksman => (44, 0.10f, 0, 23, 20),
        SoldierRole.Sentry => (12, 0.02f, 0, 17, 34),
        SoldierRole.Patrolman => (-26, 0.02f, 0, 17, -8),
        SoldierRole.Trooper => (-14, 0.05f, 3, 16.5f, 24),
        SoldierRole.Officer => (14, -0.10f, 0, 19, 40),
        SoldierRole.Watchman => (38, 0.08f, 0, 18, 34),
        SoldierRole.Relief => (30, -0.04f, 0, 19, 40),
        SoldierRole.Sergeant => (3, -0.12f, 0, 20, 40),
        _ => (17.5f, 0.04f, 0, 24, 33.7f),
    };

    private static async Task<Texture2D> Draw(SceneTree tree, SoldierLook look, int size)
    {
        // The tree and not the caller: the picture is kept for good, and would keep the caller's whole scene with it, or never be finished if that scene went first.
        var view = new SubViewport { Size = new Vector2I(size, size), OwnWorld3D = true, TransparentBg = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Msaa3D = Viewport.Msaa.Msaa4X };
        // The caller may be in the middle of being added itself.
        await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        tree.Root.AddChild(view);
        Soldier s = Soldier.Create(look);
        s.ByHand = true;
        view.AddChild(s);
        s.SetMood(SoldierMood.Alert);
        s.PlaceAt(Vector3.Zero, 0);
        bool ours = look.Faction == Faction.Squad;
        var (round, high, lean, fov, light) = Morgan.Plays(look) ? (17.5f, 0.03f, 0, 18.5f, 33.7f) : Sitting(look.Role);
        // Everything is placed round the way he looks, which is straight at -Z.
        static Vector3 About(float degrees, float far, float up) => new(-Mathf.Sin(Mathf.DegToRad(degrees)) * far, up, -Mathf.Cos(Mathf.DegToRad(degrees)) * far);
        view.AddChild(new WorldEnvironment
        {
            Environment = new Environment
            {
                BackgroundMode = Environment.BGMode.ClearColor, AmbientLightSource = Environment.AmbientSource.Color,
                AmbientLightColor = ours ? new Color(0.55f, 0.66f, 0.78f) : new Color(0.62f, 0.52f, 0.50f), AmbientLightEnergy = 0.38f, TonemapMode = Environment.ToneMapper.Agx,
            },
        });
        var key = new DirectionalLight3D { LightEnergy = ours ? 1.7f : 2.6f, LightColor = new Color(1, 0.94f, 0.86f) };
        view.AddChild(key);
        key.LookAtFromPosition(About(light, 2.88f, 3.0f), new Vector3(0, 1.6f, 0));
        var rim = new DirectionalLight3D { LightEnergy = 2.2f, LightColor = look.AccentOrDefault.Lerp(Colors.White, 0.35f) };
        view.AddChild(rim);
        rim.LookAtFromPosition(About(round + (round < 0 ? 158 : -158), 3.1f, 2.4f), new Vector3(0, 1.6f, 0));
        var camera = new Camera3D { Fov = fov };
        view.AddChild(camera);
        // Framed on his own eyes, however tall he is or however he holds his head.
        Vector3 eyes = s.EyePosition;
        camera.LookAtFromPosition(eyes + About(round, 1.63f, high), eyes + new Vector3(0.02f, Morgan.Plays(look) ? -0.075f : ours ? -0.105f : -0.030f, 0.10f));
        camera.RotateObjectLocal(Vector3.Back, Mathf.DegToRad(lean));
        camera.Current = true;
        for (int i = 0; i < 6; i++) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        await tree.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var picture = ImageTexture.CreateFromImage(view.GetTexture().GetImage());
        view.QueueFree();
        return picture;
    }
}
