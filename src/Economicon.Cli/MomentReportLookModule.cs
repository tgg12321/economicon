// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Render;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The module the material def type reaches the report-flow scene's load through, which is what the sample's
/// packs are read against when <c>presentation:moment-report</c> draws them. The rest of what that load reads
/// - the screens, the theme and the key a report is collected on - comes from
/// <see cref="PresentationDefsModule"/>, which brings the binding def type too, so only the materials are
/// left to name here (<see cref="FrameLoadModule"/> brings both for the combined frame, which reads no
/// screens). The metadata is the combined frame's own context, which already declares the material def: one
/// declaration of it in <c>econ</c> rather than a second with the same two attributes.
/// </summary>
internal sealed class MomentReportLookModule : IModule
{
    public NamespacedId Id { get; } = new("benchpack:moment-report-look");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
    }

    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(defTypes);
        defTypes.Add<MaterialDef>(PackMaterials.DefType, FrameLoadDefs.Default);
    }
}
