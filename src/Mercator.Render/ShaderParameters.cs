// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Core;

namespace Mercator.Render;

/// <summary>Mutable inputs of one prepared pack material. Each draw takes its own copy of the values.</summary>
public sealed class ShaderParameters
{
    private readonly Dictionary<string, int> _slots = new(StringComparer.Ordinal);
    private readonly ArtTexture?[] _art;
    private ShaderDraw _draw;

    internal PackShader Program { get; }

    internal ShaderParameters(PackShader program, ShaderValues? overrides, IRenderer renderer)
    {
        Program = program;
        var defaults = program.Defaults;
        _art = new ArtTexture[program.Samplers];
        Bind(defaults.Colours, overrides?.Colours, (i, channels) =>
            _draw.Values[i] = PackMaterials.Colour(channels).Fractions);
        Bind(defaults.Numbers, overrides?.Numbers, (i, value) =>
            _draw.Values[i + ShaderInputs.RowsPerType] = new Vector4((float)value, 0, 0, 0));
        Bind(defaults.Textures, overrides?.Textures, (i, id) =>
            _art[i] = renderer.LoadTexture(new NamespacedId(id)));
    }

    private void Bind<T>(ShaderValue<T>[]? defaults, ShaderValue<T>[]? overrides, Action<int, T> set)
    {
        if (defaults is null)
        {
            return;
        }

        for (var i = 0; i < defaults.Length; i++)
        {
            var item = defaults[i];
            _slots.Add(item.Name, i);
            var replacement = overrides?.FirstOrDefault(value => string.Equals(value.Name, item.Name, StringComparison.Ordinal));
            set(i, (replacement ?? item).Value);
        }
    }

    public void SetColour(string name, Rgba value) =>
        _draw.Values[Slot(name, ShaderParameter.Colour)] = value.Fractions;

    public void SetNumber(string name, float value)
    {
        if (!float.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }

        _draw.Values[Slot(name, ShaderParameter.Number) + ShaderInputs.RowsPerType] = new Vector4(value, 0, 0, 0);
    }

    public void SetTexture(string name, Texture texture)
    {
        ArgumentNullException.ThrowIfNull(texture);
        texture.ThrowIfDisposed();
        if (texture.DeviceOwner != Program.Owner?.DeviceOwner)
        {
            throw new ArgumentException("Texture belongs to another GPU device.", nameof(texture));
        }

        var slot = Slot(name, ShaderParameter.Texture);
        _art[slot] = null;
        _draw.Textures[slot] = texture;
    }

    private int Slot(string name, ShaderParameter type)
    {
        if (!Program.Description.Parameters.TryGetValue(name, out var declared) || declared != type)
        {
            throw new ArgumentException($"Shader '{Program.Description.Id}' has no {type} named '{name}'.", nameof(name));
        }

        return _slots[name];
    }

    internal Exception? Failure => _art.FirstOrDefault(texture => texture?.Failure is not null)?.Failure;

    internal bool IsOpaque => _art.Length == 0 &&
        (Program.Defaults.Colours is not { Length: > 0 } || _draw.Values[0].W == 1);

    internal bool Ready()
    {
        for (var i = 0; i < _art.Length; i++)
        {
            var texture = _draw.Textures[i] ??= _art[i]?.Loaded;
            texture?.ThrowIfDisposed();
            if (texture is not { IsReady: true })
            {
                return false;
            }
        }

        return true;
    }

    internal void Capture(ref ShaderDraw draw, Matrix4x4 model)
    {
        draw = _draw;
        draw.Model = model;
    }
}
