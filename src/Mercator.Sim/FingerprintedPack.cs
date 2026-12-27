// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Content;

namespace Mercator.Sim;

/// <summary>One pack of a load as a fingerprint holds it: which pack, and which version of it.</summary>
public readonly record struct FingerprintedPack(string Id, PackVersion Version);
