// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Platform;

/// <summary>
/// Where a command a bound action gives goes: the session's command submission, which is the only way input
/// reaches the sim (principle 5, design section 4.7). A host builds one of these over its session and its
/// player slot, so presentation names no part of the sim and the sim names no part of presentation.
/// </summary>
/// <param name="type">The command type the session carries.</param>
/// <param name="payload">The bytes of the command, which the submission copies.</param>
public delegate void CommandSubmission(NamespacedId type, ReadOnlySpan<byte> payload);
