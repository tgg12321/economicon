// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;

namespace Economicon.Host;

/// <summary>
/// Answer what the interface takes of this frame's input. The host runs this after the pump and before it
/// resolves its bindings, so what the interface took never reaches a bound action or an order.
/// </summary>
public delegate TakenInput TakeInput(InputState input);
