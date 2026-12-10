// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Core.Tests;

/// <summary>
/// A marked struct held inside another (<see cref="Order"/>), declared as a positional record: its members
/// are the properties the compiler makes of its parameters, in the parameters' order.
/// </summary>
[ByteFormat]
[StructLayout(LayoutKind.Auto)]
internal readonly partial record struct Crate(EntityId Holder, long Weight);
