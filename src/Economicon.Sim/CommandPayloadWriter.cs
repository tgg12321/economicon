// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// Writes an action's input as a command's payload through the engine's byte format. Its shape is the one
/// <see cref="ByteFormatAttribute"/> generates into a marked struct, so a host hands in that struct's
/// generated <c>Write</c> and <see cref="World.Submit{TInput}"/> puts the bytes straight into the queue.
/// What it writes, the type's <see cref="CommandPayloadReader{TInput}"/> reads back.
/// </summary>
/// <typeparam name="TInput">What one use of the action is told.</typeparam>
public delegate void CommandPayloadWriter<TInput>(ByteWriter writer, in TInput input)
    where TInput : unmanaged;
