// Script Hook VI .NET test script: drop into scripts\ as a .cs file (compiled at load).
// - every 2 s: the player's position, heading, health and the time of day, in ScriptHookVI.log;
// - F7: 5 m up (a blocking Wait loop in a key handler, then a check);
// - Insert reloads every script.
using System;
using System.Windows.Forms;
using GTA;
using GTA.Math;

public class HelloDotNet : Script
{
    int next;

    public HelloDotNet()
    {
        Interval = 0;
        Tick += OnTick;
        KeyDown += OnKeyDown;
        Log.Write($"HelloDotNet: constructed; player {Game.Player}, build {Game.Build}");
    }

    void OnTick(object? sender, EventArgs e)
    {
        if (Game.GameTime < next) return;
        next = Game.GameTime + 2000;
        Ped me = Game.PlayerPed;
        Log.Write($"HelloDotNet: {me} at {me.Position}, heading {me.Heading:0.0}, health {me.Health}, time {World.CurrentTimeOfDay}, frame {Game.FrameCount}");
    }

    void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.F7) return;
        Ped me = Game.PlayerPed;
        Vector3 before = me.Position;
        me.Position = before + new Vector3(0, 0, 5);
        Wait(500); // blocking wait: the game runs on meanwhile
        Log.Write($"HelloDotNet: F7 z {before.Z:0.00} -> {me.Position.Z:0.00} (after 500 ms)");
    }
}
