// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// One console entry over one run: what a console and a control client are told about it, and the code a run
/// of it reaches. A method of the control API and a console command a module registered are both held this
/// way, which is what lets one registry run either (work/m5-devtools-console/goal.md, <i>One registry</i>).
/// </summary>
/// <remarks>
/// A declaration (<see cref="ConsoleEntry"/>) is what a host lists without a run to reach - <c>econ call</c>
/// prints the control API's methods with no world open - so the two are apart: the declaration is static and
/// the code is a run's own.
/// </remarks>
/// <param name="Declares">What the entry is called, what it does and what it takes.</param>
/// <param name="Runs">What running it does, over the run this entry belongs to.</param>
public readonly record struct RunnableEntry(ConsoleEntry Declares, ControlMethod Runs);
