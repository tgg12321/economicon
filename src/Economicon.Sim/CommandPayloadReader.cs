// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// Reads an action's input from a command's payload, or says the bytes are not one. A payload is untrusted:
/// whatever the bytes are, the reader answers and never throws.
/// </summary>
/// <typeparam name="TInput">What one use of the action is told.</typeparam>
public delegate bool CommandPayloadReader<TInput>(ReadOnlySpan<byte> payload, out TInput input)
    where TInput : unmanaged;
