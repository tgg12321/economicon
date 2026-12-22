// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>A cell of a table, with the row and column it reads and where the table put it.</summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct LaidOutCell(int Row, int Column, LaidOutRect Rectangle);
