// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// One command a scenario file scripts, as the file says it: which player slot gives it, the tick it is
/// submitted after, its command type and the payload bytes the type's action reads its input from. The run
/// submits it to the session once that tick has run, which gives it the slot's next sequence number and the
/// tick the turn delay points at (docs/formats/scenario-file.md).
/// </summary>
/// <param name="Slot">The player slot the command comes from, under the scenario's slot count.</param>
/// <param name="AfterTick">The tick the command is submitted after: it is applied in that tick plus the turn delay.</param>
/// <param name="Type">The command type, by the ID a module of the scenario registered it under.</param>
/// <param name="Payload">The bytes the command carries, which the file writes in hexadecimal.</param>
internal sealed record ScenarioCommand(int Slot, int AfterTick, NamespacedId Type, byte[] Payload);
