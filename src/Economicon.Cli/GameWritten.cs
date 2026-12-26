// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Cli;

/// <summary>
/// What <c>econ new-game</c> wrote: the folder it made and every file it put there, as paths from that
/// folder with forward slashes. The whole list is reported and never a page of it, as
/// <see cref="ContentWritten"/> reports every pack it wrote: a caller that was told about some of the files
/// could not tell what is on disk.
/// </summary>
internal sealed record GameWritten(string Folder, ImmutableArray<string> Files);
