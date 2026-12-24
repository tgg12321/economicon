// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Session;

namespace Economicon.Cli.Tests;

/// <summary>
/// Reaches a served world the way <c>econ call</c> does - the real <see cref="ControlClient"/> over the
/// connection file in a run folder - so these tests drive a host through the client that ships, and a
/// change to the framing cannot pass unseen on one side of it.
/// </summary>
internal static class ControlCaller
{
    /// <summary>Connects to the world served out of this run folder.</summary>
    public static ControlClient ConnectTo(string runFolder)
    {
        var file = TheConnectionFileIn(runFolder);
        return ControlClient.ConnectTo(file.Endpoint, file.Token);
    }

    /// <summary>The address the connection file in this run folder names.</summary>
    public static string AddressOf(string runFolder) => TheConnectionFileIn(runFolder).Endpoint;

    /// <summary>The token the connection file in this run folder names.</summary>
    public static string TokenOf(string runFolder) => TheConnectionFileIn(runFolder).Token;

    private static ConnectionFile TheConnectionFileIn(string runFolder) =>
        ConnectionFile.ReadFrom(runFolder)
        ?? throw new TimeoutException($"No world is being served out of '{runFolder}'.");
}
