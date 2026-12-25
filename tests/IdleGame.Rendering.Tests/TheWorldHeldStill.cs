// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using IdleGame.Run;
using NUnit.Framework;

namespace IdleGame.Rendering.Tests;

/// <summary>
/// Holding a run's world still and reading the hash of the state it stands in. A test that compares two
/// worlds at one tick has to stop them there: a world left running at the game's own twenty ticks a second
/// and asked again after every answer passes the wanted tick whenever the thread that draws is held longer
/// than a tick between reading one answer and asking for the next, which a PC busy with other work does
/// often enough to redden a gate (work/m7-idle-game/plan.json, T12). Queued to speed 0 the world runs no
/// tick of its own, so the step that carries it to the wanted tick lands on it however slow the frames are.
/// </summary>
internal static class TheWorldHeldStill
{
    /// <summary>
    /// How long a run may draw before a test gives up on an answer the simulation owes it. Far past what a
    /// step or a hash takes, and there only so that a run that never answers fails rather than hangs.
    /// </summary>
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(20);

    /// <summary>
    /// Holds <paramref name="game"/>'s world still, runs it on to <paramref name="wanted"/> and gives the
    /// hash of the state it stands in there, with the world left on that tick.
    /// <paramref name="holdTheFrameThread"/> runs after every frame the waits draw, which is how a test
    /// slows the frames down on purpose.
    /// </summary>
    internal static ulong HashAt(IdleGameRun game, long wanted, Action? holdTheFrameThread = null)
    {
        var (held, hash) = HoldItStill(game, holdTheFrameThread);
        Assert.That(held, Is.LessThanOrEqualTo(wanted),
            "the world was already past the tick it was to be held at by the time it was stopped");
        if (held == wanted)
        {
            return hash;
        }

        RunItOn(game, wanted - held, holdTheFrameThread);
        var (reached, there) = HashItHere(game, holdTheFrameThread);
        Assert.That(reached, Is.EqualTo(wanted), "the held world was hashed at a tick it was not stepped to");
        return there;
    }

    /// <summary>
    /// Holds <paramref name="game"/>'s world still where it stands and gives that tick with the hash of the
    /// state it holds there.
    /// </summary>
    internal static (long Tick, ulong Hash) HashWhereItStands(
        IdleGameRun game,
        Action? holdTheFrameThread = null) =>
        HoldItStill(game, holdTheFrameThread);

    // Stops the world and answers where it came to rest. The speed is queued once and then two hashes are
    // asked for in turn: both answer at a tick boundary, so two answers from the same tick are the world
    // standing still, and the speed having been taken is read off that rather than off a clock. The ticks
    // between queueing the speed and its being taken are the only ones that run here, and there are few:
    // the simulation takes a control at the next boundary it reaches.
    private static (long Tick, ulong Hash) HoldItStill(IdleGameRun game, Action? holdTheFrameThread)
    {
        game.Host.QueueSpeed(0);
        var waited = Stopwatch.StartNew();
        var (standing, hash) = HashItHere(game, holdTheFrameThread);
        while (waited.Elapsed < LongestWait)
        {
            var (again, there) = HashItHere(game, holdTheFrameThread);
            if (again == standing)
            {
                return (again, there);
            }

            (standing, hash) = (again, there);
        }

        throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
            $"the world never stood still: it was asked to stop and reached tick {standing} with hash {hash:x16}"));
    }

    // Runs exactly this many ticks of a world already held still. Nothing of the schedule's own runs beside
    // them, so the boundary the step finishes at is the one the world is left on.
    private static void RunItOn(IdleGameRun game, long ticks, Action? holdTheFrameThread)
    {
        game.Host.QueueStep(ticks);
        var waited = Stopwatch.StartNew();
        while (waited.Elapsed < LongestWait)
        {
            game.Frame();
            holdTheFrameThread?.Invoke();
            if (game.Host.TryReadStep(out _))
            {
                return;
            }
        }

        throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
            $"the held world never finished the {ticks} ticks it was stepped on by"));
    }

    // One hash of the state the world stands in at its next tick boundary, with the tick it was taken at.
    // The simulation reads the stores itself, so nothing here reads one a tick is changing.
    private static (long Tick, ulong Hash) HashItHere(IdleGameRun game, Action? holdTheFrameThread)
    {
        game.AskForTheStateHash();
        var waited = Stopwatch.StartNew();
        while (waited.Elapsed < LongestWait)
        {
            game.Frame();
            holdTheFrameThread?.Invoke();
            if (game.TryReadTheStateHash(out var tick, out var hash))
            {
                return (tick, hash);
            }
        }

        throw new InvalidOperationException("the simulation answered no state hash");
    }
}
