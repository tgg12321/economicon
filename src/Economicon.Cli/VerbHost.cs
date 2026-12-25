// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// What a verb is handed by whoever started the program: where to write, the clock (the engine reads none of
/// its own, design section 5), the modules a scenario may name, and the things only a host knows. Until the
/// mod loader exists (M6) this is also how a mod takes part: its module, its benchmark scenario, its hash
/// trail section and its def types are handed in here, and the <c>econ</c> binary hands in none of them.
/// </summary>
internal sealed record VerbHost(TextWriter Output, TextWriter Error, TimeProvider Time)
{
    /// <summary>The modules a scenario may name (<see cref="ModuleCatalog"/>).</summary>
    public ModuleCatalog Catalog { get; init; } = ModuleCatalog.OfTheEngine;

    /// <summary>Modules that take part in every tick of the world <c>diag</c> runs, in any order.</summary>
    public IModule[] Mods { get; init; } = [];

    /// <summary>Hash trail sections <c>hash-trail</c> writes after the engine's own.</summary>
    public HashTrailSection[] TrailSections { get; init; } = [];

    /// <summary>
    /// The scenarios <c>bench</c> measures, with <see cref="Machine"/> reading the host they run on. With no
    /// machine handed in they are drawn scenes the presentation acceptance measures beside the engine's own,
    /// on this process's machine (<see cref="PresentationAcceptance"/>).
    /// </summary>
    public BenchmarkScenario[] BenchScenarios { get; init; } = [];

    /// <summary>
    /// How the machine a baseline is stored under is read, or null when the host handed in none: then
    /// <c>bench</c> measures the engine's own suite on this process's machine.
    /// </summary>
    public Func<BenchmarkHost>? Machine { get; init; }

    /// <summary>
    /// The presentation views <c>serve</c> opens on a host of its own, so a client can ask the served world
    /// for a picture of one of them. None handed in, a serve builds no host and loads no graphics at all.
    /// </summary>
    public OpenViews[] Presentation { get; init; } = [];

    /// <summary>
    /// How the screen <c>serve</c> shows is opened, or null when the host handed in none: then a serve
    /// answers none of the UI methods, because it has no tree to answer them from.
    /// </summary>
    public OpenScreen? Screen { get; init; }
}
