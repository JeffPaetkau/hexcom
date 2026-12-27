using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Battles;

// News that is not about where somebody is: the core is gone, a man is down, there is shooting. The referee keeps who can honestly say so and
// carries the words; what the hearers make of them is for their minds. Only the garrison has a use for it: the player hears everything.
public sealed partial class Battle
{
    /// <summary>Who has learned what for himself, and in which round he last did.</summary>
    private readonly Dictionary<(int Soldier, Topic Topic), int> _learned = new();

    private void LearnNews(Soldier soldier, Topic topic) => _learned[(soldier.Id, topic)] = Round;

    /// <summary>He looks about him: is the core where it should be?</summary>
    private void MissTheCore(Soldier observer)
    {
        if (observer.Side == Side.Hostile && observer.InPlay && _core != CoreState.InPlace && SeesTheStand(observer)) LearnNews(observer, Topic.CoreGone);
    }

    private bool SeesTheStand(Soldier observer)
        => _stand is { } stand && Metres(observer.Hex, stand) <= Rules.Noticing.BodyMetres && Attention(observer, stand) > Rules.Noticing.RearShare
           && Sees(Field, observer, stand, Stance.Standing) >= Rules.Noticing.LeastExposure;

    /// <summary>Those near enough to see a friend fall, or to hear him go down.</summary>
    private void MissAFriend(Soldier fallen)
    {
        foreach (var friend in Friends(fallen).Where(f => KnowsOfFall(f, fallen))) LearnNews(friend, Topic.ManDown);
    }

    private bool KnowsOfFall(Soldier friend, Soldier fallen)
        => !_fellQuietly.Contains(fallen.Id) && Metres(friend.Hex, fallen.Hex) <= Rules.Noticing.FallMetres || SeesBody(friend, fallen) || _bodiesFound.Contains((friend.Id, fallen.Id));

    /// <summary>Whether he can say such a thing from what he has seen and heard himself, or for the core, been told.</summary>
    private bool CanTell(Soldier caller, Topic topic)
    {
        if (caller.Side != Side.Hostile) return false;
        var learned = _learned.TryGetValue((caller.Id, topic), out var round);
        return topic switch
        {
            Topic.CoreGone => learned || (_core != CoreState.InPlace && SeesTheStand(caller)),
            Topic.ManDown => learned || _everyone.Any(s => s.Side == caller.Side && s.Down && KnowsOfFall(caller, s)),
            Topic.Shooting => learned && Round - round <= Rules.Talk.ShootingIsNews,
            Topic.Orders => true,
            _ => false,
        };
    }

    private void Spread(Soldier caller, CallOrder call)
    {
        Seen(caller, call.Channel);
        var reached = Friends(caller).Where(f => Reaches(caller, f, call.Channel)).ToList();
        foreach (var friend in reached)
        {
            if (call.Topic == Topic.CoreGone) LearnNews(friend, Topic.CoreGone);
            Rouse(friend, call.Topic == Topic.Shooting ? Alertness.Wary : Alertness.Alert);
        }

        Note(new WordPassed(caller.Id, call.Channel, -1, call.Place ?? caller.Hex, reached.Select(f => f.Id).ToArray(), call.Topic), caller.Side.Flag());
        Overheard(caller, call.Channel);
    }
}
