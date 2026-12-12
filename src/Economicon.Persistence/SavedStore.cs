// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Persistence;

/// <summary>
/// One store as a snapshot's bytes held it: which store it is, where in those bytes its byte form sits, and
/// whether something had written it since its last hash.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct SavedStore(NamespacedId Id, int Offset, int Length, bool WrittenSinceItsLastHash);
