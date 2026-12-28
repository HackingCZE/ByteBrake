# Architecture

This describes the planned design. Nothing here is implemented yet. The reasons behind each choice are in [decisions.md](decisions.md).

## Overview

```mermaid
flowchart LR
    App["ByteBrake.App<br/>WPF window and tray"]
    Cli["ByteBrake.Cli<br/>terminal command, 0.2"]
    Service["ByteBrake.Service<br/>Windows service"]
    Driver["WinDivert driver"]
    Json[("settings.json")]
    Db[("history database, 0.3")]

    App -->|"HTTP over named pipe"| Service
    Cli -->|"HTTP over named pipe"| Service
    Service <-->|packets| Driver
    Service --> Json
    Service --> Db
```

The service is the only part that touches traffic, limits and stored data. The app and the terminal command are clients of the same API.

## Projects

| Project | Responsibility |
|---|---|
| `src/ByteBrake.Core` | Limits, token bucket, queue rules, speed calculation. No Windows-specific code. |
| `src/ByteBrake.Service` | WinDivert binding, process lookup, API controllers, storage. |
| `src/ByteBrake.Contracts` | API messages and the API client shared by the app and the terminal command. |
| `src/ByteBrake.App` | WPF window and tray icon, using MVVM. |
| `src/ByteBrake.Cli` | The `bytebrake` terminal command. Added in 0.2. |
| `tests/ByteBrake.Tests` | Unit and integration tests. |
| E2E test project | Tests that drive the real window. Added when the window exists. |

## Traffic flow

1. WinDivert reports a new network flow together with its process ID.
2. The service remembers which process owns that flow.
3. WinDivert delivers packets. A packet has addresses and ports but no process ID, so the service finds the owner through the remembered flow.
4. The packet size is added to the counters of the process, its program and the whole PC.
5. If a limit applies, the packet waits in a queue until there is enough allowance. If the queue is full, the packet is dropped.
6. The packet is sent on.

Connections that existed before the service started need a separate lookup, because their "new flow" event was missed.

Traffic that stays inside the PC (loopback) is ignored. Local network traffic is counted and limited like any other.

### Two capture modes

- **No limits active:** packets are only observed, so normal traffic is not held up.
- **Limits active:** packets are intercepted, delayed when needed, and sent on.

CPU use must be measured early. If observing packets costs too much, measurement can move to Windows event tracing (ETW) while WinDivert keeps limiting.

## Limits

| Level | Identified by | Saved | Version |
|---|---|---|---|
| Whole PC | n/a | yes | 0.2 |
| Program | path to the EXE file | yes | 0.1 |
| Process | process ID | no, ends with the process | 0.1 |

Download and upload have separate limits. When several limits apply to the same traffic, the strictest one wins.

Limiting uses a token bucket with a bounded queue: short bursts are smoothed by delaying packets, and packets are dropped only when the queue is full.

## API

ASP.NET Core controllers, served over a named pipe instead of a network port. Development builds may also open a localhost port for easier testing.

- Any user signed in to the PC may connect. Connections from other computers are refused.
- The app asks for current speeds once per second, and stops while its window is hidden.
- The API returns error codes, never translated sentences. Clients translate them.

## Data

| Data | Where | Notes |
|---|---|---|
| Limits, settings, profiles | JSON file | Writable only by the service and administrators. Validated when loaded. |
| Last 10 minutes for graphs | Service memory | Already filled when the window opens. Lost on restart. |
| Usage history | SQLite, 0.3 | Hourly totals per program, kept for 90 days. |

From 0.1, limits are stored under a profile named `Default`, so adding profiles in 0.3 does not change the file format.

## Languages

Each language is one nested JSON file:

```json
{ "settings": { "title": "Nastavení", "language": "Jazyk" } }
```

The file is flattened when loaded, so the UI refers to a text as `settings.title`. Text missing in one language falls back to English. A test checks that all languages have the same keys.

## Failure behaviour

- If the service crashes, traffic continues without limits and Windows restarts the service.
- If the driver cannot be loaded, the service keeps running and the app explains the problem.
- If the settings file is damaged, the service must not crash or silently overwrite it.

## Tests

| Type | Covers | Runs |
|---|---|---|
| Unit | Token bucket, combined limits, speed calculation, languages | Every pull request |
| Integration | Controllers over a real named pipe, settings file, with fake traffic | Every pull request |
| E2E | Real window: open, set a limit, pause, with fake traffic | Every pull request, if reliable on GitHub's machines |
| Real speed | Real driver and a limited download | Manually before each release |

## Open questions

These are answered while working on the related issue.

- Can the real driver run on GitHub's Windows machines?
- How do we switch between the two capture modes without losing or double-counting packets?
- Where does the app store per-user choices such as language?
