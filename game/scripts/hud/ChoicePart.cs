using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>
/// At the cursor where it was asked: the few things a right click could have meant, each with its price. For what cannot be taken back, like leaving; everything else a
/// click does at once.
/// </summary>
public partial class ChoicePart : HudPart
{
    private const float Row = 30f;
    private System.Collections.Generic.IReadOnlyList<ChoiceRow> _rows = [];
    private Vector2 _at;

    public ChoicePart() => Slide = new Vector2(-6, 0);

    protected override bool Wants(HudState s)
    {
        if (s.Choice is not { } rows) return false;
        // It stays where it came up. Beside the cursor and not under it, so that a second click by mistake chooses nothing.
        if (!Wanted) _at = Hud.Cursor + new Vector2(16, -Row / 2 - 4);
        _rows = rows;
        return s.Phase == HudPhase.Orders;
    }

    public override void Arrange(Vector2 screen)
    {
        var width = _rows.Select(r => HudStyle.Width(r.Words, Strong, 16)).DefaultIfEmpty(0).Max() + 92;
        var size = new Vector2(width, _rows.Count * Row + 8);
        Home = new Rect2(_at.Clamp(new Vector2(12, 12), screen - size - new Vector2(12, 12)).Round(), size);
        Glass.Place(new Rect2(Vector2.Zero, size));
    }

    protected override void Paint()
    {
        for (var i = 0; i < _rows.Count; i++)
        {
            var (row, at) = (_rows[i], new Rect2(2, 4 + i * Row, Home.Size.X - 4, Row));
            if (Hot == row.Id) DrawRect(at, new Color(1, 1, 1, 0.1f));
            this.Words(at.Position + new Vector2(12, 6), row.Words, Strong, 16, Ink);
            this.WordsRight(new Vector2(at.End.X - 12, at.Position.Y + 7), $"{row.Cost} AP", Body, 15, Soft);
            Zone(at, row.Id, () => Hud.RaiseAction(row.Id));
        }
    }
}
