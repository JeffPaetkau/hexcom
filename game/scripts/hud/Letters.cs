using System.Linq;
using Godot;

namespace Hexcom.Game.Interface;

/// <summary>
/// Every letter in every size the interface uses, drawn once so faintly that nobody sees it, while it loads: the first banner of a raid took 40 ms to cut its letters.
/// </summary>
public sealed partial class Letters : Control
{
    private static readonly string All = string.Concat(Enumerable.Range(33, 94).Select(c => (char)c)) + "°·–×’";

    private static readonly (Font Face, int[] Sizes)[] Used =
    {
        (HudStyle.Strong, new[] { 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 24, 28, 34, 38, 40 }), (HudStyle.Body, new[] { 13, 14, 15, 16, 17, 18, 19 }), (HudStyle.Title, new[] { 38 }),
    };

    private readonly (Font Face, int Size)[] _mine;

    private Letters((Font, int)[] mine) => _mine = mine;

    /// <summary>A few sizes to a frame.</summary>
    public static System.Collections.Generic.IEnumerable<Letters> Parts()
        => Used.SelectMany(u => u.Sizes.Select(s => (u.Face, s))).Chunk(4).Select(c => new Letters(c) { MouseFilter = MouseFilterEnum.Ignore });

    public override void _Draw()
    {
        for (var i = 0; i < _mine.Length; i++) this.Words(new Vector2(4, 4 + i * 44), All, _mine[i].Face, _mine[i].Size, new Color(1, 1, 1, 0.002f));
    }
}
