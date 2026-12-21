// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Render;

/// <summary>Inputs to an engine shader, independent of the GPU backend.</summary>
public sealed class ShaderDescription
{
    internal ShaderDescription(NamespacedId id, Dictionary<string, ShaderParameter> parameters)
    {
        Id = id;
        Parameters = parameters.AsReadOnly();
    }

    /// <summary>Unique engine shader name.</summary>
    public NamespacedId Id { get; }

    /// <summary>Case-sensitive input names and types.</summary>
    public IReadOnlyDictionary<string, ShaderParameter> Parameters { get; }
}
