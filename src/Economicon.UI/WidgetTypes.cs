// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// Every kind of widget the screens of one game can show, under the ID it was registered by. A game builds one
/// of these when it starts and hands it to each <see cref="WidgetTree"/>; it is never static, so one process
/// can run many games. The engine's own kinds are registered here through the same call a mod uses, and a kind
/// is known inside a run by a dense index a tree stores on each widget.
/// </summary>
public sealed class WidgetTypes
{
    /// <summary>The registrant the engine's own kinds are registered by.</summary>
    public static NamespacedId Engine => new("engine:ui");

    private NamespacedId[] _ids = new NamespacedId[8];
    private NamespacedId[] _registrants = new NamespacedId[8];
    private WidgetType?[] _types = new WidgetType?[8];

    public WidgetTypes()
    {
        // The containers come first and have no type of their own: the tree places their children itself.
        LaidOutByTheTree(WidgetTree.Row);
        LaidOutByTheTree(WidgetTree.Column);
        LaidOutByTheTree(WidgetTree.Scroll);
        Register(Engine, new TableType());
        Register(Engine, new TextType());
        Register(Engine, new ButtonType());
        Register(Engine, new ListType());
        Register(Engine, new CheckboxType());
        Register(Engine, new TabsType());
        Register(Engine, new TextFieldType(WidgetTree.TextField));

        // The same kind under a second ID: a number field is drawn, pointed at and typed in exactly as a
        // text field is, and only the state behind it reads a number out of the text (NumberFieldWidget).
        Register(Engine, new TextFieldType(WidgetTree.NumberField));
        Register(Engine, new TooltipType());
        Register(Engine, new LineChartType());
        Register(Engine, new BarChartType());
    }

    /// <summary>How many kinds are registered.</summary>
    public int Count { get; private set; }

    /// <summary>
    /// Takes a kind into this registry and answers the index it is known by in this run. One ID names one
    /// kind: registering an ID another registrant already used is refused.
    /// </summary>
    /// <exception cref="ArgumentException">Something is registered under the type's ID already.</exception>
    public int Register(NamespacedId registrant, WidgetType type)
    {
        ArgumentNullException.ThrowIfNull(type);
        var already = IndexOf(type.Id);
        if (already >= 0)
        {
            throw new ArgumentException(
                $"A widget kind is registered under '{type.Id}' already: one ID names one kind. "
                + $"'{_registrants[already]}' registered it and '{registrant}' is registering it again.",
                nameof(type));
        }

        return Take(type.Id, registrant, type);
    }

    /// <summary>Answers the index a kind is known by in this run.</summary>
    /// <exception cref="ArgumentException">Nothing is registered under that ID.</exception>
    public int KindFor(NamespacedId id)
    {
        var kind = IndexOf(id);
        if (kind < 0)
        {
            throw new ArgumentException(
                $"No widget kind is registered under '{id}'. Registered: {TheRegisteredIds()}.", nameof(id));
        }

        return kind;
    }

    /// <summary>Answers the ID a kind index stands for, which is what anything outside this run reads.</summary>
    public NamespacedId IdOfKind(int kind)
    {
        ThrowIfNotAKind(kind);
        return _ids[kind];
    }

    internal WidgetType? TypeOf(int kind)
    {
        ThrowIfNotAKind(kind);
        return _types[kind];
    }

    internal void ThrowIfNotAKind(int kind)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(kind);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(kind, Count);
    }

    private void LaidOutByTheTree(NamespacedId id) => Take(id, Engine, null);

    private int Take(NamespacedId id, NamespacedId registrant, WidgetType? type)
    {
        if (Count == _ids.Length)
        {
            Array.Resize(ref _ids, _ids.Length * 2);
            Array.Resize(ref _registrants, _registrants.Length * 2);
            Array.Resize(ref _types, _types.Length * 2);
        }

        _ids[Count] = id;
        _registrants[Count] = registrant;
        _types[Count] = type;
        return Count++;
    }

    /// <summary>
    /// The index a kind is known by in this run, or -1 when nothing is registered under that ID: what a
    /// layout file's <c>kind</c> is checked against, where naming an unregistered kind is a fault of the pack
    /// rather than of the caller.
    /// </summary>
    internal int IndexOf(NamespacedId id)
    {
        for (var kind = 0; kind < Count; kind++)
        {
            if (_ids[kind] == id)
            {
                return kind;
            }
        }

        return -1;
    }

    private string TheRegisteredIds()
    {
        var ids = new StringBuilder();
        for (var kind = 0; kind < Count; kind++)
        {
            ids.Append(kind == 0 ? "'" : ", '").Append(_ids[kind]).Append('\'');
        }

        return ids.ToString();
    }
}
