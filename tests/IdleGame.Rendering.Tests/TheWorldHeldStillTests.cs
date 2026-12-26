// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using IdleGame.Run;
using NUnit.Framework;

namespace IdleGame.Rendering.Tests;

/// <summary>
/// The probe behind T12: a test that compares a world at a named tick must hold the world there, not hope
/// to catch it. The frame thread is held far longer than one of the game's ticks on purpose, which is what
/// a PC busy with other work does to a gate, and the hash still comes back from the tick it was asked for.
/// </summary>
/// <remarks>
/// Opens a GPU device, so the fixture runs on its own, and is handed save and player folders of its own so
/// that nothing here touches the folders of whoever plays on the machine the test runs on.
/// </remarks>
[TestFixture]
[NonParallelizable]
public class TheWorldHeldStillTests
{
    /// <summary>
    /// The tick the world is held at. Far enough past where a run opens that the frames it draws while the
    /// world is being stopped cannot carry it past, and every tick of it is run by one step, which costs no
    /// wall clock at all.
    /// </summary>
    private const long TheTickHeld = 20;

    /// <summary>
    /// How long the frame thread is held after every frame: far longer than the fiftieth of a second one of
    /// the game's own ticks takes, so a world left running passes several ticks between two answers.
    /// </summary>
    private static readonly TimeSpan OneHeldFrame = TimeSpan.FromMilliseconds(150);

    private SavesOfItsOwn _saves = new();

    [SetUp]
    public void MakeSavesOfItsOwn() => _saves = new SavesOfItsOwn();

    [TearDown]
    public void RemoveWhatTheRunWrote() => _saves.Dispose();

    // Holds every frame for longer than a tick, so it takes ten seconds however quick the PC is.
    [Test]
    [Category("Slow")]
    public void HashAt_WithTheFrameThreadHeldFarLongerThanATick_AnswersFromThatTickWithTheWorldStillOnIt()
    {
        using var game = IdleGameRun.Open(this.ALine(), IdleGameRun.BesideTheProgram);

        var hash = TheWorldHeldStill.HashAt(game, TheTickHeld, HoldTheFrameThread);

        Assert.Multiple(() =>
        {
            Assert.That(hash, Is.Not.Zero, "the world answered no state at the tick it was held at");
            Assert.That(game.Tick, Is.EqualTo(TheTickHeld), "the world ran on past the tick it was held at");
        });
    }

    // Holds the thread the frames are drawn on by working rather than by sleeping, which is both what
    // another program using this PC really does to a gate and the only way open here: sleeping is banned
    // (quality/BannedSymbols.txt).
    private static void HoldTheFrameThread()
    {
        var held = Stopwatch.StartNew();
        while (held.Elapsed < OneHeldFrame)
        {
            Thread.SpinWait(10_000);
        }
    }

    // A small hidden window, the test's own folders and no timer of the game's own: what the window's size
    // changes is how much is drawn, and this is about the ticks, not the picture.
    private IdleGameArguments ALine() =>
        new(IdleGameArguments.FewestTicks, IdleGameArguments.DefaultSeed, Width: 64, Height: 64,
            Report: null, _saves.Folder, AutosaveSeconds: 0, SaveSlot: null, LoadSlot: null,
            PlayerFolder: _saves.Player);
}
