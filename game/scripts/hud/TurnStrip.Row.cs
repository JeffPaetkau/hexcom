using System.Collections.Generic;
using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

// Who stands in the row now: the order as the state has it, and between them, for a moment, whoever has just fallen. He is struck through and drains of
// colour before his place closes, so that the eye sees who it was and not only that somebody is missing. One of ours takes twice as long.
public partial class TurnStrip
{
    private sealed class Place
    {
        public required TurnSlot Slot { get; set; }

        /// <summary>He is on his way out: struck through if he fell, and only folding if he left.</summary>
        public bool Leaving { get; set; }
        public float Age { get; set; }

        public float Lasts => Slot.Down ? Slot.Side == HudSide.Ours ? 2.1f : 1.05f : 0.35f;

        /// <summary>How far through his leaving he is, 0 to 1.</summary>
        public float Done => Leaving ? Mathf.Min(1, Age / Lasts) : 0;

        /// <summary>The share of his room he still takes: all of it until the last third.</summary>
        public float Room => 1 - Mathf.SmoothStep(Slot.Down ? 0.66f : 0f, 1f, Done);
    }

    private readonly List<Place> _row = new();
    private readonly HashSet<string> _gone = new();

    /// <summary>One of theirs is being struck out at this moment, one who was found or one who never was.</summary>
    internal bool Strikes(bool unfound) => _row.Any(p => p.Leaving && p.Slot.Side == HudSide.Theirs && p.Slot.Unfound == unfound);

    private bool StartsRound(int i) => i > 0 && _row[i].Slot.StartsRound && !_row[i].Leaving;

    /// <summary>The new order, with whoever has dropped out of it left behind the man he stood behind.</summary>
    private void Line(IReadOnlyList<TurnSlot> order)
    {
        // Another battle: nobody of the old one is there, and nobody of it is mourned in this one.
        if (_row.Count > 0 && order.All(s => _row.All(p => p.Slot.Key != s.Key))) { _row.Clear(); _gone.Clear(); }
        var alive = order.Where(s => !s.Down).ToList();
        _gone.ExceptWith(alive.Select(s => s.Key));
        var next = alive.Select(s => new Place { Slot = s }).ToList();
        string? before = null;
        foreach (var was in _row)
        {
            var id = was.Slot.Key;
            if (alive.Any(s => s.Key == id)) { before = id; continue; }
            if (!was.Leaving)
            {
                if (order.FirstOrDefault(s => s.Key == id) is { } now) was.Slot = now with { StartsRound = false, Acting = false };
                (was.Leaving, was.Age) = (true, 0);
                _gone.Add(id);
            }
            next.Insert(before is null ? 0 : next.FindIndex(p => p.Slot.Key == before) + 1, was);
            before = id;
        }
        _row.Clear();
        _row.AddRange(next);
    }

    internal void Pass(float seconds) { Age(seconds); Dirty(); }

    private bool Age(float delta)
    {
        var any = false;
        foreach (var place in _row.Where(p => p.Leaving)) { place.Age += delta; any = true; }
        _row.RemoveAll(p => p.Leaving && p.Done >= 1);
        return any;
    }

    private void PaintLeaving(Place place, float x)
    {
        var (slot, t) = (place.Slot, place.Done);
        var ours = slot.Side == HudSide.Ours;
        var alpha = 1 - Mathf.SmoothStep(0.62f, 0.88f, t);
        if (!slot.Down) alpha = 1 - t;
        // A flash, then the colour goes.
        var flash = slot.Down ? 1 - Mathf.SmoothStep(0.04f, 0.24f, t) : 0;
        var drained = slot.Down ? Mathf.SmoothStep(0.3f, 0.6f, t) : 0;
        var colour = (slot.Unfound ? Faint : slot.ShapeOnly ? Soft : ours ? Ours : Theirs).Lerp(Faint, drained).Lerp(ours ? Red : Ink, flash);
        var wide = WideOf(slot, _brief);
        if (flash > 0.01f) DrawRect(new Rect2(x - 4, 0, wide + 8, Rule - 2), (ours ? Red : Ink).Fade(0.28f * flash));
        if (ours && !_brief)
        {
            var frame = new Rect2(x, 4, 22, 27);
            Portrait(frame, slot.Portrait, slot.Role, alpha);
            if (drained < 1) Portrait(frame, slot.Portrait, slot.Role, alpha * (1 - drained), colour: true);
            this.Outline(frame, colour.Fade(0.7f * alpha));
        }
        // The bare mark: what he thought matters no longer.
        else PaintSign(slot with { Mind = null }, x, _brief, colour.Fade(alpha));
        this.WordsOver(new Vector2(x + SignOf(slot, _brief), 1), NameOf(slot, _brief), Strong, 16, colour.Fade(alpha));
        if (!slot.Down) return;
        if (!_brief) this.WordsOver(new Vector2(x + SignOf(slot, _brief), 19), slot.Unfound ? "" : "down", Body, 13, (ours ? Red : Soft).Lerp(Faint, drained).Fade(alpha));
        var struck = Mathf.SmoothStep(0.14f, 0.36f, t);
        var y = _brief ? 11f : ours ? 17f : 11f;
        DrawRect(new Rect2(x - 3, y - (ours ? 1.4f : 0.9f), (wide + 6) * struck, ours ? 2.8f : 1.8f), (ours ? Red : Ink).Lerp(Soft, drained).Fade(alpha));
    }
}
