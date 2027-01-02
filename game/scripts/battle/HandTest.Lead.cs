using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Game.Interface;
using Hexcom.Rules;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// --lead FOLDER: a raid played from outside by mouse and keys. Words come in FOLDER/ask, one to a line, the answer stands in FOLDER/told, and every order is kept
// in FOLDER/orders.txt: a later run with the same seed, way and difficulty goes on from there. tools/lead.sh does the asking.
public sealed partial class HandTest
{
    private const ulong PatienceDrawn = 120_000, PatienceDark = 1_200_000;

    private int _toldUpTo;

    private static float F(string word) => float.Parse(word, CultureInfo.InvariantCulture);

    private static Key K(string word) => Enum.Parse<Key>(word.Length == 1 && char.IsDigit(word[0]) ? "Key" + word : word, true);

    private async Task Lead(string folder)
    {
        string ask = Path.Combine(folder, "ask"), told = Path.Combine(folder, "told");
        // With --read 10 instead of --skip-briefing: as a player comes to it, with everything made ready meanwhile.
        do await Frames(20); while (_hud.PageOpen || _intent is not { Open: true } && _intent?.Offer is null && _referee.Battle.Phase != Phase.Over);
        _toldUpTo = _referee.View.LogLength;
        // Writing an order down costs 60 ms the first time, which the game itself never spends.
        _ = System.Text.Json.JsonSerializer.Serialize(new MoveOrder(default, default), typeof(MoveOrder));
        File.WriteAllText(Path.Combine(folder, "up"), "");
        for (var idle = Time.GetTicksMsec(); Time.GetTicksMsec() - idle < (DisplayServer.GetName() == "headless" ? PatienceDark : PatienceDrawn);)
        {
            string[] lines;
            try
            {
                if (!File.Exists(ask)) { await Frames(2); continue; }
                lines = File.ReadAllLines(ask);
                File.Delete(ask);
            }
            catch (IOException) { await Frames(2); continue; }
            var (says, goes) = (new List<string>(), true);
            foreach (var line in lines)
                try { goes &= await Do(line.Split(' ', StringSplitOptions.RemoveEmptyEntries), folder, says.Add); }
                catch (Exception e) { says.Add($"{line}: {e.Message}"); }
            var now = _intent.Offer is not null ? "A QUESTION" : _intent.Open ? "our order" : _referee.Battle.Phase == Phase.Over ? "over" : "not ours";
            says.Add($"round {_stage.Round}, {now}, chosen {_stage.OwnOf(_stage.Active)?.Name ?? "nobody"}, mode {_intent.Mode}");
            File.WriteAllLines(told + ".part", says);
            File.Move(told + ".part", told, true);
            if (!goes) return;
            idle = Time.GetTicksMsec();
        }
    }

    /// <summary>One line of what is asked. False when it is to leave.</summary>
    private async Task<bool> Do(string[] w, string folder, Action<string> say)
    {
        switch (w.FirstOrDefault())
        {
            case null: break;
            case "quit": return false;
            // By the screen, in its own points, or "here" where the pointer is.
            case "move": await Move(new Vector2(F(w[1]), F(w[2]))); await Frames(12); break;
            case "click": await Click(w[1] == "here" ? _at : new Vector2(F(w[1]), F(w[2]))); await Frames(4); break;
            case "right": await Right(new Vector2(F(w[1]), F(w[2]))); await Frames(4); break;
            case "key": await Press(K(w[1])); await Frames(6); break;
            case "down": Button(K(w[1]), true); await Frames(4); break;
            case "up": Button(K(w[1]), false); await Frames(4); break;
            case "hold": Button(K(w[1]), true); await Really((ulong)(F(w[2]) * 1000)); Button(K(w[1]), false); await Frames(6); break;
            case "camera":
                Input.ActionPress("camera_" + w[1]);
                await Really((ulong)(F(w[2]) * 1000));
                Input.ActionRelease("camera_" + w[1]);
                await Frames(25);
                break;
            case "wheel":
                for (var i = 0; i < Math.Abs(F(w[1])); i++)
                {
                    var turn = F(w[1]) > 0 ? MouseButton.WheelUp : MouseButton.WheelDown;
                    Button(turn, true); await Frames(1);
                    Button(turn, false); await Frames(3);
                }
                await Frames(30);
                break;
            case "frames": await Frames(int.Parse(w[1])); break;
            // By the ground, in metres: "at x,z" points there and "goto x,z" is the right button. Off the screen the camera goes there first, as a hand would take it.
            case "at" or "goto":
            {
                var m = w[1].Split(',').Select(x => (double)F(x)).ToArray();
                var hex = Hex.At(m[0], m[1]);
                if (!OnTheScreen(_intent.PlaceOf(hex))) { _camera.Set(new Vector2((float)hex.Centre.X, (float)hex.Centre.Z)); await Frames(60); }
                await Still();
                if (w[0] == "at") { await Move(OnScreen(hex)); await Frames(15); } else { await Right(OnScreen(hex)); await Frames(4); }
                say($"{w[0]} {w[1]} on the screen at {OnScreen(hex)}");
                break;
            }
            // Until an order or an answer is wanted, at most so many seconds; with a name, a picture every so often on the way.
            case "wait":
            {
                var (from, n, next) = (Time.GetTicksMsec(), 0, 0f);
                await Frames(3);
                float Gone() => (Time.GetTicksMsec() - from) / 1000f;
                while (!(_intent.Open || _intent.Offer is not null || _referee.Battle.Phase == Phase.Over && !_referee.Busy) && Gone() < F(w[1]))
                {
                    if (w.Length > 2 && Gone() >= next) { _pictures.Save(this, Path.Combine(folder, $"{w[2]}-{++n:00}.png"), ""); next += w.Length > 3 ? F(w[3]) : 1f; }
                    await Frames(1);
                }
                say($"waited {Gone():0.0} s, {n} pictures");
                await Frames(25);
                break;
            }
            case "shot": await Frames(2); _pictures.Save(this, Path.Combine(folder, w[1] + ".png"), ""); break;
            // film NAME 40 2: so many pictures, one every so many frames. With HEXCOM_FPS=30 it runs as it would without the saving.
            case "film":
                for (var i = 1; i <= int.Parse(w[2]); i++) { _pictures.Save(this, Path.Combine(folder, $"{w[1]}-{i:000}.png"), ""); await Frames(w.Length > 3 ? int.Parse(w[3]) : 2); }
                break;
            case "say": Screen(say); break;
            case "bar": say("bar: " + string.Join("; ", _hud.State.Actions.Select(a => $"{a.Id} {a.Name}{(a.Pace is { } p ? $" ({p})" : "")} {a.Cost}{(a.Refusal is null ? "" : " NO: " + a.Refusal)}"))); break;
            case "map": Map(w[1].Split(',').Select(int.Parse).ToArray(), say); break;
            // Where he can get to that has cover of these quarters on a side, in metres for "at x,z": "cover 1 3".
            case "cover":
                foreach (var of in w.Skip(1).Select(int.Parse))
                    say($"cover {of}: " + string.Join("; ", (_referee.View.Active is { } walker ? _referee.View.Reach(walker, _intent.Pace).All : []).Select(r => r.Hex).Where(h => Enumerable.Range(0, 6).Any(i => (int)_referee.View.Field.CoverOf(h)[i] == of))
                        .Take(12).Select(h => $"{h.Centre.X:0.0},{h.Centre.Z:0.0} [{string.Join(" ", Enumerable.Range(0, 6).Select(i => (int)_referee.View.Field.CoverOf(h)[i]))}]")));
                break;
            case "log":
                foreach (var e in _referee.View.EventsFrom(_toldUpTo)) say($"  {e.GetType().Name} {e}");
                _toldUpTo = _referee.View.LogLength;
                break;
            // What the squad does not know: only to find out afterwards why something was so.
            case "truth": foreach (var e in _referee.Battle.Log) say($"  {e.GetType().Name} {e}"); break;
            default: say($"what is {w[0]}"); break;
        }
        return true;
    }

    /// <summary>What stands on the screen, in words.</summary>
    private void Screen(Action<string> say)
    {
        var h = _hud.State;
        string At(string id) => _stage.Contacts.FirstOrDefault(c => $"{c.Subject}" == id) is { } c ? $"{c.Place}" : "?";
        say($"heads: {string.Join("; ", h.Heads.Select(x => $"{x.Name} {x.Chance:0%}{x.WhyNot} {x.Awareness}{(x.Flanked ? " flanked" : "")} at {At(x.Id)}"))}");
        say($"ours: {string.Join("; ", _stage.Own.Select(o => $"{o.Name} {o.Hex} hp {o.Hp} ap {o.Ap} bank {o.Bank} {o.Stance}{(o.Held is null ? "" : " held")}{(o.Down ? " DOWN" : o.Left ? " LEFT" : "")} rounds {o.Loaded}"))}");
        say($"eye: {_camera.Lens.GlobalPosition:0.0}, looking at {_camera.Focus:0.0}");
        say($"marks: {string.Join("; ", h.Markers.Select(m => $"{m.Kind} {m.Label} {m.News} {m.Age} at {m.At.X:0},{m.At.Z:0}"))}");
        foreach (var (name, view) in new (string, object?)[] { ("hover", h.Hover), ("target", h.Target), ("question", h.Reaction), ("gas", h.Gas), ("blast", h.Blast), ("smoke", h.Smoke), ("knife", h.Knife), ("mission", h.Mission) })
            if (view is not null) say($"{name}: {InWords(view, 0)}");
    }

    /// <summary>Everything in a record that says something.</summary>
    private static string InWords(object of, int deep)
    {
        var all = new List<string>();
        foreach (var p in of.GetType().GetProperties().Where(p => p.GetIndexParameters().Length == 0 && p.Name != "EqualityContract" && !p.Name.EndsWith("Portrait")))
        {
            var value = p.GetValue(of);
            if (value is null or false or "" or 0 or 0f) continue;
            string Item(object x) => x is string || x.GetType().IsValueType || deep > 1 ? $"{x}" : "{" + InWords(x, deep + 1) + "}";
            if (value is not string && value is IEnumerable many) { if (many.Cast<object>().Select(Item).ToList() is { Count: > 0 } items) all.Add($"{p.Name}=[{string.Join(" | ", items)}]"); }
            else all.Add(value.GetType().IsClass && value is not string && deep < 2 ? $"{p.Name}=({InWords(value, deep + 1)})" : $"{p.Name}={value}");
        }
        return string.Join(", ", all);
    }

    /// <summary>The ground from x0,z0 to x1,z1, a letter to the metre: ours by their first letter, ! in sight, ? where somebody was, # nobody can stand, R and Y noticed there, . in reach, _ indoors.</summary>
    private void Map(int[] v, Action<string> say)
    {
        var field = _referee.View.Field;
        char Letter(Hex hex)
            => _stage.Own.FirstOrDefault(o => o.InPlay && o.Hex == hex) is { } own ? own.Name[0]
                : _stage.Contacts.FirstOrDefault(c => c.Place == hex) is { } c ? c.InView ? '!' : '?'
                : !field.CanStand(hex) ? '#'
                : _intent.NoticedAt(hex) switch { NoticeLevel.Alerted => 'R', NoticeLevel.Suspicious => 'Y', _ => _intent.Reaches(hex) ? '.' : field.BuildingAt(hex) is not null ? '_' : ' ' };
        var across = Enumerable.Range(v[0], v[2] - v[0] + 1).ToList();
        say("      " + string.Concat(across.Select(x => x % 5 == 0 ? x < 0 ? '-' : '+' : ' ')) + $"   x from {v[0]}");
        for (var z = v[1]; z <= v[3]; z++) say($"{z,5} " + string.Concat(across.Select(x => Letter(Hex.At(x, z)))));
    }
}
