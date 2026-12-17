// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Session;

/// <summary>
/// Why a control request was refused: a JSON-RPC 2.0 error code and a message naming what was wrong, worded
/// for whoever reads the error response. A refusal is the end of that connection: the host answers with it and
/// closes, because bytes it could not read leave it unsure where the next request starts.
/// </summary>
/// <param name="Code">The JSON-RPC error code, one of the constants on this type.</param>
/// <param name="Message">What was wrong, in one sentence, naming the part of the request it was wrong in.</param>
public readonly record struct ControlRefusal(int Code, string Message)
{
    /// <summary>The content was not valid JSON, or not valid UTF-8 (JSON-RPC 2.0, section 5.1).</summary>
    public const int ParseError = -32700;

    /// <summary>The bytes were valid JSON, or valid framing, but not a request this host serves.</summary>
    public const int InvalidRequest = -32600;

    /// <summary>No method of that name is registered on this host.</summary>
    public const int MethodNotFound = -32601;

    /// <summary>The method this host ran for the request failed (JSON-RPC 2.0, section 5.1).</summary>
    public const int InternalError = -32603;

    /// <summary>
    /// The request carried no token, or not this run's token. In the range JSON-RPC 2.0 leaves to the server
    /// (-32000 to -32099), because the specification defines no code for an unauthenticated caller.
    /// </summary>
    public const int Unauthorized = -32001;
}
