// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>What the command tests share: submitting a posting, and a system that looks at the ledger.</summary>
internal static class Commands
{
    /// <summary>Submits a command of the test module's posting type.</summary>
    internal static void Post(World world, long tick, int slot, long sequence, int row, long amount) =>
        world.Submit(
            new Command(new NamespacedId(PostingsModule.Post), slot, tick, sequence, new Posting(row, amount).ToBytes()));

    /// <summary>
    /// A system of the ApplyCommands phase, constrained against nothing, that notes what the ledger's first
    /// row holds when it runs.
    /// </summary>
    internal static SystemDeclaration Reader(string id, TableStore ledger, List<long> seen) =>
        new(
            new NamespacedId(id),
            SystemPhase.ApplyCommands,
            new ActingSystem(_ => seen.Add(ledger.Read<long>(PostingsModule.Column)[0])))
        {
            Reads = [new NamespacedId(PostingsModule.Ledger)],
        };
}
