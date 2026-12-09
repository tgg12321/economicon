// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core.Tests;

/// <summary>Reads one value of a kind, under the name the test gives it, and drops it.</summary>
public delegate void ReadKind(ref ByteReader reader, string name);
