// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One pack of the load order that carries code, as a game's mod screen and this tool show it before any of
/// that code runs.
/// </summary>
/// <param name="Id">The pack's ID, which every name its code brings is under.</param>
/// <param name="Version">The pack's own version.</param>
/// <param name="Assemblies">A page of its assemblies, in the order its manifest names them, their load order.</param>
internal sealed record CodePackListed(string Id, string Version, CodeAssemblyListing Assemblies);
