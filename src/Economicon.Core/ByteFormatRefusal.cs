// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Economicon.Core;

/// <summary>
/// The one place the byte format's refusals are worded and thrown. Kept out of line so the reads and writes
/// that call it stay small enough to inline (work/m2-binary-format/progress.md, T1).
/// </summary>
internal static class ByteFormatRefusal
{
    [DoesNotReturn]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void InputCutShort(int offset, string name, string kind, int needed, int left)
    {
        var what = $"{name} ({kind})";
        throw new ByteFormatException(
            FormattableString.Invariant($"At byte {offset}, reading {what}: needs {Bytes(needed)}, {left} left."),
            offset,
            what);
    }

    [DoesNotReturn]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void BadValue(int offset, string name, string kind, string rule, long found)
    {
        var what = $"{name} ({kind})";
        throw new ByteFormatException(
            FormattableString.Invariant($"At byte {offset}, reading {what}: {rule}, found {found}."),
            offset,
            what);
    }

    [DoesNotReturn]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void BytesLeftOver(int offset, int left)
    {
        const string What = "the end of input";
        throw new ByteFormatException(
            FormattableString.Invariant($"At byte {offset}, expecting {What}: {Bytes(left)} left."),
            offset,
            What);
    }

    [DoesNotReturn]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void WritePastLimit(int offset, string kind, int needed, int limit) =>
        throw new ByteFormatException(
            FormattableString.Invariant($"At byte {offset}, writing {kind}: needs {Bytes(needed)}, the limit is {limit}."),
            offset,
            kind);

    private static string Bytes(int count) =>
        FormattableString.Invariant($"{count} {(count == 1 ? "byte" : "bytes")}");
}
