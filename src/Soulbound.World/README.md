# What the world does

What creatures think and do, without the game engine, so that the game played alone and a server with many players use the same. The numbers of the rules (health, damage, chances) stay in `Soulbound.Rules`.

| File | What is in it |
|---|---|
| `Mind.cs`, `MindDone.cs` | One creature: resting, noticing, chasing, marking a blow, striking, giving up, dying |
| `Kinds.cs`, `Moves.cs` | How each kind moves and attacks, and which places a blow reaches |
| `Around.cs` | What a mind asks for: the land, the players (`IRival`), companions (`IPet`), a dungeon (`IDen`), and a body (`IBody`) that gets through walls and shows what it does |
| `BossFight.cs`, `TheBosses.cs`, `MindBoss.cs` | How a Calamity fights: marks before each blow, three parts, what opens it, helpers, and home again when nobody is left. The second file has what only one of them does. `ILair` is what a lair asks of the game or the server |
| `Flight.cs` | The way of a spell or an arrow, for the game and for servers |
| `Terrain.cs` | The ground of a land with everything solid on it: how high it is, what is under somebody, whether a body or a spell gets through |
| `Patch.cs`, `SeedLand.cs` | How high the land lies, in the Sunfields and in a land made from a seed |
| `Solids.cs` | The solid shapes, as the game wrote them down |
| `Luck.cs`, `Space.cs`, `Sums.cs` | The engine's dice and sums, copied exactly, so that saves and seeds from before go on as they did |

In the game, `client/game/scripts/Creature.cs` is the body. On a server nobody has to show anything, so most of `IBody` does nothing unless told to.

With one player a mind does exactly what it did when it lived in the engine. With several it goes for whoever it noticed first, turns to whoever hurt it most after each of its blows, and never goes for somebody who did nothing to it and whom it didn't notice.

A change here changes both the game and the server. To see whether the game still plays the same, run the same play twice with the same seed (`--play=60 --seed=3`, headless with `--fixed-fps 60`), before and after, and compare what they print.
