// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// What <see cref="ControlRequestReader"/> takes off a client's stream: whole requests that carry this run's
/// token, and a refusal naming what was wrong for everything else.
/// </summary>
public class ControlRequestReaderTests
{
    private const string WellFormed = """{"jsonrpc":"2.0","id":7,"method":"step","params":{"ticks":3}}""";

    // What a request of nothing but a method name takes besides the name itself, so a test can pad a method
    // name out to content of exactly the limit.
    private const int WrapperBytes = 36;

    // Content of exactly the limit: the longest request a client may send, as the reader's own documentation
    // has it.
    private static readonly string ContentOfTheLimit =
        $$"""{"jsonrpc":"2.0","id":1,"method":"{{new string('p', ControlRequestReader.ContentByteLimit - WrapperBytes)}}"}""";

    [Test]
    public void TryRead_AWellFormedRequest_GivesItsMethodArgumentsAndId()
    {
        var reader = ControlRequests.ReaderOver(ControlRequests.Framed(WellFormed));

        var read = reader.TryRead(out var request);

        Assert.Multiple(() =>
        {
            Assert.That(read, Is.True);
            Assert.That(reader.Refusal, Is.Null);
            Assert.That(request.Method, Is.EqualTo("step"));
            Assert.That(Encoding.UTF8.GetString(request.Id.Span), Is.EqualTo("7"));
            Assert.That(Encoding.UTF8.GetString(request.Arguments.Span), Is.EqualTo("""{"ticks":3}"""));
        });
    }

    [Test]
    public void TryRead_ARequestWithoutParams_GivesNoArguments()
    {
        var reader = ControlRequests.ReaderOver(ControlRequests.Framed("""{"jsonrpc":"2.0","id":"a","method":"stop"}"""));

        var read = reader.TryRead(out var request);

        Assert.Multiple(() =>
        {
            Assert.That(read, Is.True);
            Assert.That(request.Method, Is.EqualTo("stop"));
            Assert.That(Encoding.UTF8.GetString(request.Id.Span), Is.EqualTo("\"a\""));
            Assert.That(request.Arguments.IsEmpty, Is.True);
        });
    }

    [Test]
    public void TryRead_TwoRequestsOnOneConnection_GivesBothInArrivalOrder()
    {
        var reader = ControlRequests.ReaderOver(
            ControlRequests.Framed("""{"jsonrpc":"2.0","id":1,"method":"step"}"""),
            ControlRequests.Framed("""{"jsonrpc":"2.0","id":2,"method":"stop"}"""));

        Assert.Multiple(() =>
        {
            Assert.That(reader.TryRead(out var first), Is.True);
            Assert.That(first.Method, Is.EqualTo("step"));
            Assert.That(reader.TryRead(out var second), Is.True);
            Assert.That(second.Method, Is.EqualTo("stop"));
            Assert.That(reader.TryRead(out _), Is.False);
            Assert.That(reader.Refusal, Is.Null);
        });
    }

    [Test]
    public void TryRead_TheClientClosedTheConnection_GivesNothingAndRefusesNothing()
    {
        var reader = ControlRequests.ReaderOver([]);

        Assert.Multiple(() =>
        {
            Assert.That(reader.TryRead(out _), Is.False);
            Assert.That(reader.Refusal, Is.Null);
        });
    }

    [TestCase("", TestName = "TryRead_NoToken_IsUnauthorized")]
    [TestCase("not-this-runs-token", TestName = "TryRead_AWrongToken_IsUnauthorized")]
    [TestCase("9Hk2mQ7tZ1xV4bN8cR0pS6wY3dL5fJ7gA2eU9iO1kT5", TestName = "TryRead_ATokenWrongInItsLastByte_IsUnauthorized")]
    public void TryRead_NotThisRunsToken_IsUnauthorized(string token)
    {
        var reader = ControlRequests.ReaderOver(ControlRequests.Framed(WellFormed, token));

        Assert.Multiple(() =>
        {
            Assert.That(reader.TryRead(out _), Is.False);
            Assert.That(reader.Refusal?.Code, Is.EqualTo(ControlRefusal.Unauthorized));
            Assert.That(reader.Refusal?.Message, Does.Contain("token"));
        });
    }

    [Test]
    public void TryRead_NoTokenHeaderAtAll_IsUnauthorized()
    {
        var reader = ControlRequests.ReaderOver(
            ControlRequests.Headed("Content-Length: 2\r\n\r\n", "{}"));

        Assert.Multiple(() =>
        {
            Assert.That(reader.TryRead(out _), Is.False);
            Assert.That(reader.Refusal?.Code, Is.EqualTo(ControlRefusal.Unauthorized));
        });
    }

    [Test]
    public void TryRead_ContentOverTheLimit_IsRefusedWithoutReadingIt()
    {
        var content = new byte[4 * 1024 * 1024];
        using var client = ControlRequests.ClientSending(ControlRequests.Claiming(content.Length, content));
        var reader = new ControlRequestReader(client, ControlRequests.TokenBytes);

        Assert.Multiple(() =>
        {
            Assert.That(reader.TryRead(out _), Is.False);
            Assert.That(reader.Refusal?.Code, Is.EqualTo(ControlRefusal.InvalidRequest));
            Assert.That(reader.Refusal?.Message, Does.Contain("over the limit"));
            Assert.That(
                client.ReadCount,
                Is.LessThanOrEqualTo(ControlRequestReader.HeaderByteLimit + 1),
                "the content must still be unread when its length is refused");
        });
    }

    [Test]
    public void TryRead_ContentOneByteOverTheLimit_IsRefused()
    {
        var reader = ControlRequests.ReaderOver(
            ControlRequests.Claiming(ControlRequestReader.ContentByteLimit + 1, []));

        Assert.Multiple(() =>
        {
            Assert.That(reader.TryRead(out _), Is.False);
            Assert.That(reader.Refusal?.Code, Is.EqualTo(ControlRefusal.InvalidRequest));
        });
    }

    [Test]
    public void TryRead_ContentAtTheLimit_IsRead()
    {
        var padding = new string('p', ControlRequestReader.ContentByteLimit - 36);
        var reader = ControlRequests.ReaderOver(
            ControlRequests.Framed($$"""{"jsonrpc":"2.0","id":1,"method":"{{padding}}"}"""));

        Assert.Multiple(() =>
        {
            Assert.That(reader.TryRead(out var request), Is.True);
            Assert.That(request.Method, Has.Length.EqualTo(padding.Length));
            Assert.That(reader.Refusal, Is.Null);
        });
    }

    [Test]
    public void TryRead_ContentCutShort_IsRefused()
    {
        var reader = ControlRequests.ReaderOver(ControlRequests.Claiming(60, Encoding.UTF8.GetBytes("{\"jsonrpc\"")));

        Assert.Multiple(() =>
        {
            Assert.That(reader.TryRead(out _), Is.False);
            Assert.That(reader.Refusal?.Code, Is.EqualTo(ControlRefusal.InvalidRequest));
            Assert.That(reader.Refusal?.Message, Does.Contain("Content-Length"));
        });
    }

    [TestCase("Content-Length 2\r\n", TestName = "TryRead_AHeaderWithNoColon_IsRefused")]
    [TestCase("Content-Length: two\r\n", TestName = "TryRead_ALengthThatIsNotANumber_IsRefused")]
    [TestCase("Content-Length: -2\r\n", TestName = "TryRead_ANegativeLength_IsRefused")]
    [TestCase("Content-Length: 99999999999999\r\n", TestName = "TryRead_ALengthTooLongToBeACount_IsRefused")]
    [TestCase("Content-Length: 2\r\nContent-Length: 2\r\n", TestName = "TryRead_ALengthGivenTwice_IsRefused")]
    [TestCase("Content-Type: application/json\r\nContent-Length: 2\r\n", TestName = "TryRead_AHeaderThisHostDoesNotServe_IsRefused")]
    [TestCase("\r\n", TestName = "TryRead_NoHeadersAtAll_IsRefused")]
    public void TryRead_AHeaderBlockThisHostCannotRead_IsRefused(string headerLines)
    {
        var reader = ControlRequests.ReaderOver(
            ControlRequests.Headed($"{headerLines}{ControlRequests.TokenLine}\r\n", "{}"));

        Assert.Multiple(() =>
        {
            Assert.That(reader.TryRead(out _), Is.False);
            Assert.That(reader.Refusal?.Code, Is.EqualTo(ControlRefusal.InvalidRequest));
            Assert.That(reader.Refusal?.Message, Is.Not.Empty);
        });
    }

    [Test]
    public void TryRead_AHeaderBlockOverItsLimit_IsRefused()
    {
        var reader = ControlRequests.ReaderOver(
            ControlRequests.Headed($"Token: {new string('t', ControlRequestReader.HeaderByteLimit)}\r\n\r\n", "{}"));

        Assert.Multiple(() =>
        {
            Assert.That(reader.TryRead(out _), Is.False);
            Assert.That(reader.Refusal?.Code, Is.EqualTo(ControlRefusal.InvalidRequest));
            Assert.That(reader.Refusal?.Message, Does.Contain("header block"));
        });
    }

    [Test]
    public void TryRead_AHeaderBlockOneByteOverItsLimit_IsRefusedByName()
    {
        var reader = ControlRequests.ReaderOver(
            ControlRequests.FramedInHeaderBlockOf(ControlRequestReader.HeaderByteLimit + 1, ContentOfTheLimit));

        Assert.Multiple(() =>
        {
            Assert.That(reader.TryRead(out _), Is.False);
            Assert.That(reader.Refusal?.Code, Is.EqualTo(ControlRefusal.InvalidRequest));
            Assert.That(reader.Refusal?.Message, Does.Contain("header block"));
        });
    }

    [Test]
    public void TryRead_AHeaderBlockAndContentBothAtTheirLimits_IsRead()
    {
        var reader = ControlRequests.ReaderOver(
            ControlRequests.FramedInHeaderBlockOf(ControlRequestReader.HeaderByteLimit, ContentOfTheLimit));

        Assert.Multiple(() =>
        {
            Assert.That(reader.TryRead(out var request), Is.True);
            Assert.That(request.Method, Has.Length.EqualTo(ContentOfTheLimit.Length - WrapperBytes));
            Assert.That(reader.Refusal, Is.Null);
        });
    }

    [Test]
    public void TryRead_TheStreamEndedInsideTheHeaders_IsRefused()
    {
        var reader = ControlRequests.ReaderOver(ControlRequests.Headed("Content-Length: 2\r\n", string.Empty));

        Assert.Multiple(() =>
        {
            Assert.That(reader.TryRead(out _), Is.False);
            Assert.That(reader.Refusal?.Code, Is.EqualTo(ControlRefusal.InvalidRequest));
            Assert.That(reader.Refusal?.Message, Does.Contain("blank line"));
        });
    }

    [TestCase("""[{"jsonrpc":"2.0","id":1,"method":"step"}]""", TestName = "TryRead_ABatch_IsRefused")]
    [TestCase("7", TestName = "TryRead_ContentThatIsNotAnObject_IsRefused")]
    [TestCase("""{"jsonrpc":"1.0","id":1,"method":"step"}""", TestName = "TryRead_AnotherVersionOfJsonRpc_IsRefused")]
    [TestCase("""{"id":1,"method":"step"}""", TestName = "TryRead_NoVersion_IsRefused")]
    [TestCase("""{"jsonrpc":"2.0","id":1}""", TestName = "TryRead_NoMethod_IsRefused")]
    [TestCase("""{"jsonrpc":"2.0","id":1,"method":3}""", TestName = "TryRead_AMethodThatIsNotAString_IsRefused")]
    [TestCase("""{"jsonrpc":"2.0","id":1,"method":""}""", TestName = "TryRead_AnEmptyMethodName_IsRefused")]
    [TestCase("""{"jsonrpc":"2.0","id":1,"method":"rpc.list"}""", TestName = "TryRead_AReservedMethodName_IsRefused")]
    [TestCase("""{"jsonrpc":"2.0","method":"step"}""", TestName = "TryRead_ANotificationWithNoId_IsRefused")]
    [TestCase("""{"jsonrpc":"2.0","id":{},"method":"step"}""", TestName = "TryRead_AnIdThatIsNotANumberOrString_IsRefused")]
    [TestCase("""{"jsonrpc":"2.0","id":1,"method":"step","params":[3]}""", TestName = "TryRead_ParamsThatAreNotAnObject_IsRefused")]
    [TestCase("""{"jsonrpc":"2.0","id":1,"method":"step","ticks":3}""", TestName = "TryRead_AMemberNoRequestHas_IsRefused")]
    [TestCase("""{"jsonrpc":"2.0","id":1,"method":"step","method":"stop"}""", TestName = "TryRead_AMemberGivenTwice_IsRefused")]
    [TestCase("""{"jsonrpc":"2.0","id":1,"method":"step"} {}""", TestName = "TryRead_MoreThanOneValueInTheContent_IsRefused")]
    [TestCase("""{"jsonrpc":"2.0","id":1,"method":"step",}""", TestName = "TryRead_ATrailingComma_IsRefused")]
    [TestCase("""{"jsonrpc":"2.0","id":1,"method":"step"/*why*/}""", TestName = "TryRead_AComment_IsRefused")]
    [TestCase("""{"jsonrpc":"2.0","id":1,"method":"step\""", TestName = "TryRead_ContentCutOffMidString_IsRefused")]
    [TestCase("", TestName = "TryRead_NoContentAtAll_IsRefused")]
    public void TryRead_ContentThatIsNotARequest_IsRefusedWithAReason(string json)
    {
        var reader = ControlRequests.ReaderOver(ControlRequests.Framed(json));

        Assert.Multiple(() =>
        {
            Assert.That(reader.TryRead(out _), Is.False);
            Assert.That(
                reader.Refusal?.Code,
                Is.EqualTo(ControlRefusal.InvalidRequest).Or.EqualTo(ControlRefusal.ParseError));
            Assert.That(reader.Refusal?.Message, Is.Not.Empty);
        });
    }

    [Test]
    public void TryRead_JsonNestedPastTheReadersDepth_IsRefused()
    {
        var deep = string.Concat(Enumerable.Repeat("""{"a":""", 200)) + "1" + new string('}', 200);
        var reader = ControlRequests.ReaderOver(
            ControlRequests.Framed($$"""{"jsonrpc":"2.0","id":1,"method":"step","params":{{deep}}}"""));

        Assert.Multiple(() =>
        {
            Assert.That(reader.TryRead(out _), Is.False);
            Assert.That(reader.Refusal?.Code, Is.EqualTo(ControlRefusal.ParseError));
        });
    }

    [Test]
    public void TryRead_ContentThatIsNotValidUtf8_IsRefused()
    {
        var content = Encoding.UTF8.GetBytes("""{"jsonrpc":"2.0","id":1,"method":"step","params":{"name":"xx"}}""");
        content[^5] = 0xC3;
        content[^4] = 0x28;
        var reader = ControlRequests.ReaderOver(ControlRequests.Claiming(content.Length, content));

        Assert.Multiple(() =>
        {
            Assert.That(reader.TryRead(out _), Is.False);
            Assert.That(reader.Refusal?.Code, Is.EqualTo(ControlRefusal.ParseError));
            Assert.That(reader.Refusal?.Message, Does.Contain("UTF-8"));
        });
    }

    [Test]
    public void TryRead_AfterARefusal_GivesNothingMoreEvenWhenTheNextRequestIsWellFormed()
    {
        var reader = ControlRequests.ReaderOver(
            ControlRequests.Framed(WellFormed, "not-this-runs-token"),
            ControlRequests.Framed(WellFormed));

        Assert.Multiple(() =>
        {
            Assert.That(reader.TryRead(out _), Is.False);
            Assert.That(reader.TryRead(out _), Is.False);
            Assert.That(reader.Refusal?.Code, Is.EqualTo(ControlRefusal.Unauthorized));
        });
    }
}
