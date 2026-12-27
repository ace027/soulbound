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

**This is not a pass yet.** Nearby updates, saving and world changes are still stand-ins, and the plan expects those to be the hard parts.

With the smaller memory setting, one seed for each crowd ([full report](../reports/region-server.md)). The plan's limits are in brackets.

| Crowd | 99% of updates within (25 ms) | Slowest update (100 ms) | 99% of results sent within (100 ms) | Cores used | Memory |
|---|---|---|---|---|---|
| Normal day, 65 players | 0.9 ms | 9.6 ms | 50 ms | 0.03 | 63 MB |
| Full battle, 145 players | 2.1 ms | 5.5 ms | 50 ms | 0.05 | 67 MB |
| Dusk war, 400 players | 4.9 ms | 7.7 ms | 52 ms | 0.09 | 80 MB |

- **The rare slow updates were memory clean-up.** Five seeds of the Dusk war, each run with both settings ([report](../reports/region-server-memory.md)): with .NET's own setting, every run had one update of 68 to 75 ms, and nearly all of it was one clean-up. With `DOTNET_GCgen0size=400000` the slowest update of a run was 7 to 13 ms. 99% of updates took about 4 ms either way.
- **The smaller setting is now the default** in `run-test.py`. Nearby updates and saving will leave more memory to clean up, so compare both again with `--gen0size default,400000`.
- **Sending is the largest part** of a Dusk war update, even though each player only gets about 1 kB a second so far.
- **The full battle played 95% of the planned player hits**, because an attack there sometimes finds fewer than five targets. The other crowds played over 99%.
- **Nobody evolved** in any measured run, so evolutions are not tested here.

## How it works

- **The region is repeatable.** The seed and each update's inputs decide everything. A run in real time never repeats exactly, because packets arrive differently, but its action log can be played again and must end with the same world.
- **Three checks end every run:** the replay gives the same fingerprint, every health, Will, XP, level, stage, fall and kill total matches a recount from the log, and every action got exactly one result.
- **Players send packets 20 times a second.** Anything that must arrive is repeated until the other side confirms it. Delay is 40 ms each way, give or take 10, and 1% of packets are lost each way.
- **Skills:** 1,000, mostly copies of today's 21, as in the stats test.

## Plug in the next parts

Each part has its own folder with one interface, a stand-in and a list of names. Add your class there, add its name to the list in the same file, and choose it with an option that `run-test.py` passes on. The three parts need no edits to each other's files.

| Part | Interface | Option | Stand-in |
|---|---|---|---|
| Nearby updates: built, see below | [`INearby`](region/Nearby/INearby.cs) | `--nearby changes` | `none`: players hear only about themselves |
| Saving, crash recovery and border crossings | [`IKeeper`](region/Saving/IKeeper.cs) | `--saving` | Nothing is saved, and gains show at once |
| World changes and squad pathfinding | [`IGround`](region/Ground/IGround.cs) | `--ground` | A field with fixed trees and rocks. Squads walk straight |

- **Saving** gets each update's permanent gains, numbered in order. The server holds the message about a gain until `SavedThrough` reaches its number, and the wait counts as response time. A crossing starts where `Region.KeepInside` stops people at the edge. Arrivals and departures must go through the log as inputs, or the replay will fail.
  **Report two loads for saving.** The bots' own load is a stress test: copied skills make it far too high at first (87 skills a second in the Dusk war's first measured minute, under 1 in the last). It shows the headroom. The load that counts for the pass rule is 10 times the simulator's own rate of permanent gains per player-hour. The review thread decided this on 2026-12-27.
- **World changes** run inside the region's update and must be repeatable. Bots already send the plan's 2 or 40 world-changing actions a second. With the stand-in they change nothing.

## Nearby updates

Run them with `--nearby changes`. [`NearbyChanges`](region/Nearby/NearbyChanges.cs) is the server's side and [`NearbyView`](region/Nearby/NearbyView.cs) the player's.

- **What a player hears:** every fighter within 150 m (place, health, Will or morale, level and stage) and every hit on them. The spec gives no range. 150 m is an assumption for the test: the spec's battle zone is about 300 m across, so a player in its middle sees all of it.
- **Only changes are sent.** Each update is written as changes to the last picture the player has confirmed. A lost packet needs no repeat, because the next update still starts from a picture the player has. After 3.2 s without a confirmation, everything is sent again.
- **Hits are sent once.** They are only for show, so a lost one stays lost. A player's own results still always arrive.
- **Every picture is checked.** The server sends a check number with each one, and the bot compares it with its own picture. One difference makes the run not correct. The tests also compare pictures with a slow, simple search of the whole region.

Left out: the way fighters face, animations, names, gear and hiding. Changes to the ground come from the world-changes part. The crowd must keep its size during a run, so arrivals and departures at a border need a change here.

## Limits

- Blocks, dodges, resistances, spirit bands and most skills are left out. Players use two attacks: one that hits one target and one that hits five.
- Whoever falls is up again at once, so the crowd keeps its size. Players fall about once a second in a battle, so only every 50th fall counts as a death to save.
- Squads lose morale but never run.
- Copied skills are earned much faster than real ones would be, so there are more permanent gains to save than in the real game. Most come in the first minutes.
- The bots and the server share one machine, so no real network card or internet is involved.
