using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Game.Interface;
using Hexcom.Rules.Battles;
using Awareness = Hexcom.Rules.Battles.Awareness;

namespace Hexcom.Game.Play;

/// <summary>A few words to somebody who has not played before, each at the moment it is of use and never again.</summary>
public sealed class Tips
{
    private static readonly Dictionary<string, (string Title, string Text)> Words = new()
    {
        ["move"] = ("Left click chooses, right click goes", "Left click one of the four, or F1 to F4; right click the ground to send him there. When you are done with all of them: End turn, or Backspace."),
        ["look"] = ("Turn and tilt the view", "Q and E turn it, Page Up and Page Down tilt it. Or hold Alt and move the mouse. Home puts it back."),
        ["end"] = ("Points you keep are not lost", "Most of what is left at the end of a turn is saved for reactions while others move."),
        ["guard"] = ("He does not know yet", "The mark over his head shows what he makes of you. Out of his sight, and behind him if you sneak, you can get close."),
        ["noticed"] = ("Somebody is on to you", "He tells the others by shout or radio. Stop him first, or be somewhere else when they come looking."),
        ["smoke"] = ("Smoke breaks their view of you", "7 or T, point between him and you, and click. For three rounds nobody sees through it, you neither, but bullets still pass. Then move."),
        ["reaction"] = ("Act during his move", "The bar is his move in seconds. Each answer lands where its line ends: quick ones catch him in the open."),
        ["core"] = ("Any of the marked exits will do", "Whoever carries the core has to get out. The others should leave too."),
        ["pace"] = ("Crouch to sneak, stand to walk or run", "9 gets him down or up and costs points; point at the button to see how far he would get then. Crouching he sneaks, slow and hardly heard. Standing, H changes between walk and run."),
    };

    private readonly BattleHud _hud;
    private readonly Settings _settings;
    private ulong _said;
    private string? _up;

    public Tips(BattleHud hud, Settings settings) => (_hud, _settings) = (hud, settings);

    /// <summary>Set for a battle entered in the middle.</summary>
    public bool Silent { get; init; }

    public void Say(string id)
    {
        if (Silent) return;
        // One at a time: what is up now is not taken away before it can be read, except by what cannot wait.
        if (id is not ("reaction" or "noticed") && Godot.Time.GetTicksMsec() - _said < 14000 && _said > 0) return;
        if (!_settings.Tips || !Words.TryGetValue(id, out var tip) || !_settings.TipsSeen.Add(id)) return;
        _said = Godot.Time.GetTicksMsec();
        _up = id;
        _hud.ShowTip(tip.Title, tip.Text, id: id);
        _settings.Save();
    }

    /// <summary>For a picture: this one now, whatever has been said.</summary>
    public void Show(string id)
    {
        if (Words.TryGetValue(id, out var tip)) _hud.ShowTip(tip.Title, tip.Text, id: id);
    }

    /// <summary>The player has just done what a tip was about: it has nothing more to say.</summary>
    public void Done(string id)
    {
        _settings.TipsSeen.Add(id);
        if (_up != id) return;
        _up = null;
        _said = 0;
        _hud.HideTip(id);
    }

    /// <summary>Its moment has passed while it was up: it goes, and has been said.</summary>
    private void Gone(string id)
    {
        if (_up == id) Done(id);
    }

    /// <summary>The start of one of ours' turn. How to choose and send is for the first round: whoever comes to the second has found out.</summary>
    public void Opens(int round, bool pressed, bool spent)
    {
        if (round > 1) Gone("move");
        if (pressed) Say("smoke");
        else if (spent) Say("end");
        else if (round == 1 && !_settings.TipsSeen.Contains("move")) Say("move");
        // To whoever has played before as well, once: for a long time nothing said that it can be tilted.
        else Say("look");
    }

    /// <summary>What an event just shown calls for.</summary>
    public void Heed(BattleEvent e, Stage stage)
    {
        switch (e)
        {
            // The first who knows, not the fifth in the middle of a fight.
            case ContactChanged c when stage.IsOurs(c.Observer) && c.Contact.Mind.Awareness is Awareness.Alerted:
                Gone("guard");
                if (stage.Contacts.All(o => o.Subject == c.Contact.Subject || o.Mind.Awareness is not Awareness.Alerted)) Say("noticed");
                break;
            case ContactChanged c when stage.Hidden && stage.IsOurs(c.Observer) && Cast.Drawn(c.Contact) && c.Contact.Mind.Awareness is Awareness.Unaware: Say("guard"); break;
            case MoveEnded m when stage.IsOurs(m.Soldier): Say("pace"); break;
            case StanceChanged s when stage.IsOurs(s.Soldier) && _up == "pace": Done("pace"); break;
            case CoreTaken c when stage.IsOurs(c.By): Say("core"); break;
        }
    }
}
