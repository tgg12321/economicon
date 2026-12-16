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

    /// <summary>The token header a well-formed request carries, for a test that writes its own headers.</summary>
    public const string TokenLine = $"Token: {Token}\r\n";

    public static byte[] TokenBytes => Encoding.ASCII.GetBytes(Token);

    /// <summary>A whole request: the content's byte length, this run's token, then the JSON.</summary>
    public static byte[] Framed(string json) => Framed(json, Token);

    /// <summary>A whole request carrying <paramref name="token"/> instead of this run's token.</summary>
    public static byte[] Framed(string json, string token) =>
        Headed(FormattableString.Invariant($"Content-Length: {Encoding.UTF8.GetByteCount(json)}\r\nToken: {token}\r\n\r\n"), json);

    /// <summary>A request whose headers say <paramref name="contentLength"/> however long the content is.</summary>
    public static byte[] Claiming(int contentLength, byte[] content) =>
        Joined(
        [
            Encoding.ASCII.GetBytes(FormattableString.Invariant($"Content-Length: {contentLength}\r\n{TokenLine}\r\n")),
            content,
        ]);

    /// <summary>
    /// A whole request whose header block is exactly <paramref name="headerBlockBytes"/> long, padded out with
    /// the spaces a client may leave between a header's colon and its value, for the header limit's own tests.
    /// </summary>
    public static byte[] FramedInHeaderBlockOf(int headerBlockBytes, string json) =>
        ClaimingInHeaderBlockOf(headerBlockBytes, Encoding.UTF8.GetByteCount(json), Encoding.UTF8.GetBytes(json));

    /// <summary>
    /// A request whose header block is exactly <paramref name="headerBlockBytes"/> long and says
    /// <paramref name="contentLength"/> however long the content is: the framing the two limits' tests draw from.
    /// </summary>
    public static byte[] ClaimingInHeaderBlockOf(int headerBlockBytes, int contentLength, byte[] content)
    {
        var block = FormattableString.Invariant($"Content-Length:{contentLength}\r\n{TokenLine}\r\n");
        var padded = block.Insert("Content-Length:".Length, new string(' ', headerBlockBytes - block.Length));
        return Joined([Encoding.ASCII.GetBytes(padded), content]);
    }

    /// <summary>A request with <paramref name="headerBlock"/> written out as it is, for the header's own tests.</summary>
    public static byte[] Headed(string headerBlock, string json) =>
        Joined([Encoding.ASCII.GetBytes(headerBlock), Encoding.UTF8.GetBytes(json)]);

    public static ControlRequestReader ReaderOver(params byte[][] requests) =>
        new(new MemoryStream(Joined(requests)), TokenBytes);

    public static ClientBytes ClientSending(params byte[][] requests) => new(Joined(requests));

    /// <summary>The JSON of each response the host wrote back, unframed.</summary>
    public static IReadOnlyList<string> ResponsesTo(ClientBytes client)
    {
        var written = client.Received;
        var responses = new List<string>();
        var at = 0;
        while (at < written.Length)
        {
            var blankLine = written.AsSpan(at).IndexOf("\r\n\r\n"u8);
            var headers = Encoding.ASCII.GetString(written, at, blankLine);
            var length = int.Parse(
                headers["Content-Length: ".Length..],
                NumberStyles.None,
                CultureInfo.InvariantCulture);
            at += blankLine + 4;
            responses.Add(Encoding.UTF8.GetString(written, at, length));
            at += length;
        }

        return responses;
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
