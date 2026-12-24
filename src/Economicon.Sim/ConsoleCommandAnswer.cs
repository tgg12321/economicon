// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// Answers one asking of a console command. It runs on the host's thread between ticks, with nothing else
/// touching the world, and reads the world as it stands: a console command answers, and a change to the
/// world goes through a command of the world's own, as every change does (design principle 5). A write from
/// here is refused by the world's store access check, which lets a store be written only by the system that
/// declared the write, during its own run.
/// </summary>
/// <param name="argument">
/// What the caller wrote after the command's name, as it wrote it, empty where it wrote nothing. This is
/// untrusted input: anything the command cannot use is refused with <see cref="ConsoleAnswer.Refuses"/>.
/// </param>
public delegate ConsoleAnswer ConsoleCommandAnswer(string argument);
