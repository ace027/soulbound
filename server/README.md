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

**This is not a pass yet.** These runs used stand-ins for nearby updates, saving and world changes, and the plan expects those to be the hard parts. Results with [world changes](#world-changes-and-squad-pathfinding) and with [nearby updates](#nearby-updates) are below.

With the smaller memory setting, one seed for each crowd ([full report](../reports/region-server.md)). The plan's limits are in brackets.

| Crowd | 99% of updates within (25 ms) | Slowest update (100 ms) | 99% of results sent within (100 ms) | Cores used | Memory |
|---|---|---|---|---|---|
| Normal day, 65 players | 0.9 ms | 9.6 ms | 50 ms | 0.03 | 63 MB |
| Full battle, 145 players | 2.1 ms | 5.5 ms | 50 ms | 0.05 | 67 MB |
| Dusk war, 400 players | 4.9 ms | 7.7 ms | 52 ms | 0.09 | 80 MB |

- **The rare slow updates were memory clean-up.** Five seeds of the Dusk war, each run with both settings ([report](../reports/region-server-memory.md)): with .NET's own setting, every run had one update of 68 to 75 ms, and nearly all of it was one clean-up. With `DOTNET_GCgen0size=400000` the slowest update of a run was 7 to 13 ms. 99% of updates took about 4 ms either way.
- **The smaller setting is now the default** in `run-test.py`. It is still the better one with [nearby updates](#nearby-updates). Saving will leave more memory to clean up, so compare both again with `--gen0size default,400000`.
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
| World changes and squad pathfinding | [`IGround`](region/Ground/IGround.cs) | `--ground settlements` ([below](#world-changes-and-squad-pathfinding)) | `field`: fixed trees and rocks. Squads walk straight |

- **Saving** gets each update's permanent gains, numbered in order. The server holds the message about a gain until `SavedThrough` reaches its number, and the wait counts as response time. A crossing starts where `Region.KeepInside` stops people at the edge. Arrivals and departures must go through the log as inputs, or the replay will fail.
  **Report two loads for saving.** The bots' own load is a stress test: copied skills make it far too high at first (87 skills a second in the Dusk war's first measured minute, under 1 in the last). It shows the headroom. The load that counts for the pass rule is 10 times the simulator's own rate of permanent gains per player-hour. The review thread decided this on 2026-12-27.
- **World changes** run inside the region's update and must be repeatable. Bots send the plan's 2 or 40 world-changing actions a second. With the stand-in they change nothing. `IGround.Changed` lists what changed in the last update, for saving.

## World changes and squad pathfinding

`--ground settlements` puts a settlement from the [shared world-change library](../client/world-changes/README.md) before every fight: 20,000 pieces for a battle, 6,000 for a small group.

**Results**, five minutes each, with nearby updates and saving still stand-ins. Every run was correct. Reports: [crowds](../reports/world-changes.md), [memory settings](../reports/world-changes-memory.md), [marching](../reports/world-changes-marching.md).

| Crowd | Memory setting | Seeds | 99% of updates within (25 ms) | Slowest update (100 ms) | World changes, 99% within | Squads, 99% within |
|---|---|---|---|---|---|---|
| Normal day, 65 players | 400000 | 1 | 0.8 ms | 6.5 ms | 0.12 ms | 0 ms |
| Full battle, 145 players | 400000 | 1 | 2.4 ms | 12.2 ms | 0.36 ms | 0.07 ms |
| Dusk war, 400 players | 400000 | 3 | 4.2 ms | 11.4 ms (worst run 12.5) | 0.33 ms | 0.10 ms |
| Dusk war, 400 players | .NET's own | 3 | 4.7 ms | 98.8 ms (worst run 124.5) | 0.35 ms | 0.15 ms |
| Dusk war, every squad marching | 400000 | 2 | 8.4 ms | 16.1 ms (worst run 17.3) | 0.38 ms | 3.6 ms |

- **World changes are cheap:** 120 pieces and 10 ground changes a second cost under 0.4 ms of an update. Telling 80 players about them adds about 1 to 2 kB a second for each.
- **Keep the smaller memory setting.** With .NET's own, every run had one clean-up of 94 to 121 ms, longer than the 65 to 72 ms before this part, probably because there is more in memory to look through. One run of three broke the 100 ms limit. The smaller setting also used 85 MB instead of 318.
- **Pathfinding is the larger cost, but only when squads march.** All 240 marching took about 36 searches a second. Over half stopped short, mostly at closed towns. A squad waited up to 0.95 s for its way, so real orders may need more work per update or a faster way to see that a town is closed.

**How it works**

- **Changes:** three actions in four break, rebuild or raise four pieces. One in four digs, piles up or tints the ground. The shares are the library's; the place is where the player aims.
- **Telling players:** everyone in a place gets every change to it, as messages that must arrive. A test rebuilds the server's world from what the bots received.
- **Bodies:** walls, posts, gates and raised walls push everyone out. House doors open. Rubble and upper storeys block nothing.
- **Ways:** each place has a map of points 1 m apart, kept up to date with every change. A squad walks straight if it can, and otherwise asks for the shortest way around. Steep ground counts as four times as long.
- **Work limit:** a search stops after 12,000 points and leads as near as it got. After 12,000 points in one update, the other squads wait for the next. The limit counts points, not time, so runs stay repeatable.
- **`--squads march`** sends every squad back and forth between the battlefield and the town every 20 seconds. In the plan's crowds squads start among their enemies and hardly walk, so those say little about pathfinding.

## Nearby updates

Run them with `--nearby changes`. [`NearbyChanges`](region/Nearby/NearbyChanges.cs) is the server's side and [`NearbyView`](region/Nearby/NearbyView.cs) the player's.

**Results**, five minutes each, with saving still a stand-in. Every run was correct, and every picture the players built matched the server's. Reports: [Dusk war](../reports/region-server-nearby-dusk.md), [other crowds](../reports/region-server-nearby.md), [with settlements](../reports/region-server-nearby-settlements.md).

| Crowd | Memory setting | Seeds | 99% of updates within (25 ms) | Slowest update (100 ms) | 99% of results sent within (100 ms) | Data per player (60 kB/s) |
|---|---|---|---|---|---|---|
| Normal day, 65 players | 400000 | 1 | 1.5 ms | 2.9 ms | 50 ms | 2.4 kB |
| Normal day, 65 players | .NET's own | 1 | 1.5 ms | 2.7 ms | 50 ms | 2.4 kB |
| Full battle, 145 players | 400000 | 1 | 3.6 ms | 5.9 ms | 51 ms | 7.8 kB |
| Full battle, 145 players | .NET's own | 1 | 3.3 ms | 48.4 ms | 51 ms | 7.7 kB |
| Dusk war, 400 players | 400000 | 5 | 10.5 ms | 18.0 ms (worst run 23.9) | 56 ms | 13.8 kB |
| Dusk war, 400 players | .NET's own | 5 | 10.1 ms | 58.9 ms (worst run 63.0) | 55 ms | 13.8 kB |
| Dusk war with `--ground settlements` | 400000 | 1 | 11.5 ms | 17.0 ms | 55 ms | 14.1 kB |

- **Nearby updates more than double a Dusk war update,** from about 4 to 10.5 ms for the slowest 1%. Working out who sees what takes 3.6 ms of that, and handing the packets to the network 5.8 ms.
- **Keep the smaller memory setting.** With .NET's own, every Dusk war run had two updates over 25 ms, and the slowest was nearly all one clean-up. The smaller setting had none, and used 80 MB instead of 201.
- **Players miss few updates.** In the Dusk war each saw about 148 fighters and 455 hits a second. 99% of updates gave a new picture, and the longest wait for one was 200 ms.
- **The limit may be under 800 players.** One 15-second trial with 800 took 31 ms, over the 25 ms limit. That is a hint, not a result: it was short, and the bots were late too.

**How it works**

- **What a player hears:** every fighter within 150 m (place, health, Will or morale, level and stage) and every hit on them. The spec gives no range. 150 m is an assumption for the test: the spec's battle zone is about 300 m across, so a player in its middle sees all of it.
- **Only changes are sent.** Each update is written as changes to the last picture the player has confirmed. A lost packet needs no repeat, because the next update still starts from a picture the player has. After 3.2 s without a confirmation, everything is sent again.
- **Hits are sent once.** They are only for show, so a lost one stays lost. A player's own results still always arrive.
- **Every picture is checked.** The server sends a check number with each one, and the bot compares it with its own picture. One difference makes the run not correct. The tests also compare pictures with a slow, simple search of the whole region.

Left out: the way fighters face, animations, names, gear and hiding. Changes to the ground come from the world-changes part. The crowd must keep its size during a run, so arrivals and departures at a border need a change here.

## Limits

- With `settlements`: hits go through walls, players and creatures walk straight into them, and nobody is hidden or slowed by a tunnel or crater.
- With `settlements`: changes are shown at once, not after they are saved. Someone who arrives in a changed place isn't sent it as it is now.
- With `settlements`: a whole town that falls in one update isn't tried.
- Blocks, dodges, resistances, spirit bands and most skills are left out. Players use two attacks: one that hits one target and one that hits five.
- Whoever falls is up again at once, so the crowd keeps its size. Players fall about once a second in a battle, so only every 50th fall counts as a death to save.
- Squads lose morale but never run.
- Copied skills are earned much faster than real ones would be, so there are more permanent gains to save than in the real game. Most come in the first minutes.
- The bots and the server share one machine, so no real network card or internet is involved.
