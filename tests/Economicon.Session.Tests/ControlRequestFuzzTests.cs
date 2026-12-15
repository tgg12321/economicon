// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using System.Text.Json;
using CsCheck;
using Economicon.Core.Tests;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// Everything a control client sends is untrusted input (design section 9): bytes of no meaning, a request
/// with a bit flipped, with its end cut off, with bytes added or lost, with headers that lie about how long
/// its content is, or with a token that is not this run's. Whatever the bytes are, the host answers them or
/// refuses them and returns: never an exception out of <see cref="ControlConnection.Serve"/>, and never a wait.
/// </summary>
/// <remarks>
/// A case writes one request, damages it, and lets a connection of its own serve it to the end, so a case says
/// nothing about the ones before it. Any exception comes out of the sample as a failure, and the test
/// returning at all is the proof that no request hung the host. The seed the sample prints runs the same
/// cases in the same order, which is what reproduces one.
/// </remarks>
public class ControlRequestFuzzTests
{
    // A few thousand requests inside the gate's second for a fast test.
    private const int FastCases = 2_000;

    // The full size the goal asks for: a hundred thousand requests, in the slow tier.
    private const int SlowCases = 100_000;

    // The shapes a case draws from: bytes of no meaning, a whole request, a request whose headers lie about
    // the length of its content.
    private const int RandomShape = 0;
    private const int WholeShape = 1;
    private const int LyingShape = 2;

    private const int MostRandomBytes = 64;

    // Deep enough either way to reach the reader's nesting cap of 16 from both sides.
    private const int DeepestArguments = 24;

    // How much the lying shape's Content-Length is out by, either way: enough to run past the content's end
    // and to cut it short, and enough to reach a length no digit string can be read as.
    private const int MostLengthError = 3;

    private static readonly Dictionary<string, ControlMethod> Served =
        new(StringComparer.Ordinal)
        {
            ["play:ping"] = static (in ControlRequest _, Utf8JsonWriter result) => result.WriteStringValue("pong"),
            ["play:echo"] = static (in ControlRequest request, Utf8JsonWriter result) =>
                result.WriteRawValue(request.Arguments.Span, skipInputValidation: true),
        };

    private static readonly string[] Tokens = [ControlRequests.Token, "not-this-runs-token", string.Empty];

    private static readonly string[] Versions = ["", """ "jsonrpc":"2.0",""", """ "jsonrpc":"1.0",""", """ "jsonrpc":2,"""];

    private static readonly string[] Methods =
    [
        """ "method":"play:ping",""",
        """ "method":"play:echo",""",
        """ "method":"play:nothing",""",
        """ "method":"",""",
        """ "method":"rpc.list",""",
        """ "method":7,""",
        "",
    ];

    private static readonly string[] Ids =
    [
        """ "id":1,""",
        """ "id":"a-7",""",
        """ "id":null,""",
        """ "id":{},""",
        "",
    ];

    private static readonly string[] Extras = ["", """ "extra":1,""", """ "jsonrpc":"2.0",""", """ "method":"play:ping","""];

    [Test]
    public void Serve_OfRandomAndDamagedRequests_AnswersOrRefusesEachAndNothingElse() =>
        AssertEveryRequestIsAnsweredOrRefused(FastCases);

    [Test]
    [Category("Slow")]
    public void Serve_OfManyRandomAndDamagedRequests_AnswersOrRefusesEachAndNothingElse() =>
        AssertEveryRequestIsAnsweredOrRefused(SlowCases);

    private static void AssertEveryRequestIsAnsweredOrRefused(int cases)
    {
        var answered = 0;
        var refused = 0;

        Cases.Sample(
            plan =>
            {
                using var client = ControlRequests.ClientSending(BytesOf(in plan));
                using var connection = new ControlConnection(client, ControlRequests.TokenBytes, Served);

                connection.Serve();

                foreach (var response in ControlRequests.ResponsesTo(client))
                {
                    answered += response.Contains("\"result\"", StringComparison.Ordinal) ? 1 : 0;
                    refused += response.Contains("\"error\"", StringComparison.Ordinal) ? 1 : 0;
                }
            },
            iter: cases,
            threads: 1,
            print: Text);

        Assert.Multiple(() =>
        {
            // Neither count is vacuous: requests the host ran and requests it would not both happened. Of the
            // 100,000 slow cases 19,192 were answered and 80,663 refused, and of the 2,000 fast ones 420 and
            // 1,578 (progress.md, T2), so a two hundredth is far enough under both to hold on every draw.
            Assert.That(answered, Is.GreaterThan(cases / 200));
            Assert.That(refused, Is.GreaterThan(cases / 200));
        });
    }

    private static Gen<Case> Cases =>
        Gen.Select(
            Gen.Frequency((4, Gen.Const(WholeShape)), (1, Gen.Const(RandomShape)), (1, Gen.Const(LyingShape))),
            Gen.Frequency((4, Gen.Const(1)), (1, Gen.Int[0, Versions.Length - 1])),
            Gen.Frequency((4, Gen.Int[0, 1]), (1, Gen.Int[0, Methods.Length - 1])),
            Gen.Frequency((4, Gen.Int[0, 1]), (1, Gen.Int[0, Ids.Length - 1])),
            Gen.Frequency((4, Gen.Const(0)), (1, Gen.Int[0, Extras.Length - 1])),
            Gen.Frequency((4, Gen.Int[0, 2]), (1, Gen.Int[0, DeepestArguments])),
            Gen.Frequency((4, Gen.Const(0)), (1, Gen.Int[0, Tokens.Length - 1])),
            Gen.Int[-MostLengthError, MostLengthError],
            Gen.Byte.Array[1, MostRandomBytes],
            Gen.Frequency((2, Gen.Const<MessageDamage.Damage>(static (bytes, _, _) => bytes)), (1, MessageDamage.Any)),
            Gen.Int[0, int.MaxValue],
            Gen.Byte.Array[1, MessageDamage.MostBytesAddedOrLost],
            static (shape, version, method, id, extra, depth, token, lengthError, random, damage, where, with) =>
                new Case(shape, version, method, id, extra, depth, token, lengthError, random, damage, where, with));

    private static byte[] BytesOf(in Case plan)
    {
        var json = JsonOf(in plan);
        var whole = plan.Shape switch
        {
            RandomShape => plan.RandomBytes,
            WholeShape => ControlRequests.Framed(json, Tokens[plan.Token]),
            _ => ControlRequests.Claiming(
                Encoding.UTF8.GetByteCount(json) + plan.LengthError, Encoding.UTF8.GetBytes(json)),
        };

        return plan.Damage(whole, plan.Where, plan.With);
    }

    // The members the case names, in the order a client writes them, with the last comma taken off again: a
    // request that is whole until it is damaged, so that what the case draws is what makes it bad.
    private static string JsonOf(in Case plan) =>
        "{"
        + string.Concat(
            Versions[plan.Version], Methods[plan.Method], Ids[plan.Id], Extras[plan.Extra], ArgumentsOf(plan.Depth))
            .TrimEnd(',')
        + "}";

    // Arguments nested as deep as the case asks, or none at all: the reader takes a request nested less deep
    // than its cap and refuses one nested deeper, and the cap is what a client cannot make the host recurse past.
    private static string ArgumentsOf(int depth) =>
        depth == 0
            ? string.Empty
            : """ "params":""" + string.Concat(Enumerable.Repeat("""{"a":""", depth)) + "1" + new string('}', depth) + ",";

    private static string Text(Case plan) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"shape {plan.Shape}, version {plan.Version}, method {plan.Method}, id {plan.Id}, extra "
            + $"{plan.Extra}, depth {plan.Depth}, token {plan.Token}, length error {plan.LengthError}, "
            + $"damaged at {plan.Where} with {Convert.ToHexString(plan.With)}, over "
            + $"{Convert.ToHexString(plan.RandomBytes)}");

    // What one case sends: the shape of the request, which member of each kind it carries, how it is framed,
    // and the damage done to it afterwards.
    private readonly record struct Case(
        int Shape,
        int Version,
        int Method,
        int Id,
        int Extra,
        int Depth,
        int Token,
        int LengthError,
        byte[] RandomBytes,
        MessageDamage.Damage Damage,
        int Where,
        byte[] With);
}
