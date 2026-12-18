// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

using SampleBasePack;

namespace Economicon.HotReload.Tests;

/// <summary>
/// A module whose one system records the first thing's count as the tick it is running in reads it, which is
/// how the test sees which database the world is on.
/// </summary>
internal sealed class WatchingModule(List<long> counts) : IModule
{
    public NamespacedId Id { get; } = new("test:reload-reader");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.AddSystem(
            new SystemDeclaration(new NamespacedId("test:reload-read"), SystemPhase.Update, new Reader(counts)));
    }

    private sealed class Reader(List<long> counts) : ISystem
    {
        public void Run(in SystemContext context) =>
            counts.Add(context.Defs.Get<ThingDef>(SlotOf(context.Defs)).Count);

        private static int SlotOf(DefDatabase defs) =>
            defs.TryGetSlot(BasePack.FirstThing, out var slot) ? slot : -1;
    }
}
