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
