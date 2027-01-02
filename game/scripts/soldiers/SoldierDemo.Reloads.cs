using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

namespace Hexcom.Game.Soldiers;

public partial class SoldierDemo
{
    /// <summary>
    /// <c>--reloads [file]</c>: every weapon with a magazine changed standing and crouched. Says how far the magazine was from his palm when he took it and from its well when it
    /// was home, and the furthest that hand and weapon went in one frame. Into the file go his joints and the weapon, twenty times a second, for tools that draw them without a window.
    /// </summary>
    private void Reloads(string? to)
    {
        using FileAccess? file = to is { Length: > 1 } ? FileAccess.Open(to, FileAccess.ModeFlags.Write) : null;
        foreach ((WeaponKind kind, bool ours) in new[] { (WeaponKind.SquadRifle, true), (WeaponKind.GuardRifle, false), (WeaponKind.KineticRifle, false), (WeaponKind.Smg, true), (WeaponKind.AutoRifle, false), (WeaponKind.MarksmanRifle, true) })
        foreach (string how in new[] { "stand", "crouch", "walk" })
        {
            var s = Soldier.Create((ours ? SoldierLook.Squad(SoldierRole.Trooper) : SoldierLook.Enemy(SoldierRole.Trooper)) with { Weapon = kind });
            _stage.AddChild(s); s.ByHand = true; s.PlaceAt(Vector3.Zero, 0); s.SetMood(SoldierMood.Alert);
            if (how == "crouch") _ = s.SetStance(SoldierStance.Crouched);
            float gone = 0;
            void go() { if (how == "walk") s.Move(new Vector3(0, 0, -(gone += 1.3f / 60)), 0, 1.3f, false); s.Advance(1 / 60f); }
            for (int f = 0; f < 120; f++) go();
            float took = -1, home = -1, hand = 0, gun = 0, bend = 0, seconds = 0, rises = 0;
            _ = s.Reload(3);
            Vector3? palmWas = null, gunWas = null;
            bool was = false;
            for (int f = 0; f < 60 * 5; f++)
            {
                go();
                MagazineLook now = s.MagazineAt();
                if (now.Out && !was) took = now.FromPalm;
                if (now.Out) { home = now.FromWell; rises = Mathf.Max(rises, now.Turned); }
                was = now.Out;
                if (palmWas is { } p) hand = Mathf.Max(hand, now.Palm.DistanceTo(p));
                if (gunWas is { } g) gun = Mathf.Max(gun, now.Gun.Origin.DistanceTo(g));
                (palmWas, gunWas) = (now.Palm, now.Gun.Origin);
                bend = Mathf.Max(bend, LeftWrist(s));
                if (s.Reloads) seconds = (f + 1) / 60f;
                if (file == null || f % 3 != 0) continue;
                string row(IEnumerable<float> v) => string.Join(" ", v.Select(x => x.ToString("0.000", CultureInfo.InvariantCulture)));
                Transform3D m = now.Gun;
                file.StoreLine($"{kind} {how} {f / 60f:0.00} | " + row(s.Outline().Where(o => o.Part is not ("Weapon" or "Eye")).SelectMany(o => new[] { o.At.X, o.At.Y, o.At.Z }))
                    + " | " + row(Flat12(m)) + " | " + (now.Out && now.Seen ? row(Flat12(now.Magazine)) : ""));
            }

            GD.Print($"reload {kind,-14} {how,-6} {seconds:0.00} s: palm {took * 100:0} cm from it as he takes it, {home * 100:0.0} cm from the well when home; at most in a frame hand {hand * 100:0} cm, weapon {gun * 100:0} cm; wrist {bend:0} degrees");
            s.Free();
        }

        static float LeftWrist(Soldier s)
        {
            Vector3 at(int bone) => s.At(bone, Vector3.Zero);
            return Mathf.RadToDeg((s.At(Rig.HandL, (Rig.Rest[Rig.HandL] - Rig.Rest[Rig.LowerArmL]).Normalized()) - at(Rig.HandL)).AngleTo(at(Rig.HandL) - at(Rig.LowerArmL)));
        }

        static float[] Flat12(Transform3D t) => new[] { t.Basis.X.X, t.Basis.X.Y, t.Basis.X.Z, t.Basis.Y.X, t.Basis.Y.Y, t.Basis.Y.Z, t.Basis.Z.X, t.Basis.Z.Y, t.Basis.Z.Z, t.Origin.X, t.Origin.Y, t.Origin.Z };
    }
}
