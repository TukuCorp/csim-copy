# csim-copy

From-scratch behavioural clone of EDF's CarbonSim multi-user emissions trading system (ETS) training simulator. Built from public documentation, trainer decks, and Vietnam technical assistance reports without reverse engineering the proprietary original.

## Architecture

```mermaid
flowchart LR
    UI["Player and Admin Browser UI"]
    Web["src/CarbonSim.Web (ASP.NET Core 10)"]
    Engine["src/CarbonSim.Engine (Pure C# 14 Library)"]
    Data["src/CarbonSim.Data (EF Core 10)"]
    DB["SQLite (dev/single-box) or PostgreSQL"]

    UI <--> Web
    Web --> Engine
    Web --> Data
    Data --> DB
```

- **Runtime and language.** .NET 10 LTS and C# 14 with nullable reference types enabled and warnings treated as errors.
- **Deterministic engine.** `CarbonSim.Engine` has no web or database dependencies. A simulation carries a seed, so the same seed replays the same run.
- **Persistence.** `CarbonSim.Data` uses EF Core 10 with SQLite for local development and single-box workshops, keeping PostgreSQL switchable.
- **Web host.** `CarbonSim.Web` runs the auction/trading clock, enforces trading windows, and serves player and administrator screens.

## Repository layout

| Path | Purpose |
|---|---|
| `CarbonSim.sln` | Solution file for engine, data, web, and test projects |
| `src/CarbonSim.Engine/` | Core ETS simulation rules, auctions, collar, and standing logic |
| `src/CarbonSim.Data/` | EF Core DbContext, entities, and migrations |
| `src/CarbonSim.Web/` | ASP.NET Core host, APIs, and UI |
| `scripts/run-demo.ps1` | Local demo launcher for Windows PowerShell |
| `demo-data/` | Sample scenarios and seed data |
| `docs/` | Operations and training docs (`deployment.md`, `handover.md`, `tester-guide.md`, `trainer-runbook.md`) |
| `CONTEXT.md` | Domain glossary defining simulation, trading system, collar, section, and standing |
| `research/` | Public specification notes, calibration envelopes, and exercise references |
| `reports/` | Fidelity reviews, playtest logs, and verification reports |

## Quickstart

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (on Windows: `winget install Microsoft.DotNet.SDK.10`).

```powershell
dotnet build CarbonSim.sln
dotnet test CarbonSim.sln
```

Run a local demo session:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/run-demo.ps1
```

See [docs/trainer-runbook.md](docs/trainer-runbook.md) for workshop facilitation steps and [docs/deployment.md](docs/deployment.md) for hosting instructions.
