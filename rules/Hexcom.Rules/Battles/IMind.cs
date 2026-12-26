namespace Hexcom.Rules.Battles;

/// <summary>
/// Somebody who plays a side, or part of one. It is given only its own side's view, so it cannot cheat by accident. Asked for one order
/// at a time until it ends the turn.
/// </summary>
public interface IMind
{
    Order Decide(SideView view, Soldier soldier);

    ReactionOption React(SideView view, ReactionOffer offer) => offer.Suggested;
}
