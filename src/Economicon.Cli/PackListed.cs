// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Cli;

/// <summary>One pack of the load order, as a player's mod screen and this tool show it.</summary>
/// <param name="Id">The pack's ID, which every name it brings is under.</param>
/// <param name="Version">The pack's own version.</param>
/// <param name="Dependencies">
/// The packs it declares it needs, with the versions of each it asks for, in the order its manifest names
/// them.
/// </param>
/// <param name="Reason">Why it sits where it does: a dependency, the ID tie-break or the player's order.</param>
/// <param name="Follows">The pack it loads after when a dependency put it there, null otherwise.</param>
/// <param name="CarriesCode">Whether it says it carries code. Its code is not loaded.</param>
/// <param name="Assemblies">
/// The assemblies it says it carries, in the order its manifest names them, which is the order they load
/// in. Empty when it carries no code.
/// </param>
internal sealed record PackListed(
    string Id,
    string Version,
    ImmutableArray<DependencyListed> Dependencies,
    string Reason,
    string? Follows,
    bool CarriesCode,
    ImmutableArray<AssemblyListed> Assemblies);
