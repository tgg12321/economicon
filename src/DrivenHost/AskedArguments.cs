// SPDX-License-Identifier: AGPL-3.0-only

// A composition root's own control wiring, compiled into every program that serves a screen, as the rest of
// this folder is (src/DrivenHost/DrivenTicks.cs says why).

using System.Text.Json;
using Economicon.Session;

namespace Economicon.DrivenHost;

/// <summary>
/// The arguments of one control request, opened for reading. Every method of this folder reads what it was
/// asked for the same way, so a request carrying no arguments at all and one carrying something that is not
/// an object are the same thing to all of them: a method given nothing.
/// </summary>
internal static class AskedArguments
{
    /// <summary>
    /// Leaves the reader on the first name of the request's arguments object, or answers false where there is
    /// none: a client that names no arguments at all sends none, and a reader over no bytes throws rather
    /// than reading nothing, so the empty case is answered before one is read.
    /// </summary>
    internal static bool TryOpen(in ControlRequest request, out Utf8JsonReader reader)
    {
        reader = new Utf8JsonReader(request.Arguments.Span);
        return !request.Arguments.IsEmpty && reader.Read() && reader.TokenType == JsonTokenType.StartObject;
    }
}
