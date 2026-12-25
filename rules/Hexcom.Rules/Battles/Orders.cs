namespace Hexcom.Rules.Battles;

/// <summary>How somebody goes. It is also the stance he sets off in and arrives in.</summary>
public enum Gait
{
    Walk,

    /// <summary>Slower, quieter and lower.</summary>
    Crouched,
}

public enum Channel
{
    /// <summary>Free and automatic, to squadmates who can see him.</summary>
    Hand,
    Shout,
    Radio,

    /// <summary>The alarm.</summary>
    Siren,
}

/// <summary>Something the active soldier is told to do. Ask <see cref="Battle.Plan"/> what it would cost and come to, then <see cref="Battle.Commit"/> it.</summary>
public abstract record Order;

/// <summary>Go there by the cheapest way, opening unlocked doors on the way. Runs to its end once ordered.</summary>
public sealed record MoveOrder(Hex To, Gait Gait = Gait.Walk) : Order;

/// <summary>Face a compass bearing.</summary>
public sealed record TurnOrder(double Bearing) : Order;

public sealed record StanceOrder(Stance Stance) : Order;

/// <summary>Shoot at somebody, in one of the weapon's modes. He turns to fire; the turn is in the price.</summary>
public sealed record FireOrder(int Target, string Mode = "Standard") : Order;

/// <summary>Change the magazine, or let the cell cool.</summary>
public sealed record ReadyWeaponOrder : Order;

/// <summary>Hold an arc with everything left in the bank. Ends the turn.</summary>
public sealed record OverwatchOrder(double Bearing, double Degrees = 90) : Order;

/// <summary>Hold for a signal: nobody armed fires until one of them springs it or somebody walks into an arc. Ends the turn.</summary>
public sealed record ArmAmbushOrder(double Bearing, double Degrees = 120) : Order;

/// <summary>Give the signal: everybody of the side who is armed and can see the target may fire, at once.</summary>
public sealed record SpringAmbushOrder(int Target) : Order;

public sealed record ThrowOrder(Hex At) : Order;

/// <summary>Open or shut a door within reach. A locked one is kicked in, loudly, by anybody without the keys.</summary>
public sealed record DoorOrder(string DoorId) : Order;

/// <summary>Use the thing in reach: take the core, throw the generator switch, cut an alarm panel (the squad), or raise the alarm at one (hostile). Null picks the nearest.</summary>
public sealed record UseOrder(string? PlaceId = null) : Order;

/// <summary>Tell the others what he knows about somebody, or about everybody he knows of.</summary>
public sealed record CallOrder(Channel Channel = Channel.Radio, int? About = null) : Order;

/// <summary>Go out by the exit he is standing in.</summary>
public sealed record LeaveOrder : Order;

/// <summary>Free: say what he is up to and why, for the opponents who can read him and for the summary.</summary>
public sealed record DeclareOrder(Activity Activity, string Reason = "") : Order;

public sealed record EndTurnOrder : Order;

/// <summary>Call the mission off: whoever is standing in an exit is out, and whoever is not is left behind. The squad's only.</summary>
public sealed record WithdrawOrder : Order;
