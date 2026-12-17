// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// Builds the text of one canonical file: JSON laid out one value to a line, two spaces a level, with a line
/// feed for every line end and a line end at the end of the file.
///
/// The layout is written here rather than taken from <c>Utf8JsonWriter</c> because the canonical form needs a
/// number whose text we choose (a <see cref="Fixed64"/> reads as the shortest decimal that reads back as the
/// same value), and the only way to hand that writer a number of our own is a raw value, which it writes
/// without the line end and indentation it gives every other token. The bytes of these files are what the
/// content fingerprint is taken over, so the layout is ours to state outright and not a framework default
/// that could differ between machines or releases.
/// </summary>
internal sealed class CanonicalText
{
    private const char LineEnd = '\n';
    private const int Spaces = 2;

    private readonly StringBuilder _text = new();

    /// <summary>Each enclosing container's "nothing in it yet", so closing one restores the one around it.</summary>
    private readonly Stack<bool> _enclosing = new();

    private bool _nothingYet = true;
    private bool _afterName;

    /// <summary>How many characters stand in the text so far, which is where the next one goes.</summary>
    public int Length => _text.Length;

    public void StartObject() => Open('{');

    public void EndObject() => Close('}');

    public void StartArray() => Open('[');

    public void EndArray() => Close(']');

    /// <summary>A field name; the value written next goes on the same line as it.</summary>
    public void Name(string name)
    {
        OnItsOwnLine();
        Quoted(name);
        _text.Append(':').Append(' ');
        _afterName = true;
    }

    public void Text(string value)
    {
        OnItsOwnLine();
        Quoted(value);
    }

    public void Whole(long value)
    {
        OnItsOwnLine();
        _text.Append(value.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// A <see cref="Fixed64"/> as the shortest decimal text that reads back as the same value.
    /// <see cref="Fixed64.ToString()"/> writes ten decimal places, the fewest that give each of its values its
    /// own text, and <see cref="NumberText"/> reads back exactly what it writes (work/m1-fixed-math/questions.md,
    /// A30), so dropping the zeros a reader would supply anyway loses nothing and writes the number the way a
    /// person writes it by hand.
    /// </summary>
    public void Step(Fixed64 value)
    {
        OnItsOwnLine();
        var written = value.ToString().TrimEnd('0');
        _text.Append(written[^1] == '.' ? written[..^1] : written);
    }

    public void Truth(bool value)
    {
        OnItsOwnLine();
        _text.Append(value ? "true" : "false");
    }

    /// <summary>A list item that holds nothing, which is the one place the form writes a null.</summary>
    public void Nothing()
    {
        OnItsOwnLine();
        _text.Append("null");
    }

    /// <summary>The finished file, ending in a line end so appending to it never joins two lines.</summary>
    public string Done() => _text.Append(LineEnd).ToString();

    private void Open(char bracket)
    {
        OnItsOwnLine();
        _text.Append(bracket);
        _enclosing.Push(_nothingYet);
        _nothingYet = true;
    }

    private void Close(char bracket)
    {
        // A container nothing was written in closes on the line it opened on: [] and {} and not a blank line.
        if (!_nothingYet)
        {
            Indent(_enclosing.Count - 1);
        }

        _text.Append(bracket);
        _nothingYet = _enclosing.Pop();
    }

    // Every value of a container starts a line of its own, after the comma that separates it from the one
    // before. A value that follows a field name stays on that name's line.
    private void OnItsOwnLine()
    {
        if (_afterName)
        {
            _afterName = false;
            return;
        }

        if (!_nothingYet)
        {
            _text.Append(',');
        }

        _nothingYet = false;
        if (_text.Length > 0)
        {
            Indent(_enclosing.Count);
        }
    }

    private void Indent(int levels) => _text.Append(LineEnd).Append(' ', Spaces * levels);

    // Only what JSON must escape, so text reads as itself and anything beyond ASCII stays the characters it
    // is: the files are UTF-8, and escaping a character a reader can hold outright would make the form depend
    // on a table rather than on the text.
    private void Quoted(string value) =>
        _text.Append('"').Append(JavaScriptEncoder.UnsafeRelaxedJsonEscaping.Encode(value)).Append('"');
}
