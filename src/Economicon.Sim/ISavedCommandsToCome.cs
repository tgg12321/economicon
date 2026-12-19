// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// The commands a save was holding for ticks that have not come, which a load puts on this run's content
/// numbering along with the world's own references (design section 4.3). A world played in a session holds
/// none of these in its queue: the peer that gathers has them, and hands them back to the host after the
/// load, which submits them for the ticks they were sent for.
/// </summary>
/// <remarks>
/// Declared here, like <see cref="ISavedWorldState"/>, because the world knows where a command type's
/// payload carries its content references and the layer that reads saves does not.
/// </remarks>
public interface ISavedCommandsToCome
{
    /// <summary>How many commands are held for ticks that have not come.</summary>
    public int CommandCount { get; }

    /// <summary>The command at <paramref name="at"/>, payload and all.</summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no such command.</exception>
    public Command GetCommand(int at);

    /// <summary>
    /// Puts <paramref name="payload"/> in place of the payload the command at <paramref name="at"/> was
    /// holding, which is the same bytes with its content references on this run's numbering.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no such command.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="payload"/> is not as long as the payload it replaces: a remap rewrites bytes where
    /// they lie and never changes how many there are.
    /// </exception>
    public void ReplacePayload(int at, ReadOnlySpan<byte> payload);
}
