// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// One operation's row of the hash trail: the operation run over the trail's fixed inputs, written as the
/// first <c>sampleLines</c> results in full and then one fold line over the whole input set (progress.md,
/// T1). The sample is what points at a result that moved; the fold is what covers every input the sample
/// leaves out.
/// </summary>
/// <param name="Name">The operation's name, the second field of every line of the row.</param>
/// <param name="Arity">How many of the input's three values the operation takes, so the line carries those.</param>
/// <param name="Run">
/// The operation, as the text of its result. A failure leaves as the exception the engine's contract gives
/// for it.
/// </param>
internal sealed record TrailRow(string Name, int Arity, Func<long, long, long, string> Run)
{
    private const string Ok = "ok";
    private const string Overflow = "overflow";
    private const string DivideByZero = "divide-by-zero";
    private const string Refused = "refused";

    // What a line carries where a result would be when the operation failed: nothing a result could be, so a
    // failure can never pass for a value.
    private const string NoValue = "-";

    // The operation's name, its arguments, its outcome and its value.
    private const int FieldsBesidesTheArguments = 3;

    public void WriteTo(HashTrail trail, int inputs, int sampleLines)
    {
        // One array for the whole row: the pieces of a line change, their number does not.
        var pieces = new string[Arity + FieldsBesidesTheArguments];
        pieces[0] = Name;

        var fold = TrailFingerprint.OffsetBasis;
        for (var index = 0; index < inputs; index++)
        {
            var (left, right) = TrailInputs.PairAt(index);
            var third = TrailInputs.BoundAt(index);
            var (outcome, value) = Ran(left, right, third);

            // The outcome is folded apart from the value, so a result that happens to read like a failure's
            // line cannot fold like one.
            fold = TrailFingerprint.Folded(fold, TrailFingerprint.OfText(outcome));
            fold = TrailFingerprint.Folded(fold, TrailFingerprint.OfText(value));

            if (index < sampleLines)
            {
                WriteSampleLine(trail, pieces, left, right, third, outcome, value);
            }
        }

        trail.Line(Name, "fold", inputs.ToString(CultureInfo.InvariantCulture), Hex(fold));
    }

    /// <summary>A raw 64-bit value as the 16 hex digits every machine writes for it.</summary>
    public static string Hex(ulong value) => value.ToString("x16", CultureInfo.InvariantCulture);

    private void WriteSampleLine(
        HashTrail trail, string[] pieces, long left, long right, long third, string outcome, string value)
    {
        pieces[1] = Hex((ulong)left);
        if (Arity >= 2)
        {
            pieces[2] = Hex((ulong)right);
        }

        if (Arity >= 3)
        {
            pieces[3] = Hex((ulong)third);
        }

        pieces[^2] = outcome;
        pieces[^1] = value;
        trail.Line(pieces);
    }

    /// <summary>
    /// What one input did: the text of a result, or the failure the engine's contract gives. The failures are
    /// part of what every machine has to agree on, so which one came out is written and folded as well.
    /// </summary>
    private (string Outcome, string Value) Ran(long left, long right, long third)
    {
        try
        {
            return (Ok, Run(left, right, third));
        }
        catch (OverflowException)
        {
            return (Overflow, NoValue);
        }
        catch (DivideByZeroException)
        {
            return (DivideByZero, NoValue);
        }
        catch (ArgumentOutOfRangeException)
        {
            return (Refused, NoValue);
        }
    }
}
