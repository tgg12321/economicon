// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module that declares a write to the tunables store, from a system or from an action of its own: what no
/// world may load, because a tunable's value changes only through the engine's set-tunable command.
/// </summary>
internal sealed class TunableWritingModule(bool fromAnAction = false) : IModule
{
    internal const string System = "c:writing";
    internal const string Action = "c:write-a-tunable";

    public NamespacedId Id { get; } = new("c:tunable-writer");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        if (fromAnAction)
        {
            builder.AddAction(
                new ActionDeclaration<Posting>(new NamespacedId(Action), new TouchingAction())
                {
                    Writes = [new NamespacedId(Tunables.Store)],
                });
            return;
        }

        builder.AddSystem(new SystemDeclaration(new NamespacedId(System), SystemPhase.Update, new NothingSystem())
        {
            Writes = [new NamespacedId(Tunables.Store)],
        });
    }
}
