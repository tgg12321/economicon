// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One file format this binary reads or writes, with the version its files carry and where it is written
/// down. <c>econ help</c> lists these, so a tool knows which version of a format it is about to read before
/// it opens a file of it.
/// </summary>
/// <param name="Name">The format, by the name its files are known by.</param>
/// <param name="FormatVersion">The version this binary reads and writes.</param>
/// <param name="Documented">The file in this repository that describes it.</param>
internal sealed record FileFormat(string Name, int FormatVersion, string Documented);
