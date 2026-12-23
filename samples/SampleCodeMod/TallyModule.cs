// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace SampleCodeMod;

/// <summary>
/// Everything this mod adds to a run, under an ID inside the pack's own: the loader refuses a module whose ID
/// is outside it, so a mod can never register under another pack's name.
/// </summary>
public sealed class TallyModule : IModule
{
    public NamespacedId Id { get; } = new("sample.code:tally");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder) => ArgumentNullException.ThrowIfNull(builder);
}
