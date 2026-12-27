# Stat changes alone

The first step of the [server load test plan](https://claude.ai/artifact/YVpVZaqxVV3KzcZ7xehiS8): how long the rules take when thousands of players change each other's stats at once, with nothing else running.

```
dotnet run -c Release --project server/stats-test -- --out reports/stats-alone
```

Every player acts once a second and hits five others. Each hit takes health from the target and gives Will to both. Each action adds affinity, XP, mastery and deed counters, then checks for new skills and evolution. The same seed always ends with the same stats, shown as a fingerprint. The full run takes about 5 minutes. `--players`, `--skills`, `--seeds`, `--warmup` and `--seconds` make it shorter.

## Result

The new numbers are in [reports/stats-alone.md](../../reports/stats-alone.md) (medians of 5 seeds). The old skill check was timed on the same machine with seed 1 only, so its numbers are a rough guide. With seed 1, both ended with the same fingerprint in all six rows.

| Skills | Players | Time per action, old | new | Memory per action, old | new | Share of one core, old | new |
|---|---|---|---|---|---|---|---|
| 21 | 1,000 | 8.0 µs | 8.7 µs | 2.9 KB | 1.0 KB | 0.8% | 0.9% |
| 21 | 5,000 | 12.4 µs | 12.2 µs | 3.2 KB | 1.0 KB | 6.2% | 6.1% |
| 21 | 10,000 | 12.2 µs | 13.9 µs | 3.2 KB | 1.0 KB | 12.2% | 13.9% |
| 1,000 | 1,000 | 106 µs | 25 µs | 114 KB | 1.2 KB | 10.6% | 2.5% |
| 1,000 | 5,000 | 118 µs | 28 µs | 114 KB | 1.2 KB | 58.8% | 14.0% |
| 1,000 | 10,000 | 111 µs | 27 µs | 114 KB | 1.2 KB | 111% | 27.2% |

- **With 1,000 skills** an action takes about a quarter of the time and leaves about 1% of the memory to clean up. With today's 21 skills the time is about the same.
- **Slow updates remain, and memory clean-up is the likely cause.** With 5,000 or more players and 1,000 skills, 99% of updates finish within 42 to 69 ms, over the plan's 25 ms for a whole server. With 1,000 players it is 1.6 ms, but one update in a run can take 40 to 63 ms, which the old check did not show (8 ms, one seed). It left more garbage, so clean-ups came often and were short.
- **One region has at most 400 players in the plan.** One seed with 400 players and 1,000 skills gave 0.7 ms for 99% of updates and 17 ms for the slowest.
- **For the region server:** cleaning up more often (`DOTNET_GCgen0size=400000`, one seed) cut the slowest update from 49 to 20 ms with 1,000 players and from 58 to 39 ms with 5,000. Test this again once the server has its other work.

## Limits

- Copied skills stand in for the 1,000 the spec plans for. About 55 copies read the same deed or affinity, so real skills with more varied rules should be quicker to check.
- Updates run back to back, not in real time.
- A player at zero health is back at once, so the crowd stays the same size.
