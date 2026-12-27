using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.Play;

/// <summary>
/// <c>--unseen-test</c>: plays the ends of shots from somebody unseen, looks at everything that is then drawn, lit or heard, and asks how often it lies within six
/// degrees of the true line. More often than guessing within the eighth that is told would, and it fails.
/// </summary>
public partial class RaidScene
{
    private async void TestUnseen()
    {
        const int shots = 240, frames = 30;
        const float near = 6f;
        var dice = new Random(7);
        var tally = new SortedDictionary<string, (int Of, int Near, double Guess, double Spread)>();
        var walls = _plan.Walls.Where(w => w.Matter == Matter.Solid && w.Foot < 0.1 && w.Height > 2 && w.A.DistanceTo(w.B) > 1.5).ToList();
        _camera.ControlsEnabled = false;

        for (var n = 0; n < shots; n++)
        {
            _effects.Clear();
            Silence();
            var (struck, end, face) = End(n % 3);
            var truth = face is { } f ? f + 150f * (dice.NextSingle() - 0.5f) : 360f * dice.NextSingle();
            var way = Bearings.Ahead(truth);
            var far = 8f + 42f * dice.NextSingle();
            var muzzle = new Spot(end.X + way.X * far, end.Y + 6 * dice.NextDouble() - 1, end.Z + way.Z * far);
            var shot = new ShotGlimpsed(n % 2 == 0 ? WeaponFamily.Kinetic : WeaponFamily.Energy, ShotGlimpsed.Somewhere(muzzle, end), end, struck, null) { Face = face };
            var to = end.ToVector();
            _camera.Set(new Vector2(to.X, to.Z) + new Vector2(dice.NextSingle() - 0.5f, dice.NextSingle() - 0.5f) * 16f, 0f, 45f, 20f);

            var wind = Mathf.PosMod(Mathf.Round(Bearings.From(to, shot.From.ToVector()) / 45f) * 45f, 360f);
            var marks = Lit(_marks).Select(m => m.At).ToHashSet();
            var seen = new Dictionary<string, List<float>> { ["the event"] = new() { Bearings.From(to, shot.From.ToVector()) }, ["(the point told before)"] = new() { Bearings.From(to, muzzle.ToVector()) } };
            _ = _playback.Arrival(shot, wind, true);
            for (var i = 0; i < frames; i++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                if (Gone) return;
                foreach (var (kind, at) in Lit(_effects)) Note(kind, at - to, 0.6f);
                foreach (var burst in _effects.GetChildren().OfType<MultiMeshInstance3D>().Where(b => b.Visible))
                    if (burst.MaterialOverride is ShaderMaterial look) Note("jets", look.GetShaderParameter("ahead").AsVector3(), 0.3f);
                foreach (var streak in _effects.GetChildren().OfType<MeshInstance3D>().Where(b => b.Visible))
                    if (streak.MaterialOverride is ShaderMaterial look && look.GetShaderParameter("from") is { VariantType: Variant.Type.Vector3 } from) Note("streaks", from.AsVector3() - to, 0.6f);
                foreach (var (_, at) in Lit(_marks).Where(m => !marks.Contains(m.At))) Note("marks", at - to, 0.6f);
                foreach (var voice in Voices().Where(v => v.Playing)) Note("sounds", voice.GlobalPosition - to, 0.6f);
            }

            // By chance: what somebody would score who guesses anywhere in what is told.
            int may = 0, hits = 0;
            for (var b = -22.4f; b < 22.5f; b += 0.2f)
                if (Unseen.May(wind + b, wind, face)) { may++; if (Unseen.Apart(wind + b, truth) < near) hits++; }
            var guess = Math.Max(2 * near / Unseen.Eighth, may == 0 ? 0 : hits / (double)may);
            foreach (var (kind, ways) in seen)
            {
                // One of each kind for each shot: the grains of one jet are one witness.
                var one = ways[dice.Next(ways.Count)];
                var t = tally.GetValueOrDefault(kind);
                tally[kind] = (t.Of + 1, t.Near + (Unseen.Apart(one, truth) < near ? 1 : 0), t.Guess + guess, t.Spread + guess * (1 - guess));
            }

            void Note(string kind, Vector3 off, float least)
            {
                if (new Vector2(off.X, off.Z).Length() < least) return;
                if (!seen.TryGetValue(kind, out var list)) seen[kind] = list = new();
                list.Add(Bearings.From(Vector3.Zero, off));
            }
        }

        var failed = 0;
        foreach (var (kind, t) in tally)
        {
            var most = t.Guess + 3 * Math.Sqrt(t.Spread);
            var control = kind.StartsWith('(');
            var bad = t.Near > most != control;
            failed += bad ? 1 : 0;
            GD.Print($"unseen: {kind}: {t.Near} of {t.Of} within {near:0} degrees of him; a guess would have {t.Guess:0}, at most {most:0}{(bad ? "   FAIL" : "")}");
        }
        foreach (var kind in new[] { "streaks", "jets", "sounds" }.Where(k => !tally.ContainsKey(k))) { failed++; GD.Print($"unseen: no {kind} at all   FAIL"); }
        GD.Print($"unseen: {shots} shots, {failed} failed");
        Leave(failed > 0 ? 4 : 0);

        (Struck, Spot, float?) End(int kind)
        {
            if (kind > 0)
            {
                double x = -25 + 50 * dice.NextDouble(), z = -20 + 45 * dice.NextDouble();
                return (kind == 1 ? Struck.Ground : Struck.Nothing, new Spot(x, _site.GroundAt((float)x, (float)z) + (kind == 1 ? 0 : 2), z), null);
            }
            var wall = walls[dice.Next(walls.Count)];
            var share = 0.2 + 0.6 * dice.NextDouble();
            var faces = Bearings.From(new Vector3((float)wall.A.X, 0, (float)wall.A.Z), new Vector3((float)wall.B.X, 0, (float)wall.B.Z)) + (dice.Next(2) == 0 ? 90f : -90f);
            var off = Bearings.Ahead(faces) * (float)wall.Thickness / 2f;
            double u = wall.A.X + (wall.B.X - wall.A.X) * share + off.X, v = wall.A.Z + (wall.B.Z - wall.A.Z) * share + off.Z;
            return (Struck.Wall, new Spot(u, _site.GroundAt((float)u, (float)v) + 1.3, v), Mathf.PosMod(faces, 360f));
        }

        IEnumerable<(string Kind, Vector3 At)> Lit(Node under) => under.GetChildren().OfType<VisualInstance3D>().Where(v => v.Visible).Select(v => (v is Light3D ? "lights" : "things", v.GlobalPosition));

        IEnumerable<AudioStreamPlayer3D> Voices() => _sound.FindChildren("*", nameof(AudioStreamPlayer3D), true, false).OfType<AudioStreamPlayer3D>();

        void Silence() { foreach (var voice in Voices()) voice.Stop(); }
    }
}
