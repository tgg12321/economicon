// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The entity one use of a command type acts on, taken from the action's input: how a command type that
/// names an entity in its payload tells the engine which value that is
/// (<see cref="ModuleBuilder.AddCommandType"/>). The engine refuses a command whose entity is not alive
/// before the action sees it (<see cref="CommandRejections.NoSuchEntity"/>).
/// </summary>
/// <remarks>
/// The input comes from a payload a player, a peer or a save wrote, so the ID it holds may be of anything:
/// this only says where in the input it is, and never whether it is good.
/// </remarks>
/// <typeparam name="TInput">What one use of the action is told.</typeparam>
public delegate EntityId CommandEntityTarget<TInput>(in TInput input)
    where TInput : unmanaged;
