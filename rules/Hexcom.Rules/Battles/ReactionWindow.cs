using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

public enum ReactionKind
{
    /// <summary>Somebody just became plain to him. Half his bank, a beat late.</summary>
    Surprise,

    /// <summary>Somebody did something in the arc he was holding. The whole bank, on time.</summary>
    Overwatch,

    /// <summary>The signal was given.</summary>
    Ambush,
}

public enum ReactionAction
{
    Fire,

    /// <summary>Turn to face it.</summary>
    Turn,

    /// <summary>Get down.</summary>
    Crouch,

    /// <summary>Call it in.</summary>
    Call,

    /// <summary>Do nothing and keep the points.</summary>
    Hold,
}

/// <summary>One thing a soldier could do with the moment.</summary>
/// <param name="Starts">Ticks from the start of the action being answered.</param>
/// <param name="Lands">When it takes effect: start plus cost. A shot lands against wherever the mover is by then.</param>
/// <param name="CatchesAt">Where the mover will be then, if nothing else stops him.</param>
/// <param name="Shot">For a shot, how it stands at that moment.</param>
/// <param name="Worth">How good the rules think it is, for ordering; the suggestion is the best.</param>
public sealed record ReactionOption(
    ReactionAction Action,
    int Cost,
    int Starts,
    int Lands,
    Hex CatchesAt,
    double Worth,
    string Words,
    ShotPlan? Shot = null,
    double? Facing = null);

/// <summary>What one soldier may do about it.</summary>
/// <param name="Purse">How many points he may spend on it.</param>
public sealed record ReactionOffer(int Reactor, int Subject, ReactionKind Kind, int Purse, IReadOnlyList<ReactionOption> Options, ReactionOption Suggested);

/// <summary>
/// The moment the battle is stopped at, waiting for one side's answers. Give each offer an answer with <see cref="Battle.Answer"/>;
/// when the last is in the battle carries on by itself, perhaps to another window. Nothing else can be ordered meanwhile.
/// </summary>
public sealed class ReactionWindow
{
    private readonly Dictionary<int, ReactionOption> _answers = new();

    internal ReactionWindow(Side asked, int subject, int tick, IReadOnlyList<ReactionOffer> offers)
    {
        Asked = asked;
        Subject = subject;
        Tick = tick;
        Offers = offers;
    }

    /// <summary>The side whose soldiers may answer.</summary>
    public Side Asked { get; }

    /// <summary>The opponent it is about.</summary>
    public int Subject { get; }

    /// <summary>Where on the committed action's clock it is stopped.</summary>
    public int Tick { get; }

    public IReadOnlyList<ReactionOffer> Offers { get; }

    public IReadOnlyDictionary<int, ReactionOption> Answers => _answers;

    /// <summary>Those not yet answered, in order.</summary>
    public IEnumerable<ReactionOffer> Open => Offers.Where(o => !_answers.ContainsKey(o.Reactor));

    internal void Put(int reactor, ReactionOption option) => _answers[reactor] = option;
}
