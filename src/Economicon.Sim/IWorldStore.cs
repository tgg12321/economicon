// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// A store as the world that owns it reaches it, whatever kind it is (a table, an entity component, the
/// entity IDs): the world tells it what the system now running declared, and marks it written.
/// </summary>
internal interface IWorldStore : IStateStore
{
    /// <summary>From here on the store asks <paramref name="check"/> before it is read or written.</summary>
    public void CheckedBy(SystemStoreAccess check);

    /// <summary>What the system now running declared it does with the store; none between two runs.</summary>
    public void DeclaredAs(DeclaredAccess access);

    /// <summary>
    /// Marks the store written, so its next hash hashes it again: the world does it for every store a system
    /// declared to write, once that system has run (design section 6).
    /// </summary>
    public void MarkWritten();
}
