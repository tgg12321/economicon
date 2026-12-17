// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Cli;

/// <summary>
/// What a run on this content would be made with, as <c>econ content validate</c> reports it: the one number
/// two runs compare first and the three parts it is made of, so whoever finds a mismatch can read off which
/// part differs (<see cref="Economicon.Sim.ContentFingerprint"/>). Both lists are reported whole rather than
/// a page at a time: parts cut short could not be compared with another machine's.
/// </summary>
/// <param name="Value">The three parts as one number, in the sixteen digits a save carries it in.</param>
/// <param name="Packs">The packs of the load with their versions, in load order.</param>
/// <param name="Modules">The modules of the run with their versions, by ID.</param>
/// <param name="ContentHash">The hash over the canonical form of every resolved def.</param>
internal sealed record ContentFingerprinted(
    string Value,
    ImmutableArray<VersionedId> Packs,
    ImmutableArray<VersionedId> Modules,
    string ContentHash);
