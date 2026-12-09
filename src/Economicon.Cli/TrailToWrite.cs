// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>What <c>econ hash-trail</c>'s options asked for.</summary>
/// <param name="Path">The file the trail's bytes go to.</param>
/// <param name="Json">Whether the summary of what was written is printed as JSON.</param>
internal sealed record TrailToWrite(string Path, bool Json);
