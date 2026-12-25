// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.Core;

/// <summary>
/// What running one console entry does: it does what <paramref name="request"/> asks and writes one JSON value
/// into <paramref name="result"/>, which becomes the result member of a control response and the answer a
/// typed line gets. A method of the control API and a console command a module registered are both written
/// this way, which is what lets one registry run either (work/m5-devtools-console/goal.md, <i>One registry</i>).
/// </summary>
/// <remarks>
/// A method runs on the host's own thread, between ticks, so it may read and change the world it was built
/// over. It must write exactly one value: write <c>null</c> when a method has nothing to report. Anything
/// that changes the world is submitted as a command, so a replay of the run holds it.
/// </remarks>
/// <param name="request">What was asked, with the arguments as the JSON the client sent.</param>
/// <param name="result">The writer the result value goes into.</param>
public delegate void ControlMethod(in ControlRequest request, Utf8JsonWriter result);
