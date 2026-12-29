using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Game.Interface;
using Hexcom.Rules.Battles;
using Soldier = Hexcom.Rules.Battles.Soldier;

namespace Hexcom.Game.Play;

/// <summary>The knife and the silenced pistol in the player's hand. Gas is thrown as all else is.</summary>
public sealed partial class Intent
{
    /// <summary>It is the pistol he aims with, whatever he holds.</summary>
    public bool Pistol => Selected == "pistol";

    /// <summary>With the rifle said outright: after a shot with the pistol that is what he holds.</summary>
    internal static FireOrder Rifle(Soldier me, int target, FireMode mode) => new(target, mode.Name, me.Sidearm is null ? null : false);

    public FireOrder ShotAt(Soldier me, int target, FireMode mode) => Pistol && me.Sidearm is not null ? new FireOrder(target, mode.Name, true) : Rifle(me, target, mode);

    /// <summary>The slow shot first, for that is what it is carried for. The same key again goes to the quicker ones, and round.</summary>
    private void TakePistol(Soldier me)
    {
        if (me.Sidearm is not { } pistol) return;
        var at = Mode == Mode.Aim && Pistol && FireMode is { } now ? pistol.Modes.ToList().FindIndex(m => m.Name == now.Name) : pistol.Modes.Count;
        Selected = "pistol";
        Mode = Mode.Aim;
        FireMode = pistol.Modes[(at - 1 + pistol.Modes.Count) % pistol.Modes.Count];
        var targets = Targets();
        Aim(Target is { } t && targets.Contains(t) ? t : targets.Cast<int?>().FirstOrDefault());
    }

    private void TakeKnife()
    {
        if (Mode == Mode.Knife)
        {
            Cancel();
            return;
        }
        var all = KnifeTargets();
        var keep = Target is { } t && all.Contains(t) ? t : all.Cast<int?>().FirstOrDefault();
        SetMode(Mode.Knife, "knife");
        FireMode = null;
        Aim(keep);
    }

    private void NextToKnife(int by)
    {
        var all = KnifeTargets().ToList();
        if (all.Count > 0) Aim(all[((Target is { } t ? all.IndexOf(t) : 0) + by + all.Count) % all.Count]);
    }

    /// <summary>Whom he can get at with a knife this turn, or has beside him: whoever it can be done to at once first, then the nearest walk.</summary>
    public IReadOnlyList<int> KnifeTargets()
    {
        if (Me is not { } me) return Array.Empty<int>();
        var all = new List<(int Id, double Rank)>();
        foreach (var c in _stage.Contacts.Where(c => _stage.ContactOf(me.Id, c.Subject) is { InView: true }))
        {
            var stab = _survey.Plan(new KnifeOrder(c.Subject));
            if (stab is { Allowed: true, Knife: { } knife }) all.Add((c.Subject, -knife.Chance));
            else if (_survey.Beside(c.Subject, c.Place) is { Count: > 0 } near) all.Add((c.Subject, near[0].Walk.Cost + (near[0].Unseen ? 0 : 200)));
            else if (c.Place.DistanceTo(me.Hex) <= 1) all.Add((c.Subject, 500));
        }
        return all.OrderBy(t => t.Rank).Select(t => t.Id).ToList();
    }

    /// <summary>Beside him it is done; further off he goes there first and has the knife in his hand when he gets there, for by then it may stand otherwise.</summary>
    private void Stab(Soldier me, int target)
    {
        if (_survey.Plan(new KnifeOrder(target)).Allowed) Give(new KnifeOrder(target));
        else if (_stage.Best(target) is { } him && _survey.Beside(target, him.Place) is { Count: > 0 } near)
        {
            if (Give(near[0].Walk.Order)) _inHand = (me.Id, "knife");
        }
        else Refuse(_survey.Plan(new KnifeOrder(target)).Refusal ?? "No way to get beside him");
    }

    private static string PaceOf(FireMode mode) => mode.Name.Replace(" shot", "").ToLowerInvariant();

    private IEnumerable<ActionView> Quietly(Soldier me, int? best)
    {
        if (me.Sidearm is { Silenced: true } pistol)
        {
            var mode = Pistol && FireMode is { } chosen ? chosen : pistol.Modes[^1];
            var plan = best is { } t ? _survey.Plan(new FireOrder(t, mode.Name, true)) : null;
            yield return new ActionView
            {
                Id = "pistol", Kind = ActionKind.Pistol, Name = pistol.Name, Paces = pistol.Modes.Reverse().Select(PaceOf).ToList(), Pace = PaceOf(mode), Badge = $"{me.LoadedIn(pistol)}", Cost = plan?.Cost ?? me.Stats.Costs.Shot(mode.Ap),
                Chance = plan is { Allowed: true, Shot: { } shot } ? (float)shot.Chance : null, Refusal = plan is null ? "Nobody in his view to shoot at" : plan.Refusal,
                Detail = $"One hit is enough for a man off his guard. Heard {pistol.Loudness:0} m.",
            };
        }
        if (!_survey.Quiet.Knife) yield break;
        var near = KnifeTargets();
        var stab = near.Count > 0 ? _survey.Plan(new KnifeOrder(Mode == Mode.Knife && Target is { } prey ? prey : near[0])) : null;
        yield return new ActionView
        {
            Id = "knife", Kind = ActionKind.Knife, Name = "Knife", Cost = stab is { Allowed: true } ? stab.Cost : _survey.KnifeCost(me), Refusal = near.Count == 0 ? "Nobody he can get beside this turn" : null,
            Detail = "Sure and without a cry if the man has no idea of him. He has to be beside him.",
        };
    }
}
