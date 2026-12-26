// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// Something the guide says that a reader could not follow: a block that says nothing about where its code
/// goes, a change whose context the file does not hold, a file the guide and the created game disagree on,
/// or a command of the guide's that did not succeed. Every message names the page and line of the block it
/// is about, so a red guide test points at the sentence to fix.
/// </summary>
internal sealed class GuideFault(string message) : Exception(message);
