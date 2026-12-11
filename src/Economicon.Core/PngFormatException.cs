// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// Bytes that are not a PNG this engine reads: a form outside the supported set, a damaged file, or a file
/// past one of <see cref="PngLimits"/>. The one exception <see cref="PngDecoder"/> throws for bad input, so a
/// loader can catch exactly this and report which pack and file the picture came from.
/// </summary>
/// <param name="message">What is wrong with the file, which source it came from, and what was expected.</param>
/// <param name="inner">What .NET said about the compressed data, when that is what went wrong.</param>
public sealed class PngFormatException(string message, Exception? inner = null) : Exception(message, inner);
