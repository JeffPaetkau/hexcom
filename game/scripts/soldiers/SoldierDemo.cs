using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Environment = Godot.Environment;

namespace Hexcom.Game.Soldiers;

/// <summary>
/// The soldiers alone on a dusk-lit floor, to look at and to take pictures of.
/// </summary>
/// <remarks>
/// <para>Live: 1 to 9 pick an action, C crouches, M changes the mood, H the way they are drawn, the right button orbits,
/// the wheel zooms, Escape quits. After <c>--</c>:</para>
/// <list type="bullet">
/// <item><c>--shot out.png</c> one picture; <c>--strip N</c> makes it a sheet of N moments, from <c>--at</c> to <c>--until</c>.</item>
/// <item><c>--roles leader,officer</c> who stands there (default all); <c>--action aim|fire|walk|...</c>; <c>--crouch</c>; <c>--mood alert</c>.</item>
/// <item><c>--view front|three|side|back|left|top|tactical</c>, <c>--away metres</c>, <c>--height m</c>, <c>--fov deg</c>, <c>--size 1920x1080</c>, <c>--tile 400x640</c>, <c>--cols n</c>.</item>
/// <item><c>--action lean</c> past the end of a wall, or over it: <c>--edge m --face m --high m --thick m</c>, and with <c>--then back|die|fire --when s</c> what follows.</item>
/// <item><c>--driven m/s</c> along a line of <c>--far m</c> as the battle does it, at <c>--speed</c> (2), crouched with <c>--low</c>.</item>
/// <item><c>--dolly PREFIX</c> the first man walks (<c>--driven</c>) or stands (<c>--stands</c>) while the lens goes <c>--from m --to m</c>: strips of every change of level, and how much the picture jumps there.</item>
/// <item><c>--noon [dull]</c> plain daylight on gravel instead of the stage's dusk; <c>--variant n</c> which man of his kind the first is.</item>
/// <item><c>--draw outline|ghost</c>, <c>--hover</c>, <c>--portraits</c> all the portraits on one sheet, <c>--bench N</c> frame times with N of them walking (<c>--near K</c>: K of them close, the others far off), <c>--level N</c> only that level of detail, and its number in the picture's name, <c>--slide</c> how far a planted boot moves.</item>
/// </list>
/// </remarks>
public partial class SoldierDemo : Node3D
{
    private static readonly SoldierRole[] Everyone = Enum.GetValues<SoldierRole>();
    private readonly Dictionary<string, string> _args = new();
    private readonly List<Soldier> _men = new();
    private Node _stage = null!;
    private SubViewport? _view;
    private Camera3D _camera = null!;
    private float _yaw = 200, _pitch = 12, _away = 9;
    private Vector3 _focus = new(0, 1, 0);

    public override void _Ready()
    {
        string[] args = OS.GetCmdlineUserArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--")) continue;
            bool value = i + 1 < args.Length && !args[i + 1].StartsWith("--");
            _args[args[i][2..]] = value ? args[i + 1] : "";
        }

        bool picture = Has("shot") || Has("bench") || Has("slide") || Has("lies") || Has("heights") || Has("falls") || Has("waiting") || Has("cost") || Has("pops") || Has("aimcheck") || Has("dolly");
        if (picture)
        {
            DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
            DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true);
            DisplayServer.WindowSetSize(new Vector2I(320, 180));
            Vector2I size = Pair("size", new Vector2I(1920, 1080));
            _view = new SubViewport { Size = size, OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Msaa3D = Viewport.Msaa.Msaa2X };
            if (Has("fsr")) { _view.Scaling3DMode = Viewport.Scaling3DModeEnum.Fsr; _view.Scaling3DScale = 0.67f; }
            AddChild(_view);
            _stage = _view;
        }
        else
        {
            _stage = this;
        }

        Set();
        if (Has("bench")) _ = Guard(Bench());
        else if (Has("slide")) _ = Guard(Slide());
        else if (Has("falls")) _ = Guard(Falls());
        else if (Has("heights")) _ = Guard(Heights());
        else if (Has("lies")) _ = Guard(Lies());
        else if (Has("waiting")) _ = Guard(Waits());
        else if (Has("cost")) _ = Guard(Cost());
        else if (Has("pops")) _ = Guard(Pops());
        else if (Has("dolly")) _ = Guard(Dolly());
        else if (Has("aimcheck")) _ = Guard(AimCheck());
        else if (Has("portraits")) _ = Guard(PortraitSheet());
        else
        {
            Line();
            if (Has("surfaces")) { Surfaces(); GetTree().Quit(); }
        else if (Has("wrists")) { Wrists(); GetTree().Quit(); }
        else if (Has("reloads")) { Reloads(_args["reloads"]); GetTree().Quit(); }
        else if (Has("turns")) { Turning((int)Number("turns", 200000)); GetTree().Quit(); }
            else if (picture) _ = Guard(Picture());
        }
    }

    private async Task Guard(Task work)
    {
        try { await work; }
        catch (Exception e) { GD.PrintErr(e.ToString()); }
        GetTree().Quit();
    }

    // ---- the floor and the light --------------------------------------------------------------------------------------

    private void Set()
    {
        if (Has("noon")) { Noon(); return; }
        bool day = Has("day");
        var sky = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.10f, 0.14f, 0.24f), SkyHorizonColor = new Color(0.52f, 0.40f, 0.36f),
            GroundHorizonColor = new Color(0.30f, 0.26f, 0.26f), GroundBottomColor = new Color(0.10f, 0.10f, 0.12f), SkyEnergyMultiplier = day ? 1.6f : 0.75f,
        };
        _stage.AddChild(new WorldEnvironment
        {
            Environment = new Environment
            {
                BackgroundMode = Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = sky }, AmbientLightSource = Environment.AmbientSource.Sky, AmbientLightEnergy = 1.0f,
                TonemapMode = Environment.ToneMapper.Agx, TonemapExposure = 1.15f, SsaoEnabled = true, SsaoIntensity = 1.6f, GlowEnabled = true, GlowIntensity = 0.5f, GlowBloom = 0.02f,
                GlowHdrThreshold = 1.1f,
            },
        });
        var sun = new DirectionalLight3D { LightColor = new Color(1.0f, 0.80f, 0.62f), LightEnergy = day ? 2.6f : 1.5f, ShadowEnabled = true, DirectionalShadowMaxDistance = 70 };
        _stage.AddChild(sun);
        sun.LookAtFromPosition(new Vector3(-14, 11, -10), Vector3.Zero);
        var fill = new DirectionalLight3D { LightColor = new Color(0.45f, 0.60f, 0.95f), LightEnergy = 0.45f };
        _stage.AddChild(fill);
        fill.LookAtFromPosition(new Vector3(10, 9, 14), Vector3.Zero);

        bool sand = Has("sand");
        Image grid = Image.CreateEmpty(512, 512, true, Image.Format.Rgb8);
        var noise = new FastNoiseLite { Frequency = 0.02f, FractalOctaves = 4 };
        for (int y = 0; y < 512; y++)
        {
            for (int x = 0; x < 512; x++)
            {
                // --sand: the raid's own yard, as bright and as orange
                float n = (sand ? 0.62f : 0.235f) + (sand ? 0.10f : 0.035f) * noise.GetNoise2D(x, y);
                bool joint = !sand && (x % 256 < 3 || y % 256 < 3);
                if (joint) n *= 0.6f;
                grid.SetPixel(x, y, sand ? new Color(n, n * 0.66f, n * 0.45f) : new Color(n, n * 0.98f, n * 0.94f));
            }
        }

        grid.GenerateMipmaps();
        var floor = new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(200, 200) },
            MaterialOverride = new StandardMaterial3D { AlbedoTexture = ImageTexture.CreateFromImage(grid), Uv1Scale = new Vector3(100, 100, 1), Roughness = 0.85f, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic },
        };
        _stage.AddChild(floor);
        _camera = new Camera3D { Fov = Number("fov", 40) };
        _stage.AddChild(_camera);
        _camera.Current = true;
    }

    /// <summary><c>--noon</c>: plain daylight on gravel, for telling whether a man looks like a man. <c>--noon dull</c> without the sun.</summary>
    private void Noon()
    {
        bool dull = _args["noon"] == "dull";
        var sky = new ProceduralSkyMaterial
        {
            SkyTopColor = dull ? new Color(0.62f, 0.65f, 0.68f) : new Color(0.32f, 0.44f, 0.60f), SkyHorizonColor = new Color(0.72f, 0.74f, 0.75f), GroundHorizonColor = new Color(0.50f, 0.48f, 0.44f),
            GroundBottomColor = new Color(0.30f, 0.28f, 0.25f), SkyEnergyMultiplier = 1.0f, SunAngleMax = 1,
        };
        _stage.AddChild(new WorldEnvironment
        {
            Environment = new Environment
            {
                BackgroundMode = Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = sky }, AmbientLightSource = Environment.AmbientSource.Sky, AmbientLightEnergy = dull ? 1.1f : 0.75f,
                TonemapMode = Environment.ToneMapper.Agx, TonemapExposure = dull ? 1.25f : 1.05f, SsaoEnabled = true, SsaoIntensity = 1.8f, SsaoRadius = 0.6f,
            },
        });
        if (!dull)
        {
            var sun = new DirectionalLight3D { LightColor = new Color(1.0f, 0.94f, 0.85f), LightEnergy = 2.2f, ShadowEnabled = true, DirectionalShadowMaxDistance = 40 };
            _stage.AddChild(sun);
            sun.LookAtFromPosition(new Vector3(-9, 12, -10), Vector3.Zero);
        }

        Image grit = Image.CreateEmpty(1024, 1024, true, Image.Format.Rgb8);
        FastNoiseLite wide = new() { Frequency = 0.006f, FractalOctaves = 5 }, fine = new() { Frequency = 0.12f, FractalOctaves = 3, Seed = 4 };
        for (int y = 0; y < 1024; y++)
        {
            for (int x = 0; x < 1024; x++)
            {
                float n = 0.44f + 0.10f * wide.GetNoise2D(x, y) + 0.22f * fine.GetNoise2D(x, y);
                grit.SetPixel(x, y, new Color(n, n * 0.945f, n * 0.86f));
            }
        }

        grit.GenerateMipmaps();
        _stage.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(300, 300) },
            MaterialOverride = new StandardMaterial3D { AlbedoTexture = ImageTexture.CreateFromImage(grit), Uv1Scale = new Vector3(75, 75, 1), Roughness = 0.97f, MetallicSpecular = 0.2f, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic },
        });
        _camera = new Camera3D { Fov = Number("fov", 40) };
        _stage.AddChild(_camera);
        _camera.Current = true;
    }

    private void Line()
    {
        SoldierRole[] who = Has("roles") ? _args["roles"].Split(',').Select(r => Enum.Parse<SoldierRole>(r, true)).ToArray() : Everyone;
        float gap = Number("gap", 1.3f);
        for (int i = 0; i < who.Length; i++)
        {
            Soldier s = Soldier.Create(new SoldierLook(who[i] <= SoldierRole.Marksman ? Faction.Squad : Faction.Enemy, who[i]) { Seed = i, StandIn = Has("standin"), Variant = (int)Number("variant", 0) + who[..i].Count(r => r == who[i]) });
            s.ByHand = Has("shot");
            _stage.AddChild(s);
            if (Has("core")) s.SetCarrying(true);
            if (Has("fade")) s.Fade(Number("fade", 0.5f), 0.01f);
            if (Has("hurt")) s.Wounded(Number("hurt", 1));
            if (Has("seat"))
            {
                // Its height, and which way it lies from him, degrees to the right.
                float[] seat = _args["seat"].Split(',').Select(float.Parse).ToArray();
                Vector3 to = Vector3.Forward.Rotated(Vector3.Up, -Mathf.DegToRad(seat[1]));
                s.SeatNear = (at, _) => new Seat(at + to * 0.45f + Vector3.Up * seat[0], -to);
                _stage.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new(1.0f, seat[0], 0.6f) }, Transform = new Transform3D(new Basis(Vector3.Up, -Mathf.DegToRad(seat[1])), new Vector3((i - (who.Length - 1) / 2f) * gap, seat[0] / 2, 0) + to * 0.75f), MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.35f, 0.36f, 0.38f), Roughness = 0.9f } });
            }
            if (Has("mood")) s.SetMood(Enum.Parse<SoldierMood>(_args["mood"], true));
            if (Has("crouch")) { s.Instant = true; _ = s.SetStance(SoldierStance.Crouched); s.Instant = false; }
            s.PlaceAt(new Vector3((i - (who.Length - 1) / 2f) * gap, 0, 0), 0);
            if (Has("hover")) s.SetHover(who[i] <= SoldierRole.Marksman ? Colors.White : new Color(1.0f, 0.35f, 0.25f));
            if (Has("draw")) s.SetHighlight(Enum.Parse<SoldierHighlight>(_args["draw"], true));
            if (Has("ways")) s.Stay(i % Ways.HowMany(Has("crouch")));
            _men.Add(s);
            s.Beside = () => _men.Where(m => m != s).OrderBy(m => m.GlobalPosition.DistanceTo(s.GlobalPosition)).Select(m => (Vector3?)m.GlobalPosition).FirstOrDefault();
            if (Has("level")) foreach (Node n in s.FindChildren("Figure", "MeshInstance3D", true, false)) Only((MeshInstance3D)n, (int)Number("level", 0));
        }
    }

    private static readonly string[] Names = { "aim", "fire", "reload", "throw", "walk", "radio", "signal", "look", "die", "use", "vault", "climb", "flinch", "turn", "crouch", "run", "die2", "die3", "forward", "down", "crouchwalk", "patrol", "stand" };

    // The wall he leans past: how far its end is to his right (minus: to his left), its face ahead of him and its height; under 1.36 he looks over it.
    private float Edge => Number("edge", 0.5f);
    private float WallFace => Number("face", 0.5f);
    private float WallHigh => Number("high", 2.4f);
    private float WallThick => Number("thick", 0.3f);
    private bool Over => WallHigh < 1.36f;

    // What he goes over: its height; --deep how thick, --open what is free above it.
    private float OverHigh => Number("overhigh", 0.95f);

    private Aabb Block(Vector3 at)
    {
        float wide = 3, side = Mathf.Sign(Edge);
        return new Aabb(at + new Vector3(Over ? -wide / 2 : side > 0 ? Edge - wide : Edge, 0, -WallFace - WallThick), new Vector3(wide, WallHigh, WallThick));
    }

    private void Lean(Soldier s)
    {
        Vector3 at = s.GlobalPosition;
        s.SetMood(SoldierMood.Combat);
        Vector3 eye = at + (Over ? Vector3.Up * (WallHigh + 0.05f) : new Vector3(Edge + 0.2f * Mathf.Sign(Edge), s.Stance == SoldierStance.Crouched ? 1.10f : 1.65f, -WallFace + 0.1f));
        Vector3 target = at + new Vector3(Number("aimat", 1.5f), 1.2f, -12);
        s.LeanAt(target, eye);
        Aabb wall = Block(at);
        _stage.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = wall.Size }, Position = wall.GetCenter(), MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.35f, 0.36f, 0.38f), Roughness = 0.9f } });
        _check = (float now) =>
        {
            Vector3 way = (target - eye).Normalized(), off = s.MuzzlePosition - eye;
            float side = (off - way * off.Dot(way)).Length();
            string inside = string.Join(" ", s.Outline().Where(o => wall.HasPoint(o.At)).GroupBy(o => o.Part).Select(g => $"{g.Key}:{g.Max(o => Mathf.Min(Mathf.Min(o.At.Z - wall.Position.Z, wall.End.Z - o.At.Z), Mathf.Min(Over ? 9 : Edge > 0 ? wall.End.X - o.At.X : o.At.X - wall.Position.X, wall.End.Y - o.At.Y))) * 100:0}cm"));
            return $"{now:0.00} s out {s.LeanedOut} eye off {(s.EyePosition - eye) * 100:0} cm, muzzle {side * 100:0} cm off the line and {off.Dot(way):0.00} m along; inside: {inside}";
        };
    }

    private Func<float, string>? _check;

    private void Play(Soldier s, string what)
    {
        Vector3 fore = -s.GlobalBasis.Z, right = s.GlobalBasis.X, at = s.GlobalPosition;
        List<Vector3> away(float m) => new() { at, at + fore * m };
        switch (what)
        {
            case "aim": s.SetMood(SoldierMood.Combat); s.AimAt(at + fore * 12 + right * 2.5f + Vector3.Up * 1.2f); break;
            case "aimup": s.SetMood(SoldierMood.Combat); s.AimAt(at + fore * 7 + Vector3.Up * 6f); break;
            case "aimdown": s.SetMood(SoldierMood.Combat); s.AimAt(at + fore * 5 + Vector3.Down * 2f); break;
            case "fire": s.SetMood(SoldierMood.Combat); s.AimAt(at + fore * 14 + Vector3.Up * 1.2f); s.Fire(); s.Fire(); s.LowerWeapon(); break;
            case "reload": s.Reload(); break;
            case "throw": s.Throw(at + fore * 12); break;
            case "walk": s.Walk(away(6)); break;
            case "corner": s.Walk(new[] { at, at + fore * 2, at + fore * 3 + right * 1.7f, at + fore * 2.5f + right * 4 }); break;
            case "patrol": s.Walk(away(4), SoldierPace.Patrol); break;
            case "run": s.Walk(away(9), SoldierPace.Run); break;
            case "crouchwalk": s.Walk(away(4), SoldierStance.Crouched); break;
            case "turn": s.Face(-fore + right * 0.05f); break;
            case "crouch": s.SetStance(s.Stance == SoldierStance.Standing ? SoldierStance.Crouched : SoldierStance.Standing); break;
            case "radio": s.Radio(); break;
            case "signal": s.Signal(); break;
            case "forward": s.Signal(SoldierSign.Forward); break;
            case "down": s.Signal(SoldierSign.GetDown); break;
            case "look": s.LookAround(); break;
            case "wary": s.SetMood(SoldierMood.Wary); break;
            case "alert": s.SetMood(SoldierMood.Alert); break;
            case "combat": s.SetMood(SoldierMood.Combat); break;
            case "use": s.Use(); break;
            case "vault": s.Vault(at + fore * 1.9f, OverHigh, Number("deep", 0.18f), Number("open", 9)); break;
            case "climb": s.Climb(at + fore * 0.9f + Vector3.Up * 3); break;
            case "climbdown": s.Climb(at + fore * 0.9f + Vector3.Down * 3); break;
            case "lean": Lean(s); break;
            case "leanhit": Lean(s); break;
            case "other": s.LeanAt(s.Ground0 + new Vector3(0, 1.2f, -12), s.Ground0 + new Vector3(-0.65f, s.Stance == SoldierStance.Crouched ? 1.10f : 1.65f, -WallFace + 0.1f)); break;
            case "flinch": s.Flinch(fore + right * 0.6f); break;
            case "shy": s.Shy(at + fore * 5 - right * 3, 0.9f); break;
            case "crack": s.Shy(at + fore * 20 + right * 6, 0.5f); break;
            case "die": s.Die(fore); break;
            case "die2": s.Die(-fore); break;
            case "die3": s.Die(right); break;
        }
    }

    private bool _changed;
    private float _driven;
    /// <summary>One level of detail of a man and no other, whatever the distance: 0 the finest. How many triangles it has is printed.</summary>
    private static void Only(MeshInstance3D him, int level)
    {
        var from = (ArrayMesh)him.Mesh;
        var made = new ArrayMesh();
        int all = 0;
        for (int s = 0; s < from.GetSurfaceCount(); s++)
        {
            Godot.Collections.Array arrays = from.SurfaceGetArrays(s);
            var index = level == 0 ? arrays[(int)Mesh.ArrayType.Index].AsInt32Array() : Hands.Lods(from, s, from.SurfaceGetArrayLen(s)).OrderBy(l => l.Key.AsSingle()).ElementAt(level - 1).Value.AsInt32Array();
            arrays[(int)Mesh.ArrayType.Index] = index;
            all += index.Length / 3;
            made.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, null, null, Hands.Threads(arrays));
        }

        Material?[] worn = Enumerable.Range(0, from.GetSurfaceCount()).Select(him.GetSurfaceOverrideMaterial).ToArray();
        him.Mesh = made;
        for (int s = 0; s < worn.Length; s++) him.SetSurfaceOverrideMaterial(s, worn[s]);
        GD.Print("level ", level, ": ", all, " triangles");
    }

    /// <summary>Where the picture goes; one level's has the level in its name.</summary>
    private string Out => Has("level") ? _args["shot"].Replace(".png", $"_level{(int)Number("level", 0)}.png") : _args["shot"];

    private Vector3[] _starts = Array.Empty<Vector3>();

    // ---- pictures ----------------------------------------------------------------------------------------------------

    private async Task Picture()
    {
        float at = Number("at", 0), until = Number("until", at + 1.5f);
        int n = Has("strip") ? (int)Number("strip", 8) : 1;
        foreach (Soldier s in _men) s.Advance(1f);
        for (int i = 0; i < Number("warm", 0) * 30; i++) foreach (Soldier s in _men) s.Advance(1 / 30f);
        Vector3 start = _men[_men.Count / 2].GlobalPosition;
        _starts = _men.Select(s => s.GlobalPosition).ToArray();
        if (Has("action")) foreach (Soldier s in _men) Play(s, _args["action"]);
        if (Has("prop")) Prop(_args["prop"]);
        float now = 0;
        void To(float t)
        {
            while (now < t - 1e-4f)
            {
                float step = Math.Min(1 / 60f, t - now);
                if (Has("driven"))
                {
                    // As the battle drives him: at a steady pace from the first moment, and stopped dead at the end.
                    float speed = Number("speed", 2), pace = Number("driven", 2), whole = Number("far", 6);
                    foreach (Soldier s in _men)
                    {
                        s.Speed = speed;
                        float next = Math.Min(_driven + pace * speed * step, whole);
                        Vector3 at = _starts[_men.IndexOf(s)] + Vector3.Forward * next;
                        s.Move(at, 0, next > _driven ? pace : 0, Has("low"));
                    }

                    _driven = Math.Min(_driven + pace * speed * step, whole);
                }

                foreach (Soldier s in _men) s.Advance(step);
                now += step;
                if (!_changed && Has("then") && now >= Number("when", 1f))
                {
                    _changed = true;
                    foreach (Soldier s in _men)
                        if (_args["then"] == "back") s.LowerWeapon();
                        else Play(s, _args["then"]);
                }
            }
        }

        Vector2I tile = Pair("tile", new Vector2I(400, 640)), size = _view!.Size;
        int cols = (int)Number("cols", Math.Min(n, 8));
        Image? sheet = n > 1 ? Image.CreateEmpty(tile.X * cols, tile.Y * ((n + cols - 1) / cols), false, Image.Format.Rgb8) : null;
        for (int i = 0; i < n; i++)
        {
            To(n == 1 ? at : Mathf.Lerp(at, until, i / (float)(n - 1)));
            if (_check is { } check) GD.Print("lean ", check(now));
            Vector3 middle = Vector3.Zero;
            foreach (Soldier s in _men) middle += s.GlobalPosition / _men.Count;
            Aim(Has("still") ? start : middle);
            for (int k = 0; k < (i == 0 ? 8 : 2); k++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Image picture = _view.GetTexture().GetImage();
            picture.Convert(Image.Format.Rgb8);
            if (sheet == null) { picture.SavePng(Out); break; }
            sheet.BlitRect(picture, new Rect2I((size.X - tile.X) / 2, (size.Y - tile.Y) / 2, tile.X, tile.Y), new Vector2I(i % cols * tile.X, i / cols * tile.Y));
        }

        sheet?.SavePng(Out);
        GD.Print("saved ", Out);
    }

    private void Prop(string what)
    {
        Vector3 size = what == "wall" ? new Vector3(4, OverHigh, Number("deep", 0.18f)) : new Vector3(0.5f, 3.4f, 0.04f), at = what == "wall" ? new Vector3(0, OverHigh / 2, -0.95f) : new Vector3(0, 1.7f, -0.40f);
        _stage.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, Position = at, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.35f, 0.36f, 0.38f), Roughness = 0.9f } });
    }

    private void Aim(Vector3 at)
    {
        string view = Has("view") ? _args["view"] : "front";
        float away = Number("away", view == "tactical" ? 30 : 8), height = Number("height", view == "tactical" ? 0.9f : 0.95f);
        (float bearing, float up) = view switch
        {
            "front" => (0f, 4f), "three" => (32f, 10f), "left" => (-90f, 4f), "side" => (90f, 4f), "back" => (180f, 6f), "backthree" => (215f, 14f), "top" => (0f, 80f), "tactical" => (28f, 48f), _ => (0f, 4f),
        };
        bearing = Number("bearing", bearing); up = Number("up", up);
        Vector3 from = new Basis(Vector3.Up, -Mathf.DegToRad(bearing)) * new Basis(Vector3.Right, Mathf.DegToRad(up)) * Vector3.Forward;
        Vector3 focus = at + Vector3.Up * height + Vector3.Right * Number("aside", 0);
        _camera.LookAtFromPosition(focus + from * away, focus);
    }

    private async Task PortraitSheet()
    {
        int size = (int)Number("portrait", 256);
        Image sheet = Image.CreateEmpty(size * 9, size * 2, false, Image.Format.Rgb8);
        sheet.Fill(new Color(0.10f, 0.13f, 0.16f));
        SoldierRole[] all = Everyone.Append(SoldierRole.Trooper).Append(SoldierRole.Trooper).ToArray();
        for (int i = 0; i < all.Length; i++)
        {
            SoldierRole r = all[i];
            Texture2D t = await Soldier.Portrait(this, new SoldierLook(r <= SoldierRole.Marksman ? Faction.Squad : Faction.Enemy, r) { StandIn = Has("standin"), Variant = i < Everyone.Length ? 0 : i - Everyone.Length + 1 }, size);
            Image p = t.GetImage();
            var under = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
            under.Fill(new Color(0.10f, 0.13f, 0.16f));
            p.Convert(Image.Format.Rgba8);
            under.BlendRect(p, new Rect2I(0, 0, size, size), Vector2I.Zero);
            under.Convert(Image.Format.Rgb8);
            sheet.BlitRect(under, new Rect2I(0, 0, size, size), new Vector2I((i < 4 ? i : i - 4) * size, (i < 4 ? 0 : 1) * size));
        }

        sheet.SavePng(Out);
        GD.Print("saved ", Out);
    }

    // ---- measurements ------------------------------------------------------------------------------------------------

    /// <summary>Frame times with a crowd walking under the tactical camera.</summary>
    private async Task Bench()
    {
        int n = (int)Number("bench", 16);
        for (int i = 0; i < n; i++)
        {
            SoldierRole r = Everyone[i % Everyone.Length];
            Soldier s = Soldier.Create(new SoldierLook(r <= SoldierRole.Marksman ? Faction.Squad : Faction.Enemy, r) { Seed = i });
            _stage.AddChild(s);
            s.PlaceAt(new Vector3((i % 4 - 1.5f) * 2.2f, 0, (i / 4 - 1.5f) * 2.2f), 90 * (i % 4));
            _men.Add(s);
        }

        Aim(Vector3.Zero);
        if (Has("near"))
        {
            // --near 5: as in the raid, so many of them six to eight metres from the lens and the others at twenty-five
            Vector3 eye = _camera.GlobalPosition with { Y = 0 }, ahead = -eye.Normalized(), across = ahead.Cross(Vector3.Up);
            int near = (int)Number("near", 5);
            for (int i = 0; i < n; i++)
                _men[i].PlaceAt(eye + (i < near ? ahead * (6 + i % 3) + across * (i - (near - 1) / 2f) * 1.1f : ahead * 25 + across * (i - near - (n - near - 1) / 2f) * 1.6f), 90 * (i % 4));
        }

        Engine.MaxFps = 0;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        RenderingServer.ViewportSetMeasureRenderTime(_view!.GetViewportRid(), true);
        async Task<string> measure()
        {
            for (int k = 0; k < 60; k++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var gpu = new List<double>(); var frame = new List<double>();
            double cpu = 0;
            ulong last = Time.GetTicksUsec();
            for (int k = 0; k < 240; k++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                ulong t = Time.GetTicksUsec();
                frame.Add((t - last) / 1000.0); last = t;
                gpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(_view.GetViewportRid()));
                cpu += Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000 / 240;
            }

            gpu.Sort(); frame.Sort();
            return $"gpu {gpu[120]:0.00} ms, frame {frame[120]:0.00} ms, 1% worst {frame[237]:0.00} ms, scripts {cpu:0.00} ms, " +
                   $"{RenderingServer.ViewportGetRenderInfo(_view.GetViewportRid(), RenderingServer.ViewportRenderInfoType.Visible, RenderingServer.ViewportRenderInfo.DrawCallsInFrame)} draws, " +
                   $"{RenderingServer.ViewportGetRenderInfo(_view.GetViewportRid(), RenderingServer.ViewportRenderInfoType.Visible, RenderingServer.ViewportRenderInfo.PrimitivesInFrame)} triangles";
        }

        foreach (Soldier s in _men) _ = Pace(s);
        GD.Print($"{n} walking: ", await measure());
        foreach (Soldier s in _men) s.Visible = false;
        GD.Print("nobody: ", await measure());
    }

    private static async Task Pace(Soldier s)
    {
        for (int i = 0; i < 40; i++)
        {
            Vector3 at = s.GlobalPosition;
            await s.Walk(new[] { at, at - s.GlobalBasis.Z * 3 });
            await s.Face(s.GlobalBasis.Z);
        }
    }

    /// <summary>The furthest any boot moves while it is meant to be on the ground, as the skeleton really stands.</summary>
    private Task Slide()
    {
        foreach (string what in new[] { "walk", "patrol", "run", "crouchwalk", "corner", "turn", "crouch", "aim", "fire", "throw", "reload", "flinch", "shy", "watch", "watchlow", "driven1x", "driven2x", "driven3x", "driven8x" })
        {
            Soldier s = Soldier.Create(SoldierLook.Squad(SoldierRole.Leader));
            s.ByHand = true;
            _stage.AddChild(s);
            s.PlaceAt(Vector3.Zero, 0);
            bool driven = what.StartsWith("driven");
            float fast = driven ? what[6] - '0' : 1;
            if (!driven) Play(s, what);
            else s.Speed = fast;
            if (what == "watchlow") _ = s.SetStance(SoldierStance.Crouched);
            if (what.StartsWith("watch")) s.Beside = () => new Vector3(-2, 0, -1);
            int frames = what.StartsWith("watch") ? 14400 : 260;
            float worst = 0, hands = 0, most = 0, gone = 0;
            var slid = new List<float>(); var from = new Vector3?[2]; var far = new float[2];
            string when = "", held = "";
            for (int i = 0; i < frames; i++)
            {
                if (driven)
                {
                    float next = Math.Min(gone + 2f * fast / 60, 7);
                    s.Move(new Vector3(0, 0, -next), 0, next > gone ? 2 : 0, false);
                    gone = next;
                }

                s.Advance(1 / 60f);
                (float foot, float hand, float bend) = s.Errors();
                if (foot > worst) { worst = foot; when = $"{i / 60f:0.00}"; }
                for (int side = 0; side < 2; side++)
                {
                    Vector3? sole = s.Sole(side);
                    if (sole is { } at && from[side] is { } was) far[side] = Math.Max(far[side], new Vector2(at.X - was.X, at.Z - was.Z).Length());
                    else if (sole is { } set) { from[side] = set; far[side] = 0; }
                    if (sole == null || i == frames - 1) { if (from[side] != null) slid.Add(far[side] * 1000); from[side] = null; }
                }

                if (hand > hands) held = $"{i / 60f:0.00}"; hands = Math.Max(hands, hand); most = Math.Max(most, bend);
            }

            GD.Print($"{what,-11} boot off its mark by at most {worst * 100:0.0} cm (at {when} s); a hand off the weapon by at most {hands * 100:0.0} cm (at {held} s); ankle bent at most {most:0} degrees; {slid.Count} contacts slide {slid.DefaultIfEmpty().Average():0.0} mm on the mean, {slid.DefaultIfEmpty().Max():0.0} at most");
            s.QueueFree();
        }

        return Task.CompletedTask;
    }

    /// <summary>How high his eyes and his weapon are in each way of standing and of being down, waiting and with his sights on somebody.</summary>
    private Task Heights()
    {
        foreach (bool low in new[] { false, true })
            for (int way = 0; way < Ways.HowMany(low); way++)
            {
                Soldier s = Soldier.Create(new SoldierLook(Faction.Squad, SoldierRole.Scout));
                s.ByHand = true; _stage.AddChild(s); s.SetMood(Has("mood") ? Enum.Parse<SoldierMood>(_args["mood"], true) : SoldierMood.Alert); s.PlaceAt(Vector3.Zero, 0);
                if (low) { s.Instant = true; _ = s.SetStance(SoldierStance.Crouched); s.Instant = false; }
                s.Stay(way);
                (float Eye, float Gun, float Foot, float Hand) Mean()
                {
                    float eye = 0, gun = 0, foot = 0, hand = 0;
                    for (int f = 0; f < 1500; f++)
                    {
                        s.Advance(1 / 60f);
                        hand = Math.Max(hand, s.Errors().Hand);
                        if (f < 1380) continue;
                        eye += s.EyePosition.Y / 120; gun += s.MuzzlePosition.Y / 120; foot = Math.Max(foot, s.Errors().Foot); hand = Math.Max(hand, s.Errors().Hand);
                    }

                    return (eye, gun, foot, hand);
                }

                var waits = Mean();
                s.AimAt(new Vector3(0, low ? 1.06f : 1.5f, -20));
                var aims = Mean();
                GD.Print($"{(low ? "down" : "up  ")} {way}: eyes {waits.Eye:0.00}, muzzle {waits.Gun:0.00}; aiming eyes {aims.Eye:0.00}, muzzle {aims.Gun:0.00}; a boot off by {100 * Math.Max(waits.Foot, aims.Foot):0.0} cm, a hand by {100 * Math.Max(waits.Hand, aims.Hand):0.0}");
                s.QueueFree();
            }

        return Task.CompletedTask;
    }

    /// <summary>Sixty falls: nothing of him under the ground when he lies, and how long after he is down the last of him moves.</summary>
    private Task Lies()
    {
        foreach (string what in new[] { "die", "die2", "die3" })
        {
            var low = new Dictionary<string, float>(); var last = new List<float>(); var lying = new List<Vector3[]>();
            for (int man = 0; man < 20; man++)
            {
                Soldier s = Soldier.Create(new SoldierLook(Faction.Squad, (SoldierRole)(man % 3)) { Seed = man });
                s.ByHand = true; _stage.AddChild(s); s.PlaceAt(Vector3.Zero, 0);
                for (int f = 0; f < 30; f++) s.Advance(1 / 60f);
                Play(s, what);
                Dictionary<string, Vector3>? was = null; float moved = 0;
                for (int f = 0; f < 200; f++)
                {
                    s.Advance(1 / 60f);
                    var now = s.Outline().GroupBy(o => o.Part).ToDictionary(o => o.Key, o => o.Last().At);
                    if (was != null && now.Any(o => o.Value.DistanceTo(was[o.Key]) > 0.0005f)) moved = (f + 1) / 60f;
                    was = now;
                    if (f > 70) foreach ((string part, Vector3 at) in now) low[part] = Math.Min(low.GetValueOrDefault(part, 9), at.Y);
                }

                last.Add(moved); lying.Add(was!.Where(o => o.Key is not ("Weapon" or "Eye")).Select(o => o.Value).ToArray());
                s.QueueFree();
            }

            var apart = new List<float>();
            for (int a = 0; a < lying.Count; a++) for (int b = 0; b < a; b++) apart.Add(lying[a].Zip(lying[b], (x, y) => x.DistanceTo(y)).Average() * 100);
            GD.Print($"LIES {what}: last movement {last.Min():0.00} to {last.Max():0.00} s; two men's joints apart {apart.Min():0} to {apart.Max():0} cm, {apart.Average():0} on the mean; lowest in cm " + string.Join(", ", low.OrderBy(o => o.Value).Take(9).Select(o => $"{o.Key} {o.Value * 100:0.0}")));
        }

        return Task.CompletedTask;
    }

    /// <summary>Six men left alone for five minutes: how long any of them stands as if frozen, and whether two of them ever do the same.</summary>
    private Task Waits()
    {
        const int Men = 6, Seconds = 300, Rate = 20;
        foreach (bool low in new[] { false, true })
        {
            var men = Enumerable.Range(0, Men).Select(i => { Soldier s = Soldier.Create(new SoldierLook(Faction.Squad, (SoldierRole)(i % 3)) { Seed = i }); s.ByHand = true; _stage.AddChild(s); s.PlaceAt(new Vector3(i * 2, 0, 0), 0); s.SetMood(SoldierMood.Alert); if (low) _ = s.SetStance(SoldierStance.Crouched); return s; }).ToArray();
            foreach (Soldier s in men) s.Beside = () => s.GlobalPosition + Vector3.Left * 2;
            for (int f = 0; f < 120; f++) foreach (Soldier s in men) s.Advance(1 / 60f);
            var gaze = new float[Men][]; var still = new float[Men]; var longest = new float[Men]; var been = new Dictionary<string, Vector3>[Men]; var wide = new Dictionary<string, (Vector3 Low, Vector3 High)>();
            for (int i = 0; i < Men; i++) gaze[i] = new float[Seconds * Rate];
            for (int f = 0; f < Seconds * Rate; f++)
                for (int i = 0; i < Men; i++)
                {
                    for (int k = 0; k < 60 / Rate; k++) men[i].Advance(1 / 60f);
                    var now = men[i].Outline().GroupBy(o => o.Part).ToDictionary(o => o.Key, o => o.Last().At - men[i].GlobalPosition);
                    gaze[i][f] = Mathf.RadToDeg(Mathf.Atan2(-(now["Eye"].X - now["Head"].X), -(now["Eye"].Z - now["Head"].Z)));
                    // Still is within two millimetres of where he was, all of him.
                    if (been[i] is not { } was || now.Any(o => o.Value.DistanceTo(was[o.Key]) > 0.002f)) { been[i] = now; still[i] = 0; }
                    else longest[i] = Math.Max(longest[i], still[i] += 1f / Rate);
                    foreach ((string part, Vector3 at) in now) wide[part] = wide.TryGetValue(part, out var w) ? (w.Low.Min(at), w.High.Max(at)) : (at, at);
                }

            double most = 0;
            for (int a = 0; a < Men; a++)
                for (int b = 0; b < a; b++)
                {
                    double ma = gaze[a].Average(), mb = gaze[b].Average();
                    most = Math.Max(most, Math.Abs(gaze[a].Zip(gaze[b], (x, y) => (x - ma) * (y - mb)).Sum() / Math.Sqrt(gaze[a].Sum(x => (x - ma) * (x - ma)) * gaze[b].Sum(y => (y - mb) * (y - mb)))));
                }

            GD.Print($"{(low ? "kneeling" : "standing")}: five minutes, longest without 2 mm of movement {longest.Max():0.00} s; two men alike at most {most:0.00}; they look " + string.Join(", ", gaze.Select(g => $"{g.Min():0}..{g.Average():0}..{g.Max():0}")) + " degrees left; reach in cm " + string.Join(", ", wide.Select(w => $"{w.Key} {(w.Value.High - w.Value.Low).Length() * 100:0}")));
            foreach (Soldier s in men) s.QueueFree();
        }

        return Task.CompletedTask;
    }

    /// <summary>Microseconds a man takes a frame, standing and driven at double speed, and the furthest a joint of his goes from one frame to the next beyond what he travels.</summary>
    private Task Cost()
    {
        const int Men = 12, Frames = 900;
        foreach (string what in new[] { "standing", "driven", "crouched" })
        {
            var men = Enumerable.Range(0, Men).Select(i => { Soldier s = Soldier.Create(new SoldierLook(Faction.Squad, Has("others") ? SoldierRole.Scout : SoldierRole.Leader) { Seed = i }); s.ByHand = true; _stage.AddChild(s); s.PlaceAt(new Vector3(i * 2, 0, 0), 0); s.Speed = 2; return s; }).ToArray();
            var watch = new System.Diagnostics.Stopwatch();
            var last = new Dictionary<string, Vector3>[Men];
            float jump = 0; string where = "";
            long rubbish = GC.GetAllocatedBytesForCurrentThread();
            for (int f = 0; f < Frames; f++)
            {
                float pace = what == "driven" ? 2 : 1.25f, gone = Math.Min(pace * 2 * (f % 300) / 60f, pace * 2 * 220 / 60f) + pace * 2 * 220 / 60f * (f / 300);
                watch.Start();
                for (int i = 0; i < Men; i++)
                {
                    if (what != "standing") men[i].Move(new Vector3(i * 2, 0, -gone), 0, f % 300 < 220 ? pace : 0, what == "crouched");
                    men[i].Advance(1 / 60f);
                }

                watch.Stop();
                if (f == 60) { watch.Reset(); rubbish = GC.GetAllocatedBytesForCurrentThread(); }
                if (!Has("jumps")) continue;
                for (int i = 0; i < Men; i++)
                {
                    var now = men[i].Outline().GroupBy(o => o.Part).ToDictionary(o => o.Key, o => o.Last().At - men[i].GlobalPosition);
                    if (last[i] is { } was && f > 60)
                        foreach ((string part, Vector3 at) in now)
                            if ((at - was[part]).Length() is var d && d > jump) { jump = d; where = $"{part} of {i} at {f}"; }
                    last[i] = now;
                }
            }

            GD.Print($"{what,-9} {watch.Elapsed.TotalMicroseconds / Men / (Frames - 61):0} us a man a frame, {(GC.GetAllocatedBytesForCurrentThread() - rubbish) / Men / (Frames - 61)} bytes; furthest jump {jump * 100:0.0} cm {where}");
            foreach (Soldier s in men) s.QueueFree();
        }

        return Task.CompletedTask;
    }

    /// <summary>Where a joint of his changes its speed most from one frame to the next, sixty frames a second, for everything he does: that is what is seen as a jerk or a pop from close by.</summary>
    private Task Pops()
    {
        const int Men = 5;
        foreach (string all in new[] { "stand", "aim", "aim+lower", "aim+crouch", "crouch", "crouch+crouch", "crouch+aim", "lean", "other", "lean+lower", "crouch+lean", "reload", "throw", "radio", "use", "signal", "vault", "flinch", "shy", "crouch+shy", "aim+shy", "die", "die2", "die3", "driven", "driven+aim", "wary+alert", "alert+aim" })
        {
            string[] what = all.Split('+');
            var men = Enumerable.Range(0, Men).Select(i =>
            {
                Soldier s = Soldier.Create(new SoldierLook(i < 3 ? Faction.Squad : Faction.Enemy, i < 3 ? (SoldierRole)i : SoldierRole.Trooper) { Seed = i });
                s.ByHand = true; _stage.AddChild(s); s.PlaceAt(new Vector3(i * 4, 0, 0), 0); s.SetMood(what[0] == "wary" ? SoldierMood.Relaxed : SoldierMood.Alert);
                return s;
            }).ToArray();
            var worst = new List<(float Much, string Where)>();
            var was = new Dictionary<string, Vector3>[Men]; var went = new Dictionary<string, Vector3>[Men];
            float gone = 0;
            for (int f = 0; f < 420; f++)
            {
                foreach (int k in Enumerable.Range(0, what.Length))
                    if (f == 60 + k * 100)
                        foreach (Soldier s in men)
                            if (what[k] == "lower") s.LowerWeapon();
                            else if (what[k] is not ("driven" or "stand")) Play(s, what[k]);
                bool drives = what[0] == "driven" && f is >= 60 and < 160;
                if (drives) gone += 3.2f / 60;
                for (int i = 0; i < Men; i++)
                {
                    if (what[0] == "driven" && f is >= 60 and <= 160) men[i].Move(new Vector3(i * 4, 0, -gone), 0, drives ? 3.2f : 0, false);
                    men[i].Advance(1 / 60f);
                    var now = men[i].Outline().GroupBy(o => o.Part).ToDictionary(o => o.Key, o => o.Last().At);
                    if (was[i] is { } before)
                    {
                        var goes = now.ToDictionary(o => o.Key, o => o.Value - before[o.Key]);
                        if (went[i] is { } old && f > 40)
                            foreach ((string part, Vector3 v) in goes) worst.Add(((v - old[part]).Length() * 100, $"{part} of {i} at {(f - 60) / 60f:0.00}s"));
                        went[i] = goes;
                    }

                    was[i] = now;
                }
            }

            GD.Print($"POP {all,-14} " + string.Join("; ", worst.OrderByDescending(w => w.Much).DistinctBy(w => w.Where[^6..]).Take(5).Select(w => $"{w.Much:0.0} cm {w.Where}")));
            foreach (Soldier s in men) s.QueueFree();
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// <c>--dolly PREFIX</c>: one man (<c>--roles</c>, <c>--variant</c>) from near to far and back at 60 frames a second, drawn as the raid draws him at 4K.
    /// He walks and the lens stands, or with <c>--stands</c> the other way about. Where the number of triangles steps he changes level: how much the picture jumps
    /// there against the frames about it is printed, and a strip of nine frames saved.
    /// </summary>
    private async Task Dolly()
    {
        (_view!.UseTaa, _view.Msaa3D) = (true, Viewport.Msaa.Disabled);
        (_view.Scaling3DMode, _view.Scaling3DScale) = (Viewport.Scaling3DModeEnum.Fsr, 0.55f);
        _args["roles"] = _args.GetValueOrDefault("roles", "leader");
        Line();
        Soldier s = _men[0];
        s.ByHand = true;
        s.Advance(1);
        float near = Number("from", 5), far = Number("to", 40), pace = Number("driven", 3.2f), slope = Mathf.DegToRad(Number("up", 25));
        int half = (int)((far - near) / pace * 60), about = Has("stands") ? 0 : 60;
        var frames = new List<(Image Crop, byte[] Small, long Triangles, float Away)>();
        const int W = 200, H = 300;
        for (int i = -20; i < half * 2 + about; i++)
        {
            // He stops at the far end and turns about in a second, as he would.
            float gone = Mathf.Max(0, i < half ? i : i < half + about ? half : 2 * half + about - i) * pace / 60, turned = Mathf.Clamp((i - half) / Mathf.Max(1f, about), 0, 1);
            bool goes = i >= 0 && (i < half || i >= half + about);
            Vector3 feet = Has("stands") ? Vector3.Zero : Vector3.Forward * gone, lens = Has("stands") ? Vector3.Back * gone : Vector3.Zero;
            if (!Has("stands")) s.Move(feet, turned * Number("about", 180), goes ? pace : 0, false);
            s.Advance(1 / 60f);
            Vector3 eye = lens + new Vector3(0, near * Mathf.Sin(slope) + 1, near * Mathf.Cos(slope)), at = feet + Vector3.Up * 0.95f;
            _camera.LookAtFromPosition(eye, at);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (i < 0) continue;
            Image whole = _view.GetTexture().GetImage();
            float away = eye.DistanceTo(at);
            int tall = (int)(2.3f / (2 * away * Mathf.Tan(Mathf.DegToRad(_camera.Fov / 2))) * _view.Size.Y), wide = tall * W / H;
            Image crop = whole.GetRegion(new Rect2I((_view.Size.X - wide) / 2, (_view.Size.Y - tall) / 2, wide, tall));
            crop.Convert(Image.Format.Rgb8);
            crop.Resize(W, H, Image.Interpolation.Lanczos);
            var small = (Image)crop.Duplicate();
            small.Resize(W / 2, H / 2, Image.Interpolation.Bilinear);
            frames.Add((crop, small.GetData(), _view.GetRenderInfo(Viewport.RenderInfoType.Visible, Viewport.RenderInfo.PrimitivesInFrame), away));
        }

        float Jump(int f)
        {
            byte[] a = frames[f - 1].Small, b = frames[f].Small;
            long sum = 0;
            for (int k = 0; k < a.Length; k++) sum += Math.Abs(a[k] - b[k]);
            return (float)sum / a.Length;
        }

        float[] jumps = Enumerable.Range(0, frames.Count).Select(f => f == 0 ? 0 : Jump(f)).ToArray();
        int nth = 0;
        for (int f = 6; f < frames.Count - 6; f++)
        {
            long was = frames[f - 1].Triangles, now = frames[f].Triangles;
            if (Math.Abs(now - was) < was / 8) continue;
            float usual = jumps[Math.Max(1, f - 20)..Math.Min(jumps.Length, f + 20)].OrderBy(j => j).ElementAt(18), most = Enumerable.Range(f - 1, 4).Max(k => jumps[k]);
            GD.Print($"level at {frames[f].Away:0.0} m {(f < half ? "going" : "coming")}: {was} > {now} triangles; the picture jumps by {most:0.00}, usually {usual:0.00}");
            Image strip = Image.CreateEmpty(W * 9, H, false, Image.Format.Rgb8);
            for (int k = 0; k < 9; k++) strip.BlitRect(frames[f - 4 + k].Crop, new Rect2I(0, 0, W, H), new Vector2I(k * W, 0));
            strip.SavePng($"{_args["dolly"]}-{nth++}-{frames[f].Away:0}m.png");
        }

        foreach (var (crop, _, _, _) in frames) crop.Dispose();
        GD.Print($"dolly: {frames.Count} frames, {nth} changes, triangles {frames.Min(f => f.Triangles)} to {frames.Max(f => f.Triangles)}; the most any frame jumps {jumps.Max():0.00} at {frames[Array.IndexOf(jumps, jumps.Max())].Away:0.0} m");
    }

    /// <summary>On the skin as it is drawn: eye to the line of sight, butt to the shoulder, cheek to the stock, for every outfit and way of aiming.</summary>
    private Task AimCheck()
    {
        var looks = new List<SoldierLook> { new(Faction.Squad, SoldierRole.Leader), new(Faction.Enemy, SoldierRole.Officer) };
        for (int i = 0; i < 5; i++) looks.Add(new SoldierLook(Faction.Squad, SoldierRole.Leader) { StandIn = true, Variant = i });
        for (int i = 0; i < 6; i++) looks.Add(new SoldierLook(Faction.Enemy, SoldierRole.Sentry) { Variant = i });
        for (int i = 0; i < 3; i++) looks.Add(new SoldierLook(Faction.Enemy, SoldierRole.Trooper) { Variant = i });
        foreach (SoldierLook look in Has("few") ? new[] { looks[0], looks[2], looks[7], looks[^1] } : looks.ToArray())
            foreach (string how in new[] { "level", "up", "down", "crouched", "crouched up", "lean", "crouched lean", "low ready", "wary ready", "crouched ready" })
            {
                Soldier s = Soldier.Create(look);
                s.ByHand = true; _stage.AddChild(s); s.PlaceAt(Vector3.Zero, 0);
                if (how.StartsWith("crouched")) _ = s.SetStance(SoldierStance.Crouched);
                for (int i = 0; i < 60; i++) s.Advance(1 / 60f);
                if (how.EndsWith("ready")) s.SetMood(how == "wary ready" ? SoldierMood.Wary : SoldierMood.Combat);
                else if (how.EndsWith("lean")) Lean(s);
                else Play(s, how.EndsWith("up") ? "aimup" : how == "down" ? "aimdown" : "aim");
                for (int i = 0; i < 240; i++) s.Advance(1 / 60f);
                GD.Print($"AIM {look.Outfit,-8} {how,-13} {s.HowHeAims()}");
                s.QueueFree();
            }

        return Task.CompletedTask;
    }

    // ---- live --------------------------------------------------------------------------------------------------------

    public override void _Process(double delta)
    {
        if (_view != null) return;
        Vector3 from = new Basis(Vector3.Up, Mathf.DegToRad(_yaw)) * new Basis(Vector3.Right, -Mathf.DegToRad(_pitch)) * Vector3.Back;
        _camera.LookAtFromPosition(_focus + from * _away, _focus);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        switch (e)
        {
            case InputEventMouseMotion m when m.ButtonMask.HasFlag(MouseButtonMask.Right):
                _yaw -= m.Relative.X * 0.3f; _pitch = Mathf.Clamp(_pitch + m.Relative.Y * 0.3f, -5, 85);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp }: _away *= 0.9f; break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown }: _away *= 1.1f; break;
            case InputEventKey { Pressed: true, Echo: false } k:
                int n = (int)(k.Keycode - Key.Key1) + (k.ShiftPressed ? 9 : 0);
                if (k.Keycode == Key.Escape) GetTree().Quit();
                else if (k.Keycode is >= Key.Key1 and <= Key.Key9 && n < Names.Length) foreach (Soldier s in _men) Play(s, Names[n]);
                else if (k.Keycode == Key.C) foreach (Soldier s in _men) Play(s, "crouch");
                else if (k.Keycode == Key.R) foreach (Soldier s in _men) s.Revive();
                else if (k.Keycode == Key.M) foreach (Soldier s in _men) s.SetMood((SoldierMood)(((int)s.Mood + 1) % 4));
                else if (k.Keycode == Key.H) foreach (Soldier s in _men) s.SetHighlight((SoldierHighlight)(((int)s.Shown + 1) % 3), 0.3f);
                break;
        }
    }

    private bool Has(string name) => _args.ContainsKey(name);

    private float Number(string name, float otherwise) => Has(name) ? float.Parse(_args[name], CultureInfo.InvariantCulture) : otherwise;

    private Vector2I Pair(string name, Vector2I otherwise)
    {
        if (!Has(name)) return otherwise;
        string[] p = _args[name].Split('x');
        return new Vector2I(int.Parse(p[0]), int.Parse(p[1]));
    }
}
