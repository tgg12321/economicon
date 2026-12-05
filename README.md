# TradeGame Engine (working name)

Standalone C# / .NET 10 engine for a long-running world and economy simulation: a physics-driven planet
(magma ocean → plate tectonics → climate → biosphere) that a medieval economy later lives on.

- `src/Engine.Core` – shared engine services
- `src/Engine.WorldSim` – planet simulation
- `src/Engine.Cli` – headless `worldsim` runner

```
dotnet test TradeGame.Engine.slnx
dotnet run --project src/Engine.Cli -c Release -- info
```

Requires the .NET 10 SDK. The game lives in the sibling repo `tradegame-game`.

## License

Copyright (C) 2026 Trenton Goins.

Licensed under the [GNU Affero General Public License v3.0 only](LICENSE). Anyone who distributes a game or tool
built on this engine, or lets users interact with it over a network (e.g. a game server), must make the complete
corresponding source available under the same license. Contributions require agreeing to the [Contributor License Agreement](CLA.md).
For other licensing terms, contact the maintainer.
