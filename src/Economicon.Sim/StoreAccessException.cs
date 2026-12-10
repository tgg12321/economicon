// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// A store was read or written by a system that did not declare it, or written while no system was running
/// (design section 4.4). Thrown by a world that checks store access
/// (<see cref="WorldBuilder.ChecksStoreAccess"/>); the message names the system, the store and the access.
/// </summary>
/// <param name="message">What touched which store, and how.</param>
/// <param name="innerException">What led to it, when something did.</param>
public sealed class StoreAccessException(string message, Exception? innerException = null)
    : Exception(message, innerException);
