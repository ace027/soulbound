# Region server and bots

Step 2 of the [server load test plan](https://claude.ai/artifact/YVpVZaqxVV3KzcZ7xehiS8): one region server that runs in real time, bots that play on it over the network, and a report of where the time goes. **Every crowd size, rate, speed and range here is an assumption for the test, not a game rule.**

```
python3 server/run-test.py --crowds normal,battle,dusk --seeds 1-5 --out reports/region-server
```

It needs Linux, Python 3, the .NET 10 SDK and four processor cores: two for the server and two for the bots. A full run takes about 6.5 minutes, so five seeds of three crowds take about 100. For a quick look, add `--seeds 1 --warmup 5 --seconds 15`. To look for the limit, use `--crowds dusk --players 500`.

| Folder | What is in it |
|---|---|
| `region` | The region: movement, collision, combat, creatures, squads and the action log. No network and no clock |
| `region-server` | The server program: the socket, the 20 updates a second, resending, measuring and checking |
| `bots` | The bots, and the delay and packet loss between them and the server |
| `common` | Small helpers shared with `stats-test` |
| `stats-test` | Step 1: [stat changes alone](stats-test/README.md) |

## Results

The full runs are still going. The numbers come in the next commit.

## How it works

- **The region is repeatable.** The seed and each update's inputs decide everything. A run in real time never repeats exactly, because packets arrive differently, but its action log can be played again and must end with the same world.
- **Three checks end every run:** the replay gives the same fingerprint, every health, Will, XP, level, stage, fall and kill total matches a recount from the log, and every action got exactly one result.
- **Players send packets 20 times a second.** Anything that must arrive is repeated until the other side confirms it. Delay is 40 ms each way, give or take 10, and 1% of packets are lost each way.
- **Skills:** 1,000, mostly copies of today's 21, as in the stats test.

## Plug in the next parts

Each part has its own folder with one interface, a stand-in and a list of names. Add your class there, add its name to the list in the same file, and choose it with an option that `run-test.py` passes on. The three parts need no edits to each other's files.

| Part | Interface | Option | Stand-in |
|---|---|---|---|
| Nearby updates | [`INearby`](region/Nearby/INearby.cs) | `--nearby` | Players hear only about themselves |
| Saving, crash recovery and border crossings | [`IKeeper`](region/Saving/IKeeper.cs) | `--saving` | Nothing is saved, and gains show at once |
| World changes and squad pathfinding | [`IGround`](region/Ground/IGround.cs) | `--ground` | A field with fixed trees and rocks. Squads walk straight |

- **Nearby updates** write into the room left in each player's packet and can ask for more packets. They are told which update each player has seen, so they can send only what changed. The bots skip these bytes, so the part must also teach them to read and check them.
- **Saving** gets each update's permanent gains, numbered in order. The server holds the message about a gain until `SavedThrough` reaches its number, and the wait counts as response time. A crossing starts where `Region.KeepInside` stops people at the edge. Arrivals and departures must go through the log as inputs, or the replay will fail.
- **World changes** run inside the region's update and must be repeatable. Bots already send the plan's 2 or 40 world-changing actions a second. With the stand-in they change nothing.

## Limits

- Blocks, dodges, resistances, spirit bands and most skills are left out. Players use two attacks: one that hits one target and one that hits five.
- Whoever falls is up again at once, so the crowd keeps its size. Players fall about once a second in a battle, so only every 50th fall counts as a death to save.
- Squads lose morale but never run.
- Copied skills are earned much faster than real ones would be, so there are more permanent gains to save than in the real game.
- The bots and the server share one machine, so no real network card or internet is involved.
