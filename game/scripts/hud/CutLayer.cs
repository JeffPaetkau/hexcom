using System.Collections.Generic;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>
/// What is left of the interface while the picture is cut to a shot: two dark bars, in the lower one who fires at whom, and beside whoever is hit what it came to.
/// A layer of its own, because the one it hangs on is hidden meanwhile and a layer does not hide those below it.
/// </summary>
public sealed partial class CutLayer : CanvasLayer
{
    private readonly CutArt _art;

    public CutLayer() : this(null!) { }

    internal CutLayer(BattleHud hud)
    {
        Layer = 11;
        AddChild(_art = new CutArt(hud));
    }

    /// <summary>For tests: what is written now, before the shot and after it.</summary>
    internal string Line => _art.Line;
    internal string Result => _art.Result;

    internal void On(bool on) => _art.On(on);
    internal void Before(Exchange e) => _art.Before(e);
    internal void Sights(string who, string whom, int metres, string where) => _art.Sights(who, whom, metres, where);
    internal void Fired() => _art.Fired();
    internal void After(Exchange e) => _art.After(e);
    internal void Hurt(HudHurt hurt) => _art.Hurt(hurt);
    internal void Clear() => _art.Clear();

    /// <summary>For a picture: the bars are in and the words up.</summary>
    internal void Settle(float since) => _art.Settle(since);

    private sealed partial class CutArt : Control
    {
        private const float Bar = 46f, Close = 0.2f, Fades = 0.25f;

        private readonly BattleHud _hud = null!;
        private readonly List<(HudHurt What, float Age)> _marks = new();
        private Exchange? _before;
        private List<Word>? _sight;
        private bool _on;
        private float _bars, _line, _fired = -1;

        public CutArt() { }

        public CutArt(BattleHud hud)
        {
            _hud = hud;
            MouseFilter = MouseFilterEnum.Ignore;
            Visible = false;
        }

        public string Line => Said() is { } words && _fired < 0 ? string.Join("", words.ConvertAll(w => w.Text)) : "";

        private List<Word>? Said() => _sight ?? (_before is { } e ? Words(e) : null);
        public string Result => _marks.Count == 0 ? "" : Told(_marks[^1].What);

        public void On(bool on)
        {
            if (on == _on) return;
            _on = on;
            // With the picture it was of everything that was said in it is gone at once; only the bars still draw back.
            if (!on) { _marks.Clear(); (_before, _sight) = (null, null); }
        }

        public void Clear() { _marks.Clear(); (_before, _sight) = (null, null); _on = false; _bars = 0; }

        public void Before(Exchange e) { _marks.Clear(); (_before, _sight, _fired, _line) = (e, null, -1, 0); }

        public void Sights(string who, string whom, int metres, string where)
        {
            _marks.Clear();
            (_before, _fired, _line) = (null, -1, 0);
            _sight = new() { new(who, Strong, 21, Ours), new(" sees ", Body, 19, Soft), new(Within(whom), Strong, 21, Theirs), new($", {metres} m{(where.Length > 0 ? $", {where}" : "")}", Body, 19, Soft) };
        }

        public void Fired() { if (_fired < 0) _fired = 0; }

        public void After(Exchange e)
        {
            // Of somebody nobody sees nothing is said, not even that nothing was seen.
            if (!_on || e.Outcome == ExchangeResult.Pending || e.TargetHead is not { } at) return;
            var ours = e.TargetOurs ?? !e.ShooterOurs;
            Hurt(new HudHurt(at, e.Damage, e.Outcome, ours) { Before = e.HpBefore, Most = e.HpMax, From = e.ShooterAt, Name = _before is { } b && b.Target != e.Target ? e.Target : null });
        }

        public void Hurt(HudHurt hurt) { if (_on) _marks.Add((hurt, 0)); }

        public void Settle(float since)
        {
            (_bars, _line) = (_on ? 1 : 0, 1);
            for (var i = 0; i < _marks.Count; i++) _marks[i] = (_marks[i].What, since);
            QueueRedraw();
        }

        public override void _Process(double delta)
        {
            var step = Mathf.Min((float)delta, 0.05f);
            if (_hud.PageOpen && !_on) _bars = 0;
            _bars = Mathf.MoveToward(_bars, _on ? 1 : 0, step / Close);
            _line += step;
            if (_fired >= 0) _fired += step;
            for (var i = 0; i < _marks.Count; i++) _marks[i] = (_marks[i].What, _marks[i].Age + step);
            Visible = _bars > 0;
            if (!Visible) return;
            Size = _hud.Screen;
            QueueRedraw();
        }

        public override void _Draw()
        {
            var screen = _hud.Screen;
            var deep = Bar * (1f - Mathf.Pow(1f - _bars, 3));
            DrawRect(new Rect2(0, 0, screen.X, deep), Black);
            DrawRect(new Rect2(0, screen.Y - deep, screen.X, deep), Black);
            if (Said() is { } words) PaintLine(words, new Vector2(screen.X / 2f, screen.Y - deep + Bar / 2f));
            foreach (var (what, age) in _marks) PaintMark(what, age, screen);
        }

        private static readonly Color Black = new(0.02f, 0.022f, 0.025f);

        private readonly record struct Word(string Text, Font Font, int Size, Color Colour);

        /// <summary>Of ours all that was decided on; of theirs only that he fires and at whom.</summary>
        private static List<Word> Words(Exchange e)
        {
            var words = new List<Word> { new(e.Shooter, Strong, 21, e.ShooterOurs ? Ours : Theirs) };
            if (!e.ShooterOurs)
            {
                words.Add(new(" fires at ", Body, 19, Soft));
                words.Add(new(Within(e.Target), Strong, 21, e.TargetOurs == false ? Theirs : Ours));
                return words;
            }
            words.Add(new(" at ", Body, 19, Soft));
            words.Add(new(Within(e.Target), Strong, 21, e.TargetOurs == true ? Ours : Theirs));
            if (e.Mode is { } mode) words.Add(new($", {mode}", Body, 19, Soft));
            if (e.Chance is { } chance) words.Add(new($"   {Percent(chance)}", Strong, 24, OfChance(chance)));
            return words;
        }

        private void PaintLine(List<Word> words, Vector2 middle)
        {
            var seen = Mathf.Clamp((_line - 0.08f) / 0.15f, 0, 1) * (_fired < 0 ? 1 : 1 - Mathf.Clamp(_fired / Fades, 0, 1));
            if (seen <= 0) return;
            var wide = 0f;
            foreach (var w in words) wide += HudStyle.Width(w.Text, w.Font, w.Size);
            var x = Mathf.Round(middle.X - wide / 2f);
            foreach (var w in words) x += this.Words(new Vector2(x, middle.Y - w.Size * 0.66f), w.Text, w.Font, w.Size, w.Colour.Fade(seen));
        }

        /// <summary>"The watchman" in the middle of a sentence.</summary>
        private static string Within(string name) => name.StartsWith("The ") ? "the " + name[4..] : name;

        private static string Told(HudHurt h)
        {
            var word = h.Outcome switch { ExchangeResult.Miss => "Miss", ExchangeResult.Down => h.Ours ? "Down" : "Killed", _ => "Hit" };
            if (h.Name is { } name) word = h.Outcome == ExchangeResult.Hit ? $"Hit {Within(name)}" : $"{name}: {char.ToLowerInvariant(word[0])}{word[1..]}";
            return h.Outcome == ExchangeResult.Hit && h.Damage > 0 ? $"{word} {h.Damage}" : word;
        }

        /// <summary>Beside him at the height of his head, on the side away from whoever fired, so that it lies on neither.</summary>
        private void PaintMark(HudHurt h, float age, Vector2 screen)
        {
            if (_hud.Lens is not { } lens || !BattleHud.Put(lens, new Rect2(Vector2.Zero, screen), h.At + Vector3.Down * 0.15f, out var at)) return;
            // How large he is in the picture says how far beside him is beside him.
            BattleHud.Put(lens, new Rect2(Vector2.Zero, screen), h.At + Vector3.Down * 0.15f + lens.GlobalBasis.X * 0.36f, out var beside);
            var off = Mathf.Clamp(Mathf.Abs(beside.X - at.X), 20, 170) + 10;
            var words = Told(h);
            const int size = 38;
            // A miss has changed nothing of his health.
            var pips = h is { Most: > 0, Before: not null, Outcome: not ExchangeResult.Miss };
            var wide = Mathf.Max(HudStyle.Width(words, Strong, size), pips ? 132 : 0);
            var right = h.From is { } from && BattleHud.Put(lens, new Rect2(Vector2.Zero, screen), from, out var shooter) ? shooter.X <= at.X : at.X < screen.X * 0.6f;
            if (right && at.X + off + wide > screen.X - 30) right = false;
            if (!right && at.X - off - wide < 30) right = true;
            var x = Mathf.Round(right ? at.X + off : at.X - off - wide);
            var y = Mathf.Round(Mathf.Clamp(at.Y - 22, Bar + 12, screen.Y - Bar - 80));

            var into = 1f - Mathf.Pow(1f - Mathf.Clamp(age / 0.12f, 0, 1), 3);
            var colour = h.Outcome == ExchangeResult.Miss ? Ink : h.Ours ? h.Outcome == ExchangeResult.Down ? Red : Orange : Good;
            this.Shade(new Rect2(x - 40, y - 8, wide + 80, pips ? 76 : 60), 0.55f * into);
            this.Words(new Vector2(x + (1 - into) * (right ? -14 : 14), y), words, Strong, size, colour.Fade(into));
            if (!pips) return;
            // What he had stands red for a moment, and then is gone.
            var gone = Mathf.Clamp((age - 0.35f) / 0.3f, 0, 1);
            TagLayer.PipsHit(this, new Rect2(x, y + 50, 132, 8), h.Before!.Value, h.Damage, h.Damage, h.Most!.Value, (h.Ours ? Ours : Theirs).Fade(into), Red.Fade(into), 1 - gone);
        }
    }
}
