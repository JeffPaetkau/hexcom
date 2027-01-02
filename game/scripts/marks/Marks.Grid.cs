namespace Hexcom.Game.Fx;

public partial class Marks
{
    private GridView? _grid;

    /// <summary>Draw the grid as it is at this moment; see <see cref="GridView"/>. Null takes all of it away.</summary>
    public void ShowGrid(GridView? view) => _grid = view;

    public void HideGrid() => ShowGrid(null);
}
