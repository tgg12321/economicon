// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What the engine's rejection event carries: the command a tick refused and why (design section 4.7). Every
/// rejected command publishes one, of the event type <see cref="CommandRejections.EventType"/>, which the
/// engine registers for every world and marks outbound, so the sim's own packs read it in the tick the
/// command targeted and the host reads it when that tick closes.
/// </summary>
/// <param name="CommandTypeKey">
/// The key of the refused command's type ID (<see cref="NamespacedId.Key"/>), the same number in every
/// process and on every machine. A reader matches it against the key of an ID it names itself.
/// </param>
/// <param name="PlayerSlot">The slot of the player the command came from.</param>
/// <param name="TargetTick">The tick that refused it, which is the tick the command targeted.</param>
/// <param name="Sequence">The command's number among those of its player slot.</param>
/// <param name="ReasonKey">
/// The key of the reason's ID, an action's own (<c>pack:name</c>) or one of the engine's
/// (<see cref="CommandRejections"/>).
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct CommandRejected(
    ulong CommandTypeKey, int PlayerSlot, long TargetTick, long Sequence, ulong ReasonKey);
