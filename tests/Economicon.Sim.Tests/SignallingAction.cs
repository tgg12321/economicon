// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>
/// An action that changes no store and publishes its input as a signal: the apply step of a command
/// publishing through the context the engine's command step runs it in.
/// </summary>
internal sealed class SignallingAction(WorldEvent<Signal> posted) : IAction<Posting>
{
    public ActionVerdict Validate(in SystemContext context, in Posting input) => ActionVerdict.Accepted;

    public void Apply(in SystemContext context, in Posting input) =>
        posted.Publish(in context, new Signal(input.Row, input.Amount));
}
