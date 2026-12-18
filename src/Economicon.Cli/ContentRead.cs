// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;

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
internal readonly record struct ContentRead(
    DefDatabase? Defs,
    CompiledRules Rules,
    ImmutableArray<OrderedPack> Packs,
    ImmutableArray<ContentError> Faults);
