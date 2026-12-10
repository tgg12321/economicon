// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module that makes a fresh counting system for every world it registers in, on that world's own metric
/// sampler, and keeps what each <see cref="Register"/> call was handed: what a test needs to show that two
/// worlds built from the same module objects share no system and no instrument.
/// </summary>
internal sealed class CountingModule : IModule
{
    /// <summary>The ID of the one system this module adds.</summary>
    internal const string System = "a:counter";

    private readonly List<CountingSystem> _made = [];

    public NamespacedId Id { get; } = new("a:counting");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The systems the module has made, one per world it registered in, in that order.</summary>
    internal IReadOnlyList<CountingSystem> Made => _made;

    /// <summary>The log the last <see cref="Register"/> call was handed.</summary>
    internal JsonLinesLog? Log { get; private set; }

    /// <summary>The metric sampler the last <see cref="Register"/> call was handed.</summary>
    internal MetricSampler? Metrics { get; private set; }

    /// <summary>The profiler the last <see cref="Register"/> call was handed.</summary>
    internal Profiler? Profiler { get; private set; }

    public void Register(ModuleBuilder builder)
    {
        Log = builder.Log;
        Metrics = builder.Metrics;
        Profiler = builder.Profiler;

        var system = new CountingSystem(builder.Metrics);
        _made.Add(system);
        builder.AddSystem(new SystemDeclaration(new NamespacedId(System), SystemPhase.Update, system));
    }
}
