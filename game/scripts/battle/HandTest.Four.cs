using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Rules.Battles;
using Side = Hexcom.Rules.Side;

namespace Hexcom.Game.Play;

// For --four-test: his picture shrinks as his turn ends, four are seen while others act, and the next one's grows.
public sealed partial class HandTest
{
    public Func<FourViews> Four { get; init; } = null!;

    private async Task AllFour()
    {
        await Frames(60);
        var four = Four();
        var me = _referee.View.Active!;
        Check("whoever is up has the whole screen", four.Whole == me.Id && _hud.Views.Count == 0 && !four.Blanked, $"{four.Whole} {me.Id}");
        await Film("whole");

        var places = new Dictionary<string, Vector2>();
        int split = 0, wrong = 0, moved = 0, dark = 0, filmed = 0;
        double longest = 0, shrink = 0, shrinking = 0;
        var late = new Dictionary<int, int>();
        for (var turns = 0; turns < 9 && _referee.Battle.Phase != Phase.Over; turns++)
        {
            var who = _referee.View.Active!;
            await ToSignal(GetTree().CreateTimer(0.4), SceneTreeTimer.SignalName.Timeout);
            await Press(Key.Backspace);
            var (wasSplit, began, first, named, shrunk) = (false, Time.GetTicksMsec(), 0ul, false, false);
            while (!(_intent.Open && !four.Changing) && _referee.Battle.Phase != Phase.Over && Time.GetTicksMsec() - began < 60000)
            {
                await Frames(1);
                if (_intent.Offer is { } offer && !four.Changing)
                {
                    Check("asked out of turn he has the whole screen", four.Whole == offer.Reactor && With(offer.Reactor), $"{four.Whole} {offer.Reactor}");
                    await Frames(20);
                    await Film($"asked-{turns}");
                    await ToSignal(GetTree().CreateTimer(0.5), SceneTreeTimer.SignalName.Timeout);
                    await Press(Key.Space);
                    continue;
                }
                if (!four.Split) continue;
                shrinking = wasSplit ? shrinking + GetProcessDeltaTime() : 0;
                if (!wasSplit) first = Time.GetTicksMsec();
                wasSplit = true;
                split++;
                foreach (var frame in _hud.Views)
                {
                    if (frame.Camera is null) dark++;
                    if (frame.Whole > 0) continue;
                    if (places.TryGetValue(frame.Id, out var was) && was != frame.At.Position) moved++;
                    places[frame.Id] = frame.At.Position;
                }
                if (_hud.Views.Count != 4) wrong++;
                foreach (var a in _cast.All.Where(a => a.Side == Side.Hostile && !a.Down))
                {
                    // Until his quarter goes dark whoever was shot down sees what he saw.
                    var due = _stage.Own.Where(o => !four.State(o.Id).Dark && _stage.ContactOf(o.Id, a.Id) is { InView: true }).Aggregate(SiteView.NobodysLayer, (all, o) => all | four.State(o.Id).Bit);
                    if (a.Showing != Showing.Hidden && ((MeshInstance3D)a.Figure.Node.FindChildren("*", nameof(MeshInstance3D), true, false)[0]).Layers != due) late[a.Id] = late.GetValueOrDefault(a.Id) + 1;
                    else late.Remove(a.Id);
                    // What is learnt in a frame is seen in the next.
                    if (late.GetValueOrDefault(a.Id) > 1)
                    {
                        wrong++;
                        var has = ((MeshInstance3D)a.Figure.Node.FindChildren("*", nameof(MeshInstance3D), true, false)[0]).Layers;
                        if (late[a.Id] == 2) GD.Print($"hand: {_stage.NameOf(a.Id)} is in {has:x} and should be in {due:x}; {a.Showing}, held {a.Held}, after {_playback.LastPlayed}");
                    }
                }
                var most = _hud.Views.Max(v => v.Whole);
                if (turns < 2 && first > 0 && !named && most is > 0.3f and < 0.8f) { named = true; await Film($"growing-{turns}"); }
                // Not the first two, of which pictures are taken on the way: that takes longer than all of it.
                if (turns >= 2 && most == 0 && !shrunk) (shrunk, shrink) = (true, Math.Max(shrink, shrinking * 1000));
                if (most == 0 && ++filmed % 40 == 1 && filmed < 400) await Film($"four-{turns}-{filmed / 40}");
                longest = Math.Max(longest, _hud.Views.Count(v => v.Camera is not null) == 0 ? 0 : four.Oldest);
            }
            if (_referee.Battle.Phase == Phase.Over) break;
            await Frames(15);
            var next = _referee.View.Active!;
            Check("then the next one's fills it", four.Whole == next.Id && With(next.Id) && _hud.Views.Count == 0 && !four.Blanked, $"{_stage.NameOf(who.Id)} to {_stage.NameOf(next.Id)}, whole {four.Whole}, {From(next.Id):0.0} m");
            if (turns < 2) await Film($"next-{turns}");
            Diary.Write($"hand: after turn {turns}: {four.Rates()}");
        }
        Check($"in between there were four ({split} frames), each in his own place, and of theirs in each only those he sees", split > 20 && wrong == 0 && moved == 0, $"{wrong} wrong, {moved} moved");
        var took = _playback.UnseenTook;
        Check($"a turn nobody notices takes {Playback.UnseenTurn} s whatever was done in it ({took.Count} of them, {(took.Count == 0 ? 0 : took.Min()):0.00} to {(took.Count == 0 ? 0 : took.Max()):0.00})", took.Count > 0 && took.All(t => t >= Playback.UnseenTurn) && took.OrderBy(t => t).ElementAt(took.Count * 3 / 4) < Playback.UnseenTurn + 0.15);
        GD.Print($"hand: it shrank in {shrink:0} ms; the oldest picture was {longest * 1000:0} ms old; {four.Rates()}; dark {dark}");

        await Press(Key.M);
        await Frames(40);
        var above = !Carried && _hud.Views.Count == 0 && !four.Blanked;
        await Film("above");
        await Press(Key.M);
        await Frames(40);
        Check("M shows the ground from above, and again gives him back", above && Carried && four.Whole == _referee.View.Active?.Id, $"{above} {Carried} {four.Whole}");
    }
}
