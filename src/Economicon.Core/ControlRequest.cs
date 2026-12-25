// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// One control request, read off a client's stream: the method to run, the arguments to run it with, and the
/// id the response must carry back.
/// </summary>
/// <remarks>
/// <see cref="Id"/> and <see cref="Arguments"/> may point into the buffer the reader that read them owns, which
/// its next read fills again: a host answers a request before it reads the next one, so it reads them where
/// they lie rather than copying every request.
/// </remarks>
/// <param name="Method">The method name, as the request spelled it.</param>
/// <param name="Id">
/// The id's JSON, a number or a string exactly as the client wrote it, which the response carries back
/// unchanged so a client can match an answer to what it asked.
/// </param>
/// <param name="Arguments">The arguments object's JSON, empty when the request carried none.</param>
public readonly record struct ControlRequest(
    string Method,
    ReadOnlyMemory<byte> Id,
    ReadOnlyMemory<byte> Arguments);
