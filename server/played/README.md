# Two players in the Sunfields

A test, not the shared server. Two players fight the same creatures with the rules of the played game, on a server that decides everything that counts. It is meant to show early what goes wrong when people play together. The game played alone doesn't use any of this.

```
dotnet run -c Release --project server/played-bots -- trials --seeds 1-20 --times 5 --out reports/two-players
dotnet run -c Release --project server/played-server -- --port 7777 --seconds 305 --out reports/two-players-server
dotnet run -c Release --project server/played-bots -- play --server 127.0.0.1:7777 --seconds 300 --players 2
```

The first plays thousands of fights over a made-up network in about half a minute, and the same seeds always give the same report. The other two belong together: the server in real time, and two test players on it. Results: [two-players.md](../../reports/two-players.md) and [two-players-server.md](../../reports/two-players-server.md).

**It listens on 127.0.0.1 only.** Nobody outside this machine can join. Letting anyone else in needs Dyllan's yes, and accounts and encryption that this test doesn't have. Nothing is ever saved: every soul here is made up on joining and gone when the server stops.

| Folder | What is in it |
|---|---|
| `played` | The region, the creatures' minds, the messages, and a player's end of the line. It uses only `Soulbound.Rules` |
| `played-server` | The server program |
| `played-bots` | Test players, the made-up network, and the trials |

## Who decides what

- **The player's own game** moves their body and starts swings, guards, dodges and skills at once. `Link` keeps a copy of the player's fight that only says whether something may start.
- **The server** decides damage, health, Will, who is hit, who is paid, and whether a step was possible. It has one `LiveCombat` for each player, around the same creatures. `LiveShared.cs` is the one addition to the rules for that.
- **Whose moment counts:** every press carries the time on the player's own screen. The server settles each player's side of things in the order of that time. So a blow that lands waits up to 0.2 s for the player's messages, and a guard raised in time counts even if its message was still on the way. Damage is never taken back. A press that arrives later than that counts from 0.2 s before it arrived, and a message can't change what an earlier one already covered.
- **Steps** are refused when they are faster than the body can go. The player is put back to where the server last had them.
- **Creatures** go for whoever they noticed first. After each of their blows they turn to whoever hurt them most in the last 10 seconds. They leave whoever fell, hid or got away, and never go for somebody who did nothing to them and whom they didn't notice.

## Who is paid

Whoever did at least 20% of all damage to a creature gets its whole experience and the kill. If nobody did that much, whoever did most does. Coin is split evenly, an odd coin and each thing go to one of them by luck. Someone who has fallen but can still be brought back is paid too.

- Damage beyond the creature's last health isn't counted, and nothing is owed for wounds from before it went home and was whole again.
- Who fell or got away before the end is paid when the creature dies: the kill, experience, coin and things, but no fight won and no "defeat" deed.
- Every kill is written down, and the trials work out a second time from who hurt what how it should have been paid.

## Losing the connection

After a second of silence the body is nobody's. It stays and can be hit until its fight is over, for a minute at most, then it is gone until its player returns. Whoever comes back gets the same body, hurt as it was. A fallen body keeps its real hour. A game that crashed knows nothing, so it hears its whole life again.

Someone who has fallen can be helped up by the other one: stand within 2 m for a second. Everybody gets one Revival potion for this, only in this test.

## The map

`sunfields.json` is what the server knows of the Sunfields: where trees, rocks and walls stand, the river's deep stretch, where creatures live, and the numbers of bodies and blows. The game writes it, so that nothing is copied by hand. After a change to the land, to a creature or to `Player.cs`:

```
godot --headless --path client/game -- --map=$PWD/server/played/sunfields.json
```

The creatures' minds in `Beast.cs` are written after `client/game/scripts/Creature.cs`, for the open ground only. **A change there has to be made here too** until the two are one.

## Limits

- **Two of everything that moves:** the creatures' minds and the test player's body exist here and in the game.
- **The server doesn't know heights,** water or floors, and it doesn't stop a body from walking through a wall. It only checks speed and the edge of the land.
- **A cheat can still gain** up to 0.2 s of reaction time by keeping quiet until a blow has landed, and a meter or so from each dodge.
- **At 120 ms each way** some messages come later than 0.2 s. Presses then count later than they were made, which makes early guards look timed. It helps more than it hurts.
- Nobody gives up here, also not when one player is measured alone, because whose word counts is open. Players can't hurt each other.
- Left out: pages, people, quests, the dungeon, spells, taming, hazards, and creatures that sleep or bleed for both players alike.
- Test players aren't people. They guard on time or not by luck, and never plan together.

## What assumes one player

For step 5, in the order found:

- **Time:** each `LiveCombat` has a clock of its own that starts at 0. The world's hour and day belong to one life and stand still while the game is closed, and every page stops the world.
- **Creatures in the rules:** `Join` sets a creature's next blow for whoever it meets, so a second player held it up. `FoeStrikes` allows one target for each blow. Sleep, bleeding, burning and Battle Cry are remembered by the player's fight and not by the creature.
- **Creatures in the game:** their minds, marks, reach and targets live in Godot, and `Creature` knows one player.
- **Pay:** a fight counted only its own damage, never passed on the size of the group, and rolled loot for each player anew. A creature that bled to death ended the fight before anyone else could be paid. Quest foes, raids and what factions think of a kill still follow one player's fight.
- **Giving up:** the choice to spare belongs to one player's fight.
- **The load test's server** has no way back in for a player who lost the connection.
