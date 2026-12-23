// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One file of a code pack whose bytes became an assembly, with a hash over exactly those bytes: what tells
/// two builds of one mod under one version apart.
/// </summary>
/// <param name="Path">The file's path inside the pack.</param>
/// <param name="Hash">
/// The hash of the loaded bytes, as every message about a fingerprint writes it, so a hash read off this
/// listing and one read off a refusal are the same word.
/// </param>
internal sealed record HashedAssemblyListed(string Path, string Hash);
