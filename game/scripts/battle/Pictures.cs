using System;
using System.IO;
using Godot;

namespace Hexcom.Game.Play;

/// <summary>Takes the pictures a run was asked for. A capture opens windowed, away from the owner's main monitor, and quits by itself.</summary>
public sealed class Pictures
{
    private readonly CommandLine _asked;
    private double _next, _settling;
    private int _taken, _looks;
    private bool _ready;

    public Pictures(CommandLine asked)
    {
        _asked = asked;
        _next = asked.ShotEvery ?? 0;
        if (asked.ShotEvery is not null) Directory.CreateDirectory(asked.Shots);
    }

    /// <summary>The moment the one picture is of has come: take it once things have settled.</summary>
    public void Ready() => _ready = true;

    public bool Waiting => _ready;

    public void Tick(Node node, double delta, string note, Action done)
    {
        if (_asked.ShotEvery is { } every && (_next -= delta) <= 0)
        {
            _next = every;
            Save(node, Path.Combine(_asked.Shots, $"{++_taken:000}.png"), note);
        }

        if (!_ready || (_settling += delta) < _asked.Settle) return;
        _ready = false;
        if (_asked.Shot is { } path)
        {
            Save(node, _looks++ == 0 ? path : Path.ChangeExtension(path, null) + $"-{_looks}.png", note);
            if (Interface.HudStyle.TurnLook()) { (_ready, _settling) = (true, _asked.Settle - 0.7); return; }
        }
        done();
    }

    public void Save(Node node, string path, string note)
    {
        // Without a screen it says at least that the moment came, and when.
        if (_asked.Headless) { GD.Print($"no picture {path}: {note}"); return; }
        var error = node.GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print(error == Error.Ok ? $"picture {path}: {note}" : $"picture {path} failed: {error}");
    }
}
