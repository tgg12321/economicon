// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace IdleGame;

/// <summary>
/// What one purchase tells the game: which kind of workshop to stand another of, at the price its kind's
/// cost curve has reached. Marked the way a pack marks its own payloads, so the build writes its reader and
/// writer (<see cref="ByteFormatAttribute"/>).
/// </summary>
/// <param name="Kind">
/// The kind to buy, as the row the load numbers it: the workshop kinds of the content in slot order, which
/// the content fingerprint of a save or a replay pins along with the packs that named them.
/// </param>
[ByteFormat]
[StructLayout(LayoutKind.Auto)]
public readonly partial record struct Purchase(int Kind);
