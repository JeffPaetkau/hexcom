namespace Hexcom.Game.Interface;

/// <summary>
/// Who goes, asked on the briefing beside how hard it is to be: one of <see cref="BriefingView.Choices"/>. The words are here so that the page and
/// whoever fills it say the same of it; what each means is the battle's to know.
/// </summary>
public static class SquadChoice
{
    /// <summary>Comes back in <see cref="BattleHud.OptionChanged"/>, with 0 for trainees and 1 for specialists.</summary>
    public const string Id = "force";

    /// <summary>For <see cref="SquadMember.Kit"/>, when they are trainees.</summary>
    public const string TraineeKit = "a grenade and a smoke grenade each";

    public static OptionView Ask(int value) => new(Id, "Who goes, on both sides", OptionKind.Choice, value, new[] { "Trainees", "Specialists" }, null, new[]
    {
        "All alike, yours and theirs: one training, one rifle. What you do decides it.",
        "Everybody has strengths and a weapon of their own.",
    });
}
