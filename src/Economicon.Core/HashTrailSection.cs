// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// One named part of the trail <c>econ hash-trail</c> writes: the exact results of one group of operations,
/// under a name of the form <c>pack:name</c>. The engine's sections and a mod's are declared the same way,
/// and each writes its lines through the <see cref="HashTrail"/> it is handed, which is what fixes their
/// bytes on every OS.
/// </summary>
public sealed class HashTrailSection
{
    private readonly Action<HashTrail> _write;

    /// <summary>Declares a section; nothing is written until the trail is.</summary>
    /// <param name="name">The section's name, <c>pack:name</c>.</param>
    /// <param name="write">Writes the section's lines, in the one order every machine must write them in.</param>
    public HashTrailSection(string name, Action<HashTrail> write)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(write);

        // The one rule the engine has for a name a pack brings, as a benchmark scenario's name follows, so a
        // section name is an ID like any other and a mod reads the same reason the engine would.
        var reason = NamespacedId.ReasonItIsNotAnId(name);
        if (reason is not null)
        {
            throw new ArgumentException(
                $"Hash trail section '{name}' must be named 'pack:name': {reason}.", nameof(name));
        }

        Name = name;
        _write = write;
    }

    public string Name { get; }

    internal void Write(HashTrail trail) => _write(trail);
}
