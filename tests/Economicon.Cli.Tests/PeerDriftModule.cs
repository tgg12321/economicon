// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli.Tests;

/// <summary>
/// A test-only module that makes the peers of one scenario run differ, which nothing a scenario file can say
/// does: a peered run builds this module once per peer, and each instance is handed the number of the peer
/// it was built for. Its one system writes that number into a table store of its own, so the peers' state
/// hashes part at the first checkpoint. Built to drift in its version instead, each peer claims a module
/// list the peer that orders the turns did not, which a session refuses before a tick runs. No engine file
/// names it: a test hands it in through the catalog.
/// </summary>
/// <param name="number">Which instance this is: the catalog builds one to read, then one per peer.</param>
/// <param name="driftsInTheVersion">
/// Where set, the number is in the version this module claims rather than in the state its system writes.
/// </param>
internal sealed class PeerDriftModule(int number, bool driftsInTheVersion = false) : IModule
{
    public const string Named = "driftmod:mod";

    /// <summary>The ID of the module's table store, whose one row holds the number of the peer it is in.</summary>
    public const string Number = "driftmod:number";

    public const string SystemId = "driftmod:remember";

    private const int NumberColumn = 0;

    public NamespacedId Id { get; } = new(Named);

    // The version the catalog reads is the first instance's, which is the one a scenario file names; what the
    // peers claim to each other is their own, so a drifting version is a difference between the peers alone.
    public ModuleVersion Version => driftsInTheVersion ? new(1, 0, number) : new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var held = builder.AddTableStore(new NamespacedId(Number), rowCount: 1, typeof(long));
        builder.AddSystem(
            new SystemDeclaration(
                new NamespacedId(SystemId), SystemPhase.Update, new Remember(held, driftsInTheVersion ? 0 : number))
            {
                Writes = [new NamespacedId(Number)],
            });
    }

    private sealed class Remember(TableStore store, long number) : ISystem
    {
        public void Run(in SystemContext context) => store.Write<long>(NumberColumn)[0] = number + context.Tick;
    }
}
