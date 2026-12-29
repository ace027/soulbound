# Region server and bots

Steps 2 and 3 of the [server load test plan](https://claude.ai/artifact/YVpVZaqxVV3KzcZ7xehiS8): a region server that runs in real time, bots that play on it over the network, saving in PostgreSQL, border crossings between nine servers, and a report of where the time goes. **Every crowd size, rate, speed and range here is an assumption for the test, not a game rule.**

```
python3 server/run-test.py --crowds normal,battle,dusk --seeds 1-5 --out reports/region-server
```

With all parts on, which is what scoring uses:

```
python3 server/run-test.py --crowds normal,battle,dusk --seeds 1-5 --ground settlements --nearby changes --saving postgres --gains simulator10 --out reports/<name>
```

It needs Linux, Python 3, the .NET 10 SDK and four processor cores: two for the server and two for the bots. A full run takes about 6.5 minutes, so five seeds of three crowds take about 100. For a quick look, add `--seeds 1 --warmup 5 --seconds 15`. To look for the limit, use `--crowds dusk --players 500`.

[Saving and crossings](#saving-crash-recovery-and-border-crossings) have four commands of their own, and also need PostgreSQL (`apt-get install postgresql`):

```
python3 server/run-test.py --saving postgres --gains simulator10 --crowds dusk --seeds 1-3 --gen0size default,400000 --out reports/saving
python3 server/run-save-test.py crash --seeds 1-8 --out reports/saving-crash
python3 server/run-save-test.py world --seeds 1-5 --out reports/saving-world
python3 server/run-save-test.py world-crash --seeds 1-4 --out reports/joined-world-crash
```

`run-save-test.py` runs with all parts on. Add `--nearby none --ground field` to repeat the older saving reports.

| Folder | What is in it |
|---|---|
| `region` | The region: movement, collision, combat, creatures, squads and the action log. No network and no clock |
| `region-server` | The server program: the socket, the 20 updates a second, resending, measuring and checking |
| `bots` | The bots, and the delay and packet loss between them and the server |
| `common` | Small helpers shared with `stats-test` |
| `stats-test` | Step 1: [stat changes alone](stats-test/README.md) |
| `played`, `played-server`, `played-bots` | Not part of the load test: [two players in the Sunfields](played/README.md), with the real fights |

## Results

**The final score is [in the next section](#score).** The numbers in this section are from step 2, when nearby updates, saving and world changes were still stand-ins.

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

## Score

**The server keeps up in all three crowds.** Five seeds for each, all parts on (`--ground settlements --nearby changes --saving postgres --gains simulator10`), one minute of warm-up and five minutes measured. Median run, worst run in brackets. Every run was correct. **One shorter test misses its limit:** over two hours memory grew by 6.5%, and the plan allows 5%.

| Crowd | 99% of updates within (25 ms) | Slowest update (100 ms) | 99% of results sent within (100 ms) | 99% of permanent gains (100 ms) | 99% of world changes (100 ms) | Data per player (60 kB/s) |
|---|---|---|---|---|---|---|
| Normal day, 65 players | 2.4 ms (2.4) | 18.7 ms (34.0) | 51 ms (51) | 58 ms (58) | 59 ms (59) | 2.5 kB |
| Full battle, 145 players | 5.4 ms (5.5) | 16.5 ms (25.7) | 52 ms (52) | 61 ms (61) | 60 ms (61) | 9.4 kB |
| Dusk war, 400 players | 12.9 ms (13.5) | 20.8 ms (35.4) | 55 ms (57) | 64 ms (79) | 65 ms (65) | 14.5 kB |

| Shorter test | Result | Limit | |
|---|---|---|---|
| Crash in a full battle, 5 | Everyone back within 1.5 s, nothing shown was lost, at most 9.0 s undone | 60 s, 0, 10 s | Pass |
| Borders: nine servers, 5 seeds | 4,764 crossings, the slowest 117 ms, nothing lost or doubled | 250 ms, 0 | Pass |
| Crash of one server out of nine, 5 | Back within 2.7 s, nothing lost or doubled, at most 5.0 s undone | 60 s, 0, 10 s | Pass |
| Two hours of full battle, 1 seed | Memory grew from 107.0 to 114.0 MB, 6.5%. Speed and correctness passed: 99% of updates took 5.3 ms, the slowest 45.8 ms | 5% | **Miss** |
| Stats alone | See [stats-test](stats-test/README.md) | none | |

- **The limit is between 700 and 800 players in one region.** 700 passes with 20.1 ms for 99% of updates (worst run 23.8). 800 fails with 28.3 ms (worst run 30.2), over the limit in all five. 500 and 600 were tried once each, and passed. Only the players grow: squads and creatures stay as in the Dusk war. One of the five runs with 700 had a single update of 124.9 ms, over the 100 ms limit. 700 still passes, because the plan judges the median run (32.7 ms). With 800 some bots were up to 1.4 s late at some point, so their load was less even.
- **The normal day needed three sets.** Other users of the cloud machine took 1.5% and 4.5% of the processor time in the first two, over the plan's 1%. Even those runs stayed within the limits.
- **The full battle played 96% of the planned player hits** (415 of 432 a second), because an attack sometimes finds fewer than five targets.
- **A crash can slow other regions for a moment.** When the database went down with a server, 3 crossings between the other regions took over 250 ms. The plan sets no limit for this.
- **In one border run, world changes took 129 ms for 99% in the slowest region.** The median run took 63 ms, and the plan has no limit for it in this test.

### Memory over two hours, and over five

**The two-hour test stays a miss (6.5%, limit 5%), but memory levels off.** Two battles of five hours, same seed and settings, were played to find out why it grew. They explain the miss and don't turn it into a pass.

The rule, fixed before both runs, compares all memory in minutes 121 to 180 with minutes 241 to 300. Under 2% means that it levels off.

| Five-hour battle | Minutes 121 to 180 | Minutes 241 to 300 | Change | Counts |
|---|---|---|---|---|
| [First](../reports/server-score-memory.md) | 122.3 MB | 123.5 MB | +1.0%, or about +2.5% corrected | No: the test's own notes grew during the run |
| [Second](../reports/server-score-memory-2.md) | 124.2 MB | 123.0 MB | **-1.0%** | **Yes: it levels off** |

- **The second run counts.** The notes kept exactly the same size, others took 0.05% of the processor time, and every check was correct. The first 20 minutes of its earlier hour were a little high. Without them the change is +0.5%, which gives the same answer.
- **What grows is mostly .NET compiling the program.** It first compiles every method quickly, and again for speed once it has been used often. The compiler needs memory of its own for that and keeps it. In both runs the large step of about 7 MB came after 83 to 85 minutes, together with newly compiled code. That is why two hours showed growth. In the second run no such step came after that. This is strong evidence, not proof: no run was made with this turned off.
- **The game's own data hardly grew:** in the second run from 16.1 to 16.4 MB still in use after a full clean-up.
- **It is one seed and five hours.** A server that runs for days needs its own check.
- **One save took 487 ms** in the two hours, so one gain was shown after 436 ms and one world change after 526 ms. 99% took 60 ms.

```
python3 server/run-test.py --crowds battle --seeds 1 --seconds 17940 --memory --ground settlements --nearby changes --saving postgres --gains simulator10 --out reports/server-score-memory-2
```

### Regions per machine

Processor time of one region, its share of the database included. **How many fit is a calculation, not a measurement.** It keeps the processor half free, for busy moments.

| Region | Cores | Memory | Regions per core at half load | On 8 cores |
|---|---|---|---|---|
| Normal day, 65 players | 0.08 | 101 MB | 6 | 48 |
| Full battle, 145 players | 0.14 | 112 MB | 3.5 | 28 |
| Dusk war, 400 players | 0.26 | 113 MB | 1.9 | 15 |

- **One check of it:** the nine servers of the border test shared two cores with their database, used 0.73 cores together, and 99% of updates took 5.0 ms.
- **Memory is never the limit:** 48 normal regions need about 5 GB, the database not counted.
- **A rented server will differ.** Its cores, disk and network aren't measured here.

Processor: Intel Xeon at 2.10 GHz. Don't compare these times with runs on another machine.

Reports: [crowds](../reports/server-score-crowds.md), [700 players](../reports/server-score-limit-700.md), [800 players](../reports/server-score-limit-800.md), [crashes](../reports/server-score-crash.md), [borders](../reports/server-score-world.md), [a crash among nine servers](../reports/server-score-world-crash.md), [two hours](../reports/server-score-long.md).

```
python3 server/run-test.py --crowds normal,battle,dusk --seeds 1-5 --ground settlements --nearby changes --saving postgres --gains simulator10 --out reports/server-score-crowds
python3 server/run-save-test.py crash --seeds 1-5 --out reports/server-score-crash
python3 server/run-save-test.py world --warmup 60 --seeds 1-5 --out reports/server-score-world
python3 server/run-save-test.py world-crash --warmup 60 --seeds 1-5 --out reports/server-score-world-crash
python3 server/run-test.py --crowds dusk --players 700 --seeds 1-5 --ground settlements --nearby changes --saving postgres --gains simulator10 --out reports/server-score-limit-700
python3 server/run-test.py --crowds battle --seeds 1 --seconds 7200 --ground settlements --nearby changes --saving postgres --gains simulator10 --out reports/server-score-long
```

## All parts together

The first runs with everything joined: [Dusk war](../reports/joined-dusk.md), [smaller crowds](../reports/joined-small.md), [crashes](../reports/joined-crash.md), [a crash among nine servers](../reports/joined-world-crash.md), [borders](../reports/joined-world.md). The [score](#score) replaces them.

### How the parts work together

- **A world change is saved before anyone sees it,** in the same database change as the gains of its update. The messages wait for that, and then go out at once, as gains do.
- **A place is saved as its changes, and now and then whole.** Every change is one small row. After 1,000 changes the place is saved as it is, and those rows go. So a server that starts again has at most about 1,000 changes to replay for each place, however old the place is.
- **Whoever comes into a place is sent it as it is now,** on foot, over a border or after a crash. After that they hear of every change. The place holds every piece and every bit of ground that isn't as it was built, compressed. An hour of the plan's battle, 144,000 changes, came to 129 kB, and it hardly grows after that.
- **A place is sent in parts,** at most four in each update (about 90 kB a second), so that a large one doesn't hold up results and gains. Until it is complete, the player's program knows only the place as it was built. A real client should ask for it before the player reaches the border.
- **Undone actions:** players number their actions, and a crash can undo some that were already confirmed. The next one may then have any higher number. That permission is now part of the player's record. Before, only the restarted server had it, so a player who crossed a border before their first new action was stuck there for good. A test shows it: `APlayerWhoCrossesABorderRightAfterACrashIsNotStuck`.
- **Every packet names its server,** with the player's key. Otherwise a player who comes over a border to a server that has just started again could take its message numbers for those of the old one.
- **How it is checked:** every place has a check number that takes in each change in order. Every bot keeps its own and must end with the server's. After a crash the last number a bot was shown must be one that the new server loaded. One bot in ten also builds the whole place, and it must be equal piece by piece. At the end the server reads its places back from the database and compares them.

### Limits

- **After a restart nobody collapses old tunnels.** They stay as they were, but the test's players only pick tunnels dug since. The place itself is complete.
- **A place belongs to one region.** The test has a settlement on each side of a border, but none across it. The spec doesn't say what happens to a building that stands on a border.
- **Making a place to send or save takes 3 to 7 ms of an update** in a town of 20,000 pieces, and up to 13 ms when nine servers share two cores. Players who arrive between two changes share one. If many arrive in a busy battle one by one, it should move to another thread.
- **In the nine-region runs players cross about 40% less often** than on the open field, probably because walls that players raise near the border stand in their way.

## How it works

- **The region is repeatable.** The seed and each update's inputs decide everything. A run in real time never repeats exactly, because packets arrive differently, but its action log can be played again and must end with the same world.
- **Three checks end every run:** the replay gives the same fingerprint, every health, Will, XP, level, stage, fall and kill total matches a recount from the log, and every action got exactly one result.
- **Players send packets 20 times a second.** Anything that must arrive is repeated until the other side confirms it. Delay is 40 ms each way, give or take 10, and 1% of packets are lost each way.
- **Skills:** 1,000, mostly copies of today's 21, as in the stats test.

## Saving, crash recovery and border crossings

**Saving stays within the plan's limits on both loads, and nothing a player was shown was ever lost.** These are from before the [score](#score). Five minutes each, 400000 as the memory setting unless it says .NET's own, 5 ms added to every save. Median run, worst run in brackets. The plan's limits are in the column heads.

| Dusk war, 400 players | Seeds | 99% of updates within (25 ms) | Slowest update (100 ms) | 99% of results sent within (100 ms) | 99% of permanent gains shown within (100 ms) |
|---|---|---|---|---|---|
| Load that counts | 3 | 5.4 ms (5.5) | 12.8 ms (13.6) | 53 ms | 60 ms (62) |
| Load that counts, .NET's own | 3 | 5.2 ms (5.3) | 62.8 ms (63.5) | 53 ms | 60 ms |
| Stress load | 2 | 8.5 ms (8.8) | 14.2 ms (17.0) | 61 ms | 65 ms |
| Stress load, .NET's own | 2 | 7.7 ms (8.2) | 58.9 ms (61.6) | 60 ms | 64 ms (65) |
| Load that counts, with `--ground settlements` | 1 | 6.6 ms | 12.0 ms | 52 ms | 61 ms |
| The same, .NET's own | 1 | 6.2 ms | 69.3 ms | 53 ms | 61 ms |
| **All three parts on:** the same with `--nearby changes` | 1 | 11.0 ms | 34.6 ms | 57 ms | 63 ms |

- **Saving is cheap for the update:** 0.2 ms on the load that counts, 2 ms on the stress load. A save takes about 10 ms, 5 of them added. The database uses 0.02 of a core and writes about 90 kB a second.
- **Keep the smaller memory setting.** With .NET's own, every run again had one clean-up of about 60 ms.
- **Eight crashes in a full battle, of four kinds:** all 145 players were back within 1.4 s (limit 60 s). At most 5.2 s of play was undone, or 9.1 s when the database went down 7 seconds before the server (limit 10 s).
- **Nine servers and 400 players who keep crossing borders:** 11,579 crossings in five runs. 99% took up to 64 ms and the slowest 80 ms (limit 250 ms). Nothing was lost or doubled.
- **All three parts together** had one update over 25 ms in five minutes, the 34.6 ms one: 16 ms of it was handing packets to the network and 6 ms a memory clean-up. That is one seed, so scoring needs more.
- **With `--nearby changes`** one run of the nine servers (2,345 crossings, slowest 73 ms) and one crash of each kind were also correct, and every picture was right.

Reports: [load that counts](../reports/saving.md), [smaller crowds](../reports/saving-small.md), [stress load](../reports/saving-stress.md), [with settlements](../reports/saving-settlements.md), [all three parts](../reports/saving-all-parts.md), [crashes](../reports/saving-crash.md), [borders](../reports/saving-world.md), and with nearby updates [crashes](../reports/saving-crash-nearby.md) and [borders](../reports/saving-world-nearby.md). The first two and the crash, border, stress and settlement reports are from before nearby updates were joined, and the first two also from before world changes were.

### How saving works

- **A player is saved whole**, as one row in PostgreSQL: life, Will, place and the number of their last action. That happens at once with every permanent gain, and for everyone at least every five seconds.
- **The update never waits for the disk.** It turns players into bytes, and another thread writes them. Whatever piles up during one save goes into the next.
- **A gain is shown the moment it is saved,** not at the next update, which would add up to 50 ms.
- **While the database is down** gains stay hidden and nobody finishes a crossing. After four seconds the world stands still, because a crash would undo too much. Everything goes on where it was once the database is back.
- **A crossing is one change in the database:** it saves the player and makes the other region their owner. So a player always belongs to exactly one region, also when a server stops halfway. The old server then sends the messages the player doesn't have yet.
- **A server that starts again** loads its region's players and goes on. An older server of the same region that is still running can't save any more, and stops.

### Two loads of permanent gains

| `--gains` | What it is |
|---|---|
| `simulator10` | **The load that counts.** 10 times the simulator's own rate, which is 2.07 levels, 0.27 skills, 0.09 evolutions and 0.02 deaths per player and hour (20 seeds of 1,000 bots, run 19 rules). Copied skills are still checked but can't be earned. Players also keep what they earn by fighting, so the real load is a little higher |
| `earned` | The stress load. Copied skills are earned as in step 2 |

`--start near-evolution` starts everyone just short of their first evolution, so that some evolve during the run. Nobody did in step 2. Many never do here, because fighting alone doesn't meet the conditions of any of their race's branches.

### What a crash can undo

Never a level, skill, evolution or death that a player was shown. Normally up to five seconds of everything else, and at most about nine when the database is slow or down: health, motes, Will, place, and also **XP, affinity, mastery and deed counters towards the next gain**. Each player goes back as a whole to one moment. A border crossing undoes nothing.

**This is a choice for the test, not a game rule.** The review thread allowed it on 2026-12-27, within the plan's 10 seconds. In the real game players would see an XP bar go back a little, so a rule for the spec is Dyllan's decision.

### Limits of these tests

- **The disk is made slower on purpose.** This cloud machine confirms a write in about 0.05 ms, which no real disk does, so 5 ms is added to every save (`--disk-ms`). A rented server needs its own measurement.
- **Killing a program isn't a power cut.** PostgreSQL is told to wait for the disk, but these tests can't show that the disk keeps its word.
- **There are no items or coins** in the test.
- **Soldiers and creatures start fresh after a crash.**
- **Everything shares one machine,** so there is no network between the servers and the database.
- **Bots say hello to all nine servers at the start,** and once a second after that, to notice one that has started again. A real client would only do that near a border.
- **In the first seconds after nine servers start on two cores,** updates come late and crossings can take up to a second. Runs are timed after the warm-up.

## Plug in the next parts

Each part has its own folder with one interface, a stand-in and a list of names. Add your class there, add its name to the list in the same file, and choose it with an option that `run-test.py` passes on. The three parts need no edits to each other's files.

| Part | Interface | Option | Stand-in |
|---|---|---|---|
| Nearby updates: built, see below | [`INearby`](region/Nearby/INearby.cs) | `--nearby changes` | `none`: players hear only about themselves |
| Saving, crash recovery and border crossings: built, see [above](#saving-crash-recovery-and-border-crossings) | [`IKeeper`](region/Saving/IKeeper.cs) | `--saving postgres` | `none`: nothing is saved, and gains show at once |
| World changes and squad pathfinding | [`IGround`](region/Ground/IGround.cs) | `--ground settlements` ([below](#world-changes-and-squad-pathfinding)) | `field`: fixed trees and rocks. Squads walk straight |

- **Players can be absent.** `Region.Players` has a place for everyone in the world, so check `Present`. The `Grid` only finds people who are there.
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
- **An early hint of the limit** (the [score](#score) has the result): 800 players may be too many. One 15-second trial with 800 took 31 ms, over the 25 ms limit. That is a hint, not a result: it was short, and the bots were late too.

**How it works**

- **What a player hears:** every fighter within 150 m (place, health, Will or morale, level and stage) and every hit on them. The spec gives no range. 150 m is an assumption for the test: the spec's battle zone is about 300 m across, so a player in its middle sees all of it.
- **Only changes are sent.** Each update is written as changes to the last picture the player has confirmed. A lost packet needs no repeat, because the next update still starts from a picture the player has. After 3.2 s without a confirmation, everything is sent again.
- **Hits are sent once.** They are only for show, so a lost one stays lost. A player's own results still always arrive.
- **Every picture is checked.** The server sends a check number with each one, and the bot compares it with its own picture. One difference makes the run not correct. The tests also compare pictures with a slow, simple search of the whole region.

Left out: the way fighters face, animations, names, gear and hiding. Changes to the ground come from the world-changes part. Players can arrive and leave at a border.

## Limits

- With `settlements`: hits go through walls, players and creatures walk straight into them, and nobody is hidden or slowed by a tunnel or crater.
- With `settlements`: a whole town that falls in one update isn't tried.
- Blocks, dodges, resistances, spirit bands and most skills are left out. Players use two attacks: one that hits one target and one that hits five.
- Whoever falls is up again at once, so the crowd keeps its size. Players fall about once a second in a battle, so only every 50th fall counts as a death to save.
- Squads lose morale but never run.
- Copied skills are earned much faster than real ones would be, so there are more permanent gains to save than in the real game. Most come in the first minutes.
- The bots and the server share one machine, so no real network card or internet is involved.
