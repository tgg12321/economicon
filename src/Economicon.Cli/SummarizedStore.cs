// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One store of a snapshot as its summary reports it: its <c>pack:name</c>, how many bytes of state it
/// wrote, and the hash of exactly those bytes - nothing compressed is hashed - as text, so the same store
/// reads the same on every machine.
/// </summary>
internal sealed record SummarizedStore(string Store, int Bytes, string Hash);
