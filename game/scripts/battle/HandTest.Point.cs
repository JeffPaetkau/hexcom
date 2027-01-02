using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Rules;

namespace Hexcom.Game.Play;

// Every hex that can be seen comes back as itself: from the hex to the screen and from there to the hex, at any way of looking, and the same with the real pointer.
public sealed partial class HandTest
{
    private readonly bool _loudly = OS.GetCmdlineUserArgs().Contains("--tell");

    private async Task Pointing()
    {
        await Ours();
        var field = _referee.View.Field;
        var all = field.Standable().ToList();
        var random = new Random(5);
        foreach (var pitch in new[] { 31f, 45f, 60f })
            foreach (var away in new[] { 8f, 21f, 45f })
            {
                var (tried, wrong, hidden, by, off, said) = (0, 0, 0, 0, 0, "");
                // From near by only some dozens are on the screen: as many places as it takes.
                for (var place = 0; place < 60 && tried < 220; place++)
                {
                    var about = all[random.Next(all.Count)];
                    var (x, z) = about.Centre;
                    _camera.Set(new Vector2((float)x, (float)z), random.Next(8) * 45f, pitch, away);
                    _camera.Settle();
                    await Frames(2);
                    foreach (var hex in all.Where(h => h.DistanceTo(about) < 30).OrderBy(_ => random.Next()).Take(away < 10 ? 400 : 120))
                    {
                        var at = _intent.PlaceOf(hex);
                        if (_camera.Lens.IsPositionBehind(at) || !new Rect2(Vector2.Zero, _hud.Screen).HasPoint(_camera.Lens.UnprojectPosition(at))) continue;
                        // Behind the brow of a hill or under a deck it cannot be seen, and the pointer is on what is before it. Some stand at the very edge of their hex.
                        var on = _camera.Lens.UnprojectPosition(at);
                        var met = _intent.Meant(on);
                        if (met is { } first && first.DistanceTo(at) > 0.4f && _camera.Lens.GlobalPosition.DistanceTo(first) < _camera.Lens.GlobalPosition.DistanceTo(at) - 0.4f) { hidden++; continue; }
                        tried++;
                        if (met is not { } back || Hex.At(back.X, back.Z) != hex && new Vector2(back.X - at.X, back.Z - at.Z).Length() > 0.05f) { wrong++; if (_loudly) GD.Print($"point: {hex} stands {at}, drawn {Place!().HeightAt(at.X, at.Z):0.00}, ground {Place!().GroundAt(at.X, at.Z):0.00}, deck {field.OnDeck(hex)}, came back at {met}"); if (said == "") said = $"{hex} gives {(met is { } m ? $"{Hex.At(m.X, m.Z)}, {new Vector2(m.X - at.X, m.Z - at.Z).Length():0.00} m off" : "nothing")}"; }
                    }
                    // And some with the pointer itself, through everything that answers to it: not where somebody or a tag is meant before the ground.
                    foreach (var hex in all.Where(h => h.DistanceTo(about) < 12).OrderBy(_ => random.Next()).Take(4))
                    {
                        if (!OnTheScreen(_intent.PlaceOf(hex)) || !Clear(hex) || _intent.Meant(OnScreen(hex)) is not { } seen || seen.DistanceTo(_intent.PlaceOf(hex)) > 0.6f) continue;
                        await Move(_camera.Lens.UnprojectPosition(_intent.PlaceOf(hex)));
                        await Frames(3);
                        if (_intent.HoverUnit is not null) continue;
                        by++;
                        // Of a crate or a wall the nearest hex beside it is meant, if he can get there.
                        if (_intent.Hover is not { } got || got != hex && got.DistanceTo(hex) > (_intent.Reaches(hex) ? 0 : 1)) { off++; if (said == "") said = $"pointing at {hex} gives {_intent.Hover}"; }
                    }
                }
                Check($"looking down {pitch:0} degrees from {away:0} m every hex comes back as itself", tried >= 200 && wrong == 0 && off == 0, $"{wrong} of {tried} wrong, {off} of {by} by the pointer, {hidden} hidden by the ground; {said}");
                GD.Print($"hand: {pitch:0} degrees, {away:0} m: {tried} hexes there and back, {by} by the pointer, {hidden} behind a brow");
            }
    }
}
