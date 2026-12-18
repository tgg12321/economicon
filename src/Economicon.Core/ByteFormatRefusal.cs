// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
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
    public static void Malformed(int offset, string name, string kind, string reason)
    {
        var what = $"{name} ({kind})";
        throw new ByteFormatException(
            FormattableString.Invariant($"At byte {offset}, reading {what}: {reason}."),
            offset,
            what);
    }

    [DoesNotReturn]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void BadNamespacedId(int offset, string name, string text, string reason)
    {
        var what = $"{name} (NamespacedId)";
        // A damaged length can include the rest of a record: quote it only in the final message, so refusing
        // it does not allocate another copy of that text in an intermediate diagnostic.
        throw new ByteFormatException(
            string.Create(CultureInfo.InvariantCulture, $"At byte {offset}, reading {what}: '{text}' is not an ID: {reason}."),
            offset,
            what);
    }

    [DoesNotReturn]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void BadPackId(int offset, string name, string text, string reason)
    {
        var what = $"{name} (Text)";
        throw new ByteFormatException(
            string.Create(
                CultureInfo.InvariantCulture,
                $"At byte {offset}, reading {what}: '{text}' is not a pack ID: {reason}."),
            offset,
            what);
    }

    [DoesNotReturn]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void OverLimit(int offset, string name, string kind, string measure, uint found, int limit)
    {
        var what = $"{name} ({kind})";
        throw new ByteFormatException(
            FormattableString.Invariant($"At byte {offset}, reading {what}: {measure} {found} is over the limit of {limit}."),
            offset,
            what);
    }

    [DoesNotReturn]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void LengthPastEnd(int offset, string name, string kind, uint length, int left)
    {
        var what = $"{name} ({kind})";
        throw new ByteFormatException(
            FormattableString.Invariant(
                $"At byte {offset}, reading {what}: needs {Bytes(length)} after its length, {left} left."),
            offset,
            what);
    }

    [DoesNotReturn]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void CountPastEnd(int offset, string name, uint count, int smallestElementSize, int left)
    {
        var what = $"{name} (Count)";

        // An unsigned 32-bit count times an int is worked out in 64 bits, which the product always fits.
        var needed = count * smallestElementSize;
        throw new ByteFormatException(
            FormattableString.Invariant(
                $"At byte {offset}, reading {what}: {count} elements need at least {Bytes(needed)}, {left} left."),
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
    public static void WritePastLimit(int offset, string kind, long needed, int limit) =>
        throw new ByteFormatException(
            FormattableString.Invariant($"At byte {offset}, writing {kind}: needs {Bytes(needed)}, the limit is {limit}."),
            offset,
            kind);

    private static string Bytes(long count) =>
        FormattableString.Invariant($"{count} {(count == 1 ? "byte" : "bytes")}");
}
