// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Reports;

/// <summary>
/// Something a run had loaded, as a report names it: its string ID and its version, both already text. A
/// report never holds the dense numbers a run gave its content, because they mean nothing outside that run.
/// </summary>
public readonly record struct VersionedId(string Id, string Version);
