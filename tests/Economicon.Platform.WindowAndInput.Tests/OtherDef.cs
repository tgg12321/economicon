// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Platform.WindowAndInput.Tests;

/// <summary>
/// A def type that is not a binding, registered beside the engine's own in the test pack: a real pack holds
/// the game's own defs as well, and the binding table takes only the ones that are bindings.
/// </summary>
internal sealed record OtherDef
{
    public required long Count { get; init; }
}
