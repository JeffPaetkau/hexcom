using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Game.Interface;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

/// <summary>A few words to somebody who has not played before, each at the moment it is of use and never again.</summary>
public sealed class Tips
{
    private static readonly Dictionary<string, (string Title, string Text)> Words = new()
    {
        ["move"] = ("Click the ground to walk", "He goes at once. Inside the inner line he still banks points for reactions afterwards. Hold the right button to turn him."),
        ["end"] = ("Points you keep are not lost", "Most of what is left at the end of a turn is banked, and pays for reactions while others move."),
        ["guard"] = ("He does not know yet", "The mark over his head shows what he makes of you. Out of his sight, behind him and crouched, you can get close."),
        ["noticed"] = ("Somebody is on to you", "He tells the others by shout or radio. Stop him first, or be somewhere else when they come looking."),
        ["reaction"] = ("Act during his move", "The bar is his move in seconds. Each answer lands where its line ends: quick ones catch him in the open."),
        ["core"] = ("Any of the marked exits will do", "Whoever carries the core has to get out. The others should leave too."),
    };

    private readonly BattleHud _hud;
    private readonly Settings _settings;
    private ulong _said;

    public Tips(BattleHud hud, Settings settings) => (_hud, _settings) = (hud, settings);

    public void Say(string id)
    {
        // One at a time: what is up now is not taken away before it can be read, except by what cannot wait.
        if (id is not ("reaction" or "noticed") && Godot.Time.GetTicksMsec() - _said < 14000 && _said > 0) return;
        if (!_settings.Tips || !Words.TryGetValue(id, out var tip) || !_settings.TipsSeen.Add(id)) return;
        _said = Godot.Time.GetTicksMsec();
        _hud.ShowTip(tip.Title, tip.Text);
        _settings.Save();
    }

    /// <summary>What an event just shown calls for.</summary>
    public void Heed(BattleEvent e, Stage stage)
    {
        switch (e)
        {
            case ContactChanged c when stage.IsOurs(c.Observer) && c.Contact.Mind.Noticed is >= Rung.Searching: Say("noticed"); break;
            case ContactChanged c when stage.IsOurs(c.Observer) && Cast.Drawn(c.Contact): Say("guard"); break;
            case CoreTaken c when stage.IsOurs(c.By): Say("core"); break;
        }
    }
}
