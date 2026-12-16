// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>The world's fault as a JSON report, with IDs written in their external form.</summary>
internal sealed record WorldFaultReport(long Tick, string Source, string Module, string ErrorType, string ErrorMessage)
{
    public static WorldFaultReport? Of(WorldFault? fault) => fault is null
        ? null
        : new(fault.Tick, fault.Source.ToString(), fault.Module.ToString(), fault.ErrorType, fault.ErrorMessage);
}
