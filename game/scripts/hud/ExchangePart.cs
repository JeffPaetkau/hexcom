using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>
/// Under the turn strip: who shoots at whom, how, and what came of it. A number that rises from a man says that he was hit;
/// this says by whom, which is what has to be known to answer it.
/// </summary>
public partial class ExchangePart : HudPart
{
    private const float H = 58f, FaceW = 40f, FaceH = 44f, Pad = 7f, Stay = 2.5f, Patience = 8f;

    private Exchange? _now;
    private float _age, _known, _wait;
    private Eased _wide;

    public ExchangePart() => Slide = new Vector2(0, -10);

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

    private float Names() => _now is not { } e ? 0
        : Mathf.Max(HudStyle.Width(Fit(e.Shooter, Strong, 21, 190), Strong, 21) + 34 + HudStyle.Width(Fit(e.Target, Strong, 21, 190), Strong, 21), HudStyle.Width(Fit(e.How, Body, 15, 380), Body, 15));

    private float Told() => _now is not { } e || e.Outcome == ExchangeResult.Pending ? 110f
        : Mathf.Max(110f, HudStyle.Width(e.Result, Strong, 25) + (e.Outcome == ExchangeResult.Down ? 30 : 0));

    private float Width() => Pad + FaceW + 12 + Names() + 12 + FaceW + 18 + Told() + 34;

    public override void Arrange(Vector2 screen)
    {
        var width = Mathf.Round(_wide.Value);
        Home = new Rect2(Mathf.Round((screen.X - width) / 2f), 120, width, H);
        Glass.Place(new Rect2(0, 0, width, H));
        Glass.Cut = new Vector4(0, 12, 0, 12);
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
        Color Side(bool ours) => ours ? Cyan : Red;

        var x = Pad;
        // Somebody unseen has no face, which is not the same as a face that has not been drawn yet.
        Portrait(new Rect2(x, Pad, FaceW, FaceH), e.ShooterPortrait, "", !e.ShooterOurs, e.ShooterPortrait is null && !e.ShooterOurs && !Hud.StandIns, Side(e.ShooterOurs).Fade(0.7f), 7, into);
        x += FaceW + 12;

        var names = Names();
        var shooter = Fit(e.Shooter, Strong, 21, 190);
        var target = Fit(e.Target, Strong, 21, 190);
        var both = HudStyle.Width(shooter, Strong, 21) + 34 + HudStyle.Width(target, Strong, 21);
        var at = x + (names - both) / 2f - (1 - into) * 12;
        at += this.Words(new Vector2(at, 6), shooter, Strong, 21, Side(e.ShooterOurs).Fade(into));
        this.Icon("arrow", new Vector2(at + 17, 19), 17, Ink.Fade(into));
        this.Words(new Vector2(at + 34, 6), target, Strong, 21, Side(hurtOurs).Fade(into));
        this.WordsMid(new Vector2(x + names / 2f, 33), Fit(e.How, Body, 15, 380), Body, 15, Soft.Fade(into));
        x += names + 12;

        Portrait(new Rect2(x, Pad, FaceW, FaceH), e.TargetPortrait, "", !hurtOurs, false, Side(hurtOurs).Fade(0.7f), 7, into);
        x += FaceW + 18;

        // The result has a field of its own, in the colour of what it means for us.
        var room = Mathf.Max(0, Home.Size.X - x);
        if (e.Outcome == ExchangeResult.Pending)
        {
            DrawRect(new Rect2(x, 10, 1, H - 20), Hair);
            for (var i = 0; i < 3; i++)
                this.Fill(Hexagon(new Vector2(x + room / 2f + (i - 1) * 18, H / 2f), 4), Soft.Fade(0.25f + 0.65f * Mathf.Max(0, Mathf.Sin(_age * 7f - i * 0.9f))));
            return;
        }
        var colour = e.Outcome == ExchangeResult.Miss ? Soft : hurtOurs ? (e.Outcome == ExchangeResult.Down ? Red : Orange) : Good;
        var flash = 1f - Mathf.Clamp(_known / 0.4f, 0, 1);
        var field = Cut(new Rect2(x, 0, room, H), 0, 12, 0, 0);
        this.Fill(field, colour.Fade((e.Outcome == ExchangeResult.Down ? 0.3f : e.Outcome == ExchangeResult.Miss ? 0.07f : 0.15f) + 0.5f * flash));
        DrawRect(new Rect2(x, 0, 2, H), colour.Fade(0.9f));
        var skull = e.Outcome == ExchangeResult.Down ? 30f : 0;
        var wide = HudStyle.Width(e.Result, Strong, 25) + skull;
        var from = x + 1 + (room - wide) / 2f;
        if (skull > 0) this.Icon("down", new Vector2(from + 11, H / 2f), 23, Ink);
        this.Words(new Vector2(from + skull, H / 2f - 14), e.Result, Strong, 25, e.Outcome == ExchangeResult.Miss ? new Color(0.8f, 0.88f, 0.9f) : Ink);
    }
}
