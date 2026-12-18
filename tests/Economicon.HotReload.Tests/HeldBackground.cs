// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.HotReload.Tests;

/// <summary>
/// The background seam of a preparation, holding each piece of work until a test releases it. It stands in
/// for the thread pool so a test can drive two edits in a fixed order, with no wall-clock wait, and can look
/// at the world between the moment a preparation starts and the moment it ends.
/// </summary>
internal sealed class HeldBackground
{
    private readonly Queue<Action> _held = new();

    /// <summary>The seam itself, handed to a preparation.</summary>
    public Action<Action> Hold => work => _held.Enqueue(work);

    /// <summary>How many pieces of work are waiting to run.</summary>
    public int Waiting => _held.Count;

    /// <summary>Runs the piece of work that has waited longest, on the calling thread.</summary>
    public void ReleaseOne()
    {
        if (_held.Count == 0)
        {
            throw new InvalidOperationException("No held work to release.");
        }

        _held.Dequeue()();
    }
}
