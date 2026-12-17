// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Cli;

/// <summary>
/// What <c>econ content write</c> wrote: the folder it wrote under and the packs it wrote there, in load
/// order. The whole list is reported, not a page of it: a write that said nothing about a pack it wrote
/// would leave the caller unable to tell what is on disk.
/// </summary>
internal sealed record ContentWritten(string Folder, ImmutableArray<PackWritten> Packs);
