using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Godot;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Minds;

namespace Hexcom.Game.Play;

/// <summary>
/// The raid in words in a file, for whoever is asked afterwards why somebody did what he did. It tells everything, known to the player or not, so nothing of it may ever come onto the screen. Written line by line as it
/// happens, so that it is whole up to the end even if the window is closed or the game falls over. The newest ten are kept.
/// </summary>
public sealed class RaidFile
{
    private const int Kept = 10;
    private readonly string _folder, _title;
    private string? _path;
    private RaidLog? _log;
    private bool _broken;

    public RaidFile(string folder, string title) => (_folder, _title) = (folder, title);

    /// <summary>The commit this was built from.</summary>
    public static string Build => typeof(RaidFile).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+').Last() is { Length: >= 8 } of ? of[..8] : "unknown";

    /// <summary>Adds what the log has to say. The first time it makes the file: a raid nobody gives an order in leaves none. Whatever goes wrong with the disk, the battle goes on.</summary>
    public void Tell(Battle battle, Func<RaidLog, string> what)
    {
        if (_broken) return;
        try
        {
            if (_log is null)
            {
                _log = new RaidLog(battle);
                Directory.CreateDirectory(_folder);
                foreach (var old in new DirectoryInfo(_folder).GetFiles("raid-*.txt").OrderByDescending(f => f.Name, StringComparer.Ordinal).Skip(Kept - 1)) old.Delete();
                _path = Path.Combine(_folder, $"raid-{DateTime.Now:yyyy-MM-dd-HHmmss}.txt");
                File.AppendAllText(_path, $"{DateTime.Now:yyyy-MM-dd HH:mm}, {_title}, build {Build}\n{_log.Head()}");
            }
            if (what(_log) is { Length: > 0 } text) File.AppendAllText(_path!, text);
        }
        catch (Exception e)
        {
            _broken = true;
            GD.Print($"the log of the raid stops here: {e.Message}");
        }
    }
}

// Everything that is ordered or answered once the raid is being played goes through these two.
public sealed partial class Referee
{
    /// <summary>Where the raid is told; null for nowhere.</summary>
    public RaidFile? Told { get; init; }

    // How a scenario is reached is not told.
    private bool _winding;

    private RaidFile? Teller => _winding ? null : Told;

    private OrderPlan Commit(Order order)
    {
        Teller?.Tell(Battle, log => log.Order(order));
        var plan = Battle.Commit(order);
        // At once and not for several together: the line for the end of a guard's turn says whom he sees at that moment.
        Teller?.Tell(Battle, log => log.News());
        return plan;
    }

    private void Respond(int reactor, ReactionOption option)
    {
        Teller?.Tell(Battle, log => log.Answer(reactor, option));
        Battle.Answer(reactor, option);
        Teller?.Tell(Battle, log => log.News());
    }
}
