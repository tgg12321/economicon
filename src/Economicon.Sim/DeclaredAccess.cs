// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>What the system now running declared it does with a store (design section 4.4).</summary>
internal enum DeclaredAccess
{
    /// <summary>The system did not name the store, or no system is running.</summary>
    None,

    /// <summary>The system named the store among those it reads.</summary>
    Read,

    /// <summary>The system named the store among those it writes, which lets it read the store too.</summary>
    Write,
}
