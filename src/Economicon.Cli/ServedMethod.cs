// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One method a served world answers, as a client is told about it: <see cref="ServedMethods.All"/> holds
/// one of these per method and <see cref="ServedWorld"/> takes each name from it, so a method a world
/// answers and a method <c>econ call</c> names cannot come apart.
/// </summary>
/// <param name="Name">The method name a request carries.</param>
/// <param name="Takes">The arguments the request's params must hold, in the order they are printed in.</param>
/// <param name="Means">What asking for it does, in one line, and what the world answers.</param>
internal sealed record ServedMethod(string Name, IReadOnlyList<ServedArgument> Takes, string Means);
