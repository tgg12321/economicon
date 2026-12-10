// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace TestMod;

/// <summary>
/// One batch of widgets sold, as the stand-in mod would save it or send it: who bought it, how many, the
/// price of one and the money it earned. Marked the way a mod marks its own data, so the build writes its
/// writer and reader (Economicon.Core, <see cref="ByteFormatAttribute"/>). The order of the members here is
/// the order of its bytes.
/// </summary>
[ByteFormat]
[StructLayout(LayoutKind.Auto)]
public readonly partial record struct WidgetSale(EntityId Buyer, long Widgets, Fixed64 Price, long Earned);
