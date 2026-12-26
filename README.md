# Economicon

A deterministic, headless-first C# / .NET 10 engine for simulationist strategy games: deep economies,
grand strategy, colony and world simulation. Multiplayer-ready (deterministic lockstep), deeply moddable,
and built to be driven, tested and debugged entirely from the command line. For PC: Windows, Linux and macOS.

Early development. Design: [`docs/design/2026-12-04-engine-design.md`](docs/design/2026-12-04-engine-design.md).

Starting a game on it: [the guide](docs/guide/1-your-first-game.md), from an empty folder to a game
with a screen of its own, and [the map of the engine](docs/guide/parts-of-the-engine.md), which says
what each part of it is for.

```
dotnet test Economicon.slnx
dotnet run --project src/Economicon.Cli -c Release -- info
```

Requires the .NET 10 SDK.

## License

Copyright (C) 2026 Trenton Goins.

Licensed under the [GNU Affero General Public License v3.0 only](LICENSE). Anyone who distributes a game or tool
built on this engine, or lets users interact with it over a network (e.g. a game server), must make the complete
corresponding source available under the same license. Contributions require agreeing to the [Contributor License Agreement](CLA.md).
For other licensing terms, contact the maintainer.
