using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Game.Interface;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// For --keys-test: Alt gives the pointer and keeps it, and whatever can be clicked can be done by a key. Keys and clicks are made up as events.
public sealed partial class HandTest
{
    private async Task Tapped()
    {
        await Press(Key.Alt);
        await Frames(6);
    }

    /// <summary>By the clock on the wall: without a screen the game's own runs ahead of it, and a tap is measured by the wall's.</summary>
    private async Task Really(ulong ms)
    {
        for (var from = Time.GetTicksMsec(); Time.GetTicksMsec() - from < ms;) await Frames(1);
    }

    /// <summary>A question: Tab goes through the answers as if they were pointed at, and the last of them is given by Space.</summary>
    private async Task Weighed()
    {
        var all = _hud.State.Reaction!.Options.Count(o => o.Refusal is null) + 1;
        var seen = new List<string>();
        for (var i = 0; i < all; i++)
        {
            await Press(Key.Tab);
            if (_hud.ReactionHot is { } hot) seen.Add(hot);
        }
        await Press(Key.Tab);
        await Film("question");
        var (meant, given) = (_hud.ReactionHot, "nothing");
        void Heard(string? id) => given = id ?? "hold";
        _hud.ReactionAnswered += Heard;
        await Press(Key.Space);
        _hud.ReactionAnswered -= Heard;
        Check($"Tab goes through the {all} answers and Space gives the one that is lit", seen.Distinct().Count() == all && given == meant, $"{string.Join(" ", seen)}; {meant}, given {given}");
    }

    private async Task ByKeys()
    {
        await Frames(90);
        var me = _referee.View.Active!;
        var (at, points) = (me.Hex, me.Ap);
        string How() => $"caught {_look.Caught}, kept {_look.Kept}, {_intent.Mode}, {me.Ap} of {points}, over {_hud.UnderCursor}, page {_hud.PageOpen}, holds {_camera.Holder is HeadCamera { Holding: true }} {(_camera.Holder as HeadCamera)?.Whom} for {_intent.Active}, elsewhere {_look.Elsewhere}, split {_hud.Split}";
        Check("on our turn the mouse looks and the bar is the keyboard's", _look.Caught && _hud.Caught, How());
        await Film("keys");

        await Tapped();
        await Frames(60);
        Check("a tap of Alt gives the pointer and leaves it there, in the middle of the bar", !_look.Caught && _look.Kept && _hud.UnderCursor.StartsWith(nameof(ActionBar)), How());
        await Film("pointer");
        await Click(_hud.PlaceOf("overwatch"));
        await Frames(6);
        Check("what is clicked on the bar is chosen, and he looks again", _look.Caught && _intent.Mode == Mode.Overwatch, How());
        await Press(Key.Escape);
        await Frames(6);

        if (_hud.State.Actions.FirstOrDefault(a => a.Refusal is not null) is { } grey)
        {
            await Tapped();
            await Click(_hud.PlaceOf(grey.Id));
            await Frames(6);
            Check($"what he cannot do now leaves the pointer: {grey.Id}", _look.Kept, How());
            await Tapped();
        }
        else
        {
            await Tapped();
            await Tapped();
        }
        Check("a second tap puts it away", _look.Caught && !_look.Kept, How());

        await Tapped();
        await Click(new Vector2(800f, 330f));
        await Frames(6);
        Check("a click into the picture puts it away and orders nothing", _look.Caught && _intent.Mode == Mode.Move && me.Ap == points && me.Hex == at && _intent.Open, How());

        Button(Key.Alt, true);
        await Really(500);
        var held = !_look.Caught;
        Button(Key.Alt, false);
        await Frames(6);
        Check("held, it is there for as long", held && _look.Caught && !_look.Kept, How());

        // To another window and back: Windows keeps the Tab to itself, and Alt comes up there or here.
        Button(Key.Alt, true);
        await Frames(3);
        _look.Notification((int)NotificationApplicationFocusOut);
        _look.Elsewhere = true;
        await Frames(10);
        var there = !_look.Caught && !_look.Kept;
        _look.Elsewhere = false;
        await Frames(3);
        Button(Key.Alt, false);
        await Frames(6);
        Check("Alt and Tab away and back: he looks, and no pointer is left over", there && _look.Caught && !_look.Kept, $"{there}, {How()}");
        await Tapped();
        _look.Notification((int)NotificationApplicationFocusOut);
        await Frames(6);
        Check("nor if it had been out", _look.Caught && !_look.Kept, How());
        Button(Key.Alt, true);
        await Press(Key.Enter);
        Button(Key.Alt, false);
        await Frames(6);
        Check("Alt with another key is no tap", _look.Caught && !_look.Kept, How());

        await Bar(me);

        var was = Drawn(me.Id);
        await Tapped();
        await Press(Key.W);
        var walks = _look.Caught;
        await Told();
        await Frames(30);
        Check("W puts it away and is a step all the same", walks && !_look.Kept && (Flat(Drawn(me.Id) - was) > 0.03f || _intent.Next is { Armed: true } || _intent.Next?.Plan.Allowed == false), $"{walks}, {Flat(Drawn(me.Id) - was):0.00} m, {How()}");
        if (_intent.Mode != Mode.Move) await Press(Key.Escape);

        foreach (var page in new[] { "", "options", "controls", "credits" })
        {
            await Press(Key.Escape);
            await Frames(20);
            if (page != "") await To(page, true);
            await Page(page == "" ? "the menu" : page);
            for (var i = 0; i < 3 && _hud.PageOpen; i++) await Press(Key.Escape);
            await Frames(20);
        }

        var before = _referee.View.Active!.Id;
        await Really(500);
        await Press(Key.Backspace);
        await Frames(10);
        Check("Backspace ends the turn", _referee.View.Active?.Id != before || _referee.Busy, How());

        _hud.OpenDebrief(new DebriefView { Outcome = Outcome.Won, Verdict = "Core taken", Account = new[] { new AccountRound(1, "Nothing yet", Array.Empty<AccountLine>()) } });
        await Really(1300);
        await Page("the end");
        await Press(Key.K);
        await Frames(10);
        await Page("what they knew");
        await Press(Key.Escape);
        await Frames(6);
        Check("and Escape goes back from it", _hud.PageHas.Zones.Contains("retry"));
        _hud.CloseDebrief();
    }

    /// <summary>Everything on the bar, the paces, the order of play and the end of the turn.</summary>
    private async Task Bar(Soldier me)
    {
        var asked = new List<string>();
        void Heard(string id) => asked.Add(id);
        _hud.ActionChosen += Heard;
        var without = new List<string>();
        // What costs points at once is tried last, and only looked up.
        foreach (var action in _hud.State.Actions.ToList())
        {
            var key = ActionBar.KeyOf(action.Kind);
            if (key == "") { without.Add(action.Id); continue; }
            if (action.Refusal is not null || action.Kind is ActionKind.Crouch or ActionKind.Stand or ActionKind.Reload or ActionKind.CallIn or ActionKind.Door or ActionKind.Use or ActionKind.Leave or ActionKind.TakeCore) continue;
            asked.Clear();
            await Press(char.IsDigit(key[0]) ? Key.Key0 + (key[0] - '0') : OS.FindKeycodeFromString(key));
            if (!asked.Contains(action.Id)) without.Add($"{action.Id} by {key}");
            for (var i = 0; i < 2 && _intent.Mode != Mode.Move; i++) await Press(Key.Escape);
        }
        _hud.ActionChosen -= Heard;
        Check($"each of {_hud.State.Actions.Count} buttons has its key and it does the same", without.Count == 0 && !_hud.PageOpen, string.Join(", ", without));

        var paces = new List<string>();
        for (var i = 0; i < 3; i++) { await Press(Key.H); await Frames(4); paces.Add($"{_intent.Pace}"); }
        Check("H goes through the paces", paces.Distinct().Count() == 3, string.Join(", ", paces));

        var slots = _hud.State.Order.Where(s => !s.Unfound).Select(s => s.Id).Distinct().ToList();
        var named = new List<string>();
        void Pointed(string? id) { if (id is not null) named.Add(id); }
        _hud.UnitHovered += Pointed;
        for (var i = 0; i < slots.Count; i++) { await Press(Key.O); await Frames(3); }
        if (slots.Count > 0) await Film("order");
        _hud.UnitHovered -= Pointed;
        Check($"O names everybody in the order of play, {slots.Count}", slots.All(named.Contains), string.Join(" ", named));
        await Press(Key.Escape);
        Check("and Escape lets them be without the menu", !_hud.PageOpen);
    }

    /// <summary>Down the page until its focus stands on that.</summary>
    private async Task To(string id, bool press)
    {
        for (var i = 0; i < 40 && _hud.PageHas.Focus != id; i++) await Press(Key.Down);
        if (press) await Press(Key.Enter);
        await Frames(10);
    }

    /// <summary>Whatever can be clicked on a page can be got to by a key.</summary>
    private async Task Page(string name)
    {
        var got = new HashSet<string>();
        for (var i = 0; i < 40; i++)
        {
            await Press(Key.Tab);
            if (_hud.PageHas.Focus is { } focus && !got.Add(focus)) break;
        }
        // With the menu's button lit Space would open that.
        if (_hud.PageHas.Focus == "menu") await Press(Key.Tab);
        // Choices of one line are gone through with left and right; the ways in have their letters and up and down; the bar at the side is scrolled by keys, and Escape goes back.
        var left = _hud.PageHas.Zones.Where(z => !got.Any(z.StartsWith) && !z.StartsWith("way:") && z is not ("bar" or "back")).ToList();
        Check($"every place on {name} can be got to by a key, {_hud.PageHas.Zones.Length}", _hud.PageHas.Zones.Length > 0 && left.Count == 0, string.Join(", ", left));
    }
}
