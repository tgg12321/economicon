// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core.Tests;

/// <summary>Reads one value of a kind, under the name the test gives it, and writes it out again.</summary>
public delegate void CopyKind(ref ByteReader reader, string name, ByteWriter writer);
