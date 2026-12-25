using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>Head-and-shoulders pictures, each drawn once in a little world of its own.</summary>
internal static class Portraits
{
    private static readonly Dictionary<(Faction, SoldierRole, int), Task<Texture2D>> Made = new();

    public static Task<Texture2D> Of(Node near, SoldierLook look, int size)
    {
        var key = (look.Faction, look.Role, size);
        if (!Made.TryGetValue(key, out Task<Texture2D>? task)) Made[key] = task = Draw(near, look, size);
        return task;
    }

    private static async Task<Texture2D> Draw(Node near, SoldierLook look, int size)
    {
        var view = new SubViewport { Size = new Vector2I(size, size), OwnWorld3D = true, TransparentBg = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Msaa3D = Viewport.Msaa.Msaa4X };
        near.GetTree().Root.AddChild(view);
        Soldier s = Soldier.Create(look);
        s.ByHand = true;
        view.AddChild(s);
        s.SetMood(SoldierMood.Alert);
        s.PlaceAt(Vector3.Zero, 0);
        bool ours = look.Faction == Faction.Squad;
        view.AddChild(new WorldEnvironment
        {
            Environment = new Environment
            {
                BackgroundMode = Environment.BGMode.ClearColor, AmbientLightSource = Environment.AmbientSource.Color,
                AmbientLightColor = ours ? new Color(0.55f, 0.66f, 0.78f) : new Color(0.62f, 0.52f, 0.50f), AmbientLightEnergy = 0.55f, TonemapMode = Environment.ToneMapper.Agx,
            },
        });
        var key = new DirectionalLight3D { LightEnergy = 2.6f, LightColor = new Color(1, 0.94f, 0.86f) };
        view.AddChild(key);
        key.LookAtFromPosition(new Vector3(-1.6f, 3.0f, -2.4f), new Vector3(0, 1.6f, 0));
        var rim = new DirectionalLight3D { LightEnergy = 3.0f, LightColor = look.AccentOrDefault.Lerp(Colors.White, 0.35f) };
        view.AddChild(rim);
        rim.LookAtFromPosition(new Vector3(2.0f, 2.4f, 2.4f), new Vector3(0, 1.6f, 0));
        var camera = new Camera3D { Fov = 24 };
        view.AddChild(camera);
        camera.LookAtFromPosition(new Vector3(-0.42f, 1.74f, -1.55f), new Vector3(0.0f, 1.66f, 0));
        camera.Current = true;
        for (int i = 0; i < 6; i++) await near.ToSignal(near.GetTree(), SceneTree.SignalName.ProcessFrame);
        await near.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var picture = ImageTexture.CreateFromImage(view.GetTexture().GetImage());
        view.QueueFree();
        return picture;
    }
}
