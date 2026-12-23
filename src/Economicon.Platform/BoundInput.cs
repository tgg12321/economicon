// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Platform;

/// <summary>Which kind of input a binding reads, which is how the frame's state is asked for it.</summary>
internal enum BoundInput
{
    Key,
    MouseButton,
    MouseWheel,
    GamepadButton,
    GamepadAxis,
}
