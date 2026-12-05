// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>One error line of a build: its code (RS0030, CS0117) and the text after it.</summary>
internal sealed record BuildError(string Code, string Message);
