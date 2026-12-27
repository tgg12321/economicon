// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// How the tree-read scene's fast tests run its frames and wait for its agent: each frame is followed by the
/// frames the answer it asked for needs to reach the screen, so what a test then reads is what the agent
/// really wrote. The agent asks on a thread of its own, and a test that ran a fixed count of frames and read
/// the counts afterwards would be asserting that this PC scheduled that thread inside them, which a PC whose
/// every core is busy need not do (work/tool-speed-scenes/questions.md, A9).
/// </summary>
internal static class TreeReadFrames
{
    // Longer than the agent's thread takes to wake on the busiest machine, and only ever reached when it
    // never woke at all: a passing test never waits it out.
    private static readonly TimeSpan GiveUpOnTheAgentWaking = TimeSpan.FromSeconds(10);

    /// <summary>One frame, and then the frames the answer it asked for needs.</summary>
    internal static void RunAnAnsweredFrame(TreeReadLoad load)
    {
        load.BeforeTick();
        load.RunTick();
        load.ServeUntilTheAgentIsIdle();
    }

    /// <summary>That many answered frames, one after the other.</summary>
    internal static void RunAnsweredFrames(TreeReadLoad load, int frames)
    {
        for (var frame = 0; frame < frames; frame++)
        {
            RunAnAnsweredFrame(load);
        }
    }

    /// <summary>
    /// Waits for the agent woken by an ask to be holding it against the screen, waiting for a frame to serve
    /// it: from there the ask is timed from a reading the agent has already taken, and the agent cannot end
    /// on its own.
    /// </summary>
    /// <exception cref="TimeoutException">The agent never reached the screen with the ask.</exception>
    internal static void WaitUntilTheAgentIsWaitingForAFrame(TreeReadLoad load)
    {
        var began = Stopwatch.GetTimestamp();
        while (!load.AnAskIsWaitingForAFrame)
        {
            if (Stopwatch.GetElapsedTime(began) > GiveUpOnTheAgentWaking)
            {
                throw new TimeoutException("The agent never reached the screen with the ask a frame lodged.");
            }

            Thread.Yield();
        }
    }
}
