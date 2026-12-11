// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Runtime.InteropServices;

namespace Economicon.Sim;

/// <summary>
/// A module's version, three numbers that always print the same way: <c>1.2.3</c>. M3 hashes the module list
/// with its versions into a save's content fingerprint (design section 4.6), so a version may have only one
/// spelling, whatever culture the host runs under.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct ModuleVersion(int Major, int Minor, int Patch)
{
    public override string ToString() => FormattableString.Invariant($"{Major}.{Minor}.{Patch}");

    /// <summary>
    /// Reads a version from the one text <see cref="ToString"/> writes: three whole numbers, each at most
    /// what an <see cref="int"/> holds, separated by dots and padded with nothing. A scenario file, a replay
    /// and a save all name their modules by ID and version as text (design section 4.6), and a version a mod
    /// wrote by hand is external data: everything else is refused, so one version has one spelling and the
    /// text in such a file means the same version wherever it is read.
    /// </summary>
    /// <returns>Whether <paramref name="text"/> is that one spelling of a version.</returns>
    public static bool TryParse(string? text, out ModuleVersion version)
    {
        version = default;
        if (text is null)
        {
            return false;
        }

        var rest = text.AsSpan();
        Span<int> numbers = stackalloc int[3];
        for (var part = 0; part < numbers.Length; part++)
        {
            // The last part runs to the end; before it, up to the next dot. A fourth part therefore leaves a
            // dot in the last one, which is not digits.
            var dot = part == numbers.Length - 1 ? -1 : rest.IndexOf('.');
            var number = dot < 0 ? rest : rest[..dot];
            if (!IsANumberWithOneSpelling(number)
                || !int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out numbers[part]))
            {
                return false;
            }

            rest = dot < 0 ? [] : rest[(dot + 1)..];
        }

        version = new ModuleVersion(numbers[0], numbers[1], numbers[2]);
        return true;
    }

    // NumberStyles.None already refuses a sign, space and digit separators; this refuses the spellings of a
    // number that int.TryParse would read but ToString would never write: nothing at all, and zero padding.
    private static bool IsANumberWithOneSpelling(ReadOnlySpan<char> number) =>
        number.Length > 0 && (number[0] != '0' || number.Length == 1);
}
