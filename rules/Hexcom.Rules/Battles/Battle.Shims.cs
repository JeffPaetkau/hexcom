using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

// What Battle.Fire.cs still calls in its old form. It is being rewritten on the cover branch; when the two are joined these go.
public sealed partial class Battle
{
    private static bool Leans(Soldier soldier, Where _) => Leans(soldier);

    private void Sound(Soldier source, Where place, NoiseKind kind, double radius, double _, bool shot) => Sound(source, place, kind, radius, shot);
}
