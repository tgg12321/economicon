// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// What a client gets back for what it sent: the method its request named run over its arguments, and its own
/// id on the response, or an error that says what the host would not do, with the world left as it was.
/// </summary>
[TestFixture]
public class ControlConnectionTests
{
    private const string Ping = "play:ping";

    private const string Echo = "play:echo";

    private const string Fails = "play:fails";

    private const string Advance = "play:advance";

    private static readonly Dictionary<string, ControlMethod> Served =
        new(StringComparer.Ordinal)
        {
            [Ping] = static (in ControlRequest _, Utf8JsonWriter result) => result.WriteStringValue("pong"),
            [Echo] = static (in ControlRequest request, Utf8JsonWriter result) =>
                result.WriteRawValue(request.Arguments.Span, skipInputValidation: true),
            [Fails] = static (in ControlRequest _, Utf8JsonWriter _) =>
                throw new InvalidOperationException("the ledger has no row 9."),
        };

    [Test]
    public void Serve_AKnownMethod_AnswersWithTheRequestsOwnId()
    {
        string[] answered = ["""{"jsonrpc":"2.0","id":7,"result":"pong"}"""];

        var responses = Answers(ControlRequests.Framed($$"""{"jsonrpc":"2.0","method":"{{Ping}}","id":7}"""));

        Assert.That(responses, Is.EqualTo(answered));
    }

    // An id is a client's own; it comes back as it was written, whether it was a number or a string.
    [Test]
    public void Serve_ARequestIdentifiedByAString_AnswersWithThatString()
    {
        string[] answered = ["""{"jsonrpc":"2.0","id":"a-7","result":"pong"}"""];

        var responses = Answers(ControlRequests.Framed($$"""{"jsonrpc":"2.0","method":"{{Ping}}","id":"a-7"}"""));

        Assert.That(responses, Is.EqualTo(answered));
    }

    // The arguments a method reads are the request's own params, not the bytes around them.
    [Test]
    public void Serve_AMethodReadingItsArguments_GivesItTheRequestsParams()
    {
        string[] answered = ["""{"jsonrpc":"2.0","id":1,"result":{"row":2}}"""];

        var responses = Answers(
            ControlRequests.Framed($$"""{"jsonrpc":"2.0","method":"{{Echo}}","params":{"row":2},"id":1}"""));

        Assert.That(responses, Is.EqualTo(answered));
    }

    [Test]
    public void Serve_TwoRequests_AnswersBothInArrivalOrder()
    {
        string[] answered =
        [
            """{"jsonrpc":"2.0","id":1,"result":"pong"}""",
            """{"jsonrpc":"2.0","id":2,"result":{"n":2}}""",
        ];

        var responses = Answers(
            ControlRequests.Framed($$"""{"jsonrpc":"2.0","method":"{{Ping}}","id":1}"""),
            ControlRequests.Framed($$"""{"jsonrpc":"2.0","method":"{{Echo}}","params":{"n":2},"id":2}"""));

        Assert.That(responses, Is.EqualTo(answered));
    }

    [Test]
    public void Serve_AMethodThisHostDoesNotServe_AnswersMethodNotFoundWithTheRequestsOwnId()
    {
        string[] answered =
        [
            """{"jsonrpc":"2.0","id":4,"error":{"code":-32601,"message":"this host serves no method named play:nothing."}}""",
        ];

        var responses = Answers(ControlRequests.Framed("""{"jsonrpc":"2.0","method":"play:nothing","id":4}"""));

        Assert.That(responses, Is.EqualTo(answered));
    }

    // A method is engine or mod code run over a client's arguments: when it throws, that request fails and the
    // next one is still answered. Otherwise one bad call would take the whole connection down with it.
    [Test]
    public void Serve_AMethodThatThrows_AnswersInternalErrorAndAnswersTheNextRequest()
    {
        string[] answered =
        [
            """{"jsonrpc":"2.0","id":1,"error":{"code":-32603,"message":"the ledger has no row 9."}}""",
            """{"jsonrpc":"2.0","id":2,"result":"pong"}""",
        ];

        var responses = Answers(
            ControlRequests.Framed($$"""{"jsonrpc":"2.0","method":"{{Fails}}","id":1}"""),
            ControlRequests.Framed($$"""{"jsonrpc":"2.0","method":"{{Ping}}","id":2}"""));

        Assert.That(responses, Is.EqualTo(answered));
    }

    // The id of a request that was never read is not known, so the refusal carries none (JSON-RPC 2.0, 5).
    // The message is escaped as the JSON writer's default encoder escapes it, which a client decodes back.
    [Test]
    public void Serve_ARequestCarryingTheWrongToken_AnswersUnauthorizedWithNoId()
    {
        string[] answered =
        [
            """{"jsonrpc":"2.0","id":null,"error":{"code":-32001,"message":"the request carried no token, or not this run\u0027s token."}}""",
        ];

        var responses = Answers(
            ControlRequests.Framed($$"""{"jsonrpc":"2.0","method":"{{Ping}}","id":1}""", "not-this-runs-token"));

        Assert.That(responses, Is.EqualTo(answered));
    }

    // The point of the token: a caller without it moves nothing. The same request with the token does advance
    // the world, so this says the token is what stopped it, not that the method does nothing.
    [Test]
    public void Serve_ARequestCarryingTheWrongToken_LeavesTheWorldAsItWas()
    {
        using var host = new WorldHost();
        var world = host.Build();
        var hashBefore = world.StateHashNow();

        var responses = Answers(
            Advancing(world),
            ControlRequests.Framed($$"""{"jsonrpc":"2.0","method":"{{Advance}}","id":1}""", "not-this-runs-token"));

        Assert.Multiple(() =>
        {
            Assert.That(world.Tick, Is.Zero, "the method ran");
            Assert.That(world.StateHashNow(), Is.EqualTo(hashBefore));
            Assert.That(responses, Has.Count.EqualTo(1));
            Assert.That(responses[0], Does.Contain("-32001"));
        });
    }

    [Test]
    public void Serve_ARequestCarryingThisRunsToken_RunsTheMethodOverTheWorld()
    {
        string[] answered = ["""{"jsonrpc":"2.0","id":1,"result":1}"""];
        using var host = new WorldHost();
        var world = host.Build();

        var responses = Answers(
            Advancing(world),
            ControlRequests.Framed($$"""{"jsonrpc":"2.0","method":"{{Advance}}","id":1}"""));

        Assert.Multiple(() =>
        {
            Assert.That(world.Tick, Is.EqualTo(1));
            Assert.That(responses, Is.EqualTo(answered));
        });
    }

    // A client whose bytes were not a request is told so and then has nothing more read from it: the stream
    // position after bytes the reader could not read is not one the next request can be read from.
    [Test]
    public void Serve_ARefusedRequestFollowedByAGoodOne_AnswersOnlyTheRefusal()
    {
        var responses = Answers(
            ControlRequests.Framed("""{"jsonrpc":"2.0","method":"","id":1}"""),
            ControlRequests.Framed($$"""{"jsonrpc":"2.0","method":"{{Ping}}","id":2}"""));

        Assert.Multiple(() =>
        {
            Assert.That(responses, Has.Count.EqualTo(1));
            Assert.That(responses[0], Does.Contain("-32600"));
        });
    }

    // A client that connects and closes without sending anything has sent no request, so there is nothing to
    // answer and nothing to refuse: Serve returns having written not one byte back. The fuzz tests' claim that
    // every request is answered or refused is stated against this, since a damage can cut a message to nothing.
    [Test]
    public void Serve_AConnectionCarryingNoBytes_WritesNothingBack()
    {
        using var client = ControlRequests.ClientSending([]);
        using var connection = new ControlConnection(client, ControlRequests.TokenBytes, Served);

        Assert.DoesNotThrow(connection.Serve);

        Assert.That(client.Received, Is.Empty);
    }

    private static Dictionary<string, ControlMethod> Advancing(World world) =>
        new(StringComparer.Ordinal)
        {
            [Advance] = (in ControlRequest _, Utf8JsonWriter result) =>
            {
                world.Advance();
                result.WriteNumberValue(world.Tick);
            },
        };

    private static IReadOnlyList<string> Answers(params byte[][] requests) => Answers(Served, requests);

    private static IReadOnlyList<string> Answers(
        IReadOnlyDictionary<string, ControlMethod> methods,
        params byte[][] requests)
    {
        using var client = ControlRequests.ClientSending(requests);
        using var connection = new ControlConnection(client, ControlRequests.TokenBytes, methods);

        connection.Serve();

        return ControlRequests.ResponsesTo(client);
    }
}
