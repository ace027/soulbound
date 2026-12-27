# Region server and bots

Steps 2 and 3 of the [server load test plan](https://claude.ai/artifact/YVpVZaqxVV3KzcZ7xehiS8): a region server that runs in real time, bots that play on it over the network, saving in PostgreSQL, border crossings between nine servers, and a report of where the time goes. **Every crowd size, rate, speed and range here is an assumption for the test, not a game rule.**

```
python3 server/run-test.py --crowds normal,battle,dusk --seeds 1-5 --out reports/region-server
```

It needs Linux, Python 3, the .NET 10 SDK and four processor cores: two for the server and two for the bots. A full run takes about 6.5 minutes, so five seeds of three crowds take about 100. For a quick look, add `--seeds 1 --warmup 5 --seconds 15`. To look for the limit, use `--crowds dusk --players 500`.

[Saving and crossings](#saving-crash-recovery-and-border-crossings) have three commands of their own, and also need PostgreSQL (`apt-get install postgresql`):

```
python3 server/run-test.py --saving postgres --gains simulator10 --crowds dusk --seeds 1-3 --gen0size default,400000 --out reports/saving
python3 server/run-save-test.py crash --seeds 1-6 --out reports/saving-crash
python3 server/run-save-test.py world --seeds 1-5 --out reports/saving-world
```

| Folder | What is in it |
|---|---|
| `region` | The region: movement, collision, combat, creatures, squads and the action log. No network and no clock |
| `region-server` | The server program: the socket, the 20 updates a second, resending, measuring and checking |
| `bots` | The bots, and the delay and packet loss between them and the server |
| `common` | Small helpers shared with `stats-test` |
| `stats-test` | Step 1: [stat changes alone](stats-test/README.md) |

## Results

**This is not a pass yet.** The numbers in this section are from step 2, when nearby updates, saving and world changes were still stand-ins. Results with saving are [below](#saving-crash-recovery-and-border-crossings), and so are those [with world changes](#world-changes-and-squad-pathfinding).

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

## Saving, crash recovery and border crossings

@@RESULTS@@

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
- **World changes are not saved yet,** although the plan says a building is never lost once a player has seen it. That is a later step, after all three parts are joined. `Keep` is called once an update, so it can take `IGround.Changed` along with the gains in one save, and the messages can wait for the save as gains do. Players who arrive in a place also need to be sent how it looks now.
- **The nine-region test runs on the open field,** without settlements. There are no items or coins in the test.
- **Soldiers and creatures start fresh after a crash.**
- **Everything shares one machine,** so there is no network between the servers and the database.
- **Bots say hello to all nine servers at the start.** A real client would do that when it comes near a border.
- **In the first seconds after nine servers start on two cores,** updates come late and crossings can take up to a second. Runs are timed after the warm-up.

## Plug in the next parts

Each part has its own folder with one interface, a stand-in and a list of names. Add your class there, add its name to the list in the same file, and choose it with an option that `run-test.py` passes on. The three parts need no edits to each other's files.

| Part | Interface | Option | Stand-in |
|---|---|---|---|
| Nearby updates | [`INearby`](region/Nearby/INearby.cs) | `--nearby` | Players hear only about themselves |
| Saving, crash recovery and border crossings (done: `postgres`) | [`IKeeper`](region/Saving/IKeeper.cs) | `--saving` | Nothing is saved, and gains show at once |
| World changes and squad pathfinding | [`IGround`](region/Ground/IGround.cs) | `--ground settlements` ([below](#world-changes-and-squad-pathfinding)) | `field`: fixed trees and rocks. Squads walk straight |

- **Nearby updates** write into the room left in each player's packet and can ask for more packets. They are told which update each player has seen, so they can send only what changed. The bots skip these bytes, so the part must also teach them to read and check them.
- **Players can be absent.** `Region.Players` has a place for everyone in the world, so check `Present`. The `Grid` only finds people who are there. Someone who arrives needs to hear everything around them, because they have seen none of it.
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

## Limits

- With `settlements`: hits go through walls, players and creatures walk straight into them, and nobody is hidden or slowed by a tunnel or crater.
- With `settlements`: changes are shown at once, not after they are saved. Someone who arrives in a changed place isn't sent it as it is now.
- With `settlements`: a whole town that falls in one update isn't tried.
- Blocks, dodges, resistances, spirit bands and most skills are left out. Players use two attacks: one that hits one target and one that hits five.
- Whoever falls is up again at once, so the crowd keeps its size. Players fall about once a second in a battle, so only every 50th fall counts as a death to save.
- Squads lose morale but never run.
- Copied skills are earned much faster than real ones would be, so there are more permanent gains to save than in the real game. Most come in the first minutes.
- The bots and the server share one machine, so no real network card or internet is involved.
