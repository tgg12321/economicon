// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>One section's entry in the summary <c>econ hash-trail --json</c> prints.</summary>
/// <param name="Section">The section's name, <c>pack:name</c>.</param>
/// <param name="Lines">The lines it wrote.</param>
/// <param name="Fingerprint">
/// The fold of its own bytes, as the 16 hex digits every machine writes for it: the number that moves when
/// that section's results move, and stays where it was when another section's do.
/// </param>
public sealed record TrailSectionSummary(string Section, int Lines, string Fingerprint);
