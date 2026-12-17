// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.Session;

/// <summary>
/// One method of the control API: it does what <paramref name="request"/> asks and writes one JSON value into
/// <paramref name="result"/>, which becomes the result member of the response.
/// </summary>
/// <remarks>
/// A method runs on the host's own thread, between ticks, so it may read and change the world it was built
/// over. It must write exactly one value: write <c>null</c> when a method has nothing to report.
/// </remarks>
/// <param name="request">What was asked, with the arguments as the JSON the client sent.</param>
/// <param name="result">The writer the result value goes into.</param>
public delegate void ControlMethod(in ControlRequest request, Utf8JsonWriter result);
