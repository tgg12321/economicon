// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// How a language writes a number filled into a text. A game or a mod registers one per language with
/// <see cref="TextLibrary.FormatNumbersOf"/>, in place of the engine's own, which reads no culture from the
/// operating system. It is called on the frame that fills the text, so it must write without allocating.
/// </summary>
/// <param name="number">The number to write.</param>
/// <param name="into">The characters to write it into, which the library owns and reuses.</param>
/// <param name="written">How many characters it took, 0 when it wrote nothing.</param>
/// <returns>
/// False when the number does not fit <paramref name="into"/>, which leaves the number out of the filled text
/// and counts it in <see cref="TextLibrary.CutTexts"/>.
/// </returns>
public delegate bool NumberText(TextNumber number, Span<char> into, out int written);
