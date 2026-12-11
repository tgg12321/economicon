// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// Rule text comes from packs, and a pack may hold anything. 125,000 texts, generated and mutated from fixed
/// seeds so every machine sees the same ones, each give a tree or an error that points inside the text: no
/// other exception, no stack overflow, and no text the parser never comes back from.
/// </summary>
public class RuleParserFuzzTests
{
    private const int TextsPerFamily = 25_000;
    private const int StartColumn = 20;

    private static readonly RulePosition Start = new("base", "defs/sample.json", 12, StartColumn);

    [Test]
    public void TryParse_RulesWrittenFromTheGrammar_AllParseAndPrintBackToTheSameGrouping()
    {
        var writer = new RuleWriter(new Draws(seed: 1));

        var faults = FaultsIn(TextsPerFamily, writer.Write, FaultInAValidRule);

        Assert.That(faults, Is.Empty);
    }

    [TestCase(Family.Mutated, 2UL)]
    [TestCase(Family.Tokens, 3UL)]
    [TestCase(Family.Characters, 4UL)]
    [TestCase(Family.Nesting, 5UL)]
    public void TryParse_TextsThatAreMostlyNotRules_EachGiveATreeOrAnErrorInsideTheText(Family family, ulong seed)
    {
        var junk = new JunkWriter(new Draws(seed));
        var outcomes = new Outcomes();

        var faults = FaultsIn(TextsPerFamily, () => junk.Write(family), text => FaultInAnyText(text, outcomes));

        Assert.Multiple(() =>
        {
            Assert.That(faults, Is.Empty);

            // A family that only ever failed, or only ever parsed, is not reaching half of the parser.
            Assert.That(outcomes.Trees, Is.GreaterThan(100), "texts that parsed");
            Assert.That(outcomes.Errors, Is.GreaterThan(100), "texts that did not");
        });
    }

    public enum Family
    {
        // A valid rule with one to three characters deleted, added, replaced, swapped, repeated or cut off.
        Mutated,

        // The syntax's own tokens, and a few it forbids, in any order.
        Tokens,

        // Characters in any order, ones no rule may hold among them, and now and then far over the length limit.
        Characters,

        // Up to 80 parentheses, prefix operators and calls inside one another, not always closed.
        Nesting,
    }

    // The first few texts that went wrong, each with what went wrong: enough to reproduce, not 25,000 lines.
    private static List<string> FaultsIn(int count, Func<string> write, Func<string, string?> faultIn)
    {
        var faults = new List<string>();
        for (var index = 0; index < count && faults.Count < 5; index++)
        {
            var text = write();
            var fault = faultIn(text);
            if (fault is not null)
            {
                faults.Add($"text {index} \"{Shown(text)}\": {fault}");
            }
        }

        return faults;
    }

    private static string? FaultInAValidRule(string text)
    {
        if (!RuleParser.TryParse(text, Start, out var tree, out var error))
        {
            return $"did not parse: {error.Kind} at column {error.Position.Column}: {error.Message}";
        }

        var printed = tree.ToString();
        if (!RuleParser.TryParse(printed, Start, out var again, out var printedError))
        {
            return $"its printed form {printed} did not parse: {printedError.Kind}: {printedError.Message}";
        }

        return string.Equals(again.ToString(), printed, StringComparison.Ordinal)
            ? null
            : $"printed as {printed}, which parses as {again}";
    }

    private static string? FaultInAnyText(string text, Outcomes outcomes)
    {
        if (RuleParser.TryParse(text, Start, out var tree, out var error))
        {
            outcomes.Trees++;
            return tree.ToString().Length > 0 ? null : "parsed to a tree that prints as nothing";
        }

        outcomes.Errors++;
        if (tree is not null)
        {
            return "gave both a tree and an error";
        }

        var endColumn = StartColumn + text.Length;
        if (error.Position.Column < StartColumn || error.Position.Column > endColumn)
        {
            return $"{error.Kind} at column {error.Position.Column}, outside the text's {StartColumn} to {endColumn}";
        }

        if (error.Position with { Column = StartColumn } != Start)
        {
            return $"{error.Kind} at {error.Position}, not in the rule's pack, file and line";
        }

        return Enum.IsDefined(error.Kind) && error.Message.Length > 0 ? null : "an error of no kind or no message";
    }

    private static string Shown(string text)
    {
        var shown = new StringBuilder();
        foreach (var character in text.Length > 200 ? text[..200] : text)
        {
            shown.Append(
                character is >= ' ' and <= '~'
                    ? character.ToString()
                    : string.Create(CultureInfo.InvariantCulture, $"\\u{(int)character:X4}"));
        }

        return shown.ToString();
    }

    private sealed class Outcomes
    {
        public int Trees { get; set; }

        public int Errors { get; set; }
    }

    /// <summary>
    /// SplitMix64 (Steele, Lea and Flood, 2014), written out here so the texts are fixed by this file and the
    /// seed alone: the same 125,000 on every machine and in every run.
    /// </summary>
    private sealed class Draws(ulong seed)
    {
        private ulong _state = seed;

        public int Below(int bound) => (int)(Next() % (ulong)bound);

        public bool OneIn(int chances) => Below(chances) == 0;

        public string Of(string[] choices) => choices[Below(choices.Length)];

        private ulong Next()
        {
            unchecked
            {
                _state += 0x9E37_79B9_7F4A_7C15;
                var mixed = _state;
                mixed = (mixed ^ (mixed >> 30)) * 0xBF58_476D_1CE4_E5B9;
                mixed = (mixed ^ (mixed >> 27)) * 0x94D0_49BB_1331_11EB;
                return mixed ^ (mixed >> 31);
            }
        }
    }

    /// <summary>
    /// Writes a valid rule by walking the grammar, one method per grammar rule, taking each optional or
    /// repeated part by a draw. A budget of at most 24 such parts keeps every rule inside both limits.
    /// </summary>
    private sealed class RuleWriter(Draws draws)
    {
        private static readonly string[] Comparisons = ["<", "<=", ">", ">=", "==", "!="];
        private static readonly string[] Additive = ["+", "-"];
        private static readonly string[] Multiplicative = ["*", "/", "//"];
        private static readonly string[] Functions = ["abs", "min", "max", "clamp", "sqrt", "round", "unknown_1"];
        private static readonly string[] Gaps = ["", " ", " ", "  ", "\t"];

        private static readonly string[] Leaves =
        [
            "0", "1", "42", "007", "9223372036854775807", "0.5", "2.0", "12.250", "true", "false", "a", "b",
            "stock", "_x1", "self.base", "self.minimum", "sample.stock", "sample.level_bonus", "a.b.c.d",
        ];

        private readonly StringBuilder _text = new();
        private int _budget;

        public string Write()
        {
            _text.Clear();
            _budget = 1 + draws.Below(24);
            Or();
            return _text.ToString();
        }

        private void Or()
        {
            And();
            while (More(5))
            {
                Token("or");
                And();
            }
        }

        private void And()
        {
            Not();
            while (More(5))
            {
                Token("and");
                Not();
            }
        }

        private void Not()
        {
            if (More(8))
            {
                Token("not");
                Not();
                return;
            }

            Sum();
            if (More(4))
            {
                Token(draws.Of(Comparisons));
                Sum();
            }
        }

        private void Sum()
        {
            Product();
            while (More(4))
            {
                Token(draws.Of(Additive));
                Product();
            }
        }

        private void Product()
        {
            Unary();
            while (More(4))
            {
                Token(draws.Of(Multiplicative));
                Unary();
            }
        }

        private void Unary()
        {
            if (More(8))
            {
                Token("-");
                Unary();
                return;
            }

            Primary();
        }

        private void Primary()
        {
            if (!More(3))
            {
                Token(draws.Of(Leaves));
                return;
            }

            if (draws.OneIn(2))
            {
                Token(draws.Of(Functions));
                Token("(");
                Arguments();
            }
            else
            {
                Token("(");
                Or();
            }

            Token(")");
        }

        private void Arguments()
        {
            if (draws.OneIn(6))
            {
                return;
            }

            Or();
            while (More(2))
            {
                Token(",");
                Or();
            }
        }

        // Whether to take an optional part: one time in so many, while the budget lasts.
        private bool More(int oneIn)
        {
            if (_budget == 0 || !draws.OneIn(oneIn))
            {
                return false;
            }

            _budget--;
            return true;
        }

        // Two tokens made of letters and digits need a space between them or they are one token; any other
        // pair may touch, and here sometimes does.
        private void Token(string token)
        {
            var runsOn = _text.Length > 0 && IsWordCharacter(_text[^1]) && IsWordCharacter(token[0]);
            _text.Append(runsOn ? " " : draws.Of(Gaps)).Append(token);
        }

        private static bool IsWordCharacter(char character) => char.IsAsciiLetterOrDigit(character) || character is '_' or '.';
    }

    private sealed class JunkWriter(Draws draws)
    {
        private const string Characters =
            "abxyselfnotandortruefalse_ASN0123456789....    \t\t(((()))),,++--**//<<>>==!!%&|?:^\"'[]{};#@~`$\\\n\r\0é€😀";

        private static readonly string[] Tokens =
        [
            "and", "or", "not", "true", "false", "self", "self.base", "self.a.b", "sample.stock", "x", "abs", "max",
            "0", "7", "42", "2.5", "0.0", "1.", "9223372036854775807", "9223372036854775808", "(", ")", ",", "+", "-",
            "*", "/", "//", "<", "<=", ">", ">=", "==", "!=", "=", "!", "%", ".", "&&", "||",
        ];

        private static readonly string[] Gaps = ["", " ", " ", "\t"];
        private static readonly string[] Openings = ["(", "-", "not ", "abs(", "max(1, "];
        private static readonly string[] Innermost = ["a", "1", "2.5", ""];

        private readonly RuleWriter _rules = new(draws);

        public string Write(Family family) => family switch
        {
            Family.Mutated => Mutated(),
            Family.Tokens => TokensInAnyOrder(),
            Family.Characters => CharactersInAnyOrder(),
            _ => Nested(),
        };

        private string Mutated()
        {
            var text = new StringBuilder(_rules.Write());
            for (var mutations = 1 + draws.Below(3); mutations > 0 && text.Length > 0; mutations--)
            {
                var at = draws.Below(text.Length);
                switch (draws.Below(6))
                {
                    case 0:
                        text.Remove(at, 1);
                        break;
                    case 1:
                        text.Insert(at, Characters[draws.Below(Characters.Length)]);
                        break;
                    case 2:
                        text[at] = Characters[draws.Below(Characters.Length)];
                        break;
                    case 3:
                        (text[at], text[^1]) = (text[^1], text[at]);
                        break;
                    case 4:
                        text.Insert(draws.Below(text.Length), text.ToString(at, draws.Below(text.Length - at) + 1));
                        break;
                    default:
                        text.Length = at;
                        break;
                }
            }

            return text.ToString();
        }

        private string TokensInAnyOrder()
        {
            var text = new StringBuilder();
            for (var tokens = draws.Below(40); tokens > 0; tokens--)
            {
                text.Append(draws.Of(Tokens)).Append(draws.Of(Gaps));
            }

            return text.ToString();
        }

        private string CharactersInAnyOrder()
        {
            var text = new StringBuilder();
            for (var length = draws.OneIn(100) ? draws.Below(3000) : draws.Below(80); length > 0; length--)
            {
                text.Append(Characters[draws.Below(Characters.Length)]);
            }

            return text.ToString();
        }

        private string Nested()
        {
            var text = new StringBuilder();
            var closings = new StringBuilder();
            for (var levels = draws.Below(80); levels > 0; levels--)
            {
                var opening = draws.Of(Openings);
                text.Append(opening);
                if (opening.Contains('(', StringComparison.Ordinal) && !draws.OneIn(200))
                {
                    closings.Append(')');
                }
            }

            return text.Append(draws.Of(Innermost)).Append(closings).ToString();
        }
    }
}
