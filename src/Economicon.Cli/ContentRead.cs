// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// What reading a set of pack folders gave: the defs they hold and the order they loaded in, or the faults
/// that stopped them. A read that is good holds a database and no fault; a read that is not holds faults and
/// no database, and its load order is as far as the packs got.
/// </summary>
/// <param name="Defs">The database the packs hold, or null where a fault stopped the load.</param>
/// <param name="Rules">The rules compiled from those defs, none where a fault stopped the load.</param>
/// <param name="Packs">The packs in load order, which is what a run says it was built from.</param>
/// <param name="Faults">What is wrong with the packs, empty where the read is good.</param>
/// <param name="Fingerprint">
/// What the load is, as a save, a replay or a joining peer names it: the packs read here with the modules
/// the caller said the program runs. Null where a fault stopped the load, because there is no content to
/// name. A caller that read packs without saying which modules run gets a fingerprint of the packs alone.
/// </param>
internal readonly record struct ContentRead(
    DefDatabase? Defs,
    CompiledRules Rules,
    ImmutableArray<OrderedPack> Packs,
    ImmutableArray<ContentError> Faults,
    ContentFingerprint? Fingerprint);
