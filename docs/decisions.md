# Decisions

Each entry lists the choice, the alternatives, and the reason. If a decision changes, update its entry and say why.

## Product

### Goal
**Chosen:** a small, well-engineered portfolio project that is a free and simple alternative to NetLimiter.
**Rejected:** competing on the number of features.
**Why:** one hard problem solved well says more than many half-finished features. Similar open source tools already exist, such as [OpenNetLimit](https://github.com/SysAdminDoc/OpenNetLimit) and [Throttle](https://github.com/FrancescoCoding/Throttle). ByteBrake is not a copy of them.

### Scope
**Chosen:** live speeds, limits, graphs, pause, blocking, whole-PC limit, history, profiles, several languages.
**Rejected:** schedules and quotas. Showing individual connections is left as a possible later improvement.
**Why:** value was compared with the new machinery each feature needs.

### Releases
**Chosen:** three releases, 0.1 to 0.3. See the [roadmap](roadmap.md).
**Rejected:** building everything before the first release.
**Why:** 0.1 is already useful and contains the hardest part.

### License
**Chosen:** MIT.
**Why:** simple and permissive. WinDivert (LGPLv3 or GPLv2) stays a separate library. Code from GPL projects must not be copied into ByteBrake.

## Structure

### Processes
**Chosen:** a Windows service and a separate desktop app without administrator rights.
**Rejected:** one administrator app; an app that starts an administrator helper.
**Why:** the two parts need different rights and different lifetimes. Limits must work with the window closed.
**Cost:** needs an installer, communication between processes, and more effort to debug. The service can also run as a console app during development.

### Projects
**Chosen:** `Core`, `Service`, `Contracts`, `App`, later `Cli`, plus tests.
**Rejected:** full Clean Architecture; only `Service` and `App`.
**Why:** a project boundary exists only where something must run, ship or be tested separately. `Core` can be tested without a driver or administrator rights.

### Communication
**Chosen:** ASP.NET Core controllers over a named pipe.
**Rejected:** controllers on a localhost port, gRPC, a custom pipe protocol.
**Why:** familiar controllers without an open port, and Windows permissions decide who may connect. API style and transport are separate choices.

### Live updates
**Chosen:** the app asks once per second.
**Rejected:** Server-Sent Events, SignalR.
**Why:** speeds change once per second anyway, so pushing gains almost nothing. Polling is simple to test and recovers by itself.

### Who may change limits
**Chosen:** any user signed in to the PC. Access from other computers is refused.
**Rejected:** administrators only; everyone reads and administrators change.
**Why:** no administrator prompts in daily use.
**Cost:** on a shared PC, one user can limit another user's programs.

## Traffic

### Driver
**Chosen:** WinDivert.
**Rejected:** our own driver; Windows QoS policies.
**Why:** Windows has no built-in download limit per program. Our own driver would need costly signing. QoS policies limit only upload.

### Measuring
**Chosen:** WinDivert both measures and limits.
**Rejected:** ETW for measuring; Windows TCP statistics.
**Why:** limiting needs WinDivert anyway, so there is one source of truth. TCP statistics miss UDP and QUIC.
**Revisit when:** measured CPU use is too high. ETW is the fallback.

### Calling WinDivert
**Chosen:** our own small binding, kept in one file.
**Rejected:** the `Divert.Windows` package.
**Why:** only a few native functions are needed, and it avoids a dependency. Mistakes here can crash the service, so changes need careful review.

### Over the limit
**Chosen:** delay packets with a token bucket, and drop them only when the queue is full.
**Rejected:** dropping immediately; an unlimited queue.
**Why:** dropping causes resends and uneven speed. Every queue needs a maximum size.

### Meaning of a row
**Chosen:** one row per program (EXE path), expandable to processes. Limits can be set on either.
**Rejected:** only processes; only programs.
**Why:** a saved limit needs an identity that survives a restart. Process IDs do not, so process limits end with the process and the app must say so.

### Local network
**Chosen:** count and limit everything except loopback.
**Rejected for now:** internet only; a user setting.
**Why:** simplest, and limits match what the graph shows. A setting can come later.

### Failure
**Chosen:** if the service fails, traffic continues without limits.
**Rejected:** stopping traffic.
**Why:** ByteBrake is not security software, and a bug must not take a PC offline. As a result, blocked programs regain access until the service restarts.

## Data

### Storage
**Chosen:** JSON for settings, limits and profiles; SQLite for history.
**Rejected:** SQLite for everything; JSON for everything.
**Why:** settings stay readable and easy to edit, and history gets a real database. Version 0.1 needs no database.

### History detail
**Chosen:** hourly totals per program, kept for 90 days.
**Rejected:** daily totals; totals per minute.
**Why:** enough for day and week charts while staying small.

### Profiles
**Chosen:** each profile is a full set of limits, and one is active.
**Rejected:** profiles that only store changes from Default.
**Why:** it is always clear which limit applies.

## App

### Framework and pattern
**Chosen:** WPF with MVVM and `CommunityToolkit.Mvvm`.
**Rejected:** code-behind; MVVM without a toolkit.
**Why:** the standard WPF pattern, testable, with the repeated code generated.

### Graph
**Chosen:** our own WPF control.
**Rejected:** ScottPlot, LiveCharts2.
**Why:** ten minutes at one point per second is only 600 points per line. Our own control also gives full freedom over the look.

### Languages
**Chosen:** nested JSON files, starting with English and Czech.
**Rejected:** flat JSON, plain text files, `.resx`.
**Why:** easy to read and translate, and related texts are grouped. The cost is a small function that flattens the tree into keys.

### Closing the window
**Chosen:** closing hides the app to the tray. Exit in the tray menu closes only the app and says that limits stay active.
**Rejected:** closing exits the app.

### Speed units
**Chosen:** KB/s and MB/s.
**Rejected for now:** Mbit/s; a user setting.
**Why:** matches what browsers and Steam show.

### Installer
**Chosen:** Inno Setup, with .NET included.
**Rejected:** WiX, MSIX.
**Why:** one familiar setup file with Czech support. MSIX is awkward with a service and a driver. An unsigned installer shows a Windows SmartScreen warning; signing can come later.

## Process

### Tests
**Chosen:** unit, integration and E2E tests, plus a manual test with real traffic. See [architecture](architecture.md#tests).

### Working on `main`
**Chosen:** `main` changes only through pull requests, with no force pushes and no exceptions for administrators. Tests become required once they exist.
**Required approvals:** none. GitHub does not let authors approve their own pull requests, so requiring one would block a solo maintainer. The maintainer reviews the diff and merges.

### Dependencies
Approved so far:

- `CommunityToolkit.Mvvm`
- `Microsoft.Extensions.Hosting.WindowsServices`
- xUnit test packages
- WinDivert
- `Microsoft.Data.Sqlite`, from 0.3

`FlaUI` is proposed for E2E tests and is not approved yet. Anything else needs approval first.
