// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace IdleGame;

/// <summary>
/// What one purchase tells the game: which workshop kind to stand another of, or which upgrade to own, at
/// the price that thing asks. Marked the way a pack marks its own payloads, so the build writes its reader
/// and writer (<see cref="ByteFormatAttribute"/>).
/// </summary>
/// <param name="Row">
/// What to buy, as the row the load numbers it among the defs of its kind, in slot order: the content
/// fingerprint of a save or a replay pins that numbering along with the packs that named them.
/// </param>
[ByteFormat]
[StructLayout(LayoutKind.Auto)]
public readonly partial record struct Purchase(int Row);
