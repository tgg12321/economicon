// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// The text the scene draws: the runs of letters each row and heading is written in, made once at setup, and
/// the counts the rows show, which change every frame.
/// </summary>
public sealed partial class TextLoad
{
    /// <summary>
    /// The count row <paramref name="row"/> shows in frame <paramref name="frame"/>: four digits, every one
    /// of them a different digit from the frame before, so each of the 500 rows changes all four of its
    /// glyphs every frame.
    /// </summary>
    public static int CountFor(int frame, int row)
    {
        // The leading digit walks 1 to 9, so the count is four digits wide in every frame.
        var thousands = 1 + (((frame + row) % 9) + 9) % 9;
        return (1000 * thousands)
            + (100 * Digit(frame + (3 * row) + 1))
            + (10 * Digit(frame + (5 * row) + 2))
            + Digit(frame + (7 * row) + 3);
    }

    private static int Digit(int of) => ((of % 10) + 10) % 10;

    // One run of text per row or heading, in one buffer: letters in words, then a space and room for the
    // digits where a row has a count. The letters differ from run to run, so the atlas ends up holding the
    // whole alphabet in both cases rather than one word's worth.
    private static char[] TextOf(int runs, int chars, int letters)
    {
        var text = new char[runs * chars];
        Array.Fill(text, ' ');
        for (var run = 0; run < runs; run++)
        {
            var at = run * chars;
            for (var letter = 0; letter < letters; letter++)
            {
                if (letter > 0 && letter % LettersAWord == 0)
                {
                    at++;
                }

                text[at++] = Alphabet[((run * 31) + (letter * 7)) % Alphabet.Length];
            }
        }

        return text;
    }
}
