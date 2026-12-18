// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.HotReload;

/// <summary>
/// One settled change to a content pack's folder: which pack, and the pack-relative paths of the files that
/// changed, in ordinal order with '/' as the separator on every platform. No <see cref="Files"/> means the
/// whole pack has to be read again, because the file system stopped saying which files changed.
/// </summary>
public readonly record struct PackEdit(string Pack, ImmutableArray<string> Files);
