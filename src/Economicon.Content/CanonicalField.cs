// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// One field of a record as the canonical writer needs it: its name, how to read it off a value of that
/// record, what kind it holds and the C# type it is declared as.
/// </summary>
internal readonly record struct CanonicalField(
    string Name, Func<object, object?> Get, DefFieldType Kind, Type Held);
