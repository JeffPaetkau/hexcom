using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>
/// The other side's account of the night, a round to a stop on a line that runs down the page. The headlines alone tell the
/// story; who did what stands under them, quieter. Longer than the page, so it scrolls.
/// </summary>
public partial class AccountView : Control
{
    private const float Spine = 62f, TextX = 96f, WhoWide = 190f, Bar = 4f;

    private sealed record Row(AccountRound Round, float Top, float Tall, List<List<string>> Words);

    private readonly List<Row> _rows = new();
    private float _tall;
    private Eased _at;
    private bool _held;

    public AccountView()
    {
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
    }

    /// <summary>How far down it is, in units.</summary>
    public float At => _at.Value;

    private float Most => Mathf.Max(0, _tall - Size.Y);
    private float Room => Size.X - 26f;

    public void Fill(IReadOnlyList<AccountRound> rounds, Vector2 size)
    {
        Size = size;
        _rows.Clear();
        var y = 6f;
        foreach (var round in rounds)
        {
            var words = round.Lines.Select(l => Break(l.Words, Body, 17, Room - TextX - 22 - WhoWide)).ToList();
            var tall = 32f + words.Sum(w => LineTall(w.Count)) + 22f;
            _rows.Add(new Row(round, y, tall, words));
            y += tall;
        }
        _tall = y;
        _at.Snap(0);
        QueueRedraw();
    }

    private static float LineTall(int lines) => 5f + Mathf.Max(1, lines) * 20f;

    /// <summary>Down by so many units; up when negative.</summary>
    public void Move(float by) => _at.Goal = Mathf.Clamp(_at.Goal + by, 0, Most);

    public void Leaf(int way) => Move(way * (Size.Y - 60));

    public void ToEnd(bool end) => _at.Goal = end ? Most : 0;

    public void Settle() { _at.Snap(_at.Goal); QueueRedraw(); }

    /// <summary>The bar was taken hold of: it follows the cursor until the button comes up.</summary>
    public void Hold() => _held = true;

    public Rect2 BarPlace => new(Position.X + Size.X - 16, Position.Y, 16, Size.Y);

    /// <summary>A frame of movement. <paramref name="cursor"/> is in the page's units.</summary>
    public void Tick(float delta, Vector2 cursor)
    {
        if (_held)
        {
            if (!Input.IsMouseButtonPressed(MouseButton.Left)) _held = false;
            else
            {
                var thumb = Thumb;
                _at.Goal = Mathf.Clamp((cursor.Y - Position.Y - thumb / 2f) / Mathf.Max(1, Size.Y - thumb), 0, 1) * Most;
            }
        }
        var was = _at.Value;
        _at.Step(delta, 18f);
        if (was != _at.Value || _held) QueueRedraw();
    }

    private float Thumb => Mathf.Max(36f, Size.Y * Size.Y / Mathf.Max(_tall, Size.Y));

    private static Color Look(AccountMood mood) => mood switch
    {
        AccountMood.Calm => Of(Mind.Unaware),
        AccountMood.Uneasy => Of(Mind.Suspicious),
        AccountMood.Searching => Of(Mind.Searching),
        AccountMood.Fighting => Of(Mind.KnowsWhere),
        _ => Faint,
    };

    private static float How(AccountMood mood) => mood switch { AccountMood.Calm => 0, AccountMood.Uneasy => 0.25f, AccountMood.Searching => 0.6f, AccountMood.Fighting => 1, _ => 0 };

    public override void _Draw()
    {
        var shift = Mathf.Round(_at.Value);
        for (var i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            var y = row.Top - shift;
            if (y > Size.Y || y + row.Tall < 0) continue;

            // The stop takes the colour of the worst of the round, so the line down the page shows the night turning.
            var worst = AccountMood.Calm;
            foreach (var line in row.Round.Lines) if (line.Mood != AccountMood.Down && line.Mood > worst) worst = line.Mood;
            if (row.Round.Lines.Count > 0 && row.Round.Lines.All(l => l.Mood == AccountMood.Down)) worst = AccountMood.Fighting;
            var colour = Look(worst);

            var stop = new Vector2(Spine, y + 12);
            if (i < _rows.Count - 1) DrawRect(new Rect2(Spine - 0.5f, stop.Y + 12, 1, row.Tall - 24), Hair.Fade(1.6f));
            this.Degree(stop, 6, How(worst), colour);
            this.WordsRight(new Vector2(Spine - 20, y + 1), $"{row.Round.Round}", Strong, 19, worst == AccountMood.Calm ? Soft : colour);
            this.Words(new Vector2(TextX, y), Fit(row.Round.Headline, Strong, 19, Room - TextX), Strong, 19, Ink);

            y += 32;
            for (var k = 0; k < row.Round.Lines.Count; k++)
            {
                var line = row.Round.Lines[k];
                var tint = Look(line.Mood);
                if (line.Mood == AccountMood.Down) this.Cross(new Vector2(TextX + 8, y + 9), 3.5f, tint); else this.Degree(new Vector2(TextX + 8, y + 9), 4.5f, How(line.Mood), tint, 1f);
                this.Words(new Vector2(TextX + 24, y), Fit(line.Who, Body, 17, WhoWide - 12), Body, 17, line.Mood == AccountMood.Down ? Faint : Soft);
                for (var w = 0; w < row.Words[k].Count; w++)
                    this.Words(new Vector2(TextX + 22 + WhoWide, y + w * 20), row.Words[k][w], Body, 17, line.Mood == AccountMood.Down ? Faint : Soft);
                y += LineTall(row.Words[k].Count);
            }
        }

        if (Most <= 0) return;
        // A hair along an edge says that there is more beyond it.
        if (shift > 1) DrawRect(new Rect2(0, 0, Room, 1), Hair);
        if (shift < Most - 1) DrawRect(new Rect2(0, Size.Y - 1, Room, 1), Hair);
        DrawRect(new Rect2(Size.X - Bar, 0, Bar, Size.Y), new Color(1, 1, 1, 0.07f));
        DrawRect(new Rect2(Size.X - Bar, (Size.Y - Thumb) * _at.Value / Most, Bar, Thumb), Soft.Fade(_held ? 1 : 0.6f));
    }
}
