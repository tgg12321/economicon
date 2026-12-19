// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What a table store's column may hold: the type code that stands for each type in the byte form, and how
/// wide its values are (work/m2-tier-a-stores/progress.md, T2). The codes are the form's, so they never
/// change once written.
/// </summary>
public sealed partial class TableStore
{
    // One code per type a column holds, and the width its values are. The three a lockstep world is made of
    // keep the codes they had, so a table of them writes the bytes and hashes to what it always did
    // (work/m2-tier-a-stores/progress.md, T2).
    private const byte LongCode = 1;
    private const byte Fixed64Code = 2;
    private const byte ContentRefCode = 3;
    private const byte Binary64Code = 4;
    private const byte Binary32Code = 5;
    private const byte IntCode = 6;
    private const byte UnsignedIntCode = 7;
    private const byte ShortCode = 8;
    private const byte UnsignedShortCode = 9;
    private const byte SignedByteCode = 10;
    private const byte ByteCode = 11;
    private const byte LastCode = ByteCode;

    // Null for a type no column holds. The IEEE 754 types are matched through their type code, because a
    // tier L assembly may not name them (ECON0100, design section 5); an enum is refused before that, since
    // Type.GetTypeCode gives an enum the code of the whole number it is built on, and an enum's values are
    // the enum's and not the table's.
    private static byte? CodeOf(Type columnType)
    {
        if (columnType is null || columnType.IsEnum)
        {
            return null;
        }

        if (columnType == typeof(Fixed64))
        {
            return Fixed64Code;
        }

        if (columnType == typeof(ContentRef))
        {
            return ContentRefCode;
        }

        return Type.GetTypeCode(columnType) switch
        {
            TypeCode.Int64 => LongCode,
            TypeCode.Double => Binary64Code,
            TypeCode.Single => Binary32Code,
            TypeCode.Int32 => IntCode,
            TypeCode.UInt32 => UnsignedIntCode,
            TypeCode.Int16 => ShortCode,
            TypeCode.UInt16 => UnsignedShortCode,
            TypeCode.SByte => SignedByteCode,
            TypeCode.Byte => ByteCode,
            _ => null,
        };
    }

    // A table holds decimal numbers when any of its columns is of one of the two IEEE 754 codes.
    private bool HoldsDecimalNumbers()
    {
        foreach (var code in _columnCodes)
        {
            if (code is Binary64Code or Binary32Code)
            {
                return true;
            }
        }

        return false;
    }

    // A table holds content references when any of its columns is of the reference code.
    private bool HoldsContentReferences()
    {
        foreach (var code in _columnCodes)
        {
            if (code == ContentRefCode)
            {
                return true;
            }
        }

        return false;
    }

    // How many bytes one value of a column of this code takes, in memory and in the form alike.
    private static int WidthOf(byte code) => code switch
    {
        LongCode or Fixed64Code or ContentRefCode or Binary64Code => sizeof(long),
        Binary32Code or IntCode or UnsignedIntCode => sizeof(int),
        ShortCode or UnsignedShortCode => sizeof(short),
        _ => sizeof(byte),
    };

    // Whether a value of this code read out of fewer than eight bytes keeps its sign in the bytes above it.
    // A decimal number is neither: its sign is a bit of its own, which widening must leave where it is.
    private static bool Signed(byte code) => code is IntCode or ShortCode or SignedByteCode;

    // Every type a column holds, as a refusal names them, in the order of their codes in the form.
    private static string TheTypesAColumnHolds()
    {
        var types = new string[LastCode];
        for (byte code = 1; code <= LastCode; code++)
        {
            types[code - 1] = TypeOf(code)!.ToString();
        }

        return string.Join(", ", types);
    }

    // The inverse of CodeOf: null for a code that is no column type's. The IEEE 754 types come by metadata
    // name, because a tier L assembly may not name them (ECON0100); both are primitives of the core library,
    // so no trimmer can take them away (work/m2-tier-a-stores/progress.md, T1).
    private static Type? TypeOf(byte code) => code switch
    {
        LongCode => typeof(long),
        Fixed64Code => typeof(Fixed64),
        ContentRefCode => typeof(ContentRef),
        Binary64Code => Type.GetType("System.Double", throwOnError: true),
        Binary32Code => Type.GetType("System.Single", throwOnError: true),
        IntCode => typeof(int),
        UnsignedIntCode => typeof(uint),
        ShortCode => typeof(short),
        UnsignedShortCode => typeof(ushort),
        SignedByteCode => typeof(sbyte),
        ByteCode => typeof(byte),
        _ => null,
    };
}
