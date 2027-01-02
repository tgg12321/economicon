// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using System.Text;

namespace Mercator.Render;

/// <summary>What a stage's SPIR-V reads and writes, to refuse code that needs what the engine never gives it.</summary>
internal sealed class SpirVNeeds
{
    private const uint Name = 5;
    private const uint IntegerType = 21;
    private const uint FloatType = 22;
    private const uint VectorType = 23;
    private const uint MatrixType = 24;
    private const uint ArrayType = 28;
    private const uint StructType = 30;
    private const uint PointerType = 32;
    private const uint Constant = 43;
    private const uint Variable = 59;
    private const uint Decorate = 71;
    private const uint DecorateMember = 72;

    private const uint ArrayStride = 6;
    private const uint MatrixStride = 7;
    private const uint Location = 30;
    private const uint Binding = 33;
    private const uint Set = 34;
    private const uint Offset = 35;

    private const uint Input = 1;
    private const uint Output = 3;

    private const uint VertexBlocks = 1;
    private const uint FragmentPictures = 2;
    private const uint FragmentBlocks = 3;
    private const uint ExtraPlace = 9;
    private const uint VertexPlaces = 14;
    private const int DeepestType = 16;

    private readonly Dictionary<uint, string> _names = [];
    private readonly Dictionary<uint, (uint Kind, uint[] Parts)> _types = [];
    private readonly Dictionary<uint, uint> _constants = [];
    private readonly Dictionary<(uint Id, uint What), uint> _decorations = [];
    private readonly Dictionary<(uint Id, uint Member, uint What), uint> _members = [];
    private readonly List<(uint Id, uint Type, uint Storage)> _variables = [];

    internal static SpirVNeeds Of(ReadOnlySpan<byte> code)
    {
        const int headerWords = 5;
        var needs = new SpirVNeeds();
        var words = MemoryMarshal.Cast<byte, uint>(code);
        for (var at = headerWords; at < words.Length;)
        {
            var length = (int)(words[at] >> 16);
            needs.Take(words[at] & 0xffff, words.Slice(at + 1, length - 1));
            at += length;
        }

        return needs;
    }

    private void Take(uint what, ReadOnlySpan<uint> operands)
    {
        switch (what)
        {
            case Name when operands.Length > 1:
                _names[operands[0]] = Encoding.UTF8.GetString(MemoryMarshal.AsBytes(operands[1..])).Split('\0')[0];
                break;

            case IntegerType or FloatType or VectorType or MatrixType or ArrayType or StructType or PointerType
                when operands.Length > 0:
                _types[operands[0]] = (what, operands[1..].ToArray());
                break;

            case Constant when operands.Length > 2:
                _constants[operands[1]] = operands[2];
                break;

            case Variable when operands.Length > 2:
                _variables.Add((operands[1], operands[0], operands[2]));
                break;

            case Decorate when operands.Length > 2:
                _decorations[(operands[0], operands[1])] = operands[2];
                break;

            case DecorateMember when operands.Length > 3:
                _members[(operands[0], operands[1], operands[2])] = operands[3];
                break;
        }
    }

    internal void CheckVertex(int extraRows, Action<string> refuse)
    {
        CheckBindings(VertexBlocks, refuse);
        foreach (var (place, name) in Places(Input))
        {
            if (NamedPlace(name) is { } named && named != place)
            {
                refuse($"compiled TEXCOORD{named} to place {place}: write [[vk::location({named})]] before it.");
            }
            else if (ExtraRowAt(place) is { } row && row >= extraRows)
            {
                refuse($"reads TEXCOORD{place}, which needs \"extra\": \"float4{(row == 0 ? "" : $"x{row + 1}")}\" on the shader.");
            }
            else if (place >= VertexPlaces + ShaderInputs.MaxExtraRows - 1)
            {
                refuse($"reads TEXCOORD{place}, which the engine does not send.");
            }
        }
    }

    internal void CheckFragment(int textures, SpirVNeeds? vertex, Action<string> refuse)
    {
        CheckBindings(FragmentBlocks, refuse, textures);
        if (vertex is null)
        {
            return;
        }

        var written = new Dictionary<uint, uint?>();
        foreach (var (place, name) in vertex.Places(Output))
        {
            written[place] = NamedPlace(name);
        }

        foreach (var (place, name) in Places(Input))
        {
            if (!written.TryGetValue(place, out var named))
            {
                refuse($"reads TEXCOORD{NamedPlace(name) ?? place}, which the vertex stage does not write.");
            }
            else if (named is not null && NamedPlace(name) is { } read && read != named)
            {
                refuse($"reads TEXCOORD{read} where the vertex stage writes TEXCOORD{named}: write [[vk::location({read})]] before both.");
            }
        }
    }

    private static uint? ExtraRowAt(uint place) => place == ExtraPlace ? 0
        : place >= VertexPlaces && place < VertexPlaces + ShaderInputs.MaxExtraRows - 1 ? place - VertexPlaces + 1 : null;

    private void CheckBindings(uint blocks, Action<string> refuse, int textures = 0)
    {
        foreach (var (id, pointer, _) in _variables)
        {
            if (!_decorations.TryGetValue((id, Binding), out var binding))
            {
                continue;
            }

            var set = _decorations.GetValueOrDefault((id, Set));
            if (set == blocks && binding < 2)
            {
                var most = binding == 0 ? ShaderInputs.BytesOfValues : ShaderInputs.BytesOfAView;
                if (BytesAt(pointer) is var bytes && bytes > (ulong)most)
                {
                    refuse($"reads {bytes} bytes of b{binding}, which holds {most}.");
                }
            }
            else if (set == blocks)
            {
                refuse($"reads b{binding}, space{set}: the engine fills b0 and b1.");
            }
            else if (set != FragmentPictures || blocks != FragmentBlocks || binding >= textures)
            {
                refuse($"reads t{binding}, space{set}, but its shader declares {textures} textures, in space2 of the fragment stage.");
            }
        }
    }

    private IEnumerable<(uint Place, string Name)> Places(uint storage)
    {
        foreach (var (id, pointer, _) in _variables.Where(variable => variable.Storage == storage))
        {
            if (_decorations.TryGetValue((id, Location), out var first))
            {
                var name = _names.GetValueOrDefault(id, "");
                yield return (first, name);
                for (var next = 1u; next < PlacesOf(pointer); next++)
                {
                    yield return (first + next, "");
                }
            }
        }
    }

    private uint PlacesOf(uint pointer) => Pointed(pointer) is var type && _types.TryGetValue(type, out var held)
        ? held.Kind switch
        {
            MatrixType when held.Parts.Length > 1 => Math.Min(held.Parts[1], VertexPlaces),
            ArrayType when held.Parts.Length > 1 => Math.Min(_constants.GetValueOrDefault(held.Parts[1]), VertexPlaces),
            _ => 1,
        }
        : 1;

    // The compiler names an input or output after its semantic: in.var.TEXCOORD3.
    private static uint? NamedPlace(string name)
    {
        const string semantic = ".TEXCOORD";
        var at = name.IndexOf(semantic, StringComparison.Ordinal);
        return at >= 0 && uint.TryParse(name.AsSpan(at + semantic.Length), out var place) ? place : null;
    }

    private uint Pointed(uint pointer) =>
        _types.TryGetValue(pointer, out var held) && held is { Kind: PointerType, Parts.Length: > 1 } ? held.Parts[1] : 0;

    private ulong BytesAt(uint pointer) => BytesOf(Pointed(pointer), stride: 0, depth: 0);

    private ulong BytesOf(uint type, uint stride, int depth)
    {
        if (depth > DeepestType || !_types.TryGetValue(type, out var held))
        {
            return 0;
        }

        var parts = held.Parts;
        return held.Kind switch
        {
            IntegerType or FloatType when parts.Length > 0 => parts[0] / 8,
            VectorType when parts.Length > 1 => parts[1] * BytesOf(parts[0], 0, depth + 1),
            MatrixType when parts.Length > 1 => (ulong)stride * parts[1],
            ArrayType when parts.Length > 1 =>
                (ulong)_decorations.GetValueOrDefault((type, ArrayStride)) * _constants.GetValueOrDefault(parts[1]),
            StructType => BytesOfMembers(type, parts, depth),
            _ => 0,
        };
    }

    private ulong BytesOfMembers(uint type, uint[] members, int depth)
    {
        var most = 0ul;
        for (var at = 0u; at < members.Length; at++)
        {
            var stride = _members.GetValueOrDefault((type, at, MatrixStride));
            most = Math.Max(
                most, _members.GetValueOrDefault((type, at, Offset)) + BytesOf(members[at], stride, depth + 1));
        }

        return most;
    }
}
