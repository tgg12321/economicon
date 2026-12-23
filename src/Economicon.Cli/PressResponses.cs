// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// The presses a host benchmark pass is waiting on an answer for, and the latencies the answers carried.
/// Frames are pipelined, so a press is answered some frames later, on the frame that first sees the
/// submission that carried it complete: only that submission may claim the answer, and a press made while
/// the one before it is still unanswered means the pass lost track of which frame answered which press.
/// Warm-up presses are answered the same way and counted nowhere, so the measured frames are all measured.
/// </summary>
internal sealed class PressResponses
{
    private long _awaited;
    private bool _measured;

    /// <summary>Measured presses made, each of which must be answered exactly once.</summary>
    internal int Presses { get; private set; }

    /// <summary>Answers to measured presses.</summary>
    internal int Responses { get; private set; }

    /// <summary>The longest latency any measured press was answered with.</summary>
    internal TimeSpan Maximum { get; private set; }

    /// <summary>The submission that carried the longest-answered measured press.</summary>
    internal long MaximumFrame { get; private set; }

    /// <summary>Whether a press is still waiting for its answer.</summary>
    internal bool IsWaiting => _awaited != 0;

    internal void Pressed(long submission, bool measured)
    {
        if (_awaited != 0)
        {
            throw new InvalidOperationException("A response was still unattributed when the next arrived.");
        }

        _awaited = submission;
        _measured = measured;
        if (measured)
        {
            Presses++;
        }
    }

    internal void Answered(long submission, TimeSpan latency)
    {
        if (submission != _awaited)
        {
            throw new InvalidOperationException("A response latency was attributed to another submission.");
        }

        _awaited = 0;
        if (!_measured)
        {
            return;
        }

        Responses++;
        if (latency > Maximum)
        {
            Maximum = latency;
            MaximumFrame = submission;
        }
    }
}
