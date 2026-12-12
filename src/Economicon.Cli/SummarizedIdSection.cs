// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One section of a snapshot's ID table as its summary reports it: the section's <c>pack:name</c> and how
/// many names it maps back to dense IDs.
/// </summary>
internal sealed record SummarizedIdSection(string Section, int Names);
