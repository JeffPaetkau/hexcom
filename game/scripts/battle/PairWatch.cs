using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Play;

/// <summary>For <c>--wall-watch</c>: every frame, how far the bodies, limbs and weapons of any two living men in the picture are in each other.</summary>
internal sealed class PairWatch
{
    private readonly record struct Rod(string Name, Vector3 A, Vector3 B, float Round);

    // What a body is made of, from joint to joint, and how thick it is in its clothes.
    private static readonly (string From, string To, float Round)[] Made =
    {
        ("Pelvis", "Chest", 0.14f), ("Chest", "Neck", 0.15f), ("Neck", "Eye", 0.09f), ("Thigh.L", "Shin.L", 0.075f), ("Thigh.R", "Shin.R", 0.075f), ("Shin.L", "Foot.L", 0.055f), ("Shin.R", "Foot.R", 0.055f), ("Foot.L", "Toes.L", 0.045f), ("Foot.R", "Toes.R", 0.045f),
        ("UpperArm.L", "LowerArm.L", 0.055f), ("UpperArm.R", "LowerArm.R", 0.055f), ("LowerArm.L", "Hand.L", 0.045f), ("LowerArm.R", "Hand.R", 0.045f),
    };

    private sealed class Meeting { public int Frames, Bad; public float Deepest; public string Where = ""; }

    private readonly Dictionary<string, Meeting> _met = new();
    private readonly Dictionary<Actor, List<Rod>> _rods = new();
    private int _pairs, _over;

    private sealed class Case { public ulong From, Last; public int Frames; public float Deepest; public string Where = ""; }

    private int _told;
    private readonly Meeting _treads = new(), _stands = new();
    private readonly List<Case> _cases = new();
    private readonly Dictionary<(int, int), Case> _open = new();

    /// <summary>The two who are deepest in each other in this frame, if any are more than a hand's breadth; for whoever films it.</summary>
    public (Actor A, Actor B, float Deep)? Now { get; private set; }

    /// <summary>Two who are passing close by each other.</summary>
    public (Actor A, Actor B)? Passing { get; private set; }

    public void Look(Cast cast, ulong frame)
    {
        Now = null; Passing = null;
        var men = cast.All.Where(a => !a.Down && a.Showing != Showing.Hidden && a.Figure is SoldierFigure).ToList();
        _rods.Clear();
        foreach (var a in men)
        {
            var walks = frame - a.MovedOn <= 1;
            foreach (var rod in Rods(a))
            {
                if (rod.Name is not ("Foot.L" or "Foot.R" or "Toes.L" or "Toes.R")) continue;
                var deep = cast.Berths.Trodden(rod.A, rod.B, rod.Name[0] == 'T' ? 0.035f : rod.Round);
                if (deep <= 0) continue;
                var m = walks ? _treads : _stands;
                m.Frames++;
                if (deep > 0.05f) m.Bad++;
                if (deep > 0.08f && _told++ % 6 == 0 && _told < 200) GD.Print($"TREAD {frame} #{a.Id} {rod.Name} {deep * 100:0} {(walks ? "walks" : "still")}: {((SoldierFigure)a.Figure).Boots()}");
                if (deep > m.Deepest) (m.Deepest, m.Where) = (deep, $"{rod.Name} of #{a.Id}{Place(a, walks)}, frame {frame}");
            }
        }

        for (var i = 0; i < men.Count; i++)
            for (var j = 0; j < i; j++)
            {
                Actor a = men[i], b = men[j];
                if (a.Figure.Node.GlobalPosition.DistanceSquaredTo(b.Figure.Node.GlobalPosition) > 4.5f) continue;
                _pairs++;
                if (a.Feet.DistanceSquaredTo(b.Feet) < 1.05f && (frame - a.MovedOn <= 1 || frame - b.MovedOn <= 1)) Passing = (a, b);
                var (deep, what) = Deepest(Rods(a), Rods(b));
                if (deep <= 0.01f) continue;
                bool walksA = frame - a.MovedOn <= 1, walksB = frame - b.MovedOn <= 1;
                var key = walksA && walksB ? "both walking" : walksA || walksB ? "one walks" : "both still";
                if (!_met.TryGetValue(key, out var m)) _met[key] = m = new Meeting();
                m.Frames++;
                if (deep > 0.05f) { m.Bad++; _over++; if (Now is not { } now || deep > now.Deep) Now = (a, b, deep); }
                if (deep > 0.05f)
                {
                    if (!_open.TryGetValue((a.Id, b.Id), out var one) || frame - one.Last > 20) _cases.Add(_open[(a.Id, b.Id)] = one = new Case { From = frame });
                    one.Last = frame; one.Frames++;
                    if (deep > one.Deepest) (one.Deepest, one.Where) = (deep, $"{what}, #{a.Id}{Place(a, walksA)} and #{b.Id}{Place(b, walksB)}, frame {frame}");
                }
                if (deep <= m.Deepest) continue;
                (m.Deepest, m.Where) = (deep, $"{what}, #{a.Id}{Place(a, walksA)} and #{b.Id}{Place(b, walksB)}, frame {frame}");
            }
    }

    private static string Off(Actor a) => a.Figure is SoldierFigure f ? f.Given() : "";

    private static string Place(Actor a, bool walks) => $" {(walks ? "walking" : "still")}{(a.Crouched ? " low" : "")}{(a.Aiming ? " aims" : "")}{(a.Passes is { } p ? $" past #{p}" : "")} {Off(a)} at {a.Feet.X:0.00},{a.Feet.Y:0.0},{a.Feet.Z:0.00}";

    private List<Rod> Rods(Actor a)
    {
        if (_rods.TryGetValue(a, out var made)) return made;
        var at = new Dictionary<string, Vector3>();
        var weapon = new List<Vector3>();
        foreach (var (part, place) in a.Figure is SoldierFigure f ? f.Outline() : Enumerable.Empty<(string, Vector3)>())
            if (part == "Weapon") weapon.Add(place); else at[part] = place;
        made = Made.Select(m => new Rod(m.To, at[m.From], at[m.To], m.Round)).ToList();
        made.Add(new Rod("Weapon", weapon[0], weapon[^1], 0.025f));
        return _rods[a] = made;
    }

    private static (float Deep, string What) Deepest(List<Rod> a, List<Rod> b)
    {
        var (deep, what) = (0f, "");
        foreach (var p in a)
            foreach (var q in b)
            {
                var near = Geometry3D.GetClosestPointsBetweenSegments(p.A, p.B, q.A, q.B);
                var d = p.Round + q.Round - near[0].DistanceTo(near[1]);
                if (d > deep) (deep, what) = (d, $"{p.Name} in {q.Name}");
            }
        return (deep, what);
    }

    /// <summary>For a check of its own: how far two bodies are from each other, less than nothing if they are in each other; and what of them is nearest.</summary>
    public (float Metres, string What) Between(Actor a, Actor b)
    {
        _rods.Clear();
        var (least, what) = (9f, "");
        foreach (var p in Rods(a))
            foreach (var q in Rods(b))
            {
                var near = Geometry3D.GetClosestPointsBetweenSegments(p.A, p.B, q.A, q.B);
                if (near[0].DistanceTo(near[1]) - p.Round - q.Round is var gap && gap < least) (least, what) = (gap, $"{p.Name} and {q.Name}");
            }
        return (least, what);
    }

    /// <summary>The same for the lens and a body.</summary>
    public float Off(Actor a, Vector3 lens)
    {
        _rods.Clear();
        return Rods(a).Min(p => Geometry3D.GetClosestPointToSegment(lens, p.A, p.B).DistanceTo(lens) - p.Round);
    }

    public void Tell()
    {
        GD.Print($"pair watch: {_pairs} pair-frames near each other, {_over} more than 5 cm in each other; giving way costs {Berths.Took / Mathf.Max(1, Berths.Looks):0} us a frame");
        foreach (var (what, m) in _met.OrderByDescending(m => m.Value.Deepest)) GD.Print($"  {what,-13} {m.Frames,5} touch, {m.Bad,4} over 5 cm, deepest {m.Deepest * 100:0} cm: {m.Where}");
        GD.Print($"  on the fallen, walking {_treads.Frames} touch, {_treads.Bad} over 5 cm, deepest {_treads.Deepest * 100:0} cm: {_treads.Where}");
        GD.Print($"  on the fallen, still   {_stands.Frames} touch, {_stands.Bad} over 5 cm, deepest {_stands.Deepest * 100:0} cm: {_stands.Where}");
        foreach (var c in _cases.OrderByDescending(c => c.Deepest).Take(12)) GD.Print($"  case {c.Deepest * 100:0} cm, {c.Frames} frames from {c.From}: {c.Where}");
    }
}
