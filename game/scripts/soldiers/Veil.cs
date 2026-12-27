using System.Threading.Tasks;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>
/// A real soldier's shape for somebody who is known of and not in sight: one picture of him standing and one of him crouching, drawn once in a little
/// world of its own. A picture and not a figure, since a figure would have to face some way, and nobody knows which.
/// </summary>
internal static class Veil
{
    /// <summary>How much of the world a picture shows, in metres, with his boots this far above its lower edge.</summary>
    public const float Wide = 1.26f, Tall = 2.1f, Foot = 0.06f;

    private static Task<(Texture2D Standing, Texture2D Crouching)>? _made;

    public static Task<(Texture2D Standing, Texture2D Crouching)> Of(Node near, SoldierLook look) => _made ??= Draw(near.GetTree(), look);

    private static async Task<(Texture2D, Texture2D)> Draw(SceneTree tree, SoldierLook look)
    {
        await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        Task<Texture2D> standing = Draw(tree, look, SoldierStance.Standing), crouching = Draw(tree, look, SoldierStance.Crouched);
        return (await standing, await crouching);
    }

    private static async Task<Texture2D> Draw(SceneTree tree, SoldierLook look, SoldierStance stance)
    {
        const int high = 640;
        var view = new SubViewport
        {
            Size = new Vector2I(Mathf.RoundToInt(high * Wide / Tall), high), OwnWorld3D = true, TransparentBg = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            Msaa3D = Viewport.Msaa.Msaa4X,
        };
        tree.Root.AddChild(view);
        Soldier s = Soldier.Create(look);
        s.Instant = true;
        view.AddChild(s);
        s.SetMood(SoldierMood.Alert);
        s.PlaceAt(Vector3.Zero, 0);
        s.SetStance(stance);
        s.Instant = false;
        view.AddChild(new WorldEnvironment
        {
            Environment = new Environment
            {
                BackgroundMode = Environment.BGMode.Color, BackgroundColor = Colors.Black, AmbientLightSource = Environment.AmbientSource.Color, AmbientLightColor = Colors.White, AmbientLightEnergy = 0.6f,
            },
        });
        var lamp = new DirectionalLight3D { LightEnergy = 1.6f };
        view.AddChild(lamp);
        lamp.LookAtFromPosition(new Vector3(1.5f, 4f, -2f), Vector3.Zero);
        var camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = Tall };
        view.AddChild(camera);
        var middle = new Vector3(0, Tall / 2 - Foot, 0);
        camera.LookAtFromPosition(middle + new Vector3(-1.4f, 0.9f, -4f), middle);
        camera.Current = true;
        for (int i = 0; i < 12; i++) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        await tree.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Image image = view.GetTexture().GetImage();
        image.GenerateMipmaps();
        var picture = ImageTexture.CreateFromImage(image);
        view.QueueFree();
        return picture;
    }
}
