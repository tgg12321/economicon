// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// A value <see cref="JsonLinesLogger.Write"/> puts into a message: an integer or a string, the kinds a call
/// can pass without allocating. Nothing else converts to it, so a call with any other value does not compile.
/// </summary>
public readonly struct LogValue
{
    private readonly string? _text;
    private readonly long _number;

    private LogValue(string? text, long number)
    {
        _text = text;
        _number = number;
    }

    public static implicit operator LogValue(long number) => new(text: null, number);

    /// <summary>No string is written as <c>(null)</c>, as the logging package's own formatter writes it.</summary>
    public static implicit operator LogValue(string? text) => new(text ?? "(null)", number: 0);

    internal void WriteTo(LineBuffer lines)
    {
        if (_text is null)
        {
            lines.WriteNumber(_number);
        }
        else
        {
            lines.WriteText(_text);
        }
    }
}
