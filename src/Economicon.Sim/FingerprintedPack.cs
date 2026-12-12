// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;

namespace Economicon.Sim;

/// <summary>One pack of a load as a fingerprint holds it: which pack, and which version of it.</summary>
public readonly record struct FingerprintedPack(string Id, PackVersion Version);
