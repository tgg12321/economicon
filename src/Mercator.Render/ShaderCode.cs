// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Mercator.Content;

namespace Mercator.Render;

internal sealed record ShaderCode(string Pack, string Path, byte[] Bytes)
{
    internal const int MaxBytes = 1024 * 1024;

    internal static ShaderCode? Read(ContentLookup lookup, ShaderForm form, ShaderFiles files, bool vertex,
        Action<string, string> refuse, out SpirVNeeds? needs)
    {
        ShaderCode? selected = null;
        SpirVNeeds? found = null;
        Check("dxil", files.Dxil);
        Check("spv", files.Spv);
        Check("msl", files.Msl);
        needs = found;
        return selected;

        void Check(string extension, string? path)
        {
            var active = string.Equals(extension, form.FileExtension, StringComparison.Ordinal);
            if (active || path is not null)
            {
                var code = ReadFile(lookup, extension, path, vertex, refuse);
                if (code is not null && extension is "spv")
                {
                    found = SpirVNeeds.Of(code.Bytes);
                }

                if (active)
                {
                    selected = code;
                }
            }
        }
    }

    private static ShaderCode? ReadFile(ContentLookup lookup, string extension, string? path, bool vertex,
        Action<string, string> refuse)
    {
        var field = (vertex ? "vertex." : "fragment.") + extension;
        if (string.IsNullOrWhiteSpace(path))
        {
            refuse(field, "Missing compiled form for this backend.");
            return null;
        }

        var found = lookup.Find(path);
        if (found.Error is { } missing)
        {
            refuse(field, $"{path} — {missing.Message}");
            return null;
        }

        var file = found.File!.Value;
        using var opened = file.OpenRead();
        if (opened.Error is { } failed)
        {
            refuse(field, failed.ToString());
            return null;
        }

        try
        {
            var stream = opened.Stream!;
            var length = stream.Length;
            if (length is 0 or > MaxBytes || length > file.Pack.Limits.MaxFileBytes)
            {
                refuse(field, $"{file.Pack.Pack}/{path} must hold 1 to {MaxBytes} bytes within the pack limit.");
                return null;
            }

            var metal = extension is "msl";
            var bytes = new byte[length + (metal ? 1 : 0)];
            var code = bytes.AsSpan(0, bytes.Length - (metal ? 1 : 0));
            stream.ReadExactly(code);
            if (stream.ReadByte() != -1 || !Matches(code, extension, vertex))
            {
                refuse(field, $"{file.Pack.Pack}/{path} is not a valid {extension} stage.");
                return null;
            }

            return new ShaderCode(file.Pack.Pack, path, bytes);
        }
        catch (IOException error)
        {
            refuse(field, $"{file.Pack.Pack}/{path} — {error.Message}");
            return null;
        }
    }

    internal static bool Matches(ReadOnlySpan<byte> code, string extension, bool vertex) => extension switch
    {
        "dxil" => Dxil(code, vertex),
        "spv" => SpirV(code, vertex),
        _ => !code.Contains((byte)0) && System.Text.Unicode.Utf8.IsValid(code) &&
            code.IndexOf(vertex ? "vertex "u8 : "fragment "u8) >= 0 && code.IndexOf("main0("u8) >= 0,
    };

    private static bool Dxil(ReadOnlySpan<byte> code, bool vertex)
    {
        const int headerBytes = 32;
        if (code.Length < headerBytes || !code.StartsWith("DXBC"u8) || Word(code[24..]) != code.Length)
        {
            return false;
        }

        var count = Word(code[28..]);
        if (count > (code.Length - headerBytes) / sizeof(uint))
        {
            return false;
        }

        var found = false;
        for (var i = 0; i < count; i++)
        {
            var offset = Word(code[(headerBytes + i * sizeof(uint))..]);
            if (offset > code.Length - 8)
            {
                return false;
            }

            var part = code[(int)offset..];
            var size = Word(part[4..]);
            if (size > part.Length - 8)
            {
                return false;
            }

            if (part.StartsWith("DXIL"u8))
            {
                found = size >= 24 && Word(part[8..]) >> 16 == (vertex ? 1 : 0) && part[16..].StartsWith("DXIL"u8);
            }
        }

        return found;
    }

    private static uint Word(ReadOnlySpan<byte> bytes) => BinaryPrimitives.ReadUInt32LittleEndian(bytes);

    private static bool SpirV(ReadOnlySpan<byte> code, bool vertex)
    {
        const int headerWords = 5;
        const uint entryPoint = 15;
        var words = MemoryMarshal.Cast<byte, uint>(code);
        if (code.Length % sizeof(uint) != 0 || words.Length < headerWords || words[0] != 0x07230203)
        {
            return false;
        }

        var found = false;
        for (var at = headerWords; at < words.Length;)
        {
            var length = (int)(words[at] >> 16);
            if (length == 0 || length > words.Length - at)
            {
                return false;
            }

            if ((words[at] & 0xffff) == entryPoint && length >= 5 && words[at + 1] == (vertex ? 0 : 4))
            {
                found |= MemoryMarshal.AsBytes(words[(at + 3)..]).StartsWith("main\0"u8);
            }

            at += length;
        }

        return found;
    }
}
