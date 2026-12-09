// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What the modules of a world being built registered for its commands: the command types, and the stores
/// their actions declared, which the engine's command step declares in turn because it is the step that runs
/// them.
/// </summary>
internal sealed class RegisteredCommands
{
    internal List<CommandType> Types { get; } = [];

    internal List<NamespacedId> ActionReads { get; } = [];

    internal List<NamespacedId> ActionWrites { get; } = [];
}
