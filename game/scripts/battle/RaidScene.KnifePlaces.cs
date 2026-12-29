using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;

namespace Hexcom.Game.Play;

// For --knife-places: the takedown from behind, one after the other, wherever on this ground two people can stand beside each other: in the open, before and
// beside walls, at crates, on slopes, indoors; the one crouched or not, the other turned this way or that. No order is given and nothing happens in the battle.
public partial class RaidScene
{
    private sealed record Place(string Kind, Vector3 By, Vector3 Him, float Off, bool Low, bool HimLow);

    private List<Place>? _places;
    private int _place = -1, _placed;
    private Actor? _hand, _prey;
    private string _how = "";
    private (float Wall, string In, float His, string HisIn, float Hand, float HandAt, float Right, float RightAt, float Lies, bool Shown) _off;
    private readonly List<(string Kind, bool Shown, bool Clean)> _seenAt = new();

    private void KnifePlaces()
    {
        if (!_started) return;
        _places ??= Places();
        const int Before = 40, Till = 40 + 240;
        if (_place >= 0 && _asked.KnifeOnly is { } only && !only.Contains(_place)) _placed = Till;
        if (_place < 0 || _placed++ >= Till)
        {
            if (_place >= 0 && _prey is not null) Sum();
            if (_prey is not null) { _prey.Held = false; _prey.Figure.Show(Showing.Hidden, 0); _prey.Showing = Showing.Hidden; }
            if (++_place >= _places.Count)
            {
                foreach (var g in _seenAt.GroupBy(t => t.Kind)) GD.Print($"places: {g.Key,-9} {g.Count(),3}, shown {g.Count(t => t.Shown),3}, of them clean {g.Count(t => t is { Shown: true, Clean: true }),3}");
                GetTree().Quit();
                return;
            }
            _placed = 0;
            _off = default;
            if (_asked.KnifeOnly is { } few && !few.Contains(_place)) { _prey = null; return; }
            _hand ??= _cast.All.First(a => a.Side == Hexcom.Rules.Side.Player && a.Figure is SoldierFigure);
            var next = _places[_place];
            _prey = _cast.Need(5000 + _place, next.Him, 0);
            _prey.Held = true;
            _prey.Figure.Show(Showing.Solid, 0);
            _prey.Showing = Showing.Solid;
            _prey.Figure.Feel(Alertness.Relaxed);
        }

        var at = _places[_place];
        var (hand, prey) = (_hand!, _prey!);
        var ahead = Bearings.From(at.By, at.Him);
        if (_placed < Before)
        {
            (hand.Feet, hand.Crouched) = (at.By, at.Low);
            hand.Bearing = hand.Wanted = ahead;
            (prey.Feet, prey.Bearing, prey.Wanted, prey.Crouched) = (at.Him, ahead + at.Off, ahead + at.Off, at.HimLow);
        }
        // Nobody has seen him by the rules, and through the eyes of one he would not be in the picture.
        if (prey.Showing != Showing.Solid) { prey.Figure.Show(Showing.Solid, 0); prey.Showing = Showing.Solid; }
        if (DisplayServer.GetName() != "headless") Film();
        if (_placed == Before)
        {
            _how = (hand.Figure as SoldierFigure)?.Sizes((SoldierFigure)prey.Figure) ?? "";
            _playback.Stage(new Knifed(hand.Id, prey.Id, false, true, 4));
            _off.Shown = hand.Figure.TakesOne;
        }
        if (_placed > Before + 4)
        {
            var when = (_placed - Before) / 30f;
            if (hand.Figure is SoldierFigure by && hand.Figure.TakesOne)
            {
                foreach (var (part, spot) in by.Outline()) if (part != "Weapon" && _solids.Inside(spot) is var p && p.Depth > _off.Wall) (_off.Wall, _off.In) = (p.Depth, $"{part} {p.Name} at {when:0.0}");
                if (by.TakesHow is { Length: > 0 } how) _how = how;
                if (by.HoldsOff is var (left, right))
                {
                    if (_asked.KnifeOnly is not null && _placed % 4 == 0 && _asked.Headless) GD.Print($"  {when:0.00}: left {left * 100:0}, right {right * 100:0}, his neck {prey.Figure.HeadTop.Y - prey.Feet.Y:0.00} up");
                    if (left > _off.Hand) (_off.Hand, _off.HandAt) = (left, when);
                    if (right > _off.Right) (_off.Right, _off.RightAt) = (right, when);
                }
            }
            if (prey.Figure is SoldierFigure him)
            {
                foreach (var (part, spot) in him.Outline()) if (part != "Weapon" && _solids.Inside(spot) is var p && p.Depth > _off.His) (_off.His, _off.HisIn) = (p.Depth, $"{part} {p.Name} at {when:0.0}");
                if (_off.Lies == 0 && him.Lies) _off.Lies = when;
            }
        }
        if (DisplayServer.GetName() == "headless" || _placed < Before - 2 || _placed % 5 != 0) return;
        System.IO.Directory.CreateDirectory(System.IO.Path.Combine(_asked.Shots, $"p{_place:00}"));
        GetViewport().GetTexture().GetImage()?.SaveJpg(System.IO.Path.Combine(_asked.Shots, $"p{_place:00}", $"{_placed:000}.jpg"), 0.92f);

        // From behind his head and from beside, by turns.
        void Film()
        {
            var behind = Array.IndexOf(_asked.KnifeOnly ?? Array.Empty<int>(), _place) % 2 == 0;
            if (_placed == 1)
            {
                _head.Switch(behind, false);
                if (behind) { _head.Follow(hand); _head.Settle(); }
                for (var i = 0; i < 24 && !behind; i++)
                {
                    _filmYaw = ahead + 90 + (i % 2 == 0 ? 15 : -15) * (i / 2);
                    _camera.Set(new Vector2(prey.Feet.X, prey.Feet.Z), _filmYaw, 22f, 3.6f);
                    _camera.Settle();
                    if (!Blocked(_camera.Lens.GlobalPosition, prey.Feet + Vector3.Up * 0.6f)) break;
                }
            }
            if (behind) _head.Follow(hand);
            else _camera.Set(new Vector2(prey.Feet.X, prey.Feet.Z), _filmYaw, 22f, 3.6f);
        }

        void Sum()
        {
            var p = _places![_place];
            // A hand's breadth in a wall is what a sleeve may do; more is seen.
            var clean = _off.Wall < 0.08f && _off.His < 0.10f && _off.Hand < 0.08f && _off.Right < 0.12f && _off.Lies > 0;
            _seenAt.Add((p.HimLow ? "he-crouched" : p.Kind, _off.Shown, clean));
            GD.Print($"place {_place:00} {p.Kind,-9} {(p.Low ? "crouched" : "standing")}, he {(p.HimLow ? "crouched" : "standing")} {p.Off,4:0} off, {p.Him.Y - p.By.Y:+0.00;-0.00} m, at {p.Him.X:0.0},{p.Him.Z:0.0}: {(_off.Shown ? "shown" : "NOT SHOWN")}{(clean ? "" : " NOT CLEAN")}, "
                + $"he in a wall {_off.Wall * 100:0} cm {_off.In}, the other {_off.His * 100:0} cm {_off.HisIn}, left hand {_off.Hand * 100:0} cm off at {_off.HandAt:0.0}, right {_off.Right * 100:0} at {_off.RightAt:0.0}, lies at {_off.Lies:0.0}; {_how}");
        }
    }

    private List<Place> Places()
    {
        var field = _referee.Battle.Field;
        var kinds = new Dictionary<string, List<(Vector3, Vector3)>>();
        foreach (var hex in field.Standable())
            foreach (var next in Enumerable.Range(0, 6).Select(hex.Neighbour).Where(field.CanStand))
            {
                Vector3 a = _footing.At(hex), b = _footing.At(next), way = ((b - a) with { Y = 0 }).Normalized(), side = way.Cross(Vector3.Up);
                if (Mathf.Abs(b.Y - a.Y) > 0.7f || _solids.First(a + Vector3.Up * 1.3f, b - a, 1f) is not null || _solids.First(a + Vector3.Up * 0.9f, b - a, 1f) is not null) continue;
                bool Tall(Vector3 from, Vector3 to, float far) => _solids.First(from + Vector3.Up * 1.3f, to, far) is not null;
                bool Short(Vector3 from, Vector3 to, float far) => _solids.First(from + Vector3.Up * 0.35f, to, far) is not null;
                var kind = Mathf.Abs(b.Y - a.Y) > 0.12f ? b.Y > a.Y ? "uphill" : "downhill"
                    : Tall(b, way, 0.9f) ? "wall-ahead"
                    : Tall(b, side, 0.7f) || Tall(b, -side, 0.7f) || Tall(a, side, 0.7f) || Tall(a, -side, 0.7f) ? "wall-beside"
                    : Short(b, way, 0.9f) ? "crate-ahead"
                    : Short(b, side, 0.7f) || Short(b, -side, 0.7f) ? "crate-beside"
                    : "open";
                if (!kinds.TryGetValue(kind, out var list)) kinds[kind] = list = new();
                list.Add((a, b));
            }

        var luck = new Random(_asked.Seed ?? 1);
        var all = new List<Place>();
        float[] offs = { 0, 60, -60, 30, -100, 100 };
        foreach (var (kind, list) in kinds.OrderBy(k => k.Key))
        {
            GD.Print($"places: {kind} {list.Count}");
            for (var i = 0; i < Math.Min(list.Count, _asked.KnifePlaces); i++)
            {
                var (a, b) = list[luck.Next(list.Count)];
                all.Add(new Place(kind, a, b, offs[i % offs.Length], i % 2 == 0, i % 5 == 4));
            }
        }
        return all;
    }
}
