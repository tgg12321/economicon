// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// Reads an action's input from a command's payload through the engine's byte format. Its shape is the one
/// <see cref="ByteFormatAttribute"/> generates into a marked struct, so a module hands in that struct's
/// generated <c>Read</c> and nothing hand-written stands between a payload and an action.
/// </summary>
/// <remarks>
/// A payload is untrusted input, and the reader is not asked to check it: whatever the bytes are, the format
/// either reads a value or throws <see cref="ByteFormatException"/>, and the engine turns that into a
/// rejection for <see cref="CommandRejections.UnreadablePayload"/>. A reader that wants a refusal of its own
/// throws the same exception.
/// </remarks>
/// <typeparam name="TInput">What one use of the action is told.</typeparam>
public delegate TInput CommandPayloadReader<TInput>(ref ByteReader reader)
    where TInput : unmanaged;
