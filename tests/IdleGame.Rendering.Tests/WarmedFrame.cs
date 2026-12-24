// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using IdleGame.Run;
using NUnit.Framework;

namespace IdleGame.Rendering.Tests;

/// <summary>
/// Draws frames of a run until it is warm, which an allocation test does before it measures anything.
/// </summary>
internal static class WarmedFrame
{
    /// <summary>
    /// The first tick the world publishes at, which is the earliest a frame can have drawn the game.
    /// </summary>
    private const long FirstTick = 1;

    /// <summary>
    /// Draws frames of <paramref name="game"/> until a frame has drawn the whole game
    /// (<see cref="IdleGameRun.HasPlayed"/>): the world has published its workshops, the picture and the
    /// yard's geometry have arrived, and a frame has drawn each workshop on its own patch.
    /// </summary>
    /// <remarks>
    /// A warm-up counted in frames alone is not enough. The first frame that takes the world's first
    /// publication is the frame that asks for the picture, creates the yard's mesh and prepares the
    /// materials, which is setup and allocates once; whether that frame falls inside a measurement depends
    /// on how fast the PC drew the frames before it, so a test warmed by frame count passes on an idle
    /// machine and fails on a busy one (work/m7-idle-game/progress.md, T4).
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="game"/> is null.</exception>
    public static void Warm(IdleGameRun game)
    {
        ArgumentNullException.ThrowIfNull(game);
        var waited = Stopwatch.StartNew();
        while (!game.HasPlayed(FirstTick))
        {
            if (waited.Elapsed >= Program.LongestPlay)
            {
                Assert.Fail(
                    $"the game drew no whole frame of itself in {Program.LongestPlay}: "
                    + $"tick {game.Tick}, {game.Frames} frames drawn");
            }

            game.Frame();
        }
    }
}
