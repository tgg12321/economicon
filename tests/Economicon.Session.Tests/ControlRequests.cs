// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;

namespace Economicon.Session.Tests;

/// <summary>
/// The bytes a control client puts on the wire, written the way <see cref="ControlRequestReader"/> documents
/// them, so a test says what is wrong with a request rather than how a request is framed.
/// </summary>
internal static class ControlRequests
{
    /// <summary>This run's token in these tests: the length and alphabet <c>econ serve</c> writes.</summary>
    public const string Token = "9Hk2mQ7tZ1xV4bN8cR0pS6wY3dL5fJ7gA2eU9iO1kT4";

    public static byte[] TokenBytes => Encoding.ASCII.GetBytes(Token);

    /// <summary>A whole request: the content's byte length, this run's token, then the JSON.</summary>
    public static byte[] Framed(string json) => Framed(json, Token);

    /// <summary>A whole request carrying <paramref name="token"/> instead of this run's token.</summary>
    public static byte[] Framed(string json, string token) =>
        Headed(Encoding.UTF8.GetByteCount(json), token, Encoding.UTF8.GetBytes(json));

    /// <summary>A request whose headers say <paramref name="contentLength"/> however long the content is.</summary>
    public static byte[] Claiming(int contentLength, byte[] content) => Headed(contentLength, Token, content);

    public static ControlRequestReader ReaderOver(params byte[][] requests) =>
        new(new MemoryStream(Joined(requests)), TokenBytes);

    private static byte[] Headed(int contentLength, string token, byte[] content)
    {
        var headers = Encoding.ASCII.GetBytes(string.Create(
            CultureInfo.InvariantCulture,
            $"Content-Length: {contentLength}\r\nToken: {token}\r\n\r\n"));
        return Joined([headers, content]);
    }

    private static byte[] Joined(byte[][] parts)
    {
        var bytes = new byte[parts.Sum(part => part.Length)];
        var at = 0;
        foreach (var part in parts)
        {
            part.CopyTo(bytes, at);
            at += part.Length;
        }

        return bytes;
    }
}
