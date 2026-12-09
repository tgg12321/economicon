// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>A field of a def, named as it was written.</summary>
internal readonly record struct DefField(string Name, DefValue Value);
