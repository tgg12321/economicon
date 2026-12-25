// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// Headless entry point: runs, sweeps and inspects simulations without any renderer. Every verb is an entry
/// of <see cref="Verbs.All"/> and is reached by looking its name up there, which is the same table
/// <c>econ help</c> prints.
/// </summary>
public static class Program
{
    /// <summary>Where a verb writes its run folders unless it was given another one (<c>--runs</c>).</summary>
    internal const string DefaultRunsFolder = "runs";

    public static int Main(string[] args) => Run(args, Console.Out, Console.Error);

    /// <summary>Runs one command line, writing to the given streams, and returns its exit code.</summary>
    public static int Run(string[] args, TextWriter output, TextWriter error) =>
        Run(args, output, error, TimeProvider.System);

    /// <summary>
    /// Runs one command line with the def types <c>content</c> is to check the packs' defs against. Until the
    /// mod loader exists (M6), this is where a sample pack's or a mod's def types are handed in, as a mod's
    /// module is handed to <c>diag</c> and its scenario to <c>bench</c>; without them nothing says what fields
    /// a def has, so the defs are reported as not checked rather than as a pack full of unknown types.
    /// <paramref name="catalog"/> are the modules the run is made with, which <c>content</c> prints as one
    /// part of the fingerprint; without one the engine's own modules are what a run would have.
    /// <paramref name="values"/> are the values a pack's rules may name, handed in beside the def types for
    /// the same reason: a caller whose def types come from modules the catalog does not hold would otherwise
    /// have its packs checked against values nothing registered.
    /// </summary>
    public static int Run(
        string[] args,
        TextWriter output,
        TextWriter error,
        DefTypeRegistry? defTypes,
        ModuleCatalog? catalog = null,
        RuleValueCatalogue? values = null)
    {
        var host = TheHost(output, error, TimeProvider.System) with
        {
            Catalog = catalog ?? ModuleCatalog.OfTheEngine,
        };
        if (args is ["content", .. var options])
        {
            return ContentCommand.Run(
                options,
                output,
                error,
                defTypes,
                values ?? host.Catalog.RuleValues(),
                host.Catalog.IdsWithVersions);
        }

        return Dispatch(args, host);
    }

    /// <summary>
    /// Runs one command line with the given clock. The engine reads no clock itself; this program is where
    /// the real one is handed in. Until the mod loader exists (M6), it is also where a mod's code is handed in:
    /// <paramref name="mods"/> are modules of the world <c>diag</c> runs, in any order.
    /// </summary>
    public static int Run(
        string[] args, TextWriter output, TextWriter error, TimeProvider time, params ReadOnlySpan<IModule> mods) =>
        Dispatch(args, TheHost(output, error, time) with { Mods = mods.ToArray() });

    /// <summary>
    /// Runs one command line with the given clock and the modules a scenario may name
    /// (<see cref="ModuleCatalog"/>). This is the one entry point every verb that runs a scenario goes
    /// through: the <c>econ</c> binary hands in the engine's own catalog, and a test hands in one that adds a
    /// mod's module or a module of its own, which is how a mod takes part until the mod loader exists (M6).
    /// </summary>
    public static int Run(
        string[] args, TextWriter output, TextWriter error, TimeProvider time, ModuleCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        return Dispatch(args, TheHost(output, error, time) with { Catalog = catalog });
    }

    /// <summary>
    /// Runs one command line with the given clock, the modules a scenario may name, and the presentation
    /// views a served world can be asked for a picture of. Until the mod loader exists (M6), this is where a
    /// mod's views are handed in, as its module is handed in beside them; the <c>econ</c> binary hands in
    /// none, and a serve that was handed none builds no host and loads no graphics.
    /// </summary>
    public static int Run(
        string[] args, TextWriter output, TextWriter error, TimeProvider time, ModuleCatalog catalog,
        params ReadOnlySpan<OpenViews> views)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        return Dispatch(
            args,
            TheHost(output, error, time) with { Catalog = catalog, Presentation = views.ToArray() });
    }

    /// <summary>
    /// Runs one command line with the given clock, the modules a scenario may name, the screen a served world
    /// shows, and the presentation views it can be asked for a picture of. Until the mod loader exists (M6),
    /// this is where a game's or a mod's screen is handed in, as its views and its modules are handed in
    /// beside it; the <c>econ</c> binary hands in none, and a serve that was handed none answers none of the
    /// UI methods. A screen needs no graphics: it is laid out and read, never drawn (<see cref="OpenScreen"/>).
    /// </summary>
    public static int Run(
        string[] args, TextWriter output, TextWriter error, TimeProvider time, ModuleCatalog catalog,
        OpenScreen screen, params ReadOnlySpan<OpenViews> views)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(screen);

        return Dispatch(
            args,
            TheHost(output, error, time) with
            {
                Catalog = catalog,
                Presentation = views.ToArray(),
                Screen = screen,
            });
    }

    /// <summary>
    /// Runs one command line with the given clock, a way to read the host a baseline is looked up under, and
    /// benchmark scenarios <c>bench</c> may run. Until the mod loader exists (M6), this is where a mod's
    /// scenario is handed in, as a mod's module is handed to <c>diag</c>.
    /// </summary>
    public static int Run(
        string[] args, TextWriter output, TextWriter error, TimeProvider time, Func<BenchmarkHost> host,
        params ReadOnlySpan<BenchmarkScenario> scenarios) =>
        Dispatch(
            args,
            TheHost(output, error, time) with { Machine = host, BenchScenarios = scenarios.ToArray() });

    /// <summary>
    /// Runs one command line with drawn benchmark scenes <c>bench presentation-acceptance</c> measures beside
    /// the engine's own, on this process's machine. Until the mod loader exists (M6), this is where a mod's
    /// drawn scene joins the engine's acceptance inventory, as a mod's scenario is handed to its own suite
    /// above (<see cref="PresentationAcceptance"/>).
    /// </summary>
    public static int Run(
        string[] args, TextWriter output, TextWriter error, TimeProvider time,
        IReadOnlyList<BenchmarkScenario> drawnScenes)
    {
        ArgumentNullException.ThrowIfNull(drawnScenes);

        return Dispatch(args, TheHost(output, error, time) with { BenchScenarios = [.. drawnScenes] });
    }

    /// <summary>
    /// Runs one command line with hash trail sections a mod declared, which <c>hash-trail</c> writes after
    /// the engine's own. Until the mod loader exists (M6), this is where a mod's section is handed in, as a
    /// mod's scenario is handed to <c>bench</c>.
    /// </summary>
    public static int Run(
        string[] args, TextWriter output, TextWriter error, params ReadOnlySpan<HashTrailSection> sections) =>
        Dispatch(
            args,
            TheHost(output, error, TimeProvider.System) with { TrailSections = sections.ToArray() });

    // A job scheduler has at least the thread that calls it. Shared by econ run and econ diag, which take the
    // same option: a verb that builds a world says how many threads its systems may split their work across.
    internal static bool IsAThreadCount(string text, out int count) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count) && count >= 1;

    private static VerbHost TheHost(TextWriter output, TextWriter error, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(time);

        return new VerbHost(output, error, time);
    }

    // The one place a verb is chosen: its name is looked up in the table, and a word the table has not is no
    // verb of this binary, answered with the names the table does have.
    private static int Dispatch(string[] args, VerbHost host)
    {
        ArgumentNullException.ThrowIfNull(args);

        if (args is not [var named, .. var options])
        {
            // No verb at all: what the binary is, as econ info says it.
            return Verbs.Info.Run([], host);
        }

        if (Verbs.Named(named) is not { } verb)
        {
            host.Error.WriteLine($"Unknown command '{named}'. Commands: {Verbs.Names}");
            return ExitCode.UsageError;
        }

        return verb.Run(options, host);
    }
}
