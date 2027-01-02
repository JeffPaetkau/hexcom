using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>How far something quiet stays quiet, by those the squad knows of. Never a figure: nobody could know it.</summary>
public enum Stir
{
    /// <summary>Nobody known would notice.</summary>
    None,

    /// <summary>Somebody would hear or half see it, and come to look.</summary>
    Look,

    /// <summary>Somebody would see it for what it is.</summary>
    Known,

    /// <summary>Nobody known of would, and there is something near that nobody knows enough of: a room not looked into, a man lost from sight. Never green.</summary>
    Unsure,
}

/// <param name="Words">"Patrolman would hear him fall".</param>
/// <param name="Rest">What is not known, or what else it hangs on, quieter: "nobody has looked in there".</param>
public sealed record StirView(Stir Grade, string Words, string? Rest = null)
{
    /// <summary>As in <see cref="Danger.Who"/>.</summary>
    public System.Collections.Generic.IReadOnlyList<string> Who { get; init; } = System.Array.Empty<string>();
}

/// <summary>A man in view who is in the middle of something that can still be stopped.</summary>
/// <param name="Id">His <see cref="EnemyTag.Id"/>.</param>
/// <param name="Words">"Staring", "Calling it in", "Going for the alarm".</param>
/// <param name="Seconds">What is left of it.</param>
/// <param name="Share">The same as a share of the whole, for the ring round his feet.</param>
public sealed record MomentView(string Id, string Words, float Seconds, float Share, bool Grave);

/// <summary>The knife in hand: whom he goes for, how it stands, and what it takes to get there. <see cref="HudState.Knife"/>.</summary>
public sealed record KnifeView
{
    /// <summary>As <see cref="TargetView.Back"/>: who could fire at him for it.</summary>
    public Danger? Back { get; init; }

    public required string Id { get; init; }
    public required string Name { get; init; }
    public int Cost { get; init; }

    /// <summary>Null before a walk: it goes by how things are when he gets there.</summary>
    public float? Chance { get; init; }
    public bool Sure => Chance >= 0.995f;

    /// <summary>Why it is what it is: "He has no idea of you", "From behind, but he is awake".</summary>
    public string Why { get; init; } = "";

    /// <summary>He takes one last step for it, which is in the price.</summary>
    public bool StepsIn { get; init; }

    /// <summary>He is not near enough: what the walk to the best place costs, which is what is ordered first. Null when he can do it now.</summary>
    public int? Walk { get; init; }

    /// <summary>What of the walk could spoil it, or that nothing known would: "Sentry would see you coming".</summary>
    public string? WalkRisk { get; init; }

    /// <summary>He has the points for the walk and the knife in one turn.</summary>
    public bool ThisTurn { get; init; } = true;

    /// <summary>Whether it is done before the man is through with what he is about. Null when he is about nothing.</summary>
    public bool? InTime { get; init; }
    /// <summary>Null before a walk: who would hear it there is not known until he is there.</summary>
    public StirView? Stir { get; init; }

    /// <summary>The places beside him, for the ground.</summary>
    public IReadOnlyList<KnifeSpot> Spots { get; init; } = Array.Empty<KnifeSpot>();

    /// <summary>Metres to which his fall is heard.</summary>
    public float Heard { get; init; }
    public string? Refusal { get; init; }
    public int Index { get; init; }
    public int Count { get; init; }
}

/// <param name="Cost">Points to get there.</param>
/// <param name="Unseen">As far as is known he would not be noticed on the way or there.</param>
public sealed record KnifeSpot(Vector3 At, int Cost, bool Unseen, bool Best = false);

/// <summary>Gas in hand and the cursor on a place. <see cref="HudState.Gas"/>.</summary>
public sealed record GasView
{
    public int Cost { get; init; }

    /// <summary>Everybody believed to be where it goes, ours first.</summary>
    public IReadOnlyList<GasRow> Inside { get; init; } = Array.Empty<GasRow>();

    /// <summary>In the open it makes them cough and no more.</summary>
    public bool Thin { get; init; }

    /// <summary>Nothing stands open on it.</summary>
    public bool Closed { get; init; }
    public int? GoneRound { get; init; }

    /// <summary>The middle of all it fills, which says to which side of a door it comes out. The floor itself is marked on the ground.</summary>
    public Vector3 Heart { get; init; }

    /// <summary>The doors it goes through or is held by.</summary>
    public IReadOnlyList<GasDoor> Doors { get; init; } = Array.Empty<GasDoor>();
    public float FallsShort { get; init; }
    public bool Leaning { get; init; }
    public bool Elsewhere { get; init; }
    public int? Walk { get; init; }
    public StirView? Stir { get; init; }

    /// <summary>As <see cref="TargetView.Back"/>: who could fire at him for it.</summary>
    public Danger? Back { get; init; }

    /// <summary>What it spoils, when it does not go in at a door: "The core lies in it".</summary>
    public string? Warning { get; init; }

    /// <summary>Set when it goes in at a shut door.</summary>
    public DoorThrow? In { get; init; }
    public string? Refusal { get; init; }
}

/// <param name="Coughs">That he breathes it.</param>
/// <param name="Cold">That he is out cold when his turn comes.</param>
public sealed record GasRow(string Name, bool Ours, float Coughs, float Cold, int RoundsOld = 0);

/// <param name="A">One jamb on the ground, <paramref name="B"/> the other.</param>
public sealed record GasDoor(Vector3 A, Vector3 B, bool Open);

internal static class QuietPaint
{
    public static int Lines(StirView? s) => s is null ? 0 : Break(s.Words, Strong, 15, ThrowPanel.Inner).Count + (s.Rest is null ? 0 : 1);

    /// <summary>What it gives away: with its sign, since this is what the three are for.</summary>
    public static void Stirs(this CanvasItem on, StirView s, ref float y, float pad, float wide)
    {
        var colour = s.Grade switch { Stir.None => Good, Stir.Look or Stir.Unsure => Amber, _ => Red };
        on.Icon(s.Grade switch { Stir.None => "tick", Stir.Unsure => "question", Stir.Look => "ear", _ => "exclaim" }, new Vector2(pad + 7, y + 9), 14, colour);
        foreach (var part in Break(s.Words, Strong, 15, wide - 2 * pad - 20)) { on.Words(new Vector2(pad + 20, y), part, Strong, 15, colour); y += 19; }
        if (s.Rest is not { } rest) return;
        on.Words(new Vector2(pad + 20, y), Fit(rest, Body, 15, wide - 2 * pad - 20), Body, 15, Soft);
        y += 19;
    }

    public static string OfTime(bool inTime) => inTime ? "Lands before he is through" : "Too late: he is through before it";
}

/// <summary>Right, with the knife in hand.</summary>
public partial class KnifePanel : ThrowPanel
{
    private KnifeView? _shown;

    protected override bool Wants(HudState s)
    {
        if (s.Knife is not null) _shown = s.Knife;
        return s.Knife is not null && s.Target is null && s.Phase == HudPhase.Orders;
    }

    private static List<(string Words, Color Colour)> Lines(KnifeView v)
    {
        var lines = new List<(string, Color)>();
        if (v.InTime is { } time) lines.Add((QuietPaint.OfTime(time), time ? Good : Red));
        if (v.StepsIn) lines.Add(("One step up to him, in the price", Soft));
        if (v.WalkRisk is { } risk) lines.Add((risk, Amber));
        if (v.Chance < 0.995f) lines.Add(("If it fails he cries out and fights", Amber));
        return lines;
    }

    protected override float HeightOf()
    {
        if (_shown is not { } v) return 100;
        if (v.Refusal is not null) return 148;
        return 56 + TallOf(Worst(null, v.Back)) + 50 + Lines(v).Count * 19 + (v.Stir is null ? 4 : 14) + QuietPaint.Lines(v.Stir) * 19 + (v.Walk is null ? Foot - 20 : Foot);
    }

    protected override void Paint()
    {
        if (_shown is not { } v) return;
        this.Words(new Vector2(Pad, 9), Fit(v.Name, Strong, 18, 180), Strong, 18, Ink);
        this.Words(new Vector2(Pad, 30), "Knife", Body, 15, Soft);
        if (v.Count > 1) this.WordsRight(new Vector2(W - Pad, 12), $"{v.Index} of {v.Count}   Tab", Body, 14, Soft);
        if (v.Refusal is { } no)
        {
            this.Words(new Vector2(Pad, 58), Fit(no, Strong, 16, W - 2 * Pad), Strong, 16, Amber);
            Feet("throw", null, "", Ink, null);
            return;
        }

        var y = 56f;
        PaintWorst(ref y, Worst(null, v.Back));
        var tint = v.Chance is { } c ? OfChance(c) : Ink;
        var beside = v.Chance is null ? 14f : 112;
        if (v.Chance is null) { }
        else if (v.Sure) this.Words(new Vector2(Pad - 1, y + 4), "Sure", Strong, 34, tint);
        else
        {
            var wide = this.Words(new Vector2(Pad - 1, y + 2), $"{Mathf.RoundToInt(v.Chance!.Value * 100)}", Strong, 40, tint);
            this.Words(new Vector2(Pad + wide + 2, y + 5), "%", Strong, 19, tint);
        }
        // Beside the figure, in at most two lines: the one thing it hangs on.
        var told = Break(v.Why, Body, 15, W - Pad - beside);
        for (var i = 0; i < told.Count && i < 2; i++) this.Words(new Vector2(beside, y + (told.Count > 1 ? 5 : 14) + i * 18), told[i], Body, 15, Ink);
        y += 50;
        foreach (var (words, colour) in Lines(v)) PaintLine(ref y, words, colour);
        y += 3;
        if (v.Stir is { } stir)
        {
            PaintRule(ref y);
            this.Stirs(stir, ref y, Pad, W);
        }

        Feet("throw", v.Walk is null ? "Knife him" : "Go there first", $"{v.Walk ?? v.Cost} AP", v.InTime == false ? Amber : Ink, () => Hud.RaiseConfirm());
        if (v.Walk is not null) this.Words(new Vector2(Pad, Home.Size.Y - 76), v.ThisTurn ? $"then {v.Cost} AP for the knife" : $"the knife, {v.Cost} AP, only next turn", Body, 14, v.ThisTurn ? Soft : Amber);
    }
}

/// <summary>Right, with gas in hand: who breathes it, for how long it hangs, and what it stirs.</summary>
public partial class GasPanel : ThrowPanel
{
    private const int Rows = 6;
    private GasView? _shown;

    protected override bool Wants(HudState s)
    {
        if (s.Gas is not null) _shown = s.Gas;
        return s.Gas is not null && s.Target is null && s.Phase == HudPhase.Orders;
    }

    private static List<(string Words, Color Colour)> Lines(GasView v)
    {
        var lines = new List<(string, Color)>();
        // Always, for nobody can know: the list is of those the squad knows of.
        lines.Add((v.Inside.Count == 0 ? v.In?.Unseen == true ? "Who would breathe it is not known" : "Nobody we know of would breathe it" : v.Thin ? "And whoever else is near" : "And whoever else is in there", Soft));
        if (v.Leaning) lines.Add(("Leaning out", Soft));
        lines.Add((v.Thin ? "In the open: they cough, no more" : v.Closed ? $"Shut in: hangs until round {v.GoneRound}" : $"A door is open: gone in round {v.GoneRound}", v.Thin ? Amber : Soft));
        if (v.FallsShort >= WorthSaying) lines.Add(($"{Percent(v.FallsShort)} to catch on something first", Amber));
        return lines;
    }

    protected override float HeightOf()
    {
        if (_shown is not { } v) return 100;
        if (v.Refusal is not null) return RefusedTall;
        var rows = Math.Min(v.Inside.Count, Rows);
        return 38 + TallOf(Worst(v.In, v.Back, v.Warning, true)) + (rows > 0 ? 20 + rows * 20 + 4 : 0) + 8 + Lines(v).Count * 19 + 8 + QuietPaint.Lines(v.Stir) * 19 + TallOf(v.In) + Foot + 8;
    }

    protected override void Paint()
    {
        if (_shown is not { } v) return;
        this.Words(new Vector2(Pad, 9), Titled("Gas", v.Elsewhere, v.In), Strong, 18, Ink);
        if (v.Refusal is { } no) { PaintRefusal(no, v.Elsewhere, v.In); return; }

        var y = 38f;
        PaintWorst(ref y, Worst(v.In, v.Back, v.Warning, true));
        if (v.Inside.Count > 0)
        {
            const float coughs = W - Pad - 66;
            this.WordsRight(new Vector2(coughs, y), "coughs", Body, 14, Faint);
            this.WordsRight(new Vector2(W - Pad, y), "out cold", Body, 14, Faint);
            y += 20;
            foreach (var row in v.Inside.OrderByDescending(r => r.Ours).ThenByDescending(r => r.Coughs).Take(Rows))
            {
                // One of ours in there is the first thing to know.
                var quiet = row.RoundsOld > 0 ? 0.7f : 1;
                var name = row.RoundsOld > 0 ? $"{row.Name}, {Ago(row.RoundsOld)}" : row.Name;
                this.Words(new Vector2(Pad, y), Fit(name, Strong, 15, coughs - Pad - 46), Strong, 15, (row.Ours ? Ours : Theirs).Fade(quiet));
                this.WordsRight(new Vector2(coughs, y), Percent(row.Coughs), Strong, 15, (row.Ours ? Amber : Ink).Fade(quiet));
                this.WordsRight(new Vector2(W - Pad, y), row.Cold < 0.005f ? "–" : Percent(row.Cold), Strong, 15, (row.Ours && row.Cold > 0 ? Red : Ink).Fade(quiet));
                y += 20;
            }
            y += 4;
        }
        if (v.Inside.Count > 0 || v.In is null) PaintRule(ref y);
        else y += 8;
        foreach (var (words, colour) in Lines(v)) PaintLine(ref y, words, colour);
        y += 4;
        PaintRule(ref y);
        if (v.Stir is { } stir) this.Stirs(stir, ref y, Pad, W);
        PaintThrow(v.Cost, v.Inside.Any(r => r.Ours) ? Amber : Ink, v.Elsewhere, v.Walk, v.In);
    }
}
