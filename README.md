# ByteBrake

A free, simple bandwidth monitor and limiter for Windows. See how much each program downloads and uploads, and slow down the ones that take too much.

> **Status: planning.** There is no working version yet. The design is written down in [docs](docs), and the work is split into [issues](https://github.com/HackingCZE/ByteBrake/issues).

## What it will do

**Version 0.1**

- Show live download and upload speed for every program, expandable to its processes
- Limit download and upload separately, for a whole program or a single process
- Show a graph of the last 10 minutes for the selected program, process or the whole PC
- Pause all limits from the tray
- Keep limits working when the window is closed, and restore them after a restart
- English and Czech interface
- Simple installer

**Later**

- 0.2: block a program, limit the whole PC, control ByteBrake from a terminal
- 0.3: usage history, profiles such as Gaming or Work

See the [roadmap](docs/roadmap.md) for details.

## How it will work

ByteBrake has two parts:

- A **Windows service** measures and limits traffic. It starts with Windows and needs administrator rights.
- A **desktop app** (WPF) shows the data and changes limits. It needs no administrator rights and talks to the service through a local API.

Traffic is captured with [WinDivert](https://github.com/basil00/WinDivert), an existing signed driver.

- [Architecture](docs/architecture.md): the parts and how data flows between them
- [Decisions](docs/decisions.md): what was chosen, what was rejected, and why

## Good to know

- ByteBrake is a speed limiter, not security software. If the service stops, traffic continues without limits.
- Some antivirus programs may flag WinDivert, because it can intercept network traffic. Anti-cheat software may object to it too.
- Download limits work by delaying data that has already arrived, so the sender slows down. This works well for TCP and is less exact for UDP and QUIC.

## Development

Built with C#, .NET 10 and WPF.

- `main` is protected. Every change goes through a pull request.
- Keep pull requests small, about 150 changed lines, and link the issue they solve.
- New dependencies and architectural changes are discussed in an issue first.

## License

[MIT](LICENSE). WinDivert is a separate project, dual-licensed under LGPLv3 or GPLv2. It will be shipped as an unmodified, separate library together with its license.
