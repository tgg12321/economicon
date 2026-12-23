// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// What a run's report says about the code its packs brought: the <c>code</c> list of the <c>run</c> section,
/// beside what reading that code cost. It sits beside <see cref="RunReport"/> to keep both files inside the
/// length the guard allows.
/// </summary>
internal sealed partial class RunReport
{
    // Which build of which mod the run was made with: every code pack of the fingerprint, with the files its
    // bytes became an assembly from and the hash of each, so a reader of the report alone can tell this run
    // from one over a rebuilt mod of the same version (work/m6-code-fingerprint/goal.md, Done when, last
    // item). Written for every run, empty where its packs brought none, and grouped the way the fingerprint
    // sorts them: by pack, then by file.
    private void WriteTheCode(ImmutableArray<FingerprintedCode> hashedCode)
    {
        _writer.WriteStartArray("code");
        for (var at = 0; at < hashedCode.Length;)
        {
            var pack = hashedCode[at].PackId;
            _writer.WriteStartObject();
            _writer.WriteString("pack", pack);
            _writer.WriteStartArray("assemblies");
            for (; at < hashedCode.Length && string.Equals(hashedCode[at].PackId, pack, StringComparison.Ordinal); at++)
            {
                _writer.WriteStartObject();
                _writer.WriteString("path", hashedCode[at].Path);
                _writer.WriteString("hash", FormattableString.Invariant($"0x{hashedCode[at].Hash:X16}"));
                _writer.WriteEndObject();
            }

            _writer.WriteEndArray();
            _writer.WriteEndObject();
            FlushWhenTheBufferIsFull();
        }

        _writer.WriteEndArray();
    }
}
