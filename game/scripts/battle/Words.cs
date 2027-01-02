using System.Linq;
using Hexcom.Rules.Battles;
using Ui = Hexcom.Game.Interface;

namespace Hexcom.Game.Play;

/// <summary>The rules' names in the player's words.</summary>
public static class Words
{
    /// <summary>A way out as the guards would call it; the squad's own names for them say how it means to go.</summary>
    private static string Theirs(string exit) => exit switch { "exit-south-west" => "the south-west fence", "exit-north-west" => "the wash", "exit-north-east" => "the east slope", _ => "the " + exit.Replace("exit-", "").Replace('-', ' ') };

    private static readonly string[] Numbers = { "", "one", "two", "three", "four", "five", "six" };

    private static string Men(int people) => people is > 0 and < 7 ? Numbers[people] : "all";

    public static Ui.OverheardView Overheard(OrdersHeard heard) => new(Order(heard), heard.Channel == Channel.Radio, heard.Round);

    /// <summary>What one of ours has overheard them order, as it was said: the ways out first. It is their voice, and what they take to be so may be wrong.</summary>
    public static string Order(OrdersHeard heard)
    {
        var said = string.Join(", ", heard.Orders.Take(4).Select(o => o.What switch
        {
            Said.Close => $"{Men(o.People)} to {Theirs(o.ExitId!)}",
            Said.Follow => $"{Men(o.People)} after them, {o.Where}",
            _ => $"they are {o.Where}, go there",
        }));
        return char.ToUpperInvariant(said[0]) + said[1..];
    }

    public static string Of(Role role) => role switch
    {
        Role.Watchman => "Watchman", Role.Patrolman => "Patrol", Role.Trooper => "Trooper", _ => role.ToString(),
    };

    /// <summary>For a picture with room for no more. No two kinds share one.</summary>
    /// <summary>What one of ours is called: by his title if he has one, without what follows the comma ("Trainee, leading").</summary>
    public static string Of(Role role, string? title) => title?.Split(',')[0] ?? Of(role);

    public static string Letter(Role role) => role == Role.Scout ? "Sc" : Of(role)[..1];

    public static string Of(Activity activity) => activity switch
    {
        Activity.Idle => "Idle", Activity.Guarding => "On guard", Activity.Patrolling => "On patrol", Activity.Resting => "Off duty",
        Activity.Looking => "Looking about", Activity.Searching => "Searching", Activity.TakingCover => "Taking cover", Activity.Fighting => "Fighting",
        Activity.Flanking => "Going round", Activity.FallingBack => "Falling back", Activity.CallingIn => "Calling in", _ => activity.ToString(),
    };

    /// <summary>For after "hears". Behind a shut door there is somebody, for that is what the ear at it was for; what has become of him it does not say.</summary>
    public static string Of(NoiseKind noise, bool door) => !door ? Of(noise) : noise switch
    {
        NoiseKind.Fall => "somebody fall behind the door", NoiseKind.Cough => "somebody cough behind the door", _ => $"{Of(noise)} behind the door",
    };

    /// <summary>For after "hears".</summary>
    public static string Of(NoiseKind noise) => noise switch
    {
        NoiseKind.Footsteps => "footsteps", NoiseKind.Shot => "a shot", NoiseKind.Beam => "a beam weapon", NoiseKind.Blast => "an explosion",
        NoiseKind.Voice => "a voice", NoiseKind.Door => "a door", NoiseKind.Siren => "the siren", NoiseKind.Glass => "glass breaking",
        NoiseKind.Reload => "somebody reloading", NoiseKind.Pop => "a smoke grenade", NoiseKind.Cry => "a cry of pain", NoiseKind.Work => "metal on metal",
        NoiseKind.Muffled => "a muffled clap", NoiseKind.Struggle => "a scuffle", NoiseKind.Fall => "something heavy falling", NoiseKind.Canister => "a dull pop",
        NoiseKind.Cough => "somebody coughing", _ => "something",
    };

    /// <summary>For a label on the map.</summary>
    public static string Label(NoiseKind noise) => noise switch
    {
        NoiseKind.Shot => "Shot", NoiseKind.Beam => "Beam", NoiseKind.Blast => "Explosion", NoiseKind.Voice => "Voice", NoiseKind.Door => "Door",
        NoiseKind.Siren => "Siren", NoiseKind.Glass => "Glass", NoiseKind.Reload => "Reloading", NoiseKind.Pop => "Smoke", NoiseKind.Cry => "A cry", NoiseKind.Work => "Metal on metal",
        NoiseKind.Muffled => "A clap", NoiseKind.Struggle => "Scuffle", NoiseKind.Fall => "A thud", NoiseKind.Canister => "A pop", NoiseKind.Cough => "Coughing", _ => noise.ToString(),
    };
}
