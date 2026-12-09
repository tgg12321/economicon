// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One piece of a world's state, known by its ID: a table of dense columns, or entity storage (design
/// section 4.3). Everything that snapshots, hashes or lists world state reaches every store through this.
/// </summary>
public interface IStateStore
{
    /// <summary>The store's identity, <c>pack:name</c>, the same in every run.</summary>
    public NamespacedId Id { get; }
}
