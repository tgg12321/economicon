// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One command a tick refused, as a host reads it back off the world (<see cref="World.GetRejectedCommand"/>):
/// which command it was and why it was refused, with the command type and the reason as the
/// <c>pack:name</c> IDs they were refused under.
/// </summary>
/// <remarks>
/// The same refusal reaches the sim's own packs as <see cref="CommandRejected"/>, which carries the two IDs
/// as keys because a sim event is a value a tick copies. A key is a hash and resolves to nothing, so a host
/// that writes a run's refusals out - <c>report.json</c>, a replay's notes - reads them here instead and
/// names them (.claude/rules/moddability.md).
/// </remarks>
/// <param name="Tick">The tick that refused the command, which is the tick the command targeted.</param>
/// <param name="PlayerSlot">The slot of the player the command came from.</param>
/// <param name="Sequence">The command's number among those of its player slot.</param>
/// <param name="Type">The refused command's type, by the ID it named.</param>
/// <param name="Reason">
/// Why it was refused: an action's own reason, or one of the engine's
/// (<see cref="CommandRejections"/>, <see cref="Tunables"/>).
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct RejectedCommand(
    long Tick, int PlayerSlot, long Sequence, NamespacedId Type, NamespacedId Reason);
