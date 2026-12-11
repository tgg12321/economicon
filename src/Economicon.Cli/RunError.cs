// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// An engine error one run met: the tick it happened on, the system that was running, the module that
/// brought that system, and what the exception said. It is what makes a run's report say where a run broke
/// rather than only that it did (design section 9, <c>errors</c> with tick and system).
/// </summary>
internal sealed record RunError(long Tick, string System, string Module, string Message);
