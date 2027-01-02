// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Content;
using Mercator.Core;

namespace Mercator.Render;

internal sealed class ShaderInputs(BoundDef source, ContentLookup lookup, ICollection<ContentError> faults)
{
    internal const int RowsPerType = 8;
    internal const int MaxTextures = 16;
    internal const int MaxExtraRows = 3;
    internal const int BytesOfValues = RowsPerType * 2 * 16;
    internal const int BytesOfAView = 21 * 16;
    private const int MaxName = 64;

    internal Dictionary<string, ShaderParameter> Check(ShaderValues values, ShaderDescription? declared = null)
    {
        var prefix = declared is null ? "defaults" : "values";
        var names = new Dictionary<string, ShaderParameter>(StringComparer.Ordinal);
        CheckList(values.Colours ?? [], "colours", ShaderParameter.Colour, RowsPerType);
        CheckList(values.Numbers ?? [], "numbers", ShaderParameter.Number, RowsPerType);
        CheckList(values.Textures ?? [], "textures", ShaderParameter.Texture, MaxTextures);
        CheckSampling(values.Textures ?? [], prefix, isShader: declared is null);
        return names;

        void CheckList<T>(ShaderValue<T>[] list, string group, ShaderParameter type, int limit)
        {
            if (list.Length > limit)
            {
                Refuse($"{prefix}.{group}", $"At most {limit} {group}.");
                return;
            }

            for (var i = 0; i < list.Length; i++)
            {
                var entry = list[i];
                var path = $"{prefix}.{group}[{i}]";
                var name = entry.Name;
                if (string.IsNullOrWhiteSpace(name) || name.Length > MaxName || !names.TryAdd(name, type))
                {
                    Refuse(path + ".name", $"Expected a unique name of 1 to {MaxName} characters, got '{name}'.");
                }
                else if (declared is not null &&
                    (!declared.Parameters.TryGetValue(name, out var expected) || expected != type))
                {
                    Refuse(path + ".name", $"Shader '{declared.Id}' has no {type} named '{name}'.");
                }

                CheckValue(path + ".value", entry.Value);
            }
        }
    }

    private void CheckSampling(ShaderTexture[] textures, string prefix, bool isShader)
    {
        for (var at = 0; at < textures.Length; at++)
        {
            CheckWord(".filter", textures[at].Filter, "nearest", "smooth");
            CheckWord(".edges", textures[at].Edges, "clamp", "repeat");
            CheckWord(".mipmaps", textures[at].Mipmaps, "off", "on");

            void CheckWord(string field, string? word, string usual, string other)
            {
                if (word is not null && !isShader)
                {
                    Refuse($"{prefix}.textures[{at}]{field}", "The shader says how its pictures are read, not the material.");
                }
                else if (word is not null && !string.Equals(word, usual, StringComparison.Ordinal)
                    && !string.Equals(word, other, StringComparison.Ordinal))
                {
                    Refuse($"{prefix}.textures[{at}]{field}", $"Expected '{usual}' or '{other}', got '{word}'.");
                }
            }
        }
    }

    private void CheckValue<T>(string field, T value)
    {
        if (value is long[] channels && !ValidColour(channels))
        {
            Refuse(field, "Expected four RGBA bytes (0 to 255).");
        }

        if (value is string id && (NamespacedId.ReasonItIsNotAnId(id) is not null ||
            lookup.Find(PackArt.PathOf(new NamespacedId(id))).Error is not null))
        {
            Refuse(field, $"Expected the ID of a pack texture, got '{id}'.");
        }
    }

    internal static bool ValidColour(long[] channels) =>
        channels.Length == 4 && channels.All(channel => channel is >= 0 and <= 255);

    internal void Refuse(string field, string reason)
    {
        var where = source.WhereOf(field) ?? source.WhereOf(field.Split('.')[0]) ?? source.Where;
        faults.Add(new ContentError(ContentErrorKind.WrongFieldType, ContentStage.Checks, where,
            $"'{source.Id}', {field}: {reason}")
        {
            Ids = [source.TypeId.ToString(), source.Id.ToString(), field],
        });
    }
}
