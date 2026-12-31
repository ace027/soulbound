# Playing together in the Sunfields

Up to eight players share one region with the rules of the played game, on a server that decides everything that counts. It began as a test with two. The game played alone doesn't use any of this.

```
dotnet run -c Release --project server/played-bots -- trials --seeds 1-20 --times 5 --out reports/two-players
dotnet run -c Release --project server/played-bots -- gifts --seeds 1-20 --hunts 12 --out gifts
dotnet run -c Release --project server/played-bots -- voices --seeds 1-20 --times 15 --players 4   # Commander's Voice in a group
dotnet run -c Release --project server/played-server -- --port 7777 --seconds 305 --out reports/two-players-server
dotnet run -c Release --project server/played-bots -- play --server 127.0.0.1:7777 --seconds 300 --players 2
```

To play it, start the server and then two games. Each is a window of its own:

```
godot --path client/game -- --join=127.0.0.1:7777 --name=Ada --race=human
godot --path client/game -- --join=127.0.0.1:7777 --name=Brom --race=elf
```

The first plays thousands of fights over a made-up network in about half a minute, and the same seeds always give the same report. The second lets one player hunt with each birthright, as it is from birth and awake; `--blows 3` makes the creatures strike three times as hard. The next two belong together: the server in real time, and two test players on it. Results: [two-players.md](../../reports/two-players.md) and [two-players-server.md](../../reports/two-players-server.md).

**It listens on 127.0.0.1 only.** Nobody outside this machine can join. Letting anyone else in needs Dyllan's yes. With `--gate 7700` players sign in first and everything is encrypted, see [accounts](../accounts/README.md). With `--join` nothing is saved: every soul is made up on joining and gone when the server stops. With accounts a soul's life is kept, see [below](#keeping-a-life).

| Folder | What is in it |
|---|---|
| `played` | The region, the messages, and a player's end of the line. It uses `Soulbound.Rules`, `Soulbound.World` for what creatures do, and `Soulbound.Accounts` for encryption |
| `played-server` | The server program |
| `played-bots` | Test players, the made-up network, the trials, and `spots`, which counts blows on weak spots |

## Who decides what

- **The player's own game** moves their body and starts swings, guards, dodges and skills at once. `Link` keeps a copy of the player's fight that only says whether something may start.
- **The server** decides damage, health, Will, who is hit, who is paid, and whether a step was possible. It has one `LiveCombat` for each player, around the same creatures. `LiveShared.cs` is the one addition to the rules for that.
- **Whose moment counts:** every press carries the time on the player's own screen. The server settles each player's side of things in the order of that time. So a blow that lands waits up to 0.2 s for the player's messages, and a guard raised in time counts even if its message was still on the way. Damage is never taken back. A press that arrives later than that counts from 0.2 s before it arrived, and a message can't change what an earlier one already covered.
- **Steps** are refused when they are faster than the body can go, lead through something solid, or hang in the air longer than a jump lasts. The player is put back to where the server last had them. A strike, a leap and a birthright may carry the body as far as they say, once.
- **A heavy attack** is three presses: drawn back, let go, or lowered. The region counts the charge itself. The game only says whether it was full there, which settles up to 0.05 seconds between the two clocks. Everybody sees who charges, and whether it is full (`Doing.Charge`, step 1).
- **A swing says which one of the chain it is,** and whether it answers a block. The server checks that it was allowed, with a tenth of a second of leeway for a chain that ran out.
- **Spells and arrows:** the player's game says when one leaves the hand, which way and toward whom. The server knows when it is ready, takes the motes, flies it (`Soulbound.World/Flight.cs`, the same sums as in the game) past creatures as that player saw them, and decides what it does. In the game it is only a picture.
- **Birthrights that move the body:** the player's game knows the ground and says where the body went. The server checks how far that may be, that the anchor was there, or that the player really came through that place at that time.
- **Awakened birthrights** grow, awaken and are told here, not in the player's game. `Legs.cs` follows a glide, a run along a wall and the crawl of a fallen body, and gives each a little room for what the messages leave out. The bound beast of Beast Friend waits until companions come to the shared world.
- **The ground:** the server builds the same land as the game from the same numbers (`Soulbound.World/Terrain.cs`) and knows every wall, tree, box and floor. It works out by itself how far somebody fell and what that costs, how deep they swim, and when their breath ends.
- **Lightning, falling rock, heat and cold** come by the server's dice, for one player at a time. Only that player's game shows them. Friends side by side should see the same lightning one day.
- **Battle Cry** shakes the creature, so it strikes everybody more softly. Every player near enough gains what the one who cried gains. Two cries never add up.
- **Creatures** go for whoever they noticed first. After each of their blows they turn to whoever hurt them most in the last 10 seconds. They leave whoever fell, hid or got away, and never go for somebody who did nothing to them and whom they didn't notice.
- **What a creature suffers from** is the same for everybody. Whoever strikes a sleeping one wakes it for all, and it bleeds once and not once for each player. What burns or bleeds is the doing of whoever did it, by the rule that the stronger one stays. If that player falls or leaves the fight, it stops hurting, but a sleep or a slow lasts its time.

## Who is paid

Whoever did at least 20% of all damage to a creature gets its whole experience and the kill. If nobody did that much, whoever did most does. Coin is split evenly, an odd coin and each thing go to one of them by luck. Someone who has fallen but can still be brought back is paid too.

- Damage beyond the creature's last health isn't counted, and nothing is owed for wounds from before it went home and was whole again.
- Who fell or got away before the end is paid when the creature dies: the kill, experience, coin and things, but no fight won and no "defeat" deed.
- Every kill is written down, and the trials work out a second time from who hurt what how it should have been paid.

## Who hears of what

`Eyes.cs` decides what each player's game is told of. Nobody hears of everything, so a region can hold more players without a longer message for each.

- **Players and creatures** are told of within 108 m, and until they are 10 m farther away. That is a little more than a creature can notice somebody from.
- **At most 20 creatures** at once: first those after this player, then those in their fight, then the nearest. Whatever a game doesn't hear of rests at home on its screen.
- **Names and races** come once, when somebody comes into sight.
- **What doesn't fit** into the message of an update goes into a message of its own.
- **`--players 4`** sets how many a region takes. Eight is the most so far. Whoever comes then waits outside until somebody has left.

Eight test players for 75 s among 14 creatures: 99% of updates took less than 1.2 ms, and each player was sent about 10 kB a second (the limits are 25 ms and 60 kB). In the first runs one update took 105 to 119 ms, over the limit of 100. It was .NET clearing its memory for the first time, with everything in it that was loaded at the start. The server now does that before anybody joins, and in two runs since the slowest update took 2.5 ms.

## Two clocks

A life has two clocks. **Its body's time** only goes on while somebody plays it: lessons, skills that go dormant, hunger, how long it has lived. **The world's time** goes on anyway: `LifeState.WorldMinutes` is the body's time plus `AwayMinutes`, and the server sets that when somebody joins. What people remember, how long a wrong is held against somebody, who has taken a dead person's place, and what may happen once a day follow the world. In the game played alone both are the same.

## Losing the connection

After a second of silence the body is nobody's. It stays and can be hit until its fight is over, for a minute at most, and for ten seconds without a fight. In the town and at the shrine it leaves at once. Then it is gone until its player returns. Whoever comes back gets the same body, hurt as it was. A fallen body keeps its real hour. A game that crashed knows nothing, so it hears its whole life again.

Someone who has fallen can be helped up by the other one: stand within 2 m for a second. It takes a Revival potion, and everybody begins with one here.

## Keeping a life

With accounts (`--gate` or `--database`) a soul keeps its life here. `Keeping.cs` has the parts, `Host.cs` uses them, and [`Souls.cs`](../accounts/Souls.cs) says what a place that keeps souls must do.

- **The first birth** happens in the game's own screen, but the server throws the dice. What it dealt is written down before the player sees it, so nobody gets a second draw by leaving.
- **What is kept:** the soul, the life, and how the body stands: its place, wounds, Will, waits, what it suffers from, how long it has lain fallen. With the life, in the same writing, go the piles it laid down and the plants it has picked, so a stop in between never loses or doubles a thing. Its traps go back into the bag. The creatures of the fight aren't kept.
- **When it is written:** for everybody every 5 seconds, when somebody leaves, and at once after a gain such as a level, a skill, a title or a rare thing. The player is told of such a gain only when it is safe. So after a crash up to 5 seconds are lost, or 10 if the database was away before it, but never something that was celebrated.
- **Only the newest hold may write.** Taking a soul gives it a number that only goes up. If the same soul enters somewhere else, the older place can't write any more and lets the body go.
- **If the database is away,** it is tried again ten times a second. When the oldest change has waited for more than 5 seconds, the region stands still and says so on every screen. It goes on by itself.
- **If the region starts again,** the games find it and ask for their bodies again. Everybody stands where they stood at the last writing.
- **A soul that can't be read,** or that a newer version wrote, is left as it is. Nobody can enter with it, and the game says why.

Try it with the real programs. The script starts a database, the gate, the region and two games, kills the region and later the database, and compares what each player had seen with what is there afterwards. It takes about a minute:

```
python3 server/played-server/run-life-test.py --godot $GODOT
```

What isn't right yet:

- Others may see a new level over somebody's head a moment before it is safe.
- Each soul is written by itself. The load test (part 8) will show whether many have to be written together.
- Whoever leaves and comes back finds the time a creature didn't see them counted anew, as with any other creature.

## Things and work

`Grounds.cs` knows what lies and grows where and who may trade and work there. What comes of it, `LiveCombat` decides, as in the game played alone.

- **Senses for the way** (`Ways.cs`): the region keeps the tracks, counts who followed one, tells the weather and uncovers hidden things for whoever has the sense. Looking for food is `Press.Gather` with `Grounds.Food`, and reading a thing is a `Chore`, answered with yes or no only.
- **Skills for people:** a shout reaches whoever would attack, and lifts no other player. `Press.Spare` for a creature that doesn't kneel begins to talk to it. If it listens, all of the victory belongs to whoever spoke (`PlayedRegion.TalkedDown`), and everybody near sees it give up. If not, only the speaker is told, with `EventKind.Stopped`. The region sees who comes near somebody with Dread Aura.
- **Every wish is a press:** wear, take off, drop, take apart, buy, sell and repair (`Press.Chore`, with a `Chore` in it), gather, pick up, work, and stopping. The server looks at the place, the coin, the weight and the hands, and answers each one by its number. The page changes nothing by itself. It waits for that answer and the life that comes after it.
- **A chore names the thing it is about** and where it lies in the bag, because the page may be older than the bag. If something else lies there by now, nothing happens.
- **Plants and veins** are each player's own, so nobody can empty a place for others. What is Rare or better is there once. If two reach for it, the first one has it and the other one's hands stop.
- **Piles** are seen and taken only by whoever laid them down, or found them too heavy. They lie for one day of the world. One player can have 24 of them, each with up to 40 kinds of things. What comes after that goes onto the nearest one, and nothing is lost.
- **Work at a station** goes on while its player stands there. Walking off, a fight or leaving the world ends it, and what was begun stays begun.
- **No page stops the world.** A page closes when something comes for its player.
- **Time goes on for who is away:** piles run out and plants grow back in real time.

`ThingsTests.cs` has a cheat for every one of these presses, and `KeepingTests.cs` kills the server between laying down and taking up. With the real programs, in about two minutes:

```
python3 server/played-server/run-errands-test.py --godot $GODOT
```

What isn't right yet:

- There are no townspeople here, so the stall outside the gate is always minded, and no price depends on what a player did to somebody.

## Evolving, falling, the Drift and the next birth

What changes a whole life is asked for with a press, and the server answers. `Fighter.cs` has everything that needs a body, and `Drifting.cs` is a soul without one.

- **Evolving** is allowed in peace, on one's own feet and with nothing after the player. The game asks first and starts the change on the screen when the server's life has the new form. The world goes on meanwhile. Nothing can touch the body for the few seconds it takes, unless its player does something.
- **A skill that would leave the bar** waits for `Press.Grow` with its id. The server takes it in peace, as with evolving, if the skill is ready. The player is told after the fight that it is.
- **The Chronicle** can be asked about one skill by whoever holds an awakened Long Memory: `Press.Ask` with its id, in peace. The server keeps what was asked, and refuses a second question.
- **What one player's birthright does for others** is in `Others.cs`. `Press.Order` calls an order, and everybody within the reach of a battle cry hears it (`EventKind.Order`). `Press.Doors` opens two doors after the server has checked how far they are apart and that both are in sight, and everybody is told where they stand. `Press.Door` goes through one: the server checks that it is open, that the body stands in it, and where it comes out. A creature takes a door only toward whoever it is after. The errands `doors` and `orders` in `run-errands-test.py` try both with two games.
- **Whoever has fallen** has an hour of real time in which others can raise them, also while their game is closed. They can call for help every 8 seconds, and everybody in the region is told where. They can let go. When the hour is up or they let go, the life is over.
- **In the Drift** a soul has no body, and nothing in the world waits for it. It chooses what to carry, and each choice is a press. The server knows what the soul can afford.
- **The dice of the Drift are thrown once.** What they gave (the race, the birthrights to choose from, the next life) is written down before the player sees it. Closing the game, losing the line and a server that is killed all lead back to the same draw. A soul that may choose its body is shown the bodies first (`Drawn.Bodies`), and `Press.Reborn` with one of them draws the rest.
- **The soul goes with the life.** `Life.Soul` is saved and told with it, and the game hears of the soul again whenever it changed.
- **Every life counts once.** Until the next life begins, the database keeps the life as it ended, with the draw beside it. The step into the next life is one writing.
- **Before the draw,** what was chosen is known only to the game. If the server starts again, the game presses it again.

`DriftTests.cs` stops the server by force 60 times over whole lives and has a cheat for every press. With the real programs, 20 kills over many lives, in about four minutes:

```
python3 server/played-server/run-rebirth-test.py --godot $GODOT
```

What isn't right yet:

- Another player's body doesn't show the change itself, only that they have a new stage afterwards.
- Nobody is told of somebody's death beyond the call for help. The Chronicle for everybody comes with several worlds.

## The time of the world

The world goes on whether anybody is there or not, and even while no server runs it. `Worlds.cs` says what is kept.

- **Its age** is real time since it was made. The hour, the moon and the weather follow from that. The server tells it to each game in its welcome, so every screen shows the same sky.
- **Creatures** that were beaten stay away for 10 real minutes, Elites for 20 and Champions for 40 (`data/areas.json`). With more than four players there, the time is divided by how many times more they are, but it is never less than 3, 6 and 12 minutes. Which creatures are away, and the raiders' snares that are gone, are written every 5 seconds. All others are at home and well when a server starts.
- **What only one can pick** is written in the same step as the soul that picked it. So it is never there twice and never lost, whatever moment the server is killed at.
- **One world, one server.** Whoever takes a world is the only one who can write it. A server that was there before finds that out within 5 seconds and stops.
- **Whoever presses nothing for an hour** is signed out, and their game says why. Walking, writing and turning pages all count.

The open test without accounts keeps no world. It begins anew each time, and its creatures are back after seconds. `--quick 1` gives that to a server with accounts too, and `--idle 30` signs people out after 30 seconds, both to try things.

`WorldTimeTests.cs` kills the server at 40 moments around a rare find. With the real programs, in about a minute:

```
python3 server/played-server/run-world-test.py --godot $GODOT
```

What isn't right yet:

- Creatures come back one by one and even in sight. Whole groups that return unseen come with the large world, in part 7.

## Talking to people

The named people are the same for everybody, and each player has an acquaintance of their own with them. `Townsfolk.cs` says who can be spoken to, and `LiveTalk.cs` in the rules what a word does. The game played alone uses the same.

- **Every word is a press** (`Press.Say`, with a `Say` in it): small talk, a request, a gift, a lesson, news, making amends. The server answers each one, and the life comes before the answer, so the page never shows something that isn't written down.
- **Where somebody stands** follows from the hour of the world (`Rounds` in `Soulbound.World`, for the server and the game). The map file holds the three places of each person's day and the ways between them. A player speaks to them from 2 m away, and a talk may go on 2 m farther off.
- **Nobody is held up.** The person goes on with their day while somebody talks to them. Several players can talk to one person at once, and none of them hears the others.
- **The skill bar, sleeping skills and new spells** are presses as well (`Arrange`, `Sleep`, `Weave`). The pages stay open meanwhile and show the life as the server tells it again.

The errand `talk` in `run-errands-test.py` lets two games talk to the same person at once, give a gift, move skills on the bar and take up a spell.

What isn't right yet:

- Fines are asked for by guards, and those come with attacks and patrols.

## Companions and mounts

`Companions.cs` holds the beasts that follow somebody. What one of them does is decided by `Heel` in `Soulbound.World`, for the server and the game played alone.

- **Feeding a wild beast** is a press. Whoever feeds it first has it to themselves until they are done. The food is gone when it begins to eat, and the wait ends when the player walks off, strikes or is attacked.
- **A tamed beast is gone for everybody,** and another one comes after the usual time. Wild beasts have names that no two of a world ever share, because players remember their friends by them. If the server stops between the two writings, the life counts: a beast that follows somebody is taken out of the world when they enter.
- **What a companion bites** counts as its tamer's. It goes only for what is in its tamer's fight, and never crosses deep water.
- **Creatures** pick a player by the usual rule, and then go for that player or for their companion, whichever is nearer. A blow reaches every companion that stands in its mark.
- **Looking after them** (`Press.Tend`) works for one's own only: feed, bandage, revive from 6 m away, let go, saddle, call. The page waits for the life that follows.
- **Riding** is as fast as `spec.taming` says, and the server checks steps against that. Almost every other press gets off first.
- **What others see:** one companion of each player, or the beast that carries them.

`CompanionTests.cs` kills the server 24 times right after somebody tamed a beast. The errand `beasts` in `run-errands-test.py` tames, rides and lets go of a boar in one game while another one watches.

What isn't right yet:

- Riders stand on their mount, because there is no riding pose yet.
- Two players' companions walk through each other's tamers.

## Quests

`Quests.cs` holds the groups of foes and the walking people that quests need, and the board. What a step does to a life is in the rules (`LiveQuestAsk.cs`), for the server and the game played alone. A quest belongs to one life. Only what stands in the world is shared.

- **Every step is a press** (`Press.Quest`, with a `QuestAsk` in it). The life comes before the answer, as it does with talking.
- **One group of foes is there for all who hold the quest.** Somebody who did 20% of the damage has beaten them. They stand there again for a holder who still needs them once no player is within 108 m.
- **Talking to them, paying them or scaring them off** does the step for every holder within 25 m, in the same way. The price is paid by whoever did it. A way that failed counts only for whoever tried it.
- **Mercy** counts for whoever let the last one go. For the other holders who fought it, it counts as beaten.
- **A person who walks along** follows whoever set out first. On arrival it counts for every holder within 25 m. The person goes home when that player has been gone for 5 minutes.
- **The board** shows the same draw to everybody, and leaves out what a life has already done.
- **The ending, and the things a quest asks for,** are each player's own.

`QuestTests.cs` tests each of these. The errands `board`, `band` and `road` in `run-errands-test.py` take a job and give it up, let two games pay raiders off together, and let two games walk somebody home. Each pair ends its quest in two ways.

What isn't right yet:


## Raids on the town

`Raids.cs` holds the one raid that everybody shares. The hour, the bell and the blows between raiders and guards are the rules of the game played alone (`Soulbound.Rules/Raids.cs`).

- **How many come** is settled when the bell rings: the number for one player, and 3 more for each further player in the town or near its north gate, at most 30. An elite leader comes along if one of them is at stage 3.
- **The guards win without help.** They stand at their four posts. While no player who can stand is within 85 m of them, nothing is played out, and after 45 s it is over.
- **Whoever did 20% of the health of one raider has defended the town.** Blows, stopped blows and dressed wounds count. It is kept by name, so somebody who leaves and comes back goes on with it, and somebody who isn't there at the end is thanked when they return. A life knows the last raid it was told of, so nobody is thanked twice.
- **The deeds that forms ask for** count for each defender as they do alone. The gate was held alone by a player who never went farther from it than 20 m, with no other player that near since the raiders came, and who did at least 80% of what the Champion suffered.
- **A raider that a guard brings down** is paid to those players who did 20% of all the damage to it, with that of the guards counted. If nobody did, nobody is paid.
- **Dressing a wound** is a press (`QuestAct.Dress`) and takes a bandage.
- **The raid quest** hangs on the board until today's raid is over. For whoever still holds it then and didn't defend the town, it can't be done any more.
- **A server that stops in the middle** goes on with the same raiders, guards and shares.

Those who come for a while have no place on the map. They get a number after all who live here (`PlayedRegion.Comes`), and the numbers are used again. Each game is told who has such a number before it hears anything else of them (`EventKind.Comes`).

`RaidTests.cs` tests each of these. In the errand `raid`, one game fights beside the guards and another dresses their wounds.

What isn't right yet: a packet tells of at most 20 creatures, so of 30 raiders the most distant ones aren't seen until some have fallen.

## Bounties, attacks on people and theft

What such a deed does to a life is in the rules (`Patrols.cs`, `Attacks.cs`, `Theft.cs`), for the server and the game played alone. The server says who stands where, who sees it, and whom else it concerns.

- **Soldiers for a bounty** (`Patrols.cs`) come for one player. A friend's first blow at them does nothing but bring a warning to their screen. The second one counts: the same loss of standing, and no pay. `Justice.cs` holds the warnings. Healing whoever they fight is no crime, and neither is standing in for them with Guardian's Vow: nobody comes after the one who took the blow.
- **Attacks on people** (`Assaults.cs`): a body stands in for the person, so everybody sees the fight. It concerns only whoever struck them, and the same warning keeps others from striking by accident. Whoever can't fight runs to the nearest guard, around the houses (`Paths.cs`). Afterwards they walk back to their day.
- **The guards** come for each player who is wanted. One guard goes for the nearest of them.
- **A fine** is asked by a guard, and the player has 30 seconds to answer. Nobody strikes them meanwhile. No answer means outside the gate for a day, and walking more than 8 m off means going on.
- **The dead are dead for everybody.** The world keeps who died and who takes their place. A life that comes later hears of it. Everybody who struck the person in that fight has killed them, and so has everybody who struck a soldier, also as far as an oath not to kill goes. Their last words can be heard by each player.
- **Theft** (`Thefts.cs`): each player can empty every basket, box and pocket for themselves, so nobody is too late. What a creature carries is there once, and it gives no coin afterwards. The server says who of the town sees a hand, by where they stand and which way they look. People look up at the nearest player who comes close, so a friend in front of them helps a thief behind them.
- **Nothing Rare lies in any of these places.** If that changes, it has to be there once for everybody, as with plants. A test says so.

`PatrolTests.cs`, `AssaultTests.cs` and `TheftTests.cs` test each of these. In `run-errands-test.py`, two games stand up to soldiers together (`hunt`), one strikes the smith while the other watches (`strike`), and two rob the same stall and somebody's pocket (`steal`). The server's `--hunted NAME` puts a bounty on somebody, and `--frail 0.35` leaves people who are attacked that share of their health.

## The dungeon

There is one dungeon, and everybody shares it. Its walls, lamps and creatures are in `Soulbound.World/Ruin.cs`, for the server and the game played alone. `Depths.cs` decides what happens in it. For the server it lies far to the west on the map (`Map.Ruin`), because a place on the ground has only one height there. The games of players who join lay it there too (`Dungeon.BeApart`).

- **The door** is a press (`Press.Delve`). In it goes only for somebody nobody fights. The way out is always open.
- **The rooms** fill again once per day of the world, all with what lived there before, and never around somebody.
- **The chest** is for each player their own, once per day of the world. Whoever comes later that day finds their own things in it.
- **The core** can be shattered once, when the guardian has fallen. Its crystals go by luck, one after another, to those who did 20% to the guardian and are still down there, or to whoever breaks it if there is nobody like that. Then it is dark for everybody, and neither rooms nor the chest fill again, until it has grown back after 7 real days. In the game played alone it stays dark for the rest of the turning.
- **Companions** follow the rule of the game played alone: one comes along, the other waits at the door. A person who walks along for a quest waits outside too, and no bounty patrol sets out for somebody below.
- **A server that stops** keeps who lies there, what was refilled when, and whether the core is dark.

`DepthsTests.cs` tests each of these. In the errand `delve`, two games go through every room, open the chest, wake the mimic, break the core and come out again.

## A whole world

With `--world SEED` a server keeps the whole world of that seed and not only the ground around Dawnwick. The welcome tells the seed to every game that joins, and that game draws the same world. The hand-made ground lies in the middle of it as it is. `SeedLand` in `Soulbound.World` knows the ground, `Map.In` puts it around the map.

- **Walls, trees, rocks and bridges** are worked out in squares of 128 m, when somebody comes near.
- **Wild creatures** (`Wilds.cs`) wake in groups when a player comes near, and sleep when nobody is. A beaten group is back once nobody is within 60 m, or after three times its own time, and never within 25 m of a player. Camps have their snares.
- **The land** (`Country.cs`) says for each player how dangerous it is, where it gives shelter, and what they find by coming there.
- **The other towns** (`Township.cs`) have walls, houses, workplaces, lamps, people, guards and a trader before the gate. `towns.solid` holds the shapes of what they are built from, and is written together with the map. A town's guards help only their own, and a raid stops nobody who isn't at Dawnwick.
- **Leylines and boats** (`Passages.cs`) are presses. The server knows which shrine a player stands at and where a boat is. On deck a body is carried, nothing touches it and nothing it asks for is done. Its companions wait, and step ashore with it. If the game or the server stops on the way, the player wakes at the jetty they have paid for.
- **At the other end** the game keeps the picture dark until the ground, the town and its people stand. The server doesn't wait for that.
- **The map** opens over a world that goes on, and closes when something comes for its player.
- **Dungeons, caves and the ways to the Underdeep** (`Hollows.cs`) are there once for everybody, and lie in places of their own beside the land. Those who live in one wake with the first player who comes in. Everybody has the chest for themselves, and there is one core. Broken by anybody, it leaves the dungeon dark for 7 real days, which is saved with the world.
- **What their rooms do** (`Hollows.Rooms`): lines that burst, lava, spores, shallow water and gusts go by the age of the world, so every game shows the same moment. `DenGround` says who stands in what, for the server and the game alike. A game knows by itself how far its player has come with a puzzle. It sends the finished order with `Delving.Riddle`, and the server looks whether it is right. Its chest is for each player their own, once per day.
- **The great ones** (`Lairs.cs`) fight with the same `BossFight` as in the game played alone, with everybody who stands in the lair. The server says ten times a second how the fight stands (`PacketKind.Lair`), and a `SeenFight` shows it. A mark strikes a player at the moment of their own time in which it comes down, so who has left it on their own screen isn't hit. What pulls at a player and the wind work in their own game, and the server allows for it.

`WildsTests.cs`, `TownshipTests.cs`, `JourneyTests.cs`, `HollowsTests.cs` and `LairTests.cs` test each of these. In the errand `ways` a game goes from another town to Dawnwick and back along the leylines, and in `ferry` one crosses the water twice while another watches from the shore. `--at town` and `--at jetty` begin there. `--hike=1 --road=1` with `--join` and `--play` walks the road to the next town. In `den` two games go through a dungeon together, in `mouth` one goes down to the Underdeep and up again, and in `great` and `regent` two fight one of the great ones. `--at den:the_old_ruin` and `--at lair:cloudbreaker` begin there, `--level 45` gives everybody that level, `--tended 1` keeps them well and `--soft 40` makes every blow against a great one count that many times.

Not here yet: what the people of the other towns ask for (quests and small tasks). No server knows their places and foes, so nobody is asked.

Known gap, for the check before outsiders may join: a changed game could stay where a great one pulls or throws it away from.

## Several worlds

Three worlds go on beside each other, each with a program of its own: `--place 1`, `--place 2` and `--place 3`, all with the same `--database`. A world has a number, a seed and an end. `Turnings.cs` in the rules says what it goes through: three days of Dawn, its Age, and six days of Dusk, ninety real days in all. When it has ended, the next one begins in its place with another land. The very first three begin as if a month lay between them, so two of them always take new souls.

- **What the worlds know of each other** is in the database only. `Beside.cs` writes down every two seconds how its own world stands and reads what the others wrote.
- **Being born:** after the birthright and the weapon the player sees the worlds in Dawn and Age, with the days each still lasts, how full it is (300 souls may live in one), its lands, and how well they suit the new body. They choose one or leave it to the Drift. The Drift takes the lands that suit best, then the world with most time left.
- **Nobody goes back** to the world they have just lived in, also not when all others are full. Then the one with the fewest souls takes them in.
- **Going there:** the soul and its new life are written down with the name of the other world. Only then the game hears `PacketKind.Elsewhere`, asks the gate again, and the gate sends it to the right region. A soul that knocks at the wrong one is sent on.
- **The end** is announced an hour, ten minutes and one minute before (`EventKind.Ending`). Then every life there passes on in peace, wherever its body is, and nobody counts as fallen. The Drift stays open there for two minutes, and after that elsewhere.
- **Whoever wasn't there** when their world ended finds the Drift open when they come back, with their life as they left it.
- **Chat** stays within one world. Only whispers reach everybody.

`BesideTests.cs` lets eight players live through more than a year of worlds in a few seconds. With the real programs, in about four minutes:

```
python3 server/played-server/run-worlds-test.py --godot $GODOT
```

`--faster 20000` lets a world end after six and a half minutes. `--into=3` sends the test bot into that world, if it can be had. Without `--place` everything is as before: one world that just goes on.

## The map

`sunfields.json` is what the server knows of the Sunfields: where trees, rocks and walls stand, what grows where, the stations and the stalls, the lamps, the river's deep stretch, where creatures live, and the numbers of the player's body and blows. `sunfields.solid` beside it holds the shapes of everything solid. The game writes it, so that nothing is copied by hand. After a change to the land, to where creatures live or to `Player.cs`:

```
godot --headless --path client/game -- --map=$PWD/server/played/sunfields.json
```

What creatures think and do is one library for the game and for servers, [`Soulbound.World`](../../src/Soulbound.World/README.md). `Beast.cs` gives a mind what a region adds: a body on flat ground, where it stood a moment ago, and blows that wait for what each player was doing. The map doesn't need the creatures' numbers any more, because both read the same `Kinds.cs`.

A part of the game's closing test, `server_map`, writes the map again and fails when the two differ: `python3 client/game/run-save-test.py --only server_map`.

## In the game

With `--join` the game shows what the server says, and only the player's own body answers at once. `Together.cs` runs it, `CreatureSeen.cs` lets creatures stand, strike and die as told, and `Partner.cs` is the other player, with name, race, level and health over their head. Nothing of it runs without `--join`, and the saved soul is never opened.

- `--delay=40` plays as if the server were 40 ms away, give or take 10, with 1% of packets lost.
- `--play=60` lets the game's own bot play and prints what it measured. `--careless`, `--good` and `--seed=2` work as they do alone.
- `--together-shots=FOLDER` with `--at=fight`, `--at=fall` or `--at=40` saves one picture and ends. `--at=page`, `drift`, `gifts`, `tree` and `change` wait for those pages. Both games choose the same moment, so their pictures can be compared.
- `--hike=1` with `--play=50` lets the bot wander over the whole land instead: it runs, jumps, swims, dives and goes over edges. The server's last lines say how often it put a body back and why. For somebody honest that should be never.
- `--throws=1` with `--play=60` lets the bot step into a raiders' snare, throw what it has and lead creatures over its traps. The server gives it these things with `--also smoke_bomb,sleep_pollen,snare,spike_trap`.
- `--errands=town` or `--errands=field` with `--play` presses the page's real buttons: see "Things and work". The server's `--at 31,249` lets everybody begin there, and `--coin 60` gives them coin.
- The server's `--also ember_bolt,gust_step,bow,blink` gives every new life these skills, materials, things to use, a first weapon or a birthright, to try them.
- The server's `--weaken 20` leaves the first player 1 health in the first fight after 20 s, to see a fall. `--fell 15` lets everybody fall every 15 s, and with `--lets-go=5` the game's bot waits 5 s for help and then lets go. `--ripe 8` gives everybody at 8 s what an open form asks for.

**Does the own body answer at once (row 2)?** Two pairs of games for five minutes each, played by the bot at 40 ms with 1% lost:

| | Result | Limit | |
|---|---|---|---|
| Moves and swings that began in the picture they were asked for | 14,224 of 14,224 | all | pass |
| Damage shown within 200 ms of the blade's arrival | 844 of 850 (99.3%) | 99% | pass |

Half of the damage shows within 133 ms. The first long run missed the limit with 98.8%. The limit stayed, and four mistakes behind it were found and fixed: too few quick messages when a blade arrives, hits that waited behind a lost part of a life, a chain of swings that began anew after every kill, and Counterblow, which the game itself didn't know of. The six late hits that are left took up to 365 ms. Some are lost messages, others are the next point in the list for step 5.

## Skills, bows, spells and birthrights

1,140 fights over a made-up network, 40 ms away with 1% lost: each of 18 skills, weapons and birthrights and one life without any, against three kinds of foe, with two test players and 20 seeds. Nobody was put back for using one. A press was refused 68 times beside 34,468 hits, nearly always because the creature had died by another blow a moment before.

What that search found, for whoever adds a skill:

- **A blow the player hears of late mustn't break what began after it.** The game broke off a new spell because of a blow from before it, and the server went on weaving the first one. A blow now says when it landed.
- **A strike from six meters away carries the body farther than the server allowed.** It now allows as much as the distance to the creature.
- **A birthright and the step of the same moment:** the step already stands where the birthright led, so the birthright goes first.
- **A strike goes after a creature that somebody else pushes away.** The server allows that much, but only toward the creature.
- **A long frame walks on after a birthright,** and all of it comes in one message. The way since the last step still counts.
- **Being put back changes only the place.** The game also broke off the spell in the hand while the server went on casting, so one correction led to more of them.
- **What a strike's moments are** is in `sunfields.json` for each skill, because not every strike takes as long as the heavy one.

Two games on one machine, 150 s with test players who set creatures on fire, make them bleed and shake their nerve: each game shows what the other player did to a creature (between 4 and 17 times a run). With 40 ms of delay 99% of the damage shows within about 200 ms of the blade, and with 80 ms the usual is 217 ms. To repeat it, look for `ERROR` in the games' output too, because a game goes on after one:

```
dotnet run -c Release --project server/played-server -- --also ember_touch,ember_bolt,backstab,blink
godot --path client/game -- --join=127.0.0.1:7777 --name=Ada --race=human --play=150 --seed=1 --delay=40
godot --path client/game -- --join=127.0.0.1:7777 --name=Brom --race=elf --play=150 --seed=2 --delay=40
```

**The magic of two players on one creature.** Marks belong to the creature, so one player can mark it with Flame and the other set off the reaction with Tide. Everybody within sight is told of the mark (one byte for each creature), of the reaction, and of burning ground and clouds (at most 16 near them). Two games of 100 s, 40 ms away, one bot that only uses Ember Bolt and one that only uses Tide Bolt: each game showed all 20 reactions, 31 and 32 pieces of ground or cloud, and marks for 39 s. To repeat it, start the server with `--also ember_bolt,tide_bolt` and the games with `--only=ember_bolt` and `--only=tide_bolt`. The report also names the three slowest updates, and how much of each was the program compiling something it did for the first time. That was nearly all of it (60 ms, 51 of them compiling), so the server now plays a few made-up fights before anybody can join (1.2 s). The slowest update is 14 ms after that.

## Heights, walls and water

Two real games on one server walk over the whole land for 50 s each at 40 ms with 1% lost, with `--hike`. In the last four such pairs, 1.7 km and 141 jumps, nobody was put back. An update with the real ground, against what it may cost, with two servers and four games at once on the machine:

| | Result | Limit | |
|---|---|---|---|
| 99% of updates | within 2.0 to 2.9 ms (the usual one 0.2) | 25 ms | pass |
| The slowest update | 46 to 52 ms | 100 ms | pass |

With the trials running beside them as well, the machine had more to do than it can, and the slowest update took 288 and 365 ms, which misses the limit. 99% stayed within 16 ms there.

The trials also try to cheat: nobody got through a wall in 20 tries, and nobody stayed higher than 0.6 m above the ground.

What real games walking over the whole land found, for whoever changes how a body moves:

- **A jump and the step of the same moment** come in one message, and the jump goes first.
- **The server hears of a fall later than it began,** so gravity counts from the first step in the air, or long falls look too fast.
- **A slope that rises under a jump** lifts the body higher than the jump alone would.
- **Running into deep water** the body still glides for a moment.
- **After a slow picture** several steps come at once, and all their time counts.
- **A body has some width.** It rests on a railing while its middle is already past it.
- **A body that runs downhill is drawn a little above the slope,** and may jump from there.
- **A body that lands may jump again in the next frame,** from a rock its game never spoke of. So the game tells of a landing at once, and where that message is lost the server looks for the rim itself.
- **One refusal must not lead to the next.** The game puts the body back a moment later than the server does, and until then its steps still come from the old place.
- **What is solid must be the same on both sides.** The game says so with `FAIL` if it isn't. The crafting stations had been missing in the joined game.

## Creatures that give up

A creature that kneels waits for whoever did the most damage to it. `PlayedRegion.Ask` finds that player, and `Own.Answers` tells their game.

- **Alone** they may take as long as the fight lasts, as in the game played alone.
- **With others who hurt it** they have 10 s (`spec.sparing.choiceSeconds`). Until then nobody else can hurt it. A blow of their own is an answer too, and gives them 10 s more to finish.
- **If they fall or leave,** the next one by damage has 10 s of their own. If everybody who hurt it has fallen, it takes heart and fights on.
- **Without an answer** it is gone with its coin, and that is nobody's mercy.
- **Pay:** everybody who would be paid for a kill gets what a spared foe gives: its experience, and an even part of the coin it hands over. The mercy, or the cruelty, and its karma are for the one who chose.
- **Whether it kneels at all** is decided by the blow that brings it below a fifth of its health, with the dice of whoever struck it: three in ten fight on. Beasts fight to the end.
- **A beast that runs**, which only those of quests do, may be struck by anybody. Once it is away, everybody who is paid has let it go.
- **The fight waits** while a creature kneels before several players. Else it would be over after 10 s without a blow, and nobody would be paid.

## Traps and thrown things

`Snares.cs` knows where traps lie and who stands on one. The player's own fight says what that does.

- **A trap works for whoever laid it.** What it catches is their blow and their fight. Only they can take it up, and it never closes under another player.
- **The game asks, the server lays.** The bar for laying runs at once. The trap is there when the server says so, up to twice the delay later.
- **Others' traps** are seen from 8 m, like the raiders'. A game is told of a raiders' snare only when its player comes that near, so a changed game can't show the rest. Of another player's trap it hears within 60 m, because it has to know it in time.
- **Whoever leaves** takes their traps along.
- **The raiders' snares** hold whoever steps in, and the raiders within 25 m come for that player. A snare is back with the next raider who is, and one that was taken only after a day of the world. `sunfields.json` says where they lie.
- **Two who take the same snare:** the first to finish has it.
- **Smoke hides everybody** from the creatures in it, not only whoever threw it. A steam cloud does the same. Sleep pollen takes the nearest one.

## Limits

- **Two of everything that moves:** the creatures' minds and the test player's body exist here and in the game.
- **The server's ground is a little kinder than the game's.** It allows for a late message, a steep slope and a slide into the water, so a cheat can hang in the air for about 0.3 s, or jump 0.6 m higher than the body can. Whoever is refused twice in one flight falls at once, and is hurt by the whole fall. That fall leaves 1 health, so that a mistake of the server's can't end an honest player's life.
- **Creatures walk around trees, rocks and walls as circles on the map,** not by the real shapes. They stand on the bare ground.
- **A cheat can still gain** up to 0.2 s of reaction time by keeping quiet until a blow has landed, and a meter or so from each dodge.
- **At 120 ms each way** some messages come later than 0.2 s. Presses then count later than they were made, which makes early guards look timed. It helps more than it hurts: such players win 5.8 of 100 fights more than those near the server (90% range 2.9 to 11.7). Counting presses from when they arrive would take 17.8 from them and stop no cheat, so it stays. Look at it again before outsiders join.
- Players can't hurt each other.
- A trap that wouldn't fit into the bag stays where it lies.
- **A game knows of other players' traps within 60 m,** though it only shows them from 8 m. A changed game could show them earlier.
- **Players can stand inside each other.** Nothing pushes them apart.
- Someone who has fallen and isn't helped up within a minute stays down. There is no next life here: start the game again.
- The help on the screen and the belt still show keys that do nothing here, such as weaving a new spell.
- A picture that takes longer than a second to draw counts as a lost connection. The body is taken up again right after.
- Test players aren't people. They guard on time or not by luck, and never plan together.

## What assumes one player

For step 5, in the order found:

- **Time:** each `LiveCombat` has a clock of its own that starts at 0. The world's hour and day belong to one life and stand still while the game is closed, and every page stops the world.
- **Creatures in the rules:** `Join` sets a creature's next blow for whoever it meets, so a second player held it up. `FoeStrikes` allows one target for each blow. Battle Cry was remembered by the player's fight. *Done since:* sleep, bleeding, burning and the like belong to the creature (`Foe.Ailing`), and so does having lost its nerve (`Foe.ShakenUntil`).
- **Creatures in the game:** their minds, marks, reach and targets live in Godot, and `Creature` knows one player.
- **Companions** belong to one player's fight. Creatures in the game now go for the nearest of the player and their companions, which the server's creatures don't know, and what a creature remembers of being hurt or fed is kept by that one fight.
- **Pay:** a fight counted only its own damage, never passed on the size of the group, and rolled loot for each player anew. A creature that bled to death ended the fight before anyone else could be paid.
- **Giving up:** the choice to spare belonged to one player's fight. *Done since:* see "Creatures that give up".
- **The game's one screen:** `Main` builds the world, the player, people, the dungeon, quests and saving in one place, and all of it reads the one `LiveCombat`. `--join` had to go around it instead of through it. Before step 5, what the world does has to be parted from what one player sees.
- **Blows in the game** are worked out where they are shown: `Player` and `Creature` ask the fight themselves the moment a blade arrives. Alone and joined now differ in one line each. *Done since:* bows, spells, all skills, traps and thrown things.
- **A blow in the game counts the picture in which it was begun,** so a blade arrives up to one picture early there. Harmless alone, but it cost 50 ms for every hit until the game told the server with the next two pictures as well.
- **Which swing it is** both sides work out for themselves, from chains, blocks, health and skills. They rarely disagree (fewer than 1 in 100 swings), and then the body shows one swing and the server counts another. *Done since:* a press says which swing it is, and the server only checks that it was allowed.
- **The short stop when a blow lands** holds only the picture of the two who fight, not time. It has to stay that way: anything that slows real time would tear the players' clocks apart.
- **A new life arrives whole,** as it would be saved, after every fight. That is simple and never wrong, but 1 to 2 kB each time, and it grows with every skill and thing.
- **The load test's server** has no way back in for a player who lost the connection.
