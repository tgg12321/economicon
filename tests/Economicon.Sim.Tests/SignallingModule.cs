// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module whose action publishes a signal while it applies, with a command type that runs it: what an
/// action's events order as. It names the event type another module registered, as a pack that reacts to
/// another pack does.
/// </summary>
internal sealed class SignallingModule : IModule
{
    /// <summary>The ID of the publishing action, and of the command type that runs it.</summary>
    internal const string Emit = "b:emit";

    public NamespacedId Id => new("b:signalling");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        var posted = builder.GetEventType<Signal>(new NamespacedId(SignalsModule.Posted));
        var emit = builder.AddAction(
            new ActionDeclaration<Posting>(new NamespacedId(Emit), new SignallingAction(posted)));
        builder.AddCommandType(new NamespacedId(Emit), emit, Posting.TryRead);
    }
}
