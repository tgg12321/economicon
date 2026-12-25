// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Reports.Tests;

/// <summary>
/// The smallest module a recorded run needs: one store and one command type whose action writes it and fails
/// on one amount. A run of it records real commands, and a replay of those commands reaches the same error.
/// </summary>
internal sealed class TillModule : IModule
{
    /// <summary>The till's one column of whole numbers.</summary>
    internal const int Column = 0;

    internal static readonly NamespacedId TakeId = new("till:take");

    private static readonly NamespacedId TillId = new("till:till");

    public NamespacedId Id { get; } = new("till:module");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        var till = builder.AddTableStore(TillId, rowCount: 1, typeof(long));
        var taking = builder.AddAction(
            new ActionDeclaration<TillPosting>(TakeId, new TakingAction(till)) { Writes = [TillId] });
        builder.AddCommandType(TakeId, taking, TillPosting.Read);
    }
}
