using System.Collections.Generic;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// At what pace he goes where he is sent.
public sealed partial class Intent
{
    public Gait Pace => _survey.Gait;

    /// <summary>All there are, from the slowest.</summary>
    public IReadOnlyList<Gait> Paces { get; } = new[] { Gait.Crouched, Gait.Walk, Gait.Run };

    private static string Named(Gait pace) => pace switch { Gait.Crouched => "crouched", Gait.Run => "run", _ => "walk" };

    /// <summary>He goes at this pace from his next order on. It costs nothing until then.</summary>
    public void SetPace(Gait pace)
    {
        if (!Open || _referee.Busy || pace == Pace) return;
        _survey.SetPace(pace);
        Relist();
    }
}
