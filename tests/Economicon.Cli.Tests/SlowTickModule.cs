// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli.Tests;

/// <summary>
/// A test-only module whose one system moves the clock on by the microseconds the test chose for each tick,
/// so a test can make a tick take longer than the hitch budget without the machine having to be slow. It
/// opens a zone of its own inside the system, so a captured tick has a zone a test can name. No engine file
/// names it: a test hands it in through the catalog, as a mod's module is handed in.
/// </summary>
internal sealed class SlowTickModule(FakeClock clock, params long[] microsecondsByTick) : IModule
{
    public const string Named = "slowmod:mod";

    public const string SystemId = "slowmod:slow";

    /// <summary>The zone the system opens around its work, which a captured tick holds.</summary>
    public const string ZoneName = "slowmod:working";

    public NamespacedId Id { get; } = new(Named);

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddSystem(new SystemDeclaration(
            new NamespacedId(SystemId),
            SystemPhase.Update,
            new SlowSystem(clock, microsecondsByTick, builder.Profiler)));
    }

    // The microseconds of the tick it is running, by the tick's place in the list the test gave, which it
    // cycles through so a test says "every tick" with one number.
    private sealed class SlowSystem(FakeClock clock, long[] microsecondsByTick, Profiler profiler) : ISystem
    {
        public void Run(in SystemContext context)
        {
            using (profiler.OpenZone(ZoneName))
            {
                clock.Advance(microsecondsByTick[(int)(context.Tick % microsecondsByTick.Length)]);
            }
        }
    }
}
