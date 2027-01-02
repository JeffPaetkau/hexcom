using System;
using Godot;
using Hexcom.Rules.Battles;
using Side = Hexcom.Rules.Side;

namespace Hexcom.Game.Play;

/// <summary>How plainly somebody is drawn.</summary>
public enum Showing
{
    Hidden,

    /// <summary>The active soldier sees him.</summary>
    Solid,

    /// <summary>Only a squadmate does.</summary>
    Outline,
}

/// <summary>Something done once with the whole body or the hands.</summary>
public enum Deed { Throw, Reload, Cool, Use, Call }

/// <summary>Something in the way that is climbed and not walked.</summary>
/// <param name="Height">Of its top above his feet; null for a ladder.</param>
/// <param name="Middle">How far along the way the middle of it is, 0 to 1.</param>
/// <param name="Thick">How much of the way it takes up, metres.</param>
/// <param name="Clear">The height that is open above its top: a window has a lintel.</param>
/// <param name="Square">Straight across it.</param>
/// <param name="Slide">How far to his right he goes over it, to have enough of it on both sides.</param>
/// <param name="Climbs">There is not enough of it to lie down on.</param>
public sealed record Crossing(Vector3 From, Vector3 To, float? Height, float Middle = 0.5f, float Thick = 0.3f, float Clear = 9f, Vector3? Square = null, float Slide = 0f, bool Climbs = false);

/// <summary>What the playback asks of a soldier's body. One implementation wraps the soldiers' own figures; the other is a peg for the time before them.</summary>
public interface IFigure
{
    Node3D Node { get; }

    /// <summary>Multiplier on everything that takes time.</summary>
    float Speed { set; }

    /// <summary>Every frame: where the feet are, which way he faces and how fast he goes over the ground on screen, 0 for standing.</summary>
    void Drive(Vector3 feet, float bearing, float metresPerSecond, bool crouched, double delta);

    /// <summary>Before <see cref="Drive"/>: the way he will face when he has done turning. Going another way than that he steps back or aside.</summary>
    void WillFace(float bearing) { }

    /// <summary>Whether he was told to run or to walk, whatever speed it is played at; null: not known, and it goes by the speed.</summary>
    void Runs(bool? run) { }

    /// <summary>Where he will come to a stand, if that is known; null: he goes on.</summary>
    void WillStop(Vector3? at) { }

    /// <summary>He is walked by hand: what drives him gathers way and brakes already, and he is not to come behind it a second time.</summary>
    void Led(bool on) { }

    /// <summary>Every frame of getting over something low or along a ladder, on top of <see cref="Drive"/>: how far he has got, 0 to 1.</summary>
    void Cross(Crossing crossing, float share);

    /// <summary>Weapon up and on a place, or down again.</summary>
    /// <param name="eye">Where his eye goes for it, if he has to lean out past something or over it; null from where he stands.</param>
    /// <param name="upright">He only looks: before him is no room for the weapon, and he keeps it up against him.</param>
    void Aim(Vector3? at, Vector3? eye = null, bool upright = false);

    /// <summary>
    /// The cover he makes use of where he stands, or where he is going to: told on his last step, with <see cref="WillStop"/>, he brakes straight into it.
    /// Told another side, he changes over by himself; null, he stands as anywhere. It may be said every frame. While he is on his way it only waits.
    /// </summary>
    void Covers(Hexcom.Game.Soldiers.Cover? cover) { }

    /// <summary>Somebody keeps his head down for him: as low behind it as it lets him, until this is taken back.</summary>
    bool Suppressed { set { } }

    /// <summary>
    /// How long there is until the shot, seconds on the screen, said before <see cref="Aim"/>: out of cover he is out and on his target by then. Null: in his own time.
    /// </summary>
    float? ShootsIn { set { } }

    /// <summary>
    /// The weapon is on what <see cref="Aim"/> named, and wherever he had to go for it he is there: round the corner, up over the top, or where he stood. In cover
    /// he finds his way out himself when <see cref="Aim"/> is told no eye; <c>Aim(null)</c> takes him back in.
    /// </summary>
    bool OnTarget => LeanedOut;

    /// <summary>He is out where he was sent to lean, with the weapon on its target.</summary>
    bool LeanedOut { get; }

    /// <summary>Pull the trigger, and where the muzzle was as he did.</summary>
    Vector3 Fire(Vector3 at);

    /// <param name="at">Where on him, if that is known.</param>
    void Hit(Vector3 from, Vector3? at, int damage);

    /// <summary>Something went close past him or burst near by and did him no harm: he ducks. 0 to 1.</summary>
    void Shy(Vector3 from, float strength);

    /// <summary>Where the one beside him is, for whoever has time to look round.</summary>
    Func<Vector3?>? Beside { set; }

    /// <summary>How far to his right he holds his head while somebody sees with him, degrees; his eyes do not wander then. Null: he looks where he likes.</summary>
    float? Looks { set; }

    /// <summary>He covers something and has no time for anything besides.</summary>
    bool OnWatch { set { } }

    /// <summary>Takes a man from behind with the knife and lets him down without a sound: his figure and the other's do it together. False if it cannot be shown from where they stand.</summary>
    /// <param name="stroke">Called when the knife goes in.</param>
    /// <param name="laid">Called when the other touches the ground.</param>
    bool Takes(IFigure him, Action? stroke = null, Action? laid = null) => false;

    /// <summary>Goes for one who is awake to it: they have each other by the arms, and it ends with the knife in him or with the two of them apart. False if it cannot be shown.</summary>
    bool Grapples(IFigure him, bool wins, Action? stroke = null, Action? laid = null) => false;

    /// <summary>He is still at that.</summary>
    bool TakesOne => false;

    /// <summary>He has fallen, or is on his way down.</summary>
    bool Fallen => true;

    /// <summary>The radio speaks in his ear. True if he puts a hand to it.</summary>
    bool Hears() => false;

    /// <summary>The way he is drawn facing, degrees of the compass. Null for a stand-in, which has no cover to turn to.</summary>
    float? Turned => null;

    /// <param name="at">Where on him it hit, if that is known.</param>
    /// <param name="blast">How near it burst, 0 to 1; 0 for a round.</param>
    void Fall(Vector3 from, bool atOnce, Vector3? at = null, float blast = 0);

    /// <summary>Once he lies still: the place on the ground under where he was hit.</summary>
    Vector3? Bleeds { get; }

    void Do(Deed deed, float seconds);

    /// <summary>Throws what is in his hand there.</summary>
    /// <param name="shell">What it looks like.</param>
    /// <param name="peak">How far it rises.</param>
    void Throw(Vector3 at, Color shell, float peak) => Do(Deed.Throw, 0.8f);

    /// <summary>Where the hand is that throws, if he has one.</summary>
    Vector3? Hand => null;

    /// <summary>What he was last told to throw has left his hand.</summary>
    bool Threw { get; }

    void Show(Showing how, float seconds);

    void Highlight(bool on);

    void CarryCore(bool on);

    /// <summary>He breaks a pane with the butt, there and that way through; <paramref name="breaks"/> as it goes. False if it cannot be shown.</summary>
    /// <param name="sill">How high the lower edge is, which he clears with the butt; <paramref name="sweeps"/> where, as he does.</param>
    bool BreaksPane(Vector3 pane, Vector3 into, float sill, Action breaks, Action<Vector3> sweeps) => false;

    /// <summary>He is at his magazine.</summary>
    bool Reloads => false;

    /// <summary>He puts a hand on the leaf of a door, and it is there when <paramref name="moves"/> sets it off. False if it cannot be shown.</summary>
    /// <param name="at">Where the hand is on it, as the leaf goes; <paramref name="into"/> straight through the door, away from him.</param>
    bool OpensDoor(Func<Vector3> at, Vector3 into, Action moves) => false;

    /// <summary>He takes the core out of its stand and onto his back; <paramref name="off"/> as it comes free. False if it cannot be shown.</summary>
    bool LiftsCore(Vector3 core, Action off) => false;

    /// <summary>He is still at one of these.</summary>
    bool Handles => false;

    /// <summary>How he carries himself.</summary>
    void Feel(Alertness alertness);

    Vector3 HeadTop { get; }
}

/// <summary>A capsule with a nose.</summary>
public sealed partial class PegFigure : Node3D, IFigure
{
    private readonly StandardMaterial3D _skin;
    private readonly Node3D _body = new();
    private bool _crouched, _fallen;

    public PegFigure(Side side, Role role)
    {
        Name = $"Peg {role}";
        _skin = new StandardMaterial3D
        {
            AlbedoColor = side == Side.Player ? new Color(0.25f, 0.5f, 0.75f) : new Color(0.75f, 0.25f, 0.2f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        };
        _body.AddChild(new MeshInstance3D { Mesh = new CapsuleMesh { Radius = 0.25f, Height = 1.8f, Material = _skin }, Position = new Vector3(0f, 0.9f, 0f) });
        _body.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.08f, 0.08f, 0.9f), Material = _skin }, Position = new Vector3(0.18f, 1.35f, -0.4f) });
        AddChild(_body);
    }

    public Node3D Node => this;

    public float Speed { get; set; } = 1f;

    public void Drive(Vector3 feet, float bearing, float metresPerSecond, bool crouched, double delta)
    {
        Position = feet;
        RotationDegrees = new Vector3(0f, -bearing, 0f);
        _crouched = crouched;
        if (!_fallen) _body.Scale = _body.Scale.Lerp(new Vector3(1f, crouched ? 0.69f : 1f, 1f), 0.2f);
    }

    public void Aim(Vector3? at, Vector3? eye = null, bool upright = false) => LeanedOut = eye is not null;

    public bool LeanedOut { get; private set; }

    public bool Threw => true;

    public Vector3 Fire(Vector3 at) => ToGlobal(new Vector3(0.18f, _crouched ? 0.95f : 1.35f, -0.85f));

    public void Hit(Vector3 from, Vector3? at, int damage) { }

    public Vector3? Bleeds => null;

    public void Shy(Vector3 from, float strength) { }

    public Func<Vector3?>? Beside { set { } }

    public float? Looks { set { } }

    public void Fall(Vector3 from, bool atOnce, Vector3? at = null, float blast = 0)
    {
        _fallen = true;
        if (atOnce) _body.RotationDegrees = new Vector3(88f, 0f, 0f);
        else CreateTween().TweenProperty(_body, "rotation_degrees", new Vector3(88f, 0f, 0f), 0.5f / Speed);
    }

    public void Do(Deed deed, float seconds) { }

    public void Cross(Crossing crossing, float share)
        => _body.Position = Vector3.Up * ((crossing.Height ?? 0f) * Mathf.Sin(share * Mathf.Pi));

    public void Show(Showing how, float seconds)
    {
        Visible = how != Showing.Hidden;
        _skin.AlbedoColor = new Color(_skin.AlbedoColor, how is Showing.Outline ? 0.35f : 1f);
    }

    public void Highlight(bool on)
    {
        _skin.EmissionEnabled = on;
        _skin.Emission = new Color(0.4f, 0.4f, 0.4f);
    }

    public void CarryCore(bool on) { }

    public void Feel(Alertness alertness) { }

    public Vector3 HeadTop => GlobalPosition + Vector3.Up * (_fallen ? 0.4f : _crouched ? 1.25f : 1.8f);
}
