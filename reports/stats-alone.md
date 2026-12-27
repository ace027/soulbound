# Stat changes alone

Each player acts once a second and hits 5 others. The server updates 20 times a second, on one core. Nothing else runs: no movement, network or saving.
Each row is 5 seeds, 30 s of warm-up and 60 s measured (1,200 updates). Updates run back to back, not in real time. Processor: Intel(R) Xeon(R) Processor @ 2.80GHz, workstation GC.

| Skills | Players | Stat changes a second | Typical update | 99% of updates within | Slowest update (any seed) | Share of one core | Time per action | Memory per action |
|---|---|---|---|---|---|---|---|---|
| 21 | 1,000 | 15,000 | 0.38 ms | 0.67 ms (worst seed 1.05) | 26.0 ms | 0.9 % | 8.7 µs | 1.0 KB |
| 21 | 5,000 | 75,000 | 2.69 ms | 18.62 ms (worst seed 20.54) | 49.0 ms | 6.1 % | 12.2 µs | 1.0 KB |
| 21 | 10,000 | 150,000 | 6.09 ms | 36.20 ms (worst seed 40.26) | 62.6 ms | 13.9 % | 13.9 µs | 1.0 KB |
| 1,000 | 1,000 | 15,000 | 1.11 ms | 1.63 ms (worst seed 2.06) | 62.5 ms | 2.5 % | 24.9 µs | 1.2 KB |
| 1,000 | 5,000 | 75,000 | 6.26 ms | 41.58 ms (worst seed 52.73) | 82.0 ms | 14.0 % | 28.1 µs | 1.2 KB |
| 1,000 | 10,000 | 150,000 | 11.67 ms | 69.08 ms (worst seed 72.90) | 99.1 ms | 27.2 % | 27.2 µs | 1.2 KB |

Medians are across seeds. The plan's speed limit for the whole server is 25 ms for 99% of updates and 100 ms for the slowest. Stats are only one part of that.
Processor time taken by other users of the machine: at most 0.3 % in any run.
