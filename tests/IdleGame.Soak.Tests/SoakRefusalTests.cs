// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace IdleGame.Soak.Tests;

/// <summary>
/// What a soak says when it cannot play at all. A nightly job reads its log, so a world that could not be
/// built out of the modules it was handed has to name what was wrong rather than leave a stack trace: a pack
/// carrying code is the usual reason, and a modder reading that log is the usual reader.
/// </summary>
[TestFixture]
internal sealed class SoakRefusalTests
{
    [Test]
    public void Run_GivenAModuleWhoseWorldCannotBeBuilt_SaysWhatWasWrong()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        IModule[] modules = [new IdleModule(), new RegistersNothingModule()];

        var exit = Program.Run(["--seeds", "1", "--ticks", "10"], output, error, modules);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(1));
            Assert.That(error.ToString(), Does.Contain(RegistersNothingModule.Named));
            Assert.That(output.ToString(), Is.Empty, "a soak that never played wrote a report");
        });
    }

    // A module the world refuses: it claims the ID the game's own module already holds, which a world cannot
    // build two of.
    private sealed class RegistersNothingModule : IModule
    {
        public const string Named = "idle:game";

        public NamespacedId Id { get; } = new(Named);

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder)
        {
        }
    }
}
