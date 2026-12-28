# Roadmap

Detailed tasks are in [GitHub issues](https://github.com/HackingCZE/ByteBrake/issues), grouped by [milestone](https://github.com/HackingCZE/ByteBrake/milestones). Issues are numbered roughly in the order they should be done.

## 0.1: monitor and limit

1. **Foundation:** solution and automatic tests
2. **Measuring:** WinDivert binding and live speeds in a console. This is the biggest risk, so it comes first.
3. **Limiting:** token bucket, bounded queue, first real speed test
4. **Service:** settings, API over a named pipe, Windows service
5. **App:** design, process list, limits, graph, tray, languages
6. **Release:** E2E tests, installer, measured results

## 0.2: more control

- Block a program
- Limit the whole PC
- `bytebrake` terminal command

## 0.3: history and profiles

- Hourly usage history
- Profiles such as Gaming or Work

## Ideas for later

Not planned, no issues yet.

- Show the connections of each process
- Choose between MB/s and Mbit/s
- Exclude the local network from limits
- Signed installer
