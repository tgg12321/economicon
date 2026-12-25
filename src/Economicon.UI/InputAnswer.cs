// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// What an agent is told about an input it asked a running screen for: whether it reached the widget, and
/// the frame it was applied at, which is the frame after the one that was in flight when it asked. An agent
/// reads what the input did from the tree of that frame or a later one.
/// </summary>
/// <param name="Refusal">Why the input could not reach the widget, or <see cref="InputRefusal.None"/>.</param>
/// <param name="Frame">The frame the input was applied at.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct InputAnswer(InputRefusal Refusal, long Frame);
