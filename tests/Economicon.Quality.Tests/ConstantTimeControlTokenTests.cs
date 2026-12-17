// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

// The control API's token is the whole of a caller's authority over a running world (design section 9): a
// comparison that returns as soon as two bytes differ tells a caller how much of the token it guessed right,
// which turns guessing the token from hopeless into a few thousand tries.
public class ConstantTimeControlTokenTests
{
    private const string ComparesTheTokenByItsBytes = """
        namespace Scratch;

        public sealed class Reader
        {
            private readonly byte[] _token = [];

            public bool Carries(ReadOnlySpan<byte> token) => token.SequenceEqual(_token);
        }
        """;

    private const string ComparesTheTokenInConstantTime = """
        namespace Scratch;

        public sealed class Reader
        {
            private readonly byte[] _token = [];

            public bool Carries(ReadOnlySpan<byte> token) =>
                CryptographicOperations.FixedTimeEquals(token, _token);

            public bool Named(ReadOnlySpan<byte> name) => name.SequenceEqual("Token"u8);

            public bool OnAValue(ref Utf8JsonReader reader) => reader.TokenType == JsonTokenType.String;
        }
        """;

    private static readonly string[] Declarations = ["class ControlRequestReader"];

    private static readonly string[] TheComparisonOnLineSeven =
        ["Reader.cs:7: public bool Carries(ReadOnlySpan<byte> token) => token.SequenceEqual(_token);"];

    private static readonly string[] TheReadersFiles = ["ControlRequestReader.cs", "ControlRequestReader.Json.cs"];

    private static IReadOnlyList<string> Sources { get; } =
        EngineSources.Declaring("Economicon.Session", Declarations);

    [Test]
    public void ControlRequestReaderSources_CompareTheRunsTokenInConstantTimeAlone()
    {
        var uses = Sources.SelectMany(path => VariableTimeTokenUse.In(path, EngineSources.Text(path))).ToArray();

        Assert.That(
            uses,
            Is.Empty,
            $"How long a comparison takes tells a caller the token:{Environment.NewLine}"
                + string.Join(Environment.NewLine, uses.Select(use => use.ToString())));
    }

    [Test]
    public void ControlRequestReaderSources_CompareTheRunsTokenAtAll()
    {
        Assert.That(
            Sources.Select(EngineSources.Text),
            Has.Exactly(1).Contain("CryptographicOperations.FixedTimeEquals"));
    }

    [Test]
    public void ControlRequestReaderSources_AreFoundByTheDeclarationRatherThanListed()
    {
        Assert.That(Sources.Select(Path.GetFileName), Is.EquivalentTo(TheReadersFiles));
    }

    [Test]
    public void In_ASourceThatComparesTheTokenByItsBytes_NamesTheFileTheLineAndTheCode()
    {
        var uses = VariableTimeTokenUse.In("Reader.cs", ComparesTheTokenByItsBytes);

        Assert.That(uses.Select(use => use.ToString()), Is.EqualTo(TheComparisonOnLineSeven));
    }

    [Test]
    public void In_ASourceThatComparesTheTokenInConstantTime_FindsNothing()
    {
        Assert.That(VariableTimeTokenUse.In("Reader.cs", ComparesTheTokenInConstantTime), Is.Empty);
    }
}
