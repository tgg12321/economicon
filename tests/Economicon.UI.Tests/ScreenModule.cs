// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.UI.Tests;

/// <summary>
/// The module the engine's screen and widget def types reach a load through, which is what a pack of layouts
/// is read against. The <c>econ</c> binary registers the same two the same way, with a serializer context of
/// its own.
/// </summary>
internal sealed class ScreenModule : IModule
{
    public NamespacedId Id { get; } = new("testpack.screens:screens");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
    }

    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(defTypes);
        defTypes.Add<ScreenDef>(ScreenLibrary.ScreenDefType, ScreenDefs.Default);
        defTypes.Add<WidgetDef>(ScreenLibrary.WidgetDefType, ScreenDefs.Default);
        defTypes.Add<ViewDef>(ScreenLibrary.ViewDefType, ScreenDefs.Default);
    }
}
