using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>
/// Under the turn strip: who shoots at whom, how, and what came of it. A number that rises from a man says that he was hit;
/// this says by whom, which is what has to be known to answer it.
/// </summary>
public partial class ExchangePart : HudPart
{
    private const float H = 44f, Pad = 14f, Stay = 2.5f, Patience = 8f;

    private Exchange? _now;
    private float _age, _known, _wait;
    private Eased _wide;

    public ExchangePart() => Slide = new Vector2(0, -10);

    protected override bool OverViews => true;

    public override bool Solid => false;

    // It goes by its own clock, not by the state.
    protected override bool Wants(HudState s) => Wanted;

    public void Say(Exchange e)
    {
        var up = Wanted && Visible;
        _now = e;
        _age = _known = _wait = 0;
        // One that follows another takes its place at once; only the words come in afresh.
        if (!up) { Restart(); _wide.Snap(Width()); }
        Wanted = true;
        Dirty();
    }

    /// <summary>The same exchange with its result. If it has gone meanwhile it comes back, since the result is what matters.</summary>
    public void Tell(Exchange e)
    {
        if (!Wanted || _now is null) { Say(e); return; }
        if (_now.Outcome != e.Outcome || _now.Result != e.Result) _known = 0;
        _now = e;
        Dirty();
    }

    public void Clear() { Wanted = false; Reset(); }

    private void Reset() { _now = null; Restart(); }

    private const float To = 26f;

    private float Names() => _now is not { } e ? 0
        : Mathf.Max(HudStyle.Width(Fit(e.Shooter, Strong, 17, 190), Strong, 17) + To + HudStyle.Width(Fit(e.Target, Strong, 17, 190), Strong, 17), HudStyle.Width(Fit(e.How, Body, 14, 380), Body, 14));

    private float Told() => _now is not { } e || e.Outcome == ExchangeResult.Pending ? 80f
        : Mathf.Max(80f, HudStyle.Width(e.Result, Strong, 18));

    private float Width() => Pad + Names() + Pad + 1 + Pad + Told() + Pad;

    public override void Arrange(Vector2 screen)
    {
        var width = Mathf.Round(_wide.Value);
        Home = new Rect2(Mathf.Round((screen.X - width) / 2f), BattleHud.Ceiling + 2, width, H);
        Glass.Place(new Rect2(0, 0, width, H));
    }

    protected override bool Animate(float delta)
    {
        if (_now is not { } e) return false;
        _wide.Goal = Width();
        _wide.Step(delta, 20f);
        // Nobody reads it behind a page, so its time stands still there.
        if (!Hud.PageOpen)
        {
            _age += delta;
            if (e.Outcome == ExchangeResult.Pending) _wait += delta; else _known += delta;
        }
        // A result that never comes must not leave it there for good.
        if (_known > Stay || _wait > Patience) Wanted = false;
        return true;
    }

    public override void Settle()
    {
        if (_now is not null) { _wide.Snap(Width()); _age = 1; _known = _now.Outcome == ExchangeResult.Pending ? 0 : 1; }
        base.Settle();
    }

    protected override void Paint()
    {
        if (_now is not { } e) return;
        var into = 1f - Mathf.Pow(1f - Mathf.Clamp(_age / 0.16f, 0, 1), 3);
        var hurtOurs = e.TargetOurs ?? !e.ShooterOurs;
        Color Side(bool ours) => ours ? Ours : Theirs;

        var names = Names();
        var shooter = Fit(e.Shooter, Strong, 17, 190);
        var at = Pad + this.Words(new Vector2(Pad, 5), shooter, Strong, 17, Side(e.ShooterOurs).Fade(into));
        this.Words(new Vector2(at + 7, 5), "at", Body, 15, Soft.Fade(into));
        this.Words(new Vector2(at + To, 5), Fit(e.Target, Strong, 17, 190), Strong, 17, Side(hurtOurs).Fade(into));
        this.Words(new Vector2(Pad, 24), Fit(e.How, Body, 14, 380), Body, 14, Soft.Fade(into));

        // The result has a field of its own, in the colour of what it means for us.
        var x = Pad + names + Pad;
        DrawRect(new Rect2(x, 8, 1, H - 16), Hair);
        var middle = x + (Home.Size.X - x) / 2f;
        if (e.Outcome == ExchangeResult.Pending) return;
        var colour = e.Outcome == ExchangeResult.Miss ? Soft : hurtOurs ? (e.Outcome == ExchangeResult.Down ? Red : Orange) : Good;
        this.WordsMid(new Vector2(middle, H / 2f - 10), e.Result, Strong, 18, colour.Fade(Mathf.Clamp(_known / 0.1f, 0, 1)));
    }
}
