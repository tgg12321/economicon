// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One pack or one module of a <see cref="ContentFingerprinted"/>, with the version of it that took part.
/// Both are reported the same way because a fingerprint compares them the same way: an ID and a version, and
/// nothing about where the thing came from.
/// </summary>
internal sealed record VersionedId(string Id, string Version);
