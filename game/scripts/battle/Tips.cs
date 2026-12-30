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
        ["move"] = ("Click the ground to walk", "He goes at once. Inside the inner line he still has points saved for reactions afterwards. A right click turns him."),
        ["keys"] = ("W, A, D and S walk him", "W and S go where he looks and back, A and D aside. He walks as long as you hold the key, and stops when there is something to see. Hold Q or E to look round a corner to the left or right, or in at a shut door. The wheel changes his pace. M shows the ground from above, where a click sends him."),
        ["end"] = ("Points you keep are not lost", "Most of what is left at the end of a turn is saved for reactions while others move."),
        ["guard"] = ("He does not know yet", "The mark over his head shows what he makes of you. Out of his sight, behind him and crouched, you can get close."),
        ["noticed"] = ("Somebody is on to you", "He tells the others by shout or radio. Stop him first, or be somewhere else when they come looking."),
        ["smoke"] = ("Smoke breaks their view of you", "7 or T, look at the ground between him and you, and click. For three rounds nobody sees through it, you neither, but bullets still pass. Then move."),
        ["reaction"] = ("Act during his move", "The bar is his move in seconds. Each answer lands where its line ends: quick ones catch him in the open."),
        ["see"] = ("Back to his eyes", "M puts the camera behind his head again: you see what he sees. Hold M for a glance at the other view."),
        ["look"] = ("The mouse looks for him", "Move it and he turns his head, which costs nothing. Further round his body has to come along, a point at a time. W goes where you look. Every button has its key; tap Alt for the pointer."),
        ["core"] = ("Any of the marked exits will do", "Whoever carries the core has to get out. The others should leave too."),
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
