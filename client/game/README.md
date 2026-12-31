# The game client

The vertical slice so far: six races in part of the Sunfields, about 800 m across, with farmland, a river and a walled town. There are nine kinds of creatures to fight, a small dungeon under the old ruin, eleven fighting skills to earn and use, twelve bolts and two other spells to learn, a birthright for every life, titles, evolution, things to carry, wear and trade, thirty people to talk to, places to find, and what comes after a fall: the revival hour, the Drift and the next life. Time and weather pass: a day lasts 40 minutes.

The soul is kept when the game closes, and goes on where it was.

## Play it

You need the .NET 10 SDK and Godot 4.8 (.NET version).

```
dotnet build client/game/SoulboundGame.csproj
godot --path client/game
```

The first time, run `godot --headless --path client/game --import` before playing, so the models are imported.

| | Keyboard and mouse | Gamepad |
|---|---|---|
| Move, look | WASD, mouse | Sticks |
| Sprint | Shift | Hold left stick pressed |
| Sneak (again to stop) | V | Press left stick briefly |
| Attack | Left click | X |
| Guard | Hold right click | LB |
| Dodge | Q or Ctrl | B |
| Jump | Space | A |
| Use (doors, chests, the core, stalls, people, things on the ground, plants, ore, stations) | E | Y |
| Use a skill | 1 to 8 | Hold LT (the first four) or RT (the rest), then X, Y, B or A |
| Skills page (peace only) | B | D-pad right |
| Weaving page | C | D-pad left |
| Use an active birthright | F | LB and RB together |
| Show the next title | T | D-pad up |
| Use what is on the belt (drink, throw, bandage) | X | RB on its own |
| Next thing on the belt | Z | Press right stick |
| Belongings (peace only) | I | Back (View) |
| Evolution page (skip the sequence) | R (Space) | D-pad down (A) |
| Zoom, free the mouse | Wheel, Esc | |

On every page a gamepad moves with the D-pad, presses with A and goes back with B.

## Creatures and the dungeon

- **In the open:** Dire Boars around the wayshrine, Goblin Raiders on the road to the ruin, Bandits by the eastern wheat, and in the world of a seed twelve small groups more, level 1 near the wayshrine and up to 4 farther out. A hostile Knight walks the east road and a Slayer the southern woods. Both are far too strong for a new soul: they stand far from the start, warn before they come and give up a chase. The Slayer only hunts those born as monsters, undead or dragonkin. A Battlemage guards Dawnwick. It fights only if struck, or if someone the town is closed to stays after its warning, and never leaves the town.
- **Under the old ruin** in the west (use its door): raiders, bandits, a boar den, a treasury with one chest and one Mimic, and Wisp Swarms around a Radiance core, with a Rune Guardian that must fall before the core can be shattered. Its foes are level 5 to 10, so it isn't meant for a new life; the door says so, and that it is too strong for you now, as at every dungeon. The guardian never leaves its room, and heals once the player does. Emptied rooms fill again once a day while the player is elsewhere. Shattering the core gives a crystal and leaves the dungeon dark until the next life, which is a new turning.
- The Goblin Raider, Bandit, Knight, Battlemage, Slayer and Rune Guardian are **plain stand-ins**: the Human's body in one color, until they get bodies of their own.

## Races

Human, Elf, Dwarf, Beastfolk, Goblin and Slime can all be played. A first life picks one of the four Humanoids; later the Drift draws.

- **Bodies.** The Human, the Elf and the Slime have bodies of their own. For the Beastfolk, the Dwarf and the Goblin a temporary body stands in where its file is present (see "Stand-in bodies"), and otherwise the Human at that race's size (`assumed.slice.bodies` in `data/config.json`, test values). Size never changes speed, reach or damage. Add `models/dwarf.glb` and the game uses it for Dwarves, unstretched. It needs the Human's skeleton and clips, and materials named like his (`dwarf_face`, `dwarf_hair`). `Body` decides this.
- **The Slime** is made by `art/slime.py` and drawn by `shaders/jelly.gdshader`. It has the Human's clips but no sword: it strikes by stretching the part of its skin that hangs on the bone `hand_R`.
- **What works here:** Versatility's faster skills, a Slime's healing from what it defeats, and Feral Instinct. A Beastfolk slips the first unguarded blow of a fight from an ambusher, such as the Mimic. That earns no Will and teaches nothing.
- **Goblins** are not welcome in Dawnwick, and Wayfinder doesn't lead them there. Its stalls refuse them and say why, until they are Hobgoblins.
- **What does nothing yet:** Sylvan Step, Deep Forge, Scavenger, and the limits of the Elf, Dwarf and Beastfolk. Nothing here tracks, crafts or swims. The cards say so (`race.*.now` in the strings).

## Stand-in bodies

The Beastfolk, the Dwarf and the Goblin have **temporary** bodies, so that they can be told apart while their own looks are made. They are not the final looks, and **they must be gone before any release, any build given to others and any public video**.

- **Where they are.** `models/stand_ins/beastfolk.glb`, `dwarf.glb` and `goblin.glb`, each with its `.import`. Git ignores that folder on purpose, because this repository is public. The six files are kept in the project's shared folder, under `stand-ins/game-files`; copy them here. Without them the game builds, runs and passes its tests with the Human in their place.
- **What the game says.** It prints one line at the start, `Bodies not final: ...`, and the race's card says the body is a stand-in. A race's own `models/RACE.glb` always wins over a stand-in.
- **What they change.** Looks only. Size, speed, reach and what the body bumps into still come from the data.
- **How they are made.** In [Mazat](https://github.com/maravillalabs/mazat) (commit `91e6798`, version 1.3.0), from the recipes in `art/stand_ins`: `npm ci --omit=dev --ignore-scripts`, then `node tools/create.mjs goblin.json goblin`. Then `blender -b -P client/game/art/stand_in.py -- client/game/models/stand_ins/goblin.glb goblin.vrm goblin`. That script sets the height and proportions and adds the Beastfolk's tail and the Goblin's ears and tusks. A new file also needs an `.import` with the Human's settings, or Godot spills its pictures into the folder.
- **License, known** (read 2026-12-28): Mazat calls itself MIT, and says characters made with it may be used commercially. Its library holds thousands of files whose listed source is VRoid Studio, and its people carry VRoid's part names. VRoid's guidelines say those parts belong to pixiv, and that an app that outputs avatars made of them needs a separate license from pixiv.
- **License, unknown:** whether Mazat has such a license. Its documents mention none. Until that is clear, treat these bodies as not ours to publish.

## Skills in a fight

- **The bar** has eight places on keys 1 to 8, filled in the order skills are earned. The last four only show once they hold something; the reminders for attack and jump make way for them. A spell being learned always has the last place. A skill is gold while there is Will enough for it. Will starts each fight low and fills by hitting, timing guards and dodges, and being hurt. Parry works through the guard, so it takes no place.
- **The Skills page** (B, or D-pad right) shows everything a life knows, only in peace. The bar stays in sight at the top. Press a skill, then the one it should change places with. A life can lay out **four bars** of eight and take another one with a press; a new one begins as the one before it. Below stand six tabs: Fight, Magic, Body, Senses, People and Crafts (Q and E, or the shoulder buttons). A dot marks a skill you haven't looked at yet. What works by itself stands small below what you press, and what sleeps comes last. A new skill takes a free place on the bar by itself, and if there is none the game says that it waits on the page. All of it is saved with the life, alone and in a shared world. Which tab a skill stands on follows from its kind; `groups` in `data/general-skills.json` names the ones where it doesn't.
- **Parry:** block 50 melee hits. A guard raised just in time stops the blow and staggers.
- **Power Strike:** land 50 heavy attacks (see "Heavy attacks" below) on 5 or more kinds of foes. Each foe a heavy attack hits counts once. The third swing of a chain counted until heavy attacks came; what a life had then stays. The fifth kind is only met in the dungeon, or by taking on someone far too strong. The rule in the data also accepts 50 kills across 5 species, because the simulator has no heavy attacks. It costs 11.6 Will, takes a second, hits one foe and staggers it, which stops the blow it was making. The more often in a row, the shorter: see "Fifteen effects" below.
- **Battle Cry:** fight outnumbered 10 times. It costs 6 Will. Foes within 10 m who are already fighting and not behind a wall deal 20% less damage for 8 seconds, and the player deals 10% more. Using it again renews it.
- **Counterblow** (passive): strike right after a block 30 times. An attack pressed within 0.6 seconds of stopping a blade or a body with the guard is a counter: it lands after 0.15 seconds and is worth a full attack. It costs nothing and earns no Will. The guard can stay up.
- **Second Wind** (passive): recover from under 10% health 5 times. It counts when a foe's blow took you that low and you get back to half without falling. Once in a fight, a blow that leaves you under a quarter gives back a tenth of your health. A life with the Second Breath birthright only gets the birthright's.
- **Feint:** bait 20 attacks that miss, by stepping out of the mark or dodging. It costs 10.2 Will: a false swing, then a real one of power 6 that ignores armor. It doesn't stagger.
- **Adrenaline** (passive): land 50 hits under a quarter of your health. While you are that low, you move and swing 10% faster.
- **Tactical Retreat:** escape 10 losing fights: a foe has hurt you, you are under 35% health, and you get away. It costs 6 Will: a leap of 7 m back from the foe, also out of a swing, and nothing can hit you for 0.6 seconds. Only in a fight, and at most every 3 seconds.
- **Backstab:** 10 kills from behind (the rear 120 degrees). It costs 9.5 Will: a quick strike of power 5, worth one and a half times as much from behind. The spec has no general critical hits, so this is only for Backstab. It doesn't stagger.
- **Unarmed Mastery** (passive): 30 unarmed kills. Blows without a weapon deal 10% more. A Slime fights that way, and so does anyone with wraps or empty hands.
- **Berserker** (passive): 30 kills under a quarter of your health. Below half health, blows by hand grow stronger, up to 20% more.
- **Gust Step:** dodge 30 attacks. It costs 4 motes: a dash of 6 m in a quarter of a second, the way you are moving. It isn't a dodge, so a blow on the way still lands. It can be used as often as a dodge.
- **Mana Shield:** take 30 spell hits, or learn it from the Rune Guardian. It costs 4 motes. For 8 seconds, motes take half of what is left of a blow after armor, guard and Battle Cry. One mote stops 1% of your full health, and the shield breaks at zero.
- **Techniques of the catalog,** in `LiveActives.cs` and `LiveThrowing.cs`. What each asks of the hands stands in `data/general-skills.json`, and the skill bar says when it is missing.
  - **Shield Bash** (shield, stuns for 1 s), **Earthshaker** and **Blade Dance** (all around), **Assassinate** (ends a sleeping or unsuspecting foe of a low tier) and **War Cry** (everyone near deals 15% more, foes deal 20% less, and low ones run for 2 s). Of two cries only the stronger counts.
  - **Rapid Fire** (five arrows) and **Pin Down** (holds a foe for 2 s) need a bow. Each arrow rolls its own critical hit. They reach as far as the bow does.
  - **Throwing:** a thing put on the belt in the bag page can be thrown at whoever is looked at, with or without the skill. It lies where it landed and belongs to whoever threw it. With nothing on the belt, the skill takes the cheapest common thing, never food.
  - **Taunt:** foes within 10 m come for the player for 4 s, not again for 10 s, and never bosses or Champions. Its deed counts blows drawn off anybody: other players, companions and people of the town.
  - **Perfect Parry** (works by itself): a blade parried in time comes back to whoever swung it, for Will. Never the big blow of a boss.
  - **Fortress:** a stance that takes two thirds off every blow. Nothing pushes the player, and they can't take a step. A dodge or a jump ends it.
  - **Eagle Eye** (works by itself): bows and arrow skills reach 40 m, and the guard button looks closer while no foe is within 5 m. A creature hit from beyond its reach looks for the archer for 8 s and then goes home.
- All of these from Counterblow on are in `LiveTechniques.cs`, and their numbers are test values under `assumed.liveTechniques`. The simulator doesn't know them: they come from the `data/skills.*.game.json` files. `.claude/skills/add-skill` explains how to add another one.
- `src/Soulbound.Rules/LiveSkills.cs` decides the rest. Battle Cry's numbers are test values under `assumed.liveCombat`. `Player` moves and `Main` shows it. A `skill.*.now` string says what a skill does here.
- **When a blow lands**, the picture of both sides stops for a moment: about 0.07 seconds for a light hit or a spell, 0.1 for a heavy one, 0.14 for a skill's strike or a timed guard, 0.05 for a block and 0.08 when the player is hurt. The one who was struck shakes.
  - It is only the picture. The fight's clock, movement and every timing go on, and the picture catches up right after, because other players will share the fight. Starting any other move ends the stop at once.
  - A creature whose own blow lands within 0.3 seconds isn't stopped, so its timing can still be read. A caster or thrower far away isn't stopped by its own hit.
  - The lengths are in `Freezes.cs`, and `Actor.Freeze` does the rest.
- **To judge fights with the skills at hand**, start with `--trained`: a normal first birth, but the life already knows all three and is level 6. The screen says "Test start". Nothing is saved, so nothing carries over.

## Heavy attacks

Every weapon, and an empty hand, has one simple heavy attack beside its chain of three. The rules are in `LiveHeavy.cs`, the numbers under `assumed.liveCombat.heavy`: first values nobody has played.

- **How to:** hold left click (X on a gamepad). The light swing comes at once, and if the button is still down when it ends, the weapon is drawn back. Letting go strikes. Middle click draws it back straight away, and a quick press of it strikes without a charge.
- **Worth:** the strike takes 0.8 seconds, a full charge up to 1 second more, both at the weapon's pace. It deals 1 to 2.25 full attacks: a quarter more than light swings in the same time, charged or not. Will comes by the time it took, as with every swing, and the extra quarter earns none.
- **Cost:** 25 stamina, taken when it is let go. None comes back while the weapon is drawn, and a body out of breath can't begin. Light swings stay free.
- **A full charge staggers**, for 1.2 seconds, then half and a quarter of that, then not at all for a while, on the timer that skills share. Bruisers stand firm as they do against the last blow of a chain. An arrow never staggers.
- **While it is drawn** the body only shuffles and has no guard. A blow that gets through breaks it, and so do a guard, a dodge, a skill, deep water, a step off a ledge, the mount and freeing the mouse with Esc. None of them costs stamina.
- **How one can tell:** light runs into the hand, a full charge bursts, sounds and beats, and the word under the bar changes. The sound is worked out in `Charging.cs`; the game has no sound files yet.
- **What isn't there yet:** moves of its own (it borrows the third swing) and a special finisher for each weapon.
- **Tests:** `--trained --heavy`, with pictures `--heavy-shots=FOLDER`. The test player only uses light swings, unless started with `--heavies=quick`, `--heavies=full` or `--heavies=held` (holds a full charge long enough for others to see it).

## Moving, falling and sneaking

The rules are in `Exertion.cs`, `Stealth.cs`, `LiveMoving.cs` and `LiveStealth.cs`, and the numbers in `spec.moving` and `spec.stealth`. All are first values nobody has played.

- **Stamina.** Sprinting is free until something fights you. Then it lasts 10 seconds, and an exhausted body only runs until 30 of 100 stamina are back. The bar shows under the Will bar while it isn't full.
- **Falls.** 5 m are safe, and each meter more takes a tenth of full health. What counts is the highest point since the feet left the ground, so a second jump in the air saves nobody. A birthright that moves the body (Blink, Swap, Anchor Point) starts the fall over.
- **Sneaking** halves the speed and shortens the distance at which a creature notices you: by half in front of it, by half again behind it, and more in the dark. A creature that hears something stops, turns and shows a "?" with a caption. After a second it knows. Sprinting, dodging, a fall and a fight end the sneaking.
- **Dim light** is night outside and the space between the lamps in the dungeon. Lamps and shrines make their own light.
- **A blow out of hiding** is critical: 1.5 times as hard. The player has to sneak (or be melded), and the creature must suspect nothing when the blow begins. An arrow at a calm creature from afar is none, if the archer stands upright.
- **Critical hits.** One of the player's blows in twenty hits 1.5 times as hard, and all blows that roll are divided by 1.025, so the average stays. Blows that are always critical (from hiding, Backstab from behind) keep their full worth. The dice are a stream of their own (`Criticals.cs`, `spec.critical`), so a fight falls the same with and without them.
- **Shadow Meld** (8 motes, 20 s) works in dim light and in peace. It is earned by ten minutes unseen near foes, at most one minute a day for each creature.
- **Ambushers**, such as the Mimic, show the mark of their first blow for at least a second before it lands; with Danger Sense for two, and a line says which side it comes from (`Mind.Winds`). Later blows are as quick as before. A blow meant for the player counts for "Be ambushed", whether it hits or not.
- **What isn't there yet:** sounds, skills that end a fight by hiding, and skills that reveal the hidden.

## Deep water

The rules are in `Exertion.cs` and `LiveSwimming.cs`, the numbers in `spec.moving.swimming`. The river is knee-deep, except for one stretch of about 60 m upstream of the bridge that is up to 3 m deep (`Land.Deep`). No road leads through it, so nobody has to swim. Small bodies such as the Slime swim everywhere in the river.

- **Swimming** begins where the water is deeper than the shoulders: 2.6 m/s, or 3.9 m/s while stamina lasts, also outside a fight. Holding V dives (B on a gamepad), and letting go comes up again.
- **Breath** lasts 30 seconds under water and shows as a bar. Without it, 5% of full health is lost each second, and nobody rests meanwhile. No killer is named.
- **What works:** light weapons and spells. Guarding, dodging, jumping, sneaking, leaps, warhammers and bows don't.
- **Who sinks:** a Dwarf, and whoever wears plate or carries too much. They walk on the bottom at half speed, and a caption warns them first.
- **A fall** into water at least 2 m deep is safe up to 15 m.
- **Two skills:** Swimming for 5 km, and Water Breathing for nearly drowning on three different days.
- **Creatures** don't enter the deep stretch.
- **What isn't there yet:** swimming moves, sounds, freezing water, and creatures that live in water.

## Beasts

The rules are in `Taming.cs` and `LiveTaming.cs`, the numbers in `spec.taming`. The Sunfields have one beast that can be tamed, the Dire Boar.

- **Befriending** needs no skill: come within 3 m of a calm beast, offer food it eats (E), and stay beside it for a minute. The food is gone either way. A wild boar attacks at sight, so sneak up from behind, or hold Beast Friend. A beast you hurt in the last five minutes won't have it. A friend never attacks again in this life, and every new beast in its place is another one.
- **Taming:** ten friends teach Animal Taming. From then on, the beast may also follow at the end of the wait. One that doesn't is still a friend, and can be asked again the next day. Animal Taming grows into Beast Master, for two companions and large beasts.
- **A companion** follows, bites what fights you, and draws blows to itself: a foe goes for whoever is nearest. A blow hurts it as it would hurt you, armor included, but it can't guard. It never swims, and catches up when it falls behind.
- **Hands on a wound** (First Aid, Healer): from the bar, for the hurt companion one looks at, or else oneself (`Tending.cs`).
- **Looking after them** (G, or Y on a gamepad with nothing else to use): food once a day keeps them loyal, bandages heal, a Revival Potion brings a fallen one back within an hour. A hungry one stops fighting, and leaves in the end. Letting one go asks twice; it stays a friend.
- **In a dungeon** only one comes along (`spec.taming.companionsInDungeons`). On the page the player picks who. The other waits at the door, where nothing happens to it. Inside, every companion fights as one of two would, with half its strength and half its health (`powerAsPair` in `spec.taming`), so nobody gains by keeping only one.
- **Nothing to farm:** the same beast teaches once as a friend and once when it is first asked to follow. Companions leave alone whoever gave up or ran, and what they do to somebody's soldier counts as the player's deed.
- **With everything else:** companions let a sleeping foe sleep. Smoke hides them too, but Unseen and an Iron-skin Tonic work only for whoever drinks them. Beasts of a quest or a raid can't be befriended. What a companion does in a quest's fight or a raid counts as the player's part.
- **Riding:** let a companion carry you, and H calls it. It comes in 3 seconds and runs at twice the usual pace, on dry ground under the open sky. A blow of your own gets you off, any harm throws you off, and nobody can call it in a fight.
- **Saved:** companions, the mount and friends belong to the life, so they survive a damaged place. Where they stand and what they were doing is saved with the place.
- **What isn't there yet:** a riding pose, sounds, more tameable beasts, skills for companions, Calming Incense, and the extra skill that creatures tamed by awakened Gentle Hands will have.

## Golems

The rules are in `Golems.cs`, the numbers in `data/golems.json`. A golem goes where a companion goes and does what a companion does, but it is a thing: it eats no food and never leaves out of hunger or fear.

- **Two skills become one.** On the Skills page, whoever knows Enchanting and either Smithing or Carpentry finds both under "These could become one". The page says what is used up, that it can't be learned again in this life, and which other known fusions that would close. It takes two presses, in peace, and never happens by itself. What comes of it is named only if a life of this soul has had it before.
- **Building:** with Golem Craft, the forge and the workbench offer golems of wood, stone and metal: eight pieces, an aether crystal and eight minutes. Metal ones can also be made to ride on. Better material and quality make a stronger one.
- **Looking after them** (G, the page of the beasts): an aether shard keeps a golem going for a day, a repair kit gives back a quarter of its health, and one that stood broken for an hour goes dark. A crystal wakes it again.
- **In a dungeon** one companion comes along, golem or beast. The page is where the player picks who.
- **Golem Lord**, for up to three, is earned with golems built (`GolemRecord.Built`).
- **What isn't there yet:** bodies of their own (stand-ins, colored by what they are made of).
- **In a shared world** they follow like beasts do (`Heel`), and everybody sees them. Fuel, kits, a new crystal and taking one apart are the same presses as for a beast (`Press.Tend`), and two skills become one with `Press.Weave`, 3. The errand `golem` tries it.

## Traps

The rules are in `LiveTraps.cs`, the numbers in `spec.traps`, and what each trap does is with it in `items.json`. The client (`Traps.cs`) knows where they lie and says who stepped on one.

- **The Snare** needs no skill: one oak and one linen make three at a workbench, and the stalls sell it. It holds the first foe that steps on it for 2 s, with the same bind that skills use, and does no damage. A foe that is held can still strike.
- **The Spike Trap** needs Trap Making, which comes with 15 creatures caught. One iron and one oak make three. It strikes with power 6 as well, and its quality changes that. The weapon in your hand, your techniques and your luck don't.
- **Laying:** use it from the belt (X), or from the bag with "Lay it here". It takes 3 s, never in a fight, and moving stops it without losing the trap. Three lie at once. A fourth is laid too, and the oldest falls apart. E takes one up again in 2 s.
- **Who sets one off:** any creature that can fight, also one that minds its own business. A friend, a companion, a spirit, townspeople and the town's guards never do, not even in a fight with you. Those who come for a bounty do: they run to where they last saw you, so a trap on the way is a good play. A foe is caught once in a fight, and control wears off as with any other: half as long the second time, half as long on a champion.
- **What it counts as:** a blow of yours, so it starts the fight, and whoever it hits remembers. Each creature teaches once, and only if the trap really held it.
- **The raiders' snares:** three around their camp in the west, two in the dungeon's first room, with a rag on a stick. They are seen from 8 m. Whoever steps in is held for 2 s, unhurt, and the raiders come. Leap over them, walk around, or take them (E) while nobody fights you. They are back when a raider is, but one that you took only after a day of the world, because three snares a minute would be worth more than any craft. In the wide land every camp of two or more goblin raiders has two or three around it, always at the same spots for a seed (`WorldLife.Snares`, numbers under `fill` in `areas.json`). They come back when the beaten camp does. Of all the raiders' snares the player keeps at most five in a day of the world, any more fall apart in the hands.
- **Being held** is said four ways: a caption, the word over you, the line with the seconds, and the rope around your feet for as long as it holds.
- **Saved** with the place. If the land has changed, your traps are back in your bag.
- **Trap Master** puts the first bolt on the bar into a Spike Trap, for one shard. The trap's card says which.
- **What isn't there yet:** traps in a dungeon of your own and against other players (step 9), Danger Sense warning of traps, and sounds. In a shared world the server says what a trap does: see `server/played/README.md`.

## The world of a seed

Every life is lived in the whole world of its own seed, and Dawnwick is where it begins. `-- --world=4` is a test start in the world of seed 4 that never touches the player's own soul. `-- --patch` leaves everything out but the 800 m around Dawnwick: that is all the shared server knows so far, so `--join` and `--gate` play there too.

- **What is there:** land, sea, rivers, roads and trails, bridges, trees and rocks of all lands, with stand-in colors for each land, their creatures, things to gather, dangers and names, a map, and towns with people. **What isn't yet:** lives that begin in those towns.
- **A world for every life:** a rebirth changes worlds. The next one follows from the last (`LifeWorld.Next`), so closing the game never rolls again, and it is worked out while the soul is in the Drift, tells its first words, or is at the first page. The change itself takes about 0.7 s, without that head start 3 more. A life saved before worlds were part of the game gets a world around it. If the land has changed since a life was saved (`WorldGround.Version` stands beside its seed), it keeps everything it has and wakes at Dawnwick's wayshrine, because the ground it stood on may be gone. `--lives` tests it all: two lives, a fall and a revival, saves in between, a life from before there were worlds, and land that has moved.
- **Where it comes from:** `WideLand.cs` puts the map of `WorldGround` (rules, no engine) around the patch, so that both share one set of coordinates. The patch keeps its ground and blends into the seed's between 300 and 432 m from its middle. Its roads get joined to the seed's.
- **How it is built:** `WideWorld.cs` draws square pieces, fine ones nearby and coarse ones far off, out to 3.4 km. They are worked out beside the game, about 5 ms for each, and put into the scene for at most 2 ms in one frame. Ground within 150 m is solid. If the player ever is where it isn't yet, that piece is made at once, which takes about 8 ms and happens after a jump to another place. `Catch` puts somebody who fell through back on top.
- **No pauses for memory:** the engine's C# side used to stop the picture for 0.1 to 0.2 seconds every few minutes to clear away small objects, also without a seed's world. `Tidy.cs` now does it often and in small helpings. Ask for rays through `Rays.cs` and set shader values that change every frame with `Names.Of`, so less is left behind.
- **Its creatures:** `WorldLife` says which groups live where. The seed puts none on the hand-made ground around Dawnwick; those there are the same in every world and stand in `aroundHome` in `areas.json`, or in `Main.cs` for the first few. All of them come back as late as the wild ones: 10 minutes, 20 for the Knight and the Slayer. `Herds` in Soulbound.World wakes those within 160 m of a player, puts them away beyond 200 m, and knows which have lost someone and when they are whole again; `Wildlife.cs` gives them bodies. A group that is in a fight, on its way home or held stays awake. `KindsWild.cs` holds how they fight: the blows belong to the behavior from the Bestiary, and only size, speed and color to the kind. They wear the bodies there are, in one plain color. `Footing` keeps them out of trees, deep water and havens. The save keeps them as a part of its own, `wild`.
- **Test the creatures:** `-- --wild` stands before one group of every kind, beats a pack, saves in the middle and waits for it to return. `-- --duels` or `--duels=storm_hawk,ogre --tries=20` measures the test player with only a sword against one creature of each kind at its own level. All of them take half an hour of computing, so run them in parts side by side. With `--trained --skilled` it uses Parry, Power Strike and Battle Cry too, and prints a `TRY` line for each fight to compare runs with. `--bold` never guards or dodges. `--gear=rare` (or `fine`) gives it a sword and plate of that grade and lets it evolve as often as its level allows, `--good` makes it play well, and `--longest=400` lets a fight last that many seconds. Champions need all three.
- **Where one is:** `Whereabouts` in the rules says which area a spot belongs to and what can be found there, `Wandering.cs` asks it twice a second. A new area shows its name at once and counts as found when nothing is fighting the player. Towns, dungeons and outposts are found from 60 m. A creature's land, the dangers and what quests ask for all follow from the area.
- **Things to gather** (`Growing.cs`) appear within 110 m and are put away beyond 140 m, two at most in one look. `Footing.Level` moves them to gentle ground. What was taken is kept in the save as before.
- **Dangers** come from the land one stands in, with a color for each kind. Towns of all lands are safe.
- **Its towns:** `TownPlan` in the rules says from the seed where everything stands: a wall with a gate for each way that comes in, the places to work at around the square, houses along the ways, and outside of a gate the shrine with a second forge, workbench and brewing table. `Towns.cs` puts that up from 420 m on, a little in each frame, and takes it away beyond 560 m. They wear Dawnwick's houses. Everybody may use what is there.
- **Leyline travel:** whoever has stood within 4 m of a shrine can travel to it from any other (E). It takes 5 seconds of standing still and 10 motes, paid when the leyline takes one. A step or a blow breaks it off, and it takes nobody who is in a fight, Hunted by a faction, or followed by a patrol or a raid. `LiveTravel.cs` has the rules, `Traveling.cs` the rest, and the numbers are `spec.leylines`. The shrines are kept with the life among the things it has met, so no save format changed.
- **Test the towns:** `-- --towns` walks through every gate of every town, up to every place to work, and travels from shrine to shrine. `-- --town-shots=FOLDER` takes pictures.
- **Their people:** every town of the seed keeps 21 posts filled. `data/people.json`, `towns`, says which posts there are, where each works and whom they are close to, who runs the town, and how long the lists of names and voices are; what everybody says is in `strings.en.json`. `Townsfolk` in the rules picks who holds a post from the seed. `People.Holder` and `People.Now` give the person; `ContentSet.People.ById` only knows the post. `TownDay` says where each one stands by day, in the evening and at night, and finds the ways around everything that was built.
- **Growing the lists:** never remove or move a name, a voice or a line of news. Add at the end, raise `lists` by one, and give every size a second number. A life keeps the number it was born with, so nobody it knows turns into somebody else. `TownsfolkTests.NobodyTurnsIntoSomebodyElse` watches over it.
- **In the game** `Folk.StepTowns` lets a town's people in, one per frame, from 160 m on, and out again behind the player. `Life.Towns.Here` is the town whose gate, guards and traders the player deals with. Each town shuts its own gate, for whoever its own rulers can't stand or whoever its guards were after.
- **Their quests:** `data/quests.json`, `towns`, has 22 templates. `Errands` in the rules fills them from the seed with the town's own people, creatures and places, so a quest is the same for everybody in a world. Its id is `TOWN.TEMPLATE`, and `Quests.Of`, `Find` and `Words` know both kinds. The town's clerk shows the list of the day (`Life.Towns.Today`): up to 4 quests and 4 small tasks. A finished task rests for 7 days, a finished quest doesn't come back. `ErrandGround` looks for the places outside the town: level and dry, in the town's own land, away from camps, roads and each other, and with a way on foot from the gate. That takes a third of a second or so for a town, so `TownQuests.cs` starts it beside the game from 500 m on. A quest whose place wasn't found is not offered. Foes stand there while the player is within 220 m, and the save part `errands there` keeps them.
- **Changing a template:** what an errand in a saved world asks for must stay the same. `ErrandTests.AQuestStaysWhatItIs` watches over it. A new template goes to the end of the list. Texts are in `strings.en.json`, `errand.*`, with words in braces that the seed fills in.
- **Test the quests:** `-- --town-quests` plays the first step of every template in every way it can be done, looks at the list of the clerk and saves in between (2 minutes). `--only=IDS`, `clerk` or `saving` does a part of it, `-- --town-quest-shots=FOLDER` takes pictures.
- **Their raids:** every town is raided every second day, half of them on the days in between (`Raids.On` with a town). Only the town within whose bell the player is (160 m from its wall) rings it and is played out. Everywhere else the guards hold and nothing is worked out. Nobody comes sooner than 60 seconds after the player did. `TownDay.Raid` finds the ground: a gate, four places in a row before it, and up to 72 m of open land for the raiders. A town without such ground (15 of 2,656 in 400 worlds) is never raided. Who raids which land is `townRaiders` in `data/quests.json`. The captain and three guards go to the gate; if one of them is dead the next guard takes the place. A raid that is on, and the last one of each town, are kept in the save part `raids`.
- **What can be stolen there:** six places with goods and four boxes in each town (`theft`, `town` in `data/factions.json`), beside whoever they belong to. `TownDay.Wares` says where, apart from people and benches, so that the key means one thing at a time.
- **Test raids and goods:** `-- --town-raids` lets every town be raided and takes everything that lies about once (10 minutes). `--only=raids,part,saving,away,champion,goods` does some of it.
- **The bounty board:** it hangs with the quests, on the board in Dawnwick and with the clerk of every other town (`Bounties`, numbers in data/quests.json). Every seven in-game days it shows up to three Elites or Champions that live in that land anyway, drawn from the twelve nearest to the town that this life was never paid for, and beside them the boss of the land. It says their rank, level and area; of a boss only the land. The targets taken on are on the map, and the nearest one is in the corner of the screen.
- **What counts:** beating the target, letting it go when it gives up, or taming it. Any clerk pays, once for each target in a life, and a quarter more to whoever is Trusted by the Slayers' Lodge. If it falls without the player, the board shows another. In a few worlds the Sunfields hold fewer than three, and Dawnwick's board is that short.
- **Test bounties:** `-- --bounties` takes one on in every town, finds it, beats it and is paid (1 minute). `--only=thornwick,faster,saving,boss` does some of it.
- **Test the people:** `-- --folk` walks up to every town, looks at noon, evening and night, talks with sixteen people in each, trades, and brings the guards of one town out. `-- --folk-shots=FOLDER` takes pictures.
- **Its bosses:** a boss wakes with its lair like any group. `Lair.cs` shows what its fight (`BossFight` in Soulbound.World) says: marks on the ground with the spots that are safe, burning ground, helpers and what stands there. `Lairs.cs` steps them, tells the player what counts, and saves a fight in a part of its own. What a boss called is never saved, by the `Keeper`; it comes anew when the fight is picked up again. The bodies are stand-ins (`LairShapes`).
- **Test the bosses:** `-- --bosses` or `--bosses=ID,ID` fights each boss of a world through its three parts, opens it, saves in the middle, leaves it alone until it is whole again, beats it and waits until it returns. Which bosses there are is up to the seed: the usual one has nine, `--world=5` has Riftborn, Cloudbreaker and Lamplighter, `--world=3` the Glass Wyrm. `--boss-shots=FOLDER` takes pictures.
- **Practice fights** without the game are in `BossFightTests` and `Pit.cs` of Soulbound.World.Tests: computer players on a flat floor.
- **Its dungeons and caves:** three dungeons in each land and up to ten caves. The first is one of the land's areas. The others stand where leylines knot, in level ground that `WorldGround.FindKnots` lays far from everything else, always where one can walk to from a road or trail. No path leads there, so they are found by their ruin. The danger around them says which core they have (`wildCores` in `data/areas.json`), and the seed deals out their names (`dens` in `data/lands.json`). Three more knots in each land have level ground and a name (`PlaceKind.Knot`), and a door once a core has grown there. `DungeonPlan` in the rules says from the seed where the rooms are, who is in them and what grows there: 5 rooms for a Shard core, 9 on two floors for a Crystal, 16 on four floors for a Heart. The numbers are `rules.dungeon` in `data/areas.json`. `Doors.cs` puts the doors into the land, and the words over them say how strong everybody inside is. `Den.cs` builds what lies behind one while the player is inside, 700 m under its own door, in plain walls. Only one is ever there (`Delving.cs`).
- **Cores grow and break:** another core grows in every land every seven in-game days until it has had six (`dungeonGrowsEveryDays` in `data/lands.json`). `Cores` in the rules works that out from the world's age alone, so nothing is saved for it. Whoever is in a land reads that one grew, but not where. Its ruin comes up while the player is more than 160 m away, and only then can it be found. A broken core still counts among the six, stays dark, and gives the whole land 5% more of its aspect for the rest of the turning (`brokenCoreLifts`), never more than the 1.8 that holds inside dungeons. The ruin under Dawnwick's fields has no aspect, so breaking its core changes nothing above.
- **What happens in them:** `DenState` remembers who is missing from which room, whether the chest was opened today and whether the core is broken. Rooms fill again once a day of the world, never around the player or one door away. The chest holds something once a day, and the core can only be shattered while nobody is left in its room. The save keeps all that as a part of its own, `dens`, so no format number changed.
- **What the core does to the rooms:** `DungeonPlan` also says where the gauntlets are and which chambers and halls show the core's aspect; `DenRooms.cs` builds them and says what they do right now, `Delving.StepRooms` does it to the player. The numbers are `gauntlet` and `theme` under `dungeon` in `data/areas.json`.
  - **A gauntlet** is a room with two or three lines from wall to wall that burst one after another. Posts rise for 0.6 s first (longer with Foresight), then the line burns for 1.2 s and takes 12% of the health once, and can kill. A dodge gets past. Whoever waits for the right moment loses nothing. One is on the way on every floor but the last, and in half of the Shard dungeons. Nobody lives in it.
  - **Half of the chambers and halls** show the aspect: lava pools (as elsewhere), shallows that slow, pillars that stop arrows, gusts that push 2.5 m every 5 s, spore clouds (1% of the health a second), bright light, no lamps, or mana that comes back half as fast. Pools, clouds and pillars never stand on the way between two doors. A third of the groups is drawn from creatures of the aspect.
  - **All of that ends** once the core is broken, only the pillars stay. Nothing of it is saved.
- **Puzzles** (`DenPuzzles.cs`, twice): every side room that is no treasury has one, so some Crystal and most Heart dungeons. Either four stones have to be touched in the order that the far wall shows (a row of their shapes, from the lowest to the highest), or every plate of the floor stepped on exactly once. A mistake puts everything out and costs nothing. Then the chest opens, with what a Shard dungeon's chest holds, once a day like the other. How far somebody has come isn't saved, an emptied chest is.
- **Core Wardens** guard the cores of Crystal and Heart dungeons (`Kind.Warden`). Their heavy blow is made of the core's aspect. In a Heart a Champion of the land stands before the core itself, and the Warden in the room before it. Each chamber of a cave counts as a cave explored.
- **Test them:** `-- --dungeons` goes on foot through every room of one dungeon of each size and of two caves, lets one creature of each kind come after the player, opens the chest, saves, breaks the core and comes back a day later. `-- --dungeon-shots=FOLDER` takes pictures. `-- --rooms` (or `--rooms=8` for another world) goes through four gauntlets, straight on and waiting, stands in a room of each aspect, breaks its core and solves a puzzle of each kind; `--room-shots=FOLDER` takes pictures. `-- --den-fights=1-20` lets the test player, a level 9 Human in fine gear, clear a Shard dungeon of another world on each try and prints a `DEN` line; add `--weapon=bow` or `--spells`, and `--plain-dens` for the same dungeons without any of this, to compare.
- **The map** opens with M, or Start on a gamepad. North is up, which is -Z, and east is +X. The wheel zooms and dragging moves it. Only the land of birth is on it at first; others appear when one walks into them. A town that was reached names the next towns by road or ferry, with direction and minutes (`LifeMap`). It never shows bosses' lairs or anything secret. The strip at the top of the screen is a compass.
- **The Underdeep** lies beneath the map, in worlds that have one. It is a land of its own: a sloping floor, one river from wall to wall, the town Deephold, a ceiling 12 to 70 m up with pillars, glowing crystals instead of a sky, and no weather or time of day. In the numbers it lies south of the map (`WorldGround.DeepFrom`), so ground, creatures, finds and saves work as everywhere, and `IsDeep` and `Roof` say what is different. `Depths` in the rules makes it from the seed. The land above is the same with and without it, so the land's version didn't change.
- **Three ways down:** a cave mouth in each of three lands, with a tunnel of 190 m behind it, 18 m deep, which comes out at the place below that is nearest to it. The tunnel is a `DungeonPlan` without creatures and can be walked from both ends. Leylines lead to Deephold's shrine and back.
- **Its map** is a second sheet, which shows once one has been there. The map opens on the sheet one is on.
- **Against its dangers** (rockfall and darkness) it takes a Torch: 1 oak and 1 linen make 3, for 8 coins each at every merchant. It burns for 40 minutes, also helps in the Hollow Barrows and the Riftlands, and nobody with a light stands in the dark, so no sneaking bonus and no Shadow Meld. Using a torch again, or deep water, puts it out.
- **Test it:** `-- --underdeep` goes down and up all three ways on foot, travels by leyline, turns the map over, meets creatures, gathers, lights a torch, saves and runs against the walls. `-- --underdeep-shots=FOLDER` takes pictures.
- **Its ferries:** `WorldBoats.cs` in the rules finds a shore near each town for every ferry of the map, lays a trail there and a jetty out to deep water, and draws the boat's line over the water. `Boats.cs` puts up jetties, boats and wrecks in plain boards from 420 m on. At the end of a jetty E pays 5 coin and boards; everybody may, also those whom a town keeps out, but nobody in a fight. `Sailing.cs` has the ride: one minute on deck, however far it is (`spec.boats`). The boat goes 9 m/s at most, so a long way turns dark in the middle and light again near the other shore. Nothing attacks and nobody falls off. A save on the way wakes them at the jetty they paid for.
- **The lair in the sea** is a ring of nine rocks in shallow water around 7 m of deep water, with three wrecks at its inner edge, so nobody has to swim. A boat goes there from a second jetty near Gullhaven. Its fare covers both ways, so the way back is free. The Leviathan itself isn't there yet.
- **Test the boats:** `-- --boats` walks out on every jetty of a world, tries to board without coin, sails every line in both directions, walks ashore and around the ring, and saves in between. `-- --boat-shots=FOLDER` takes pictures.
- **Test all that:** `-- --places` walks into every land, gathers, is struck by a danger, reads the map and saves in between. `-- --map-shots=FOLDER` takes four pictures of map and compass.
- **Test the speed:** `--headless -- --journey=150`, without `--fixed-fps` and with nothing else going on, runs along the roads for 150 s with everything that lives there and says how long the frames took. The longest was 15 to 25 ms in the cloud, without drawing.
- **Test the land:** `--headless --fixed-fps 60 -- --world=4 --wide` walks Dawnwick's exits, the longest road and five trails, and stands at every town and boss. `--every-way` walks all roads and trails, about 10 minutes. `--only-joins` stops after the exits. `--bridges` crosses every bridge from both sides, about half a minute for each world. `--way=PLACE` walks only the ways to one place. It fails if anyone gets stuck, has to swim, falls through or walks too long, and it prints the longest frame. `--wide-shots=FOLDER` takes pictures (`--only=patch_high,valley,rimehold,rimehold_foot,bridge1`).

## The dangers of the land

The rules are in `Hazards.cs` and `LiveDangers.cs`, the numbers in `spec.hazards` and `spec.environmentalDangers`. The Sunfields have two: lightning, which strikes a spot, and heat, which creeps in. At danger tier 1 one comes about every fifty hours of play outdoors, so use `--dangers` to see them, or start the game with `--danger=lightning` or `--danger=heat`: then one comes every few seconds, and nothing is saved.

- **Lightning** marks the ground where you stand, and a caption counts three seconds. Whoever has left the circle by then is not hurt. The circle reaches 3 m from where you stood (`assumed.liveDangers.spotMeters`), because the spec gives no size. Its edge is violet and stands up out of tall grass.
- **Heat** takes thirty seconds and can't be sidestepped. The body flushes more and more often. The town or the wayshrine stops it in time.
- **A fight** holds back a hazard that hasn't begun, and stops the heat where it is. The caption then says that it waits.
- **What it costs:** a tenth of full health, past guard and armor, and the same again after each twenty minutes of play. Nobody rests until the town or the ground around the old wayshrine ends it; a revival or an evolution does too. It can end a life, and then no killer is named.
- **Indoors** nothing comes, and a dungeon counts as indoors.
- **The dice** are their own and are saved, so a fight falls the same with and without them.
- **What isn't there yet:** preparing for it (the Cooling Draught comes with crafting), campfires, sounds, lightning only in bad weather, and other regions, which first must say which of the twelve kinds of land they are.

## Things to carry

- **A life begins** with a Standard weapon of the player's choice (sword, warhammer, spear, bow, wraps, or a staff or wand of Flame, Tide or Radiance), a leather jerkin and no coin. A Slime holds nothing until a later form, and strikes at a sword's pace until then (`ownBlows` in `data/races.json`). Everything stays behind when the life ends.
- **Weapons** differ in pace, power, reach and Will (`data/items.json`). A bow shoots 25 m, and there are always arrows. A quarter of the armor counts for nothing against a warhammer, whose third blow in a row throws the foe off balance. Bruisers such as the Dire Boar and the Knight stand firm against some of these: a Common one is thrown by every second, an Elite or Champion by every third (`assumed.liveCreatures.bruiserStaggersEvery`). One that stands open after a heavy blow of its own is always thrown, and so is anyone by a parry. A skill that staggers isn't withstood either, but it holds shorter each time. A staff or wand makes the bolts of its aspect 1 mote cheaper. Two one-handed weapons strike faster and a little lighter. The skill bar and the guard work with every weapon.
- **Armor:** light, mail and plate, and robes. Mail and plate slow the wearer, and some spells come apart in them. A shield goes in the second hand.
- **Quality** multiplies blows, techniques and armor, never spells. **Wear:** a weapon lasts 9,000 seconds of blows that land, and armor 200 times the wearer's health. A broken weapon still strikes at 80%; broken armor protects nothing.
- **Finds.** Every defeated creature leaves coin. Beasts and monsters may leave a material, people may leave worn gear, and magic ones a crystal. Chests and the core hold more.
- **Weight.** Over the limit there is no sprint and no dodge. What would go past one and a half times the limit stays on the ground, and so does what the player lays down. It can be picked up for one day of the world, by when the creatures there have returned. Coin always comes along.
- **Belongings** (I, or Back on a gamepad) is the page for all of it. **Market stalls** in Dawnwick sell common gear and materials, buy at two fifths of the price, and repair.
- **A weapon's card** says how hard it strikes and how often, in the bag and at the stall.
- **Not yet:** light and heavy armor's extra Will waits until techniques carry intents.
- `src/Soulbound.Rules/Items.cs` knows what things are, cost and do (`Outfit`, `Loot`, `Merchant`), and `LiveGear.cs` is what a player does with them. The numbers are in `spec.items` in `data/config.json`. In the client, `Carrying` ties it together, `BagScreen` is the page and the stall, `ArmScreen` the first weapon, `Piles` what lies on the ground and `Held` what is seen in the hand. Weapons other than the sword are a few plain shapes for now.
- **A life without things** (`Belongings` is null) fights exactly as before there were any. The simulator uses that, except in its shared world (see "Gathering and crafting").

## Gathering and crafting

- **24 spots** in the Sunfields and one dungeon room give herbs, iron, oak, flax, fish and food. Taking one takes 3 seconds beside it. Moving or a blow breaks it off and nothing is lost. It grows back after two days in the world (80 minutes). 10% also give a shard. Herbalism, Mining and Fishing give a second unit 20% of the time, and Mining raises the shard chance to 15%. `Growing.cs` has the places.
- **Stations** stand in Dawnwick: a forge (metal), a workbench (wood, leather, cloth), a brewing table and a cooking fire. A second fire burns by the wayshrine. Another forge, workbench and brewing table stand outside the north gate, past Nan Sedge's stall, for those whom the town keeps out. A Dwarf needs no forge (Deep Forge): their page of things has a button that opens the forge's page wherever they stand, with the same time, materials and odds. `Stations.cs` has the places.
- **Work** takes a minute per unit of material and goes on while the player stands there, with the page open or closed. The world doesn't wait: potions wear off and hunger comes. Walking away or a fight stops it. What is done is kept, and the next time it goes on from there. The materials are spent when a piece begins.
- **How good it gets:** without the craft's skill everything is Crude. With it, a piece comes out as its material aims for (75%) or one lower. The best a craft rank can aim for goes up with the rank, which is the total mastery of all craft skills. One unit of a better material in a Common piece is a gamble: 55% one better, 10% ruined. The page shows the odds and what each result would do before anything is spent.
- **Recipes:** everyone knows the Common ones. Those for Fine and better are learned from a dungeon's chest (10%), at once. Teachers come later.
- **Potions:** besides the draughts, Swiftness (speed), Iron-skin Tonic (armor), Smoke Bomb (foes within 5 m lose the player for 4 s), Unseen (10 s, or until anything that harms) Sleep Pollen (the nearest foe within 5 m for 6 s) and three against the dangers of a land: they come half as often for 40 minutes, and a hit doesn't go on hurting. The Cooling Draught is for hot lands, the Warming Draught for cold ones, the Antidote for the Verdant Deep and Gloamfen, and it ends poison too. All share the 30 second wait. Hiding never ends or wins a fight. A better potion is stronger, or lasts longer if it has no strength.
- **Food:** any two different ingredients make a dish. The first one decides what it helps for a day: meat health, fish motes, plants rest. Only one meal counts at a time. After three days of play without food, someone is hungry and rests half as fast, and nothing worse. Constructs, spirits and the undead never are.
- **A spell in a weapon or shield.** Whoever knows a spell finds "Set a spell into an item" on the page of the station where that item is worked on (metal at a forge, wood at a workbench). Choose the item, the spell and an aether crystal: a shard holds a spell of power 8, a crystal 22, a heart 36. The work takes 3 minutes beside the station, and the crystal is only spent at the end. The item then casts the spell 3 times without motes, 6 times if its maker knows Enchanting, which 10 such works teach. It goes on the skill bar only where the player puts it, on the Skills page: it never pushes anything off. After one charge, no item works for 30 seconds. Charges fill up in the hand on a leyline (100 seconds each, and every wayshrine of the Sunfields stands on one) or from the player's own motes on the page of what they carry. A cast that is broken off keeps its charge. A broken weapon casts nothing. A charge has the spell's own strength, and it teaches its user nothing.
  Better crystals and more charges wait for whoever knows Enchanting. `LiveImbuing.cs` holds the rules in a fight, `data/imbuing.json` the numbers, `EnchantScreen` the page.
  Measured in the dungeon with 20 paired seeds, a fighter without magic who fills it between fights: 4 charges used in a run (150 seconds) and no clear effect on the health lost, with Ember Bolt, Flame Burst or Radiant Burst in the sword.
- **Runes.** Fine items have one place for a rune, Masterwork two, Legendary three. "Carve a rune" on the page of a station takes an aether crystal and 3 minutes, and the rune stays for good: in a full item it takes the place of one the player picks. There are eight, and each adds 5 points to one thing: blows, spells, flow of motes, armor, speed, health, how near creatures must come to notice, and what spells do to the wearer. They add to the quality of an item and don't multiply it, the same rune twice helps once, and those on a broken item sleep. Healing spells and charges in items are not helped.
  Only a Dwarf who became a Runesmith can carve today. Runecraft grows from Enchanting and Scholarship, and Scholarship waits for books; the page says so. A Runesmith can also practice on plain wood for a shard. `CarveScreen` is the page, `Imbuing.Adds` what the fight asks.
  Measured in the dungeon with 20 paired seeds, with a rune in weapon, jerkin and shield against none: 20 and 20 runs won, and no clear effect on the health lost (-0.07 bars, 90% range -0.36 to +0.23).
- **In the bag:** eat, take a piece of gear apart for half of its material (a Goblin gets three quarters), and mend a piece with a repair kit of its grade in a minute.
- **The Revival Potion** (a wheelflower and a crystal) needs a Rare recipe, and the one dungeon so far only teaches Fine ones. It works on companions. Every quality of it does the same.
- **Waiting for what they need:** Calming Incense can't be made yet, because nothing it does is in the game.
- **A Grand Alchemist** finds "Brew it with another" on a potion's recipe, and picks the second one there.
- **A Gourmet** has a skill lent by each cooked dish they eat, and picks it on the dish's card in the bag.
- `Crafting.cs` in the rules holds recipes, odds and food, `LiveCrafting.cs` what a player does. The numbers are `spec.crafting`, `spec.gathering` and `spec.food` in `data/config.json`, and the recipes in `data/items.json`. In the client, `Working` ties it together and `CraftScreen` is the page. The plants and stations are plain shapes for now.
- **The simulator** finds, wears, repairs, crafts and sells gear in its shared world (`--phase 2`; `--off gear` leaves it out, `--set meat=0` or `repair-found=0` turn off one part). `SharedGear.cs` lists what it leaves out.

## A camp and a home

Only for whoever plays alone, in the world of a seed. The shared world follows later.

- **Fieldstone** lies around every rock: 2 to 4 pieces, 3 seconds, no tool, no experience. The rock stays, and there are new ones after two days in the world. Merchants don't buy or sell it.
- **A camp** takes one oak and 5 seconds, from the page of things. One can cook at its fire, and rests half again as fast within 6 m of it. It isn't safe ground. There is one at a time, and it is gone after a day in the world with its owner more than 60 m away.
- **A claim stone** (10 Fieldstone and an aether crystal, at a workbench) makes 20 m of ground one's own. No spot is marked: the land is asked as it is, so every world has room and the same seed always gives the same answers. The ground has to be dry and level within 4 m, without a road, 60 m from where creatures live or the foes of a town's errand can stand, 40 m from towns and other places, and 300 m from dungeon cores and the ends of leylines. If it won't do, one plain sentence says why.
- **Choosing a place:** what will stand there is shown see-through before the player, green or red. The wheel (or the keys for weaving and the Skills page) turns it, a click sets it, Escape leaves it.
- **A house** takes 6 oak, 20 Fieldstone and 1 iron. Hold the use key beside its ground to build, 5 units a minute. Letting go, walking off or a blow stops it, and what is done stays done. It has a chest, rest is twice as fast in it, and no wild creature walks in. Soldiers and raiders never appear in the yard.
- **A workshop** takes 4 oak, 10 Fieldstone and 2 iron, one for each home. The page at the claim stone asks for its craft first: Smithing brings a forge, Tailoring, Carpentry and Trap Making a workbench, Alchemy a brewing table. Cooking isn't offered, because a dish never comes out worse. Everything that station can do works there, and safe work in the chosen craft comes out one step lower 15% of the time instead of 25%. That needs the craft's skill, and daring work gains nothing. The page of the station shows the better odds. The craft can't be changed later. While the upkeep isn't paid, nobody can work there.
- **Two farm plots and a garden** take 1 oak and 5 Fieldstone each. A plot has four beds for food plants: one plant in a bed is three after two days in the world (80 minutes of play). The garden has two beds for common herbs: one becomes two after three days. The use key takes what is ripe, or opens the page to plant something. Both happen at once, only in peace. Each ripe bed teaches as much as picking one such plant in the wild, but nothing that counts wild plants counts it, and no shard comes with it. Ripe plants wait, and what is too heavy lies on the ground.
- **A beehive** takes 1 oak and 2 Fieldstone. One honey comes every day in the world, and three fit in it.
- **A pen** takes 2 oak and 5 Fieldstone, and holds three tamed beasts. They don't get hungry there, take no place among the companions, and neither fight, guard nor carry. Its page is at the gate. One that is ridden, in a fight or fallen can't be left there, and neither can a golem or the beast that joined a Beast Friend by itself. Taking one along again needs a free place at one's side.
- While the upkeep isn't paid, nothing can be planted or taken, and beasts in the pen get hungry as anywhere else. They can always be taken out, even once the ground is lost.
- **On the map** the home is a small house with its name, and beside the map stands which way it lies and how far. Once the ground is lost it is gray, because the chest can still be emptied.
- **Upkeep** is 5 coin and one oak or Fieldstone for each day in the world, up to seven days ahead, paid at the claim stone. The game warns when a day is left and when it isn't paid. While it isn't, the house and the workshop give nothing and the chest only gives back. After seven unpaid days the ground is lost, and the chest still gives back what lies in it. Days are those of the life's own play, so nothing is lost while the game is closed.
- The home ends with the life, because its world does. The Drift names it once.
- **How long it takes:** a claim stone and everything a homestead can have need 62 Fieldstone, which is about 21 rocks: 5 minutes at a run, and 14 minutes of building, beside the coin.
- `LiveHomes.cs` in the rules holds what it costs and gives, `BuildGround.cs` in `Soulbound.World` where the land allows it, `Homes.cs` and `HomeScreen.cs` the game's side. The numbers are in `data/settlements.json`, the buildings are plain stand-ins.

## Status effects and healing

- **Fifteen effects** are in `spec.status` in `data/config.json`, for creatures and players alike. A skill or a creature names the one it causes with `inflicts` in its data, and pays for it out of its power. Control effects (heavy slow, bind, blind, sleep, fear, stun) last 100%, 50%, 25% and then not at all, until 15 seconds pass without one. A Champion shakes them off in half the time. A stagger by a skill or a technique is on the same timer: 1.2, 0.6, 0.3 seconds, then "Stands firm", on a Champion too (`Ailing.Stagger`). A parry, a broken guard and a weapon's last blow always hold for the whole time and don't count.
- **Who causes one now:** Ember Bolt and Ember Touch burn, a sword's third blow bleeds a foe that isn't bleeding yet, Frost Grip slows, Light Flare blinds foes within 5 m, and the Rune Guardian slows whoever it hits. The other effects work in the rules and wait for the skills and creatures that cause them.
- **On screen** each effect has a sign and its name, over the foe's health and under the player's, so color is never the only clue.
- **The belt** goes through the draughts and bandages in the bag, one at a time. A draught takes a second at a slow walk and gives 30% at once. A dodge breaks it off and costs nothing. Then no potion works for 30 seconds. A bandage gives 10% over 10 seconds and ends bleeding, but only out of a fight. Stalls sell both.
- **Rest** begins 8 seconds after the last blow, given or taken. A burn or a bleed on a foe counts as a blow.
- **Mend** is a fourth woven spell that heals only its caster. It is built but not offered (`offered` in `data/skills.magic.game.json`), because it made the dungeon clearly easier. `--knows=mend` starts a life with it.
- `Ailments.cs` holds the effects themselves, `LiveAilments.cs` what they do in a fight and `LiveHealing.cs` healing and the belt. In the client, `Mending` shows them.

## People

- **Thirty people** live in Dawnwick (24) and on the farms (6). They work by day, meet in the evening and go home at night; the guards, the healer, the innkeeper and the trader at the gate stay out. Where someone is follows from the world's hour alone, so it is never saved. The Crown and the Temple each have three possible leaders, and the world's seed picks one.
- **Talking** (use, in peace) opens a page while the world waits. Pass the time of day, ask for news, ask what they really want, or give a gift. Small talk shows their three traits one by one.
- **A request** can be put in seven ways, with the chance on each button. Words that fit a trait add 15 points, words that offend one take 15. A lie is harder and remembered if caught. A threat counts levels instead of friendship, and is always remembered. Nobody can threaten a child. Each request can be tried once a day with each person, and the result is saved before it is shown.
- **Regard.** A person keeps their 8 strongest memories of a life. From 5 they are a friend, from 20 a close friend, and at -10 or less they are an enemy, who answers a request only to a threat. Small talk and gifts can mend that. News goes round Dawnwick in a day and reaches the same faction's people elsewhere in three. What someone only heard counts 2 at most, and plain talks aren't news. The next life starts as a stranger.
- **Who isn't welcome in Dawnwick** (Goblins, until they are Hobgoblins) is turned away by everyone inside. The trader at the gate and the people on the farms talk to anyone.
- **What it teaches:** every request counts as social, a lie also as deceit and a threat as cruelty. That is what makes the Human's Noble form possible.
- **Not yet:** guards who help you in a fight of your own. Blows pass by people unless you choose to attack them (see below).
- `data/people.json` says who they are and holds every number; what they say is in `data/strings.en.json` under `person.`, `trait.` and `ui.talk.`. `src/Soulbound.Rules/People.cs` decides everything (`People` for opinions and chances, `LiveCombat` for talks and gifts). In the client, `Folk` places them and finds their ways, `Talking` ties it together and `TalkScreen` is the page. They wear the Human's body in the color of their faction until they get their own.
- **Some lines state a rule of the game** (what a stall pays, how a broken blade cuts). The test `WhatPeopleSayAboutTheRulesIsTrue` names each line, and fails when the rule changes.

## Standing with the factions

- **Twelve factions** each think something of a life, from −100 to 100, in six steps: Hunted, Hostile, Wary, Trusted, Honored and Sworn. The page "Where you stand" in the bag shows all of them, with their friends, their feuds and any price on your head.
- **At birth** it follows the race, plus what the soul's earlier lives left behind. A quarter of what a life's deeds changed is passed on, up to 50, and a quarter of the older rest fades first. No life starts below −59, so being Hunted always takes deeds of this life.
- **What changes it now:** defeating or sparing a creature that attacks first within 150 m of the town (+1, three times a day, up to +30), a gift (+1), a lie that is caught (−5), a threat somebody else sees (−3), striking a member of a faction (−5 once a fight), killing a guard (−10) or another member (−20). Half of it, turned around for feuds, goes to the faction's friends and foes, one step far. People within 15 m see it. The dead tell nobody. Fighting back against someone who came for you never makes you Hunted by itself.
- **The town** is closed to anyone the Crown is Hostile to, whatever their race. The Battlemage attacks them if they stay, the stalls refuse them, and the trader outside the north gate still buys, sells and repairs. She only turns away the Hunted.
- **Prices:** a tenth more for goods and repairs while the Crown is only Wary, the listed price from Trusted on. Selling always pays two fifths.
- `src/Soulbound.Rules/Reputation.cs` holds the rules, `LiveStanding.cs` what a fight does to them, and `data/factions.json` the values. In the client, `Standings` watches and tells, and `StandingPage` is the page.

## Amends, fines and losing somebody

`Amends.cs` and `Losses.cs` hold the rules, `AmendsTalk.cs` adds them to the talks. First values, not yet played.

- **A wrong** is a lie that was caught, a threat or a broken promise. Each is kept on the life with what it really cost with each faction (`LifeState.Wrongs`).
- **Making it right.** From the next in-game day on, the person can be asked how. They want twice what the damage was worth, at 10 coin a point: 100 coin for a lie, 60 for a threat, 200 for a broken promise. Or they want a small job without a fight, which the world's seed picks and which pays nothing else. Then the memory weighs nothing any more, and half of the lost standing is back with every faction that lost some. Factions that gained by the wrong lose that again, so nobody can climb by lying and paying for it. People listen to this even in a town that is closed to the player, but not while their faction hunts them.
- **A fine.** If a guard within 15 m sees a threat that cost standing, he comes when the talk is over: 10 coin for each point lost, or a day outside the gate. Paying gives half of the standing back. The person still has to be asked. Races the town keeps out anyway lose nothing by refusing.
- **Forgiven by a faction.** Whoever cost themselves standing, was Hostile and becomes Trusted again. Three counters wait for races that come later: `people_made_right`, `factions_forgave` and `last_words_told`.
- **Losing somebody.** `close` in `people.json` says who is family or a close friend of whom, always both ways. When one dies, the others mourn for three days and give no work, and promises to them wait. Whoever knows that the player did it takes 30 off their regard: those who saw it at once, the others when the news reaches them. If nobody saw it, nobody is blamed. Last words go to somebody who was close, or to the gravekeeper if nobody is left. A killer gets no thanks for them, and it counts for no deed.

## Attacking people

`Attacks.cs` holds the rules, `Attacking.cs` puts them in the world. First values, not yet played.

- **It always takes a choice.** "Attack them" is the last thing that can be said in a talk. It lists what it costs and asks once more, with No selected. It isn't there for children, in the temple and its garden, within 10 m of a shrine, during a raid, or while the Peaceful Vow is kept.
- **How they fight** follows from their own level: like a lesser creature, from 10 like a common one, from 15 like an elite one. The brave and those from level 10 fight back, the others run for a guard. A `Creature` stands in for them while it lasts (`Main.TurnInto`), and they walk back to their day afterwards.
- **What it costs.** The first blow somebody sees is a wrong like any other, 5 with their faction, and a guard asks for the fine in the middle of it. Strike on, or strike again, and the guards within 40 m come until the player is 60 m away or falls, and the gate is shut for a day. Burning and bleeding are no second blow. A blow nobody saw is told by the one who was struck, once they are out of the fight. A death costs 20 more, 10 for a guard, and 5 points of cruelty unless they came at the player first.
- **What it gives:** nothing. No experience, coin, loot, skill, mastery, kill or mercy.
- **A companion** leaves whoever you attack alone, because its bite would count as your second blow. It bites guards who come for you, and patrols.
- **The dying** lie there for a minute and have a word for somebody they loved.
- **Somebody new** has the post after three days, or the next morning for the innkeeper, the healer and the gate trader, whose stall goes on in between. The world's seed picks one of 400 names, with 8 ways to talk. They know nobody. `People.Now` says who has a post, `People.Was` who had it.
- **In a raid** there is nobody at a dead guard's post. With no guard left, the raiders go after 45 seconds, and no town is lost.

## Stealing

`Theft.cs` holds the rules, `Thieving.cs` puts them in the world, and `theft` in `data/factions.json` lists the twelve places and eight locked boxes. First values, not yet played.

- **Hold the key** at a basket, a box or a pocket: 2 seconds for goods, 8 for a lock (3 with Lockpicking), 1 for a pocket. Letting go, moving, a blow or an alarm stops it, and then nothing was done. The words over it always say how many people see you.
- **What is there** depends on the world's seed and is back after two in-game days, a pocket after six. A box also holds 3 coin.
- **Seen** by anybody with a name, it costs 5 with their faction and a point more for every 20 coin of worth, and the one robbed remembers it. If a guard sees it, they take it back and ask for the fine. The fine can't be paid with what was stolen. Afterwards it can be made right for twice the worth.
- **Unseen** it costs nothing. The owner only says the next day that something is missing. "Unseen" means that no witness and not the one robbed saw it, so nothing taken from your own fight counts.
- **The camps' boxes** belong to nobody. They count for Lockpicking (20 locks), but not as unseen thefts.
- **Pockets** of people who are awake need Phantom Thief (Lockpicking and 20 unseen thefts), from behind or beside. In town they are only offered while you sneak, so a talk never turns into a theft. Whoever is approached that way doesn't look up. Raiders, bandits and the like have a pocket too, and once it is empty they leave no coin.
- **Goblins:** a Goblin Sneak's dodge close past somebody takes their coin (from people of the town only if it began sneaking), and a Goblin Scrounger (30 unseen thefts) empties a foe's pocket in the middle of a fight.

## Being hunted

`Patrols.cs` holds the rules, `Hunting.cs` puts them in the world. First values, not yet played.

- **Once a day**, at an hour the world's seed picks between 8 and 20, the faction that thinks worst of a Hunted player sends people for the bounty: two soldiers from −60, three from −70, four from −80, and a leader with three from −90. Only in the open, more than 150 m from the town, never in a fight, a raid or a dungeon, never against a vow-keeper (a vow taken while Hunted or during an alarm gives no shelter until that is over; `LiveCombat.TakeVow`, which nothing in the game calls yet), and not in the first five days of a life.
- **They come** from 60 m away with a word about how many and from where, go to where the player was last seen, and look around there. After 90 seconds without a sight of the player they give up for that day. Running away worked in 119 of 120 tries, but these soldiers are level 1: this is to be measured again once patrols get their levels from the regions. The town, the gate stall and a dungeon end it too.
- **Falling to them** pays the bounty: the faction's opinion goes to −59, also if somebody helps the player up. That jump doesn't count for the legacy. Beating them costs nothing more and pays like other foes of their kind.
- **Guards** go for whoever the Crown hunts within 15 m. Within 6 m of the trader outside the north gate nobody does, so there is a way back: she has one small job a day for the Hunted, and nothing else.

## Quests, promises and lessons

- **Where they come from.** The board in the square offers up to 4 quests and 4 small jobs a day, picked by the world and the day. The gate trader has small jobs for those the town keeps out, and the giver tells you more. A gold mark stands over a giver, a blue light over a place. You hold 3 at most (the bag has a page for them). What a quest is worth follows the danger of the place, at most one tier above your stage.
- **Every step has more than one way**, and at least one is without a fight. A quest ends with a choice between two endings, which is saved before its result is shown.
- **What a faction thinks** decides what it offers and how much you earn with it: 1.5 times for an ending the giver's faction likes, half for one it punishes. Only the first quest of a day pays coin for each faction. Small tasks always pay.
- **A promise** makes the standing 1.25 times as much. Giving up a quest costs 3, breaking a promise 10, and the giver remembers it as a lie. If somebody else made it impossible, nothing is lost.
- **People you bring** walk at your pace, wait while you fight or are more than 45 m away, and have 100 health per tier.
- **Foes of a quest** wait where they are until you strike or speak. They give loot and experience once.
- **Lessons:** a teacher of a faction that trusts you counts what you do toward one skill 1.25 times for a day of the world, for 50 coin. It never hands out the skill.
- `Quests.cs`, `LiveQuests.cs` and `Lessons.cs` hold the rules, `data/quests.json` the quests. `Questing.cs` puts them in the world, `QuestTalk.cs` and `QuestScreen.cs` show them.

## Raids on Dawnwick

- **The bell** rings 5 minutes before goblins come down the north road, every second day between 10 and 17 o'clock. From Stage 3 a captain leads them, and every tenth day a Death Knight with skeletons.
- **The guards win alone**, and no town is lost. Helping for at least half an even share, by blows, by guarding or by dressing wounds, counts as having defended the town: the Human's Hero needs it.
- **Raiders stop at the gate** and never go after someone who keeps the Peaceful Vow. Once the host is beaten, its leader turns back after 20 seconds unless you fight him. If you are far away or under the ground, the guards hold without you.
- **Someone at work** at the forge, the workbench or the brewing table outside the gate is out of the raiders' sight and can go on working.
- **Hiding** from raiders with a Smoke Bomb or an Unseen Potion sends them back to the guards. The same goes for a quest's raiders and whoever walks with you. A raider asleep from Sleep Pollen harms nobody until a guard's blow wakes it.
- `Raids.cs` holds the rules and `Raiding.cs` the bell, the posts and the fight.

## Foes who give up

- **Under a fifth of its health** a foe that can think kneels, drops its weapon and waits. One press of E lets it go: it leaves half its coin and runs. Three in ten fight on instead (`fightsOnChance`): "Fights on" shows over them, and they don't give up any more in that fight. Named people and whoever a quest is about always give up. Beasts fight to the end. Only a beast that a quest is about runs, because letting it go is one of the ways, and it has got away after 24 m. Wisps, constructs, mindless undead, guards at their post and leaders never give up.
- **Letting it go** counts as sparing it, gives the same experience as beating it, and no loot. It stays away for one day of the world. One that gets no answer until the fight ends slips away with its coin, and was spared too.
- **Silver Tongue** ends a fight the same way before it has begun: near a foe that nobody has hurt, E says how likely it is to listen, and two seconds of talk decide (`Words.cs`). It kneels too, and waits for the same word.
- **Striking it down** is cruel. For the first second after it gives up, blows that were already on their way do nothing, and a swing that also reaches a foe who still fights spares it.
- **Karma counts deeds:** one mercy a day for sparing a thinking foe, and once a day two points of cruelty for killing one that had surrendered. The soul light shows both.
- `LiveSurrender.cs` holds the rules, `spec.sparing` and `spec.karma` in `data/config.json` the values, `Mercy.cs` and `Creature` show it.

## Magic

- **A first spell** is woven by hand. The Weaving page (C, only in peace) shows twelve bolts, what goes into each, what it costs and how well it holds. Five are open to anybody; the seven compounds take magic rank 2. Pick one and cast it: by hand it takes 1.5 seconds, and after 5 finished casts it is a skill that takes 0.35. A blow or a dodge breaks a cast off, which costs nothing and doesn't count. The cast needn't hit anything. Changing to another spell keeps the casts already made.
- **The bolts** cost 5 motes each, the number of motes in their weave: **Ember** (6 at once and 2 more as a burn over 4 seconds), **Tide** (6, and pushes about 2 m) and **Radiant** (8).
- **Motes** are the blue bar. They flow back at 1.5 a second times how dense the aether is for the aspect cast last. Radiance and Vita are dense in the Sunfields, so a Radiant Bolt is paid back faster.
- **Aiming.** A bolt goes to the foe nearest to where the view points, within 18 m and in sight, or straight ahead. It bends a little, and stops at the first body or wall.
- **No safe place to shoot from.** A bolt does nothing to a creature that couldn't answer: from safe ground, from outside the town at a Battlemage, from outside the room the guardian keeps, or from a spot the creature can't come near (`Creature.CanAnswer`).
- **Ember Touch, Frost Grip and Static Palm** are used as one blow by hand for motes, and **Light Flare** as a burst around the player. Static Palm's arc to other foes isn't built, and its card says so.
- **The other bolts:** Stone and Gale (8, nothing else), and seven compounds: Magma (half of it burns), Frost (slows), Mire (slows much), Storm (pushes), Thorn (holds in place), Dawn (more against the undead) and Doubt (the foe hits softer). What a compound does follows from its two aspects (`data/magic.json`), so a new one is data only.
- **Marks and reactions.** A spell leaves the sign of its aspect on a foe for 3 seconds: it stands over the foe with a ring that runs down, and in the foe's box in words. A hit with another aspect sets off a reaction, says its name, and clears the sign. Then nothing new can start on that foe for 2 seconds. Flame and Tide make a cloud in which foes lose sight of you, Flame and Gale a fire that spreads 5 m, Flame and Stone burning ground, and so on. A burn counts as a mark of Flame, once. Creatures' spells mark you by the same rules.
- **Who a reaction reaches:** foes that fight you or would attack you on sight, never calm animals, people or companions. Under the Peaceful Vow only those who fight you already. Such a kill is yours in everything, except for a skill's own deed.
- **A cast can go wrong** when armor takes from its stability. The Weaving page and the armor's card say how often, and that half of those hurt you. Of those that go wrong, half come apart, a quarter strike back, and a quarter land half as hard again and hurt you a little.
- The ring and the balls of mist are plain shapes for now (`Reacting.cs`).
- **Dark spells:** Umbra Bolt (8), Necrotic Bolt (6, and a quarter of what it does heals you) and Poison Bolt (half at once, half as poison over time). With a Radiance spell and an Umbra spell both awake, each works at half strength until one of them sleeps, and the Weaving and Skills pages say so before and after.
- **Skills that grow.** When a fight ends, a skill that has what it needs turns into the next one, keeps its place on the bar, and says so. Ember Touch becomes **Flame Burst** (bursts over 4 m where it lands) if it was used on groups, **Searing Lance** (goes through everyone in its way) if on single foes, or **Ember Trail** (fire lies where you run, for 4 seconds) if mostly when badly hurt. Light Flare becomes **Radiant Burst**. The Skills page says what a skill can become and what is still missing.
- **A skill you press never turns by itself into one you don't.** Power Strike could become Executioner, which only works by itself, and that would leave you without your strongest blow. So the game tells you once, after a fight, that it is ready, and nothing changes until you say yes on the Skills page, with two presses. The offer never runs out. The rule goes by the kind of skill, so later ones follow it too. In a shared world the page works for this alone: the order of the bar and sleep aren't known to the server yet.
- **Sleep.** On the Skills page, in peace, a skill can be put to sleep and woken with the button below it, by mouse, keyboard or gamepad. It leaves the bar, does nothing, and is in no other skill's way. The page lists sleeping skills under a heading of their own.
- `src/Soulbound.Rules/Weave.cs` counts a weave's cost, power and stability, and `LiveMagic.cs` decides the rest. The bolts are in `data/skills.magic.game.json`, which the simulator doesn't read. In the client, `Weaving` ties it together, `WeavingScreen` is the page, `Bolts` flies them and `Aspects` holds each aspect's color and sign. Cast times, range, speed, burn time and push are test values under `assumed.liveCombat`.

## Battle Will

- **Techniques** are built from a form and one to three intents, on the Techniques page beside the Weaving page (C, then T; D-pad left and a bumper on a gamepad; only in peace). The page says the price with the weapon in hand, what the technique does and which Will rank it takes. What three intents do together shows only once they were used. One technique at a time can be tried out, on the last place of the bar. After 5 uses that land it is a skill.
- **Forms.** *Strike*: one blow. *Flurry*: three hits, 0.2 s apart. *Sweep*: all in half a circle in front, 60% each. *Lunge*: from 5 m farther. *Counter*: only in the 0.6 s after a blow was stopped, 25% stronger; its place on the bar then says NOW. *Stance*: press to begin and to end. Each intent takes Will every second (Ward and Steel 2, the others 0.5), blows still give Will, and it ends with the fight. *Projection* (rank 3): flies 10 m and hits everybody on its way.
- **Intents.** Sever bleeds and can cut spells, Crush staggers, Pierce goes through armor and reaches farther, Ward softens the next blow, Swift lets you act sooner, Steel keeps you steady. In a stance they change your ordinary blows or what you take. A weapon makes the intents it favors cheaper.
- **Will rank** adds up the mastery of all Will skills. Of the techniques a player built, only the three best count.
- **Will in the weapon** (rank 2) and the **Surge** (rank 3) are places on the bar. They are offered once and never push a skill off a full bar; the Skills page can put them there later. A Surge takes a full meter: for 6 seconds blows are stronger and faster, and techniques are free. From rank 4 half a meter gives half a Surge.
- **Cutting a spell:** a severing technique with Will in the weapon, landed while a creature is casting. Begun while the spell is being cast, it lands after 0.3 seconds instead of 0.58, so there is time to see the spell first. The spell is gone. It counts on the shared control timer, so no creature can be kept from casting for good.
- **Pressure.** With the meter above the mark at three quarters, lesser and common foes within 5 m hesitate once in a fight for a second, and badly hurt ones run for two.
- **Drive** differs by race: beasts gain Will faster, dragonkin more slowly. The undead never lose it in peace.
- **Magic and Will together** (rank 2 in both) pull the soul two ways until rank 3 in both. A notice says so when it begins, and both pages say what it does.
- **In a shared world** the region decides all of it. Others see a stance, a Surge, an imbued weapon and a projection.
- `src/Soulbound.Rules/WillArts.cs` and `Techniques.cs` hold the rules, `LiveWill.cs` connects them to a fight, `data/will.json` has the numbers. In the client, `WillScreen` is the page and `Wielding` shows what happens. **A new technique with a name of its own** needs a line in `LiveCombat.FormOf`: its plan, its reach and whether it hits all around.
- **Spellblade** (rank 3 in both, rank 2 for Humans, and 100 hits with Will in the weapon on foes of at least your level minus 5). On the Skills page, in peace, a technique with a blow of its own can carry a spell for one foe. It costs the Will of the one and the motes of the other, and both land together, up to 36 power. Without the motes the technique lands alone, and so it does when the cast goes wrong. The place on the bar shows the spell's sign, dim while the motes are missing.
- **Unison** (Mythic; both at rank 5, and a fight won in which both meters were full at once). What a technique carries counts half as much again, up to 54 power together.
- `LiveBlade.cs` connects both skills to the fight. To try them: `--spells --knows=spellblade,magic-rank:3,will-rank:3,carry:power_strike=ember_bolt`.
- **Not yet:** Clash (needs fights between players) Will for shielding an ally, and Twin Soul: the soul already counts the lives that earned Spellblade, its reward comes with the other Soul skills.

## Birthrights and titles

- **The first birth.** The Chronicle asks three questions. Each answer leans the deal toward one or two groups of birthrights. Then the player picks a body among the Humanoids with rules data, and one of three birthrights from three different groups. A first life is dealt Common and Rare ones only.
- **What ends a life is remembered**, also when no creature did it: a fall, drowning, or the hazard. The Drift says so, and it draws the birthright that would have helped: Cat's Fall, Deep Lungs, or Weatherborn after heat, cold or a storm. A life that a revival saved keeps nothing of it.
- **Later births.** Once the Drift has drawn the race, three more are dealt. How the last life was lived and ended leans them, and so does never having held one. A Birthright echo keeps the last one instead, but not two lives in a row.
- **A birthright grows and awakens.** Each in-game day of play on which it does something gives 25 points of mastery, each use 0.4. At mastery 10, and with its deed done, it takes its stronger form for the rest of the life, by itself. Its card and the Skills page (B) say what the deed is and how far it is. A foe that is let go counts as beaten.
- **Two stronger forms are moves of their own:** holding the jump key glides with Featherstep, and runs along a wall with Fleetfoot, once in a flight for 1.5 s. Stubborn Heart lets a fallen body crawl and use what doesn't heal.
- **All 64 are in the data, 50 work here** (`playable` in `data/birthrights.json`), and only those are dealt. Four of them do something for other players (`needsOthers`), so they are only dealt on a shared server. Where only part of one works, its card tells just that part (`birthright.*.now` in the strings).
- **Hundred Hands** (F): for 6 seconds every technique lands once more, at once and on the same foe. The gold number with a plus is the repeat. Ready again after 90 seconds.
- **Loaded Dice** (F goes from a hit to a drop to a tame): the next roll of that kind comes out as chosen, once in an in-game day, twice awakened. Only one drop a day, and gear is Fine at most, so a Champion's stays luck. In a group the chosen thing goes to whoever loaded the dice.
- **Spell Thief** (F): for 10 seconds after a creature's spell has hit, the key gives it back once, as a plain bolt of an aspect the player knows, for the usual motes. Awakened, one that wasn't given back is kept until the in-game day ends.
- **Mote Sight** shows magic within 15 m and how dense the aether is, like Mana Sense. **Thrifty Weave** takes a mote off weaves of up to 5. With **Backlash Ward** a weave that goes wrong only fizzles. **Leyline Child** gets motes back twice as fast on a leyline, and the map draws the leylines of the land as dashed lines.
- **Hollow Core** holds no motes: weaves draw from the aether within 10 m, which thins for a minute, so a caster runs for fresh ground. Awakened, foes' spells are weaker there.
- **Echo Hearing** marks who moves within 15 m where the eyes don't find them. Whoever was heard before they were seen counts for its deed. **Warning Chill** gives more time before the first blow of somebody who lies in wait, and awakened it shows traps.
- **Long Memory** shows up to six skills in "Nearly yours", from the first deed on. Awakened, the Skills page (B) offers six skills that nothing hints at yet, and tells the rule of one of them, once in a life.
- **Appraiser's Eye** shows what everything is worth in the bag and on the ground, and awakened who made a piece of gear.
- **Treasure Nose**: rare materials that grow within 20 m have a small gold star. Awakened, the chest of each dungeon holds one more thing, once in a life.
- **Second Chance**: work that would be ruined, a beast that wouldn't follow or somebody who says no is tried again by itself with the same chance, once an in-game day and three times awakened.
- **Crossroads** shows what each way out of a quest pays and whose regard it changes. Awakened, the last choice can be taken back once in a life and until the next in-game day, on the page of quests. On a shared server the server does it, and nobody else's quest changes.
- **Familiar Face**: factions that remember good deeds of this soul meet it one step higher, at most Trusted.
- **Honeyed Words**: people start out with a better opinion, and a town that is wary asks no more than one that trusts. Awakened, it talks one foe a day out of a fight, as the skill Silver Tongue does.
- **Steady Forge** keeps all that went into ruined work, and awakened nothing is ruined. With **Masterwork Spark** one piece in ten comes out one step better, awakened one in five.
- **Living Workshop**: gear its bearer made gains a level for each three in-game days it is carried, up to three. Each is worth 3% more damage or protection to them. A piece with a level can be given a name in the bag.
- **Kindred Spirit**: Will and motes of others within 15 m come back 10% faster.
- **Commander's Voice**: a tap on F calls the others to strike the creature one looks at, and their next blow at it is worth 20% more. Held, 1 to 3 pick between that, "to me" and "get back", and whoever is called runs 20% faster for 5 seconds.
- **Mender** repairs its own gear in 3 seconds anywhere in peace, and mends a player whose body is a construct with a repair kit. Awakened, whoever it helps up has half their health.
- **Threshold** (F) opens two linked doors, one just ahead and one up to 30 m where the player looks. Everybody can walk through, foes too.
- **Unbroken** isn't dealt yet, because nothing in the played game staggers a player. **Fault Line** isn't either, because no spell in the game mixes an opposed pair.
- Moving ones never pass a wall or a sealed door. Swap won't bring a creature onto safe ground. Anchor Point and Rewind go back the way the player came, so never through the dungeon's door.
- **Titles** are earned by deeds and shown after the name; only the one on show gives its bonus. Of the 23, five work in the game: Giant Slayer, Monster Hunter, Wyrm Hunter (three dragonkin slain), Beloved (Honored by three factions at once) and Wanted, a mark that stays on show while a faction pays for you. Those for bosses follow with the bosses (`README.md`, Titles). Around Dawnwick only Wanted can be earned: the land there has too few kinds of beasts and no dragonkin, and every creature is level 1.


## Oaths

- **At a wayshrine**, "Swear an oath" on the map page opens the page of the oaths: what breaks each, what it gives and what it opens. It asks twice, because an oath holds until the life ends. Oaths that wait for something are shown with what they wait for.
- **Before a birth** the page is under the birthrights. There an oath can be taken back until the life wakes. A soul's first life can only swear at a shrine.
- **What would break an oath** is held back once: a line on the screen names the oath, and only doing it again breaks it. Night Oath and Shield Oath show a clock that runs. Whoever broke one is an Oathbreaker for the rest of the life, beside the name and for other players too.
- **The Skills page** tells for each oath how long it has been kept, and the Drift which ones were kept to the end.
- `--oaths` swears, is warned, breaks, saves, falls and is born again with an oath, and prints what worked. `--oath-shots=FOLDER` saves pictures. `run-errands-test.py --only oaths` does the same at a wayshrine of the server.

## Evolution and places to find

- **The gate.** At form level 10 (6,686 XP) a life can take a Stage 2 form if it has done what the form asks. The game says so once, and a small "R Evolve" stays up. Nobody evolves by itself, in a fight, or with a creature after them.
- **The page** shows the whole tree, the strongest affinities, and what each next form asks for and gives. The last form of a tree stays a "?" until reached. Branches nothing in the game can open yet are marked, from the list in `assumed.slice.deeds`.
- **The sequence** takes 6.8 seconds and can be skipped after one. The world, its creatures and its clock stand still from opening the page until the sequence ends.
- **What works here:** a Hobgoblin is let into Dawnwick, a Shieldbearer isn't pushed when it blocks, and a Wildblood moves 25% faster for 5 seconds after a kill (test values). Every form gets the 5% higher stats and the full heal. The other skills do nothing yet, and the page says so (`form.*.now` in the strings).
- **Looks.** An evolved form keeps the body it had. New looks need the project owner's yes first.
- **Six places** can each be found once per life by pressing Use beside a small gold light: the old ruin, the mill hill, the Temple of the Dawn, the stone bridge, the west farm and the eastern mill. Each is one discovery of exploration and scholarship, as in the simulator. They are what lets a Human or an Elf evolve: about four are enough.
- **A Dwarf** becomes a Shieldbearer by blocking everyone and killing mostly boars and wisps. One who kills everything doesn't, because a kill is worth five times a block.

## The soul light

On trial: it only shows with `--soul-light`. Around each played body runs a thin, faint line of light. Hair, clothes and eyes keep their own colors.

- **Its color says how the soul has lived.** Battle is rose red, magic deep blue, crafting and trade lime, exploring and stealth jade, social play orchid, and peace sky blue. The strongest way sets the color. The next one gets the outermost line, and the two are never mixed, because rose and blue would make the violet of Umbra. No color is an aspect's.
- **It changes with every life.** A new soul is nearly white, and its first life can fill it. After that one life moves it at most halfway. Dying never makes it jump.
- **Mercy** makes it brighter. **Cruelty** puts a charcoal edge between the body and the light. Mercy doesn't take that away; only atoning will, once that exists. Nothing here gives mercy or cruelty yet.
- **It is looks only.** `SoulLight` in Soulbound.Rules decides it from the affinities of each life, with the test values in `assumed.soulLight`. The simulator reads none of it. The Skills page and the Drift also say it in words.
- **It must never give anyone away.** Whoever is hidden, unseen or in disguise has to turn it off (`SoulAura.Shown`). Nothing here hides a player yet.
- **It keeps still.** The large, moving aura is Battle Will's.
- **The look that comes with it:** brighter shade with a warm edge, blue distance, calmer cloud edges and greener land. All of it hangs on the shader global `soul_look`. Dawnwick's square keeps its own look.

`SoulAura` draws it as four bands: the body's back faces pushed out, held outside the body and its ink line by the stencil buffer. That draws the body five more times, so measure it before many players wear one at once.

## Falling and being reborn

1. **Fallen.** At 0 HP the body stays and the soul rises beside it for one real hour. Call for help, hold on and watch, or let go. Letting go asks twice, because it ends the life.
2. **The Drift.** The Chronicle tells the life from what really happened in it. The death leaves a free imprint. The rest are bought with Soul Essence, and a soul's first death pays for one of them. A click or key skips the telling. If the life finished something the soul had worked on for longer, that is told here as well.
3. **Reborn.** The next race is drawn with the odds shown, then a birthright is picked. Its card says what works here and whether its body is still a stand-in.

**The page of the soul** (`SoulPage`) shows what the soul can do in every life and what it is working on. A button leads to it from the Drift and from the page of quests, or from the bag in a shared world. The button only appears once there is something to show.

## How it fits together

- `src/Soulbound.Rules/LiveCombat.cs` decides every number: damage, Will, blocks, unlocks. The client only says what touched what.
- `src/Soulbound.Rules/Drift.cs` decides everything between two lives: Essence, imprints, odds and the eulogy's facts. `FallenScreen` and `DriftScreen` show it, built from the pieces in `Ui`.
- `src/Soulbound.Rules/Birthrights.cs` deals birthrights, `LiveBirthright.cs` is what they do in a fight, and `Titles.cs` is titles. `FirstBirthScreen` and `BirthrightCards` show the choice. `Gifts` is the birthright out in the world: the button, the moves, and what the player sees.
- `src/Soulbound.Rules/Evolution.cs` reads the tree for a life being played and holds what the new forms do; `LifeEngine` decides whether a form can be taken. In the client, `Evolving` runs it, `EvolutionScreen` is the page, `Transformation` the sequence and `Places` the six places.
- `src/Soulbound.Rules/WorldClock.cs` says what time it is and what the weather does. Both follow from the world's age and a seed alone. Its numbers are in `data/config.json` under `assumed.liveWorld`.
- `scripts/` is the client: `Main` ties it together, `Player`, `Creature`, `Dungeon`, `CameraRig`, `Effects`, `Hud`. `Look` decides what each named material looks like.
- The region: `Land` holds only numbers (heights, river, roads, fields, where the town is), and `World` builds from it. `Town` puts up the buildings, `Flora` moves the grass and wheat along with the player, `Heavens` draws the sky, light and weather, `Scenery` names the building materials.
- `Feet` walks the player through the solid world with the physics engine: walls stop, steps are climbed, bridges and floors carry. Buildings are solid by their own shape, so a dungeon or a cave needs nothing extra. Creatures in the dungeon and the town walk the same way. Those in the open follow the ground and are kept out of buildings, the town and the shrines by `World.Clear`.
- `Kinds` lists how each creature looks, moves and attacks; `Creature` plays any of them. `Mark` is the warning on the ground, and also decides whether a blow reaches the player. What a creature can take and how hard it hits is in `data/creatures.game.json` and `data/creatures.json`.
- The dungeon lies 70 m below the ruin in the same world. Its rooms are built by `art/town.py` ("dungeon"); `Dungeon` holds the same floor plan for finding the way. `WildDungeon` in the rules decides refills, the chest and the core. `World.Below` swaps the sky's light for the dungeon's.
- `shaders/` is the anime look: two-tone light with tinted shade (`light.gdshaderinc`), ink outlines, painted sky, grass that shares its color with the ground. `Heavens` sets the shared values (`shade_tint`, `sunlit`, `daylight`, `night`, `gust`, `wet`) every frame. Unshaded materials should multiply by `daylight`, or they glow at night.
- **Dawnwick's square** has a finer look than the rest of the world. Every setting is at the top of `SquareLook.cs`: shadow tints, rim light, contact shading, grass, haze and the color grade. Change them there, not in the shaders. `in_square()` in `square.gdshaderinc` is 1 in the square and 0 elsewhere, and at 0 every shader draws what it did before. It fades out over 9 m, so the first houses around the square share a little of it. Haze and grade follow the camera, so distant hills look paler from inside the square.
  - Shading where things meet the ground comes from a map of the square that is made once when the world loads. Things that are placed or moved later are not in it. Only the player's feet are added every frame.
  - `painted.gdshader` knows stone, wood, cloth, metal, plaster and leaves by the name of the material in the model (`Scenery.cs`). `art/town.py` writes the direction of the grain into beams and slats.
- `art/` holds the Blender scripts that make every file in `models/`. Change a script and run it again, for example `blender -b -P client/game/art/mimic.py -- client/game/models/mimic.glb`. Add a folder at the end to get preview pictures.
- **The Human** starts in VRoid Studio 2.18.1 and is finished by a script: `blender -b -P client/game/art/human.py -- client/game/models/human.glb Human.vrm`. The script recolors the outfit, splits the coat into tails, adds the hair's spikes and streaks, and puts everything on the game's skeleton with its moves and sword. `Human.vrm` and its `human.vroid` project are not in this repository. They are on the project owner's PC in `characters/human`, next to the repository folder.
- **The Elf** is made the same way: `blender -b -P client/game/art/elf.py -- client/game/models/elf.glb Elf.vrm`. The script recolors the outfit, sharpens the ears, lowers the boot heels and lays the hair over the hood. `Elf.vrm` and `elf.vroid` are in `characters/elf` on the same PC.
- `art/figure.py` holds what the races from VRoid share: the skeleton, the sword, every move and the way VRoid's parts are moved over. After a change there, build each of them again.
- **Sculpted characters (on trial, none in the game yet).** `art/sculpted.py` builds a whole person from tables of numbers, with no ready-made parts: `blender -b -P client/game/art/sculpted.py -- - look.png`. The tables and tools are in `art/sculpt/`, and `Person.build` turns the finished person into other builds. The skill `character-sculpt` tells how to make a character from a drawn sheet.
- **VRoid terms** (vroid.com/en/studio/guidelines, read 2026-12-27): exported models may be edited and used in commercial games unless an item shows its own terms. We used only built-in items: the masculine base, one face set, one shaggy mullet hair set, and the outfit "Long Coat (Stand-up Collar)" with its trousers and boots. Checked in VRoid Studio 2.18.1 on 2026-12-27: it shows no terms of its own on any of these items or on the export screens. The Elf uses the same base and face, the long straight hair set with bangs, the caped coat "Dress (Long Sleeve)", "Pants (No Crease)" and brown lace-up long boots, all built in. Checked the same way on 2026-12-27 for the hair, coat, trousers and boots: no terms shown. Check again if VRoid Studio or an item changes. An in-game character creator that changes or combines VRoid parts needs a separate license from pixiv.
- All words come from `data/strings.en.json`, under `ui.`.

## Your soul is kept

The game saves by itself: every 4 seconds, whenever something is finished (a level, a skill, a form, a title, a fall), before a draw is shown, and when it closes. Start it again and it offers to continue. The button says "Loading" until the world is there.

- **Things** are saved whenever something is found, bought, sold, worn or laid down. A life from before there were things is asked for its weapon first, and then goes on with its health, skills and place, also in a fight.
- **In a fight**, everything waits exactly as it was: health, cooldowns, burns, bolts in the air, a blow already swung. After coming back it all stands still for 4 seconds, or until you act. If a new version of the game has changed the land, the life wakes at the wayshrine instead, away from the fight, and is told so.
- **The world** a life is lived in is saved as its seed, with the version of the land (`LifeWorld`). It stays the same through falls, and the next life gets another. If a new version of the game has moved the land, the life wakes at the wayshrine. See "The world of a seed".
- **While fallen**, the revival hour is a real one and runs on. Closing says so first, with the time left. If it runs out, it was a normal death.
- **In the Drift**, the race and birthrights are saved before the wheel shows them, so closing the game never draws again.
- **A crash or a power cut** undoes at most 5 seconds, and never something finished.
- **A new soul** asks twice. The old one is moved to `earlier`, and the game never deletes it.
- **A damaged save, or one from a newer version**, is told and left alone. The good copy from before it is offered.

The files are in the game's own folder (`%APPDATA%\Godot\app_userdata\The Soulbound Chronicles\soul` on Windows): `soul.sav`, `soul.before.sav` and `earlier`. To bring an old soul back, close the game and copy its file over `soul.sav`.

For whoever adds something that must be kept:

- **Part of a life** goes in `SavedLife` (raise `Format`, read it only `if (format >= N)`), **part of the soul** in `SavedSoul`. A server will keep the same bytes.
- **Part of the running play** (the fight, creatures, the dungeon, the camera) goes in that class's own `Keep`. Raise `SavedGame.PlayFormat` and read it only `if (k.Since(N))`.
- Older saves must still load: `tests/Soulbound.Rules.Tests/saves` holds one from each format. A test also fails when a class of the rules gets a field that nobody saves. The game's own classes have no such test, so there `run-save-test.py` has to notice.
- Anything rolled and then shown must be saved before it is shown.
- Then run `python3 client/game/run-save-test.py`.

## Tests that play the game

Put these after `--` on the Godot command line. The ones that take pictures need a window; the others also run with `--headless --fixed-fps 60`.

- To end the game from code, call `Closing.Quit(GetTree())`, never `GetTree().Quit()`. Godot 4.8 freezes if it shuts down while shaders are still being prepared, so `Closing` waits for that first.
- `--play=100`: a bot plays for 100 seconds, then prints fights, blocks and frame times. Add `--careless` for a bot that never guards: it falls, lets go and is reborn, over and over. Add `--rescue` as well and its calls for help are answered, to test being revived.
- `--controls`: presses every key and button and prints what each did, including the first birth, an evolution, one fall, the Drift and the next life. It works with `--headless` or in a window, and ends with an error code if a click in the Drift misses.
- `--meet=knight` (or another creature's id) with `--play`: starts beside that creature, already angry.
- `--items`: chooses a first weapon, fights with every kind, and finds, wears, lays down, buys, sells, repairs and breaks things. `--item-shots=FOLDER` saves pictures of the pages and weapons; add `--fixed-fps 60` before the `--`, and `--only=stall,bow` for some of them.
- `--moving`: sprints in a fight, falls from heights, sneaks up on a boar by day and night and strikes from hiding, and prints what worked. `--moving-shots=FOLDER` saves pictures.
- `--dangers`: lets lightning and heat come, steps aside, stands in it, runs to the town, and prints what worked. It also closes and opens the game while each is on its way. `--dangers-shots=FOLDER` saves pictures; add `--only=lightning-marked` for one of them.
- `--water`: swims, dives, nearly drowns, drowns, falls into the river and walks its bottom as a Dwarf, and prints what worked. `--water-shots=FOLDER` saves pictures.
- `--taming`: sneaks up to a boar, befriends and tames it, fights beside it, looks after it, rides, closes and opens the game, and prints what worked. `--taming-shots=FOLDER` saves pictures; add `--only=riding,two` for some of them.
- `--traps`: lays, takes up and saves traps, catches boars, earns Trap Making, makes a Spike Trap, and steps into the raiders' snares, leaps over one and takes one. `--trap-shots=FOLDER` saves pictures; without a graphics card use lavapipe (`--rendering-driver vulkan`), because the ground has to be seen. `--no-snares` with `--delve` leaves the raiders' out, to compare.
- `--crafts`: treats a wound of the player and one of a companion, brews two potions as one, puts a bolt into a trap, eats a Gourmet's dish and forges as a Master Smith, by the keys and pages a player has, and saves in between.
- `--golem-work`: fuses two skills, builds a golem, lets it fight, mends, fuels and wakes it, rides one, closes and opens the game, and prints what worked. `--golem-shots=FOLDER` saves pictures, with `--only=` for some. `--golems=1` (or 3) starts with golems, as `--companions` does with beasts.
- `--companions=1` (or 2): starts with companions that follow, to try them at once. With `--delve --unaided --trained` it measures the dungeon with them, and `--plain` makes a bot that only strikes, guards and dodges, and `--tended` makes companions whole after every fight.
- `--mending`: tries every effect on both sides, the four skills that cause one, the belt, draughts, bandages, rest and Mend. `--mending-shots=FOLDER` saves pictures.
- `--crafting`: takes something at every spot, works at every station, eats, takes apart, mends, and uses the new potions. `--crafting-shots=FOLDER` saves pictures of the spots (by material), the stations and their pages, for example `--only=forge,forge-page`.
- `--homes`: picks up stones, puts up a camp, claims ground, raises everything a home can have, lives, works and plants there, leaves a beast in the pen, looks at the map, lets the upkeep run out, closes and opens the game in between, and prints what worked. `--home-shots=FOLDER` saves pictures, `--only=NAME,NAME` some of them.
- `--gather-hours=3`: someone who only gathers, for that many hours, with nobody in the way. Prints units, walking and waiting. `--sprint`, or `--with=herbalism,mining` for the skills.
- Without a graphics card, pictures of pages and of the HUD are much faster with `--rendering-method gl_compatibility --rendering-driver opengl3` before the `--`. The ground isn't drawn there.
- `--weapon=bow` with `--play`: the bot fights with that weapon. `--seed=3` gives it other luck, and `--good` better timing.
- `--delve`: the bot goes through the whole dungeon and uses everything in it. It is healed when low, so this checks the way through and not the balance. With `--unaided` nobody heals it, and it prints one `RESULT` line for comparing runs; add `--seed=3`, and `--good` or `--careless` for how it plays. With `--reacts` it mixes the elements of its spells on purpose. With `--sneaks` it creeps up behind whatever is calm and strikes from hiding.
- `--early=20`: a new life for 20 minutes or until it falls. It walks to random spots around the wayshrine (`--within=400`, `--from=0` meters), fights what it sees and isn't too strong for it, and prints one `EARLY` line: fights, the seconds between them, what beat it. `--ruin=0` sends it into the Old Ruin after that many minutes. `--race=slime`, and `--seed=3` for another world and other luck.
- `--fights=FOLDER`: a picture of each creature about to strike. Add `--fixed-fps 60` before the `--`, and `--only=mimic,knight` for some of them.
- `--gate=127.0.0.1:7700`: signs in to an account first, and then plays on that gate's server. See [accounts](../../server/accounts/README.md). `--sign-in-trial=NAME` lets the game type for itself, and `--sign-in-shots=FOLDER` saves a picture of every page.
- `--join=127.0.0.1:7777`: plays the Sunfields with one other player on the server of the [two-player test](../../server/played/README.md), which explains `--name=`, `--delay=`, `--together-shots=` and `--at=` too. Nothing is saved.
- `--map=FILE`: writes down what a server has to know of the Sunfields (and beside it, in a `.solid` file, every solid shape), for the [two-player test](../../server/played/README.md), and ends.
- `--gifts`: uses every birthright in the real world, with its walls, doors and creatures, then the awakened forms, and prints what worked. Add `--only=blink,swap` for some of them.
- `--gift=blink`: skips the first birth and starts as a Human holding that birthright. `--awake` starts with its stronger form, and `--measure` also allows one that isn't dealt yet. With `--delve --unaided --trained` that measures the dungeon with it.
- `--people`: checks a whole day of everyone's walks, and talks, asks, lies, threatens and gives, trades at the gate, reads the standing page, and lets foes go or doesn't. `--people-shots=FOLDER` saves pictures of it; add `--fixed-fps 60` before the `--`, and `--only=street,talk` for some of them.
- `--amends`: threatens and lies, pays a guard, goes outside for a day, makes it right in coin and by a job, and loses somebody. `--amend-shots=FOLDER` saves pictures of it.
- `--thefts`: steals from every place, box and pocket, seen and unseen, answers for it, and dodges past people. `--only=places,seen,boxes,pockets,foes,dash,saving` for some parts, `--theft-shots=FOLDER` for pictures. `--steal-hours=4` lets a thief walk from place to place for four hours and prints what came of it, with `--with=lockpicking,phantom_thief`, `--race=goblin --dash` and `--from-hour=20`.
- `--attacks`: attacks people, is fined and chased, hears last words, meets newcomers, survives raids with dead guards, walks to the gate trader while Hunted, and meets every kind of patrol. `--only=talk,runs,fine,alarm,death,saving,raid,gate,patrol,beast,away` for some parts (`away` runs from patrols of three, of four and with a leader; `--tries=20`, and `--late` to run only once they come for you), `--attack-shots=FOLDER` for pictures.
- `--quests`: goes every way of every quest with both endings, learns a lesson, saves in the middle of a quest and stands at the gate for raids. About 10 minutes. `--only=fence,saving,pages,raids,champion,hot` for some of it, `work` and `hiding` for raids beside the crafting places and with potions, `beasts` for a raid and a road with a companion, `--quest-shots=FOLDER` for pictures.
- `--race=goblin`: skips the first birth and starts as that race. Works with the others, for example `--play` or `--walk`.
- `--races`: plays every race from birth to rebirth and tries what is special about each. `--only=goblin` for some of them. Each takes about 15 seconds.
- `--ready`: skips the first birth and starts at the gate, with what the branches within reach ask for. Works with `--race=dwarf`.
- `--evolutions`: every race evolves into every form it can reach, finds the places, tries the new skills, and charges at walls as fast as anyone can move. `--only=goblin`, or `places`, `tongue`, `stand`, `frenzy`.
- `--evolution-shots=FOLDER`: pictures of the page, the sequence and a place. Add `--fixed-fps 30` before the `--`, and `--only=human,moments,place` for some of them.
- `--race-shots=FOLDER`: pictures of the race cards and of each race born, guarding, fighting, fallen and reborn. Add `--fixed-fps 30` before the `--`, and `--only=cards,goblin-born` for some of them.
- `--birth-shots=FOLDER`: pictures of the first birth and of birthrights in play. Add `--fixed-fps 30` before the `--`, and `--only=keen_nose` for one of the later ones. `--only=longest` shows both birth screens with the longest texts they can hold.
- `--studio=FOLDER`: pictures of the Slime, the Mimic, the chest and the Wisp Swarm on a plain stage, without building the world.
- `--model=FOLDER`: saves the Human (or another race, with `--race=elf`) from all sides, near and far, plus a sheet of every move, in the game's own light, and at night, at sunset and in rain.
- `run-save-test.py` (beside this file) plays with the game closed, killed and opened again in the middle, and checks that nothing differs from playing in one go. `--only fight,fallen` for some of it. It takes about ten minutes on four cores.
- `--save=FOLDER`: keeps the soul in that folder. Without it, the tests and test starts save nothing and never touch your own soul: any option that isn't listed as harmless in `Saving.cs` counts as a test start. `--continue` skips the start screen, `--leave=S` closes after S seconds of play, `--crash=S` stops dead, `--away=S` pretends S seconds passed while closed, and `--saving=STEP` plays one sitting of the test above (`--saving-shots=FOLDER` takes its pictures, with `--fixed-fps 60`).
- `--trained`: a test start whose first life knows Parry, Power Strike and Battle Cry. Works with the others, for example `--delve`.
- `--spells`: `--trained`, and the life also knows the five bolts of magic rank 1. Works with the others, for example `--delve`.
- `--held=ember_bolt:3`: the first weapon holds this spell with 3 charges, on the first place of the skill bar. With `--delve` it is filled from the player's motes between fights.
- `--enchanting`: sets a spell into a sword at the forge, puts it on the bar, casts it until it is empty and fills it again. `--enchanting-shots=FOLDER` saves pictures; `--only=NAME,NAME` for some of them.
- `--runes`: carves runes at the forge, checks what they do, replaces one and practices, and prints what worked. `--runes-shots=FOLDER` also saves pictures. `--outfit=masterwork` starts with a weapon, shield and jerkin of that quality, and `--carved=rune_of_life,rune_of_stone` with runes on them.
- `--will`: builds techniques on the page, uses every form and intent, a Surge, Will in the weapon and a cut spell against real creatures, and prints what worked. `--will-shots=FOLDER` saves pictures; `--only=NAME,NAME` for some of them.
- `--knows=will-rank:3,tech:sweep:crush,will:surge`: starts at a Will rank, with a built technique (`tech:`, the form, then the intents) and with a Surge or `will:imbue` on the bar. `--cuts` lets the test player keep a severing technique for spells that are being cast.
- `--form=corrosion_slime`, with `--race=slime`: in `--duels` and `--delve` the test player has evolved until it is that form, whatever the forms ask for, and its foes are as many levels higher. `--form-skills=dissolve` lets only these race skills work, `--form-skills=` none. `--forest` makes the land count as a forest, `--hour=23` keeps a duel at that hour.
- `--actives`: earns and uses the techniques of the catalog against real creatures, and prints what worked. `--active-shots=FOLDER` saves pictures; `--only=NAME,NAME` for some of them.
- `--carry=iron:30`: a test life begins with these things in its bag, for example to throw them.
- `--knows=feint,counterblow`: the first life also starts with these skills. Works with the others, for example `--trained --delve`.
- `--techniques`: earns and uses each skill that `assumed.liveTechniques` lists, against real creatures, tries the Skills page, and prints what worked. `--only=feint` for some of them, `--only=bar` for the page.
- `--technique-shots=FOLDER`: a picture of each of them. Add `--fixed-fps 60` before the `--`.
- `--freezes`: lands every kind of blow and prints how many frames the picture stopped on each side, and whether the fight's clock, the swing and a dodge went on as they should. Needs `--fixed-fps 60` before the `--`.
- `--soul-light`: turns on the soul light and the look that comes with it (see "The soul light"). Works with the others, for example `--trained`. **L** puts it away and brings it back, to compare. **K** tries on each color, then mercy, cruelty and the soul's own again; it changes nothing about the soul.
- `--soul-trial=FOLDER`: fights, lives, dies and is reborn with it, and prints whether the light followed. Add `--headless --fixed-fps 60` before the `--` for the checks alone (about 10 seconds), and `--only=play`, `--only=death` or `--only=quests` for a part of it. The last one is about what a soul remembers: its page, the free echoes, choosing a body, and the life that follows.
- `--souls=FOLDER`: pictures of it on the Human, the Elf and the Slime at every hour. Add `--only=six,marks_night` for some of them; the list is in `SoulShots.cs`.
- `--no-freeze`: leaves out the short stop when a blow lands, to compare. Works with the others. Played runs must print the same with and without it.
- `--growth`: grows Ember Touch after a fight, puts a skill to sleep and wakes it, uses the four grown spells and the dark ones on three boars, and prints what worked. `--growth-shots=FOLDER` also saves pictures, with `--only=page,burst` for some.
- `--senses`: finds the weak spot of a boar, reads a foe, hears one from behind, sees a spell before it comes and the land in the dark, hides the signs on the Skills page, and prints what worked. `--senses-shots=FOLDER` saves pictures; add `--only=weak-spot,read` for some of them. With `--roams` a caster without motes for a bolt runs around its foe until it has them, which is what a Hollow Core asks for; `--duels` takes `--gift=ID` too, and its `TRY` lines tell the motes spent. With `--flanks` the test player of `--delve` and `--duels` goes around a foe to its weak spot, and with `--circles` it walks the same way without seeing one, to tell what the skill does from what walking does.
- `--ways`: in the world of a seed, finds a hidden thing, follows a beast that ran away, reads things, sees the weather ahead, finds a place that Pathfinding shows and looks for food, and prints what worked. `--ways-shots=FOLDER` saves pictures.
- `--speaking`: haggles at a stall, asks a second time, frightens raiders with a shout and by being near them, and talks a bandit out of a fight, and prints what worked. `--speaking-shots=FOLDER` saves pictures.
- `--magic`: learns a spell, throws bolts in the real world, against walls and from safe ground, and mixes elements on two boars, and prints what worked.
- `--spell-shots=FOLDER`: pictures of the Weaving page and the spells. Add `--fixed-fps 60` before the `--`, and `--only=page` for some of them: each takes about a minute without a graphics card.
- `--skill-shots=FOLDER`: pictures of the skills in use, the bar and the card. Add `--fixed-fps 60` before the `--`, and `--only=3-land,5-cry` for some of them.
- `--clip=fight:8`: plays one staged shot for a video, then quits. Meant for `tools/record.py`.
- `--shots=FOLDER`: saves pictures of the shrine, the Human, a boar, a fight and the unlock. Add `--fixed-fps 60` before the `--` so motion looks right.
- `--death-shots=FOLDER`: saves eleven pictures from a fall to the second life. Use `--fixed-fps 30`, and `--only=6-drift,9-born` for some of them.
- `--hour=22.5`: starts the world at that time of day. Works with the others, for example to see a fall at night.
- `--tour=FOLDER`: saves pictures of the region at set places, hours and weathers, with triangle and draw counts. Add `--only=valley,night` for some of them; the list is in `Tour.cs`. `square`, `square_close` and `square_evening` show Dawnwick's square with the player in it.
- `--pace=8`: with `--tour`, also times the frames for that many seconds at each place and prints one `PACE` line. Needs a window.
- `--plain-square`: draws Dawnwick's square like the rest of the world, to compare. Works with the others, for example `--tour`.
- `--walk` and `--walk --race=slime`: run both, because the Slime's body is much lower than the others. Each sends the player over the bridge, up the temple steps, through a gate, the river and a field, and against walls, then runs from the Knight, the Slayer and the Battlemage. With `--patch` it also walks against the edge of the old ground; the whole world has none there. Prints what went wrong, if anything.

## Film it for a video

`tools/record.py` films staged shots with Godot's movie writer and joins them into one MP4. It needs Python and ffmpeg, and the game built and imported as above.

```
python tools/record.py --godot PATH_TO_GODOT valley:4 run:4 fight:8 -o out/clips/sample.mp4
python tools/record.py --godot PATH_TO_GODOT --shape upright fight:12 -o out/clips/short.mp4
```

- **Shots** (`:8` is the length in seconds). `Clips.cs` stages them, and a new shot is one more method there.
  - The world: `valley`, `dawn`, `day` (afternoon to night), `rain`, `run`, `bridge`, `gate`, `temple`, `river`.
  - Characters: `human`, `elf`, `slime`.
  - Fights: `fight` (three raiders), `dungeon`, `block` (the Nearly yours count rising, with the display on), `guard` (a timed guard), `strike` (Power Strike), `cry` (Battle Cry), `slime-fight`.
  - Evolution: `place` (finding one), `tree` (the page), `evolve`, and `evolve-slime` or another race. The sequence has its own length.
  - Death: `fall`, `fallen` (the hour of the soul), `drift` (the story of the life), `reborn` (the draw, made to land on Slime).
  - Gameplay, with the game's own camera and the display on: `play-walk`, `play-boar`, `play-raiders`, `play-slime`, `play-door` (the ruin's door and its level warning), `play-dungeon` (the first room), `play-boars` (the boar den), `play-guardian` (the core room). The test bot plays, and nobody heals it.
  - What came next, in `MoreClips.cs`. With the display on: `play-sneak`, `play-backstab`, `play-mercy` (a bandit gives up and is let go), `play-lightning` (out of the circle), `play-struck` (not out of it), `play-fall`, `play-dive`, `play-talk`, `play-stall`, `play-loot`, `play-potion`, `play-bandage`, `play-return` (closing the game in a fight and coming back), `play-by-hand` (slow casts, and one broken off), `play-learned` (the fifth cast, then the skill), `play-bolts`, `play-magic-dungeon`, `play-feint`, `play-gust`. Pages: `talk-ways`, `talk-lie`, `talk-friend`, `standing`, `weaving-page`, `skills-page`, `first-weapon`. Without it: `sneak`, `fight-far`, `judged` and `kneeling` (a foe who gave up), `lightning`, `storm`, `bolts`, `swim`, and the town as `people`, `people-none`, `people-evening`, `people-home` and `people-close` (by the tavern in the evening, for an upright picture).
  - Taming, quests and crafting, in `LaterClips.cs`. With the display on: `play-feed`, `play-companion`, `play-ride`, `play-fence` (turnips for the boar), `play-band` (talking three raiders into leaving), `play-bell` and `play-raid`, `play-iron`, `play-herbs`, `play-fish`, `play-forge`, `play-forged`, `play-cook`. Pages: `quest-board`, `fence-choice`, `fence-tell`, `fence-hide`, `forge-page`, `forge-odds`. Without it: `ride`, `board`, `farmer`.
  - Theft, attacks, snares and patrols, in `VillainClips.cs`. With the display on: `play-bench` (nobody sees it), `play-seen` (a guard does), `play-box`, `play-alarm`, `play-shut-out`, `play-snare`, `play-snared`, `play-rag`, `play-held`, `play-leap`, `play-bounty`, `play-hunted`, `play-hunter-snared`, `play-bounty-paid`. Pages: `attack-page`, `outcast`, `talk-amends`. Without it: `box`, `walk-away`.
  - Two players, in `TogetherClips.cs`: `two-fight`, `two-turn` (the boar goes for one, then for the other), `two-guard`, `two-fall` (one falls, the other helps them up), `two-coin`, `two-gather` (both pick the same plant), `two-trade` (one buys at the stall outside the gate, the other works at the forge), `two-reborn` (one falls, lets go and is born again), `two-heroes`. Two games run at once on this computer, one of them with the server in it, and bots play both. They wait for each other at every frame. The film shows them side by side, or one above the other when it is upright, so these need a run without other shots. `two-heroes` and `two-stand` (both stand where they are) show only the first game, without the display, and go with other shots.
  - Later powers, in `PowerClips.cs`. A spell in a sword: `sword-spell`, `enchant-page`, `sword-charges` (three casts with a cut between them instead of the wait), `sword-shrine` (it fills up faster than in the game), `sword-ready`. Weak Point: `weak-light`, `weak-crit`, `weak-moves`, `weak-page`, and with two players `two-weak`. Birthrights: `gift-choice`, `gift-jump`, `gift-card`, `gift-glide`, `gift-wall`, `gift-land`. The quest that takes ten lives: `road-fall`, `road-human`, `road-elf`, `road-slime` (the draw stops on it), `road-page`.
  - Battle Will, in `WillClips.cs`. The page: `will-page` (it opens), `will-form`, `will-intent`, `will-forms` (all seven), `will-intents` (up to three). With the display: `will-group` (a sweep staggers a group), `will-fifth` (the fifth that lands makes it a skill), `will-three`, `will-counter`, `will-stance`, `will-cut` (a wight's spell), `will-surge`, `will-dungeon`. Without it: `will-aura`, `will-evening`. Numbers: `card-will`.
  - Loaded Dice and the senses, in `SenseClips.cs`: `dice-card`, `dice-key`, `dice-hit`, `dice-find`, `dice-end`, `sense-sky`, `sense-map`, `sense-sign`, `sense-food` (ten seconds of looking, shortened), `sense-view`. Two players and one boar: `two-boar`, `two-feed`, `two-own`, `two-ride`, `two-friends`. The boars are calm there, and the minute of taming passes before the film.
  - What the first big playtest changed, in `TestedClips.cs`. Heavy attacks: `heavy-light`, `heavy-bar`, `heavy-full`, `heavy-broken`, `heavy-close`, `heavy-weapons` (three weapons, with cuts). A spell on a sword move: `blade-hit`, `blade-page`, `blade-bar` (the second blow without motes), `blade-group`, `blade-close`. Who gives up: `last-boar`, `last-falls`, `last-kneels`, `last-fights`, `last-faces`. The start: `start-human`, `start-slime` (both fall in the Old Ruin), `start-ruin`, `start-door`, `start-empty`, `start-groups` (three groups, with cuts), `start-skill`, `start-evening`. Numbers: `card-ruin`.
  - Golems and what came with them, in `GolemClips.cs`. Golems: `golem-walk`, `golem-forge` (the eight minutes run by), `golem-fight`, `golem-page` (out of fuel, and a shard), `golem-ride`. Two skills that become one: `fuse-page`, `fuse-spends`, `fuse-unknown`, `fuse-sure` (never the second press, which names what comes of it), `fuse-hero`. A bandit talked out of a fight: `talk-off-offer`, `talk-off-talks`, `talk-off-kneels`, `talk-off-deaf`, `talk-off-close`. Spell Thief: `thief-hit`, `thief-back`, `thief-card`, `thief-wait`, `thief-close`. A new dungeon every week, with the world a week older: `core-grown`, `core-spot` (before and after, with a cut), `core-door`, `core-dark`, `core-evening`.
  - The rooms of the dungeons, in `RoomClips.cs`. A gauntlet: `gate-lines`, `gate-run` (hit twice), `gate-posts`, `gate-wait` (through unhurt), `gate-back`, `gate-long`. Puzzles: `plates-room`, `plates-steps`, `plates-twice` (a mistake, and from the start again), `plates-last`, `stones-room`. Halls: `room-core`, `room-lava`, `room-gusts`, `room-spores`, `room-dark`, `room-kin`, `room-out` (the core is beaten and the lava goes out). `card-dens` is a card with two measurements.
  - The gifts one is born with, in `BornClips.cs`: `one-cards`, `one-last` (nothing is taken), `one-hears`, `one-sword`, `one-ways`.
  - Two players and one quest, in `TogetherQuests.cs`: `two-quest` (both take it at the board), `two-road` and `two-walk` (they bring Osric home), `two-ends` (each picks another ending).
  - An oath, in `VowClips.cs`: `vow-low` (almost dead, and the draught is held back), `vow-page` (The Iron Body is sworn), `vow-blocks`, `vow-warned` (the words from near, longer than in the game), `vow-broken`, `vow-alone`.
  - The Calamities, in `BossClips.cs`, all in world 3. Without the display: `lair-storm`, `lair-warlord`, `lair-regent`, `lair-dragon`, `lair-wyrm`, `lair-evening`, `wyrm-wait`. With it: `boss-mark` (out of the marks), `boss-storm`, `boss-hunt`, `boss-banner`, `boss-grave`, `boss-wyrm`, `boss-fall` (and the empty lair), `wyrm-run`, `wyrm-still`, `wyrm-hit`. A number: `card-bosses`.
  - The worlds of a seed, in `WorldClips.cs`: `world-out` and `world-out-next` (up and away from the valley, in one world and in the next life's), `world-maps` (three next to each other, everything on them; only for a wide picture), `world-map`, `world-map-next`, `world-land-1` to `world-land-4` (flights), `world-road`, `world-shrine` (along the leylines), `world-wolves`, `world-hawks`, `world-scorpions`, `world-drakes`, `world-fall`, `world-reborn`, `world-wakes`, `world-evening`.
  - Spells that react, in `SpellClips.cs`: `mix-mark`, `mix-sign` (close to the sign), `mix-steam`, `mix-sandstorm`, `mix-wildfire`, `mix-magma`, `mix-frost`, `mix-thorn`, `mix-lava`, `mix-doubt`, `mix-marked` (the wisps mark the player), `mix-page`, `mix-plate` (a cast comes apart in plate, another strikes back), `mix-all` (every bolt, in the evening), and with two players `two-steam`. The Knight that stands firm: `play-throws`, `play-firm`. Numbers on a dark ground: `card-mix`, `card-firm`.
  - Towns of a seed, their people and the ferries, in `TownClips.cs`: `world-town` (through the gate and among the people), `world-gate` (the same, shorter, with a cut), `world-town-next` (the next life's town), `world-faces` (three people with their names), `world-inn` (the inn in the evening, the square at night), `world-shut` (a town that doesn't want this player), `world-ferry` (the dark middle of the ride is cut short). In the normal game: `play-heavy`, `play-run`, `habits-page` (three skills at work by themselves), `play-dark-sky`.
  - Skills that grow, in `GrowthClips.cs`: `grow-touch` (Ember Touch on one foe), `grow-burst` (Flame Burst on a group), `grow-lance` (Searing Lance through a line), `grow-trail` (Ember Trail, badly hurt and chased), `grow-message` (a fight ends and the skill has grown), `grow-page` (what it will become), `grow-flare`, `grow-radiant`, `grow-bar` (grown skills in the evening). Dark magic: `dark-umbra`, `dark-poison`, `dark-necrotic`, `dark-both` (light and dark at half strength), `dark-asleep` (the light bolt while the dark one sleeps), `dark-page` (putting it to sleep). Numbers: `card-grow`, `card-killed`, `card-fights`, `card-cheat`, `card-steal`.
  - Dungeons and what lies below, in `DeepClips.cs`: `deep-hill` (down to a door in a hillside), `den-door-1` to `den-door-3`, `den-small`, `den-stairs`, `den-warden`, `den-cave`, `deep-mouth`, `deep-tunnel`, `deep-out`, `deep-view` (a flight), `deep-map`, `deep-town`, `deep-alone`, `deep-up`.
  - `+hud` after any other name keeps the display on for that shot, such as `fight+hud:8`.
- **Staged, not played:** in every shot but the `play-` ones, a filmed fighter never runs out of health, and counts and draws are set up beforehand. The shots in `MoreClips.cs` and the files after it are all staged, the `play-` ones too: their moves, the foe's health and what a person remembers are set so that the moment happens.
- **What comes out:** 1080p at 60 frames a second, or upright for Shorts. `--size`, `--fps` and `--hud` change that. Each shot is also kept on its own in a folder beside the video. There is no sound yet.
- **The first playable version** (PR 48) can be filmed too, in a second copy of the repository. Build and import that copy as above, then add `--game ../soulbound-first/client/game` and use the shots `first-shrine`, `first-fight`, `first-parry`, `first-edge` and `first-human`:
  ```
  git worktree add --detach ../soulbound-first b2509ef
  git -C ../soulbound-first apply "$(pwd)/tools/film/first-version.patch"
  ```
- The frame rate of the video is always even, however slowly the computer draws. A slow one only takes longer. The same shot can be filmed again after a change, for a before and after.
- While it films, `client/game/override.cfg` sets the picture's size, because Godot ignores `--resolution` for movies. It is removed at the end. If the tool was stopped by force, delete it, or the game keeps that window size.
- Where drawing is slow, `--every 12 --fps 12` draws one picture a second. That is enough to check how a shot is staged.
- One shot can be about three minutes long at most, because Godot's movie file stops at 4 GB.

## Known limits

- Mining asks for 200 ore, and the Sunfields have two iron veins, so one life can't earn it here. It waits for more regions, like the deeds that count ore, gems, metal or kinds of plants for the Slime.
- Fishing's deed asks for ten kinds of fish, and the Sunfields have three. It waits for more regions.
- The town's doors don't open, so people go in only by vanishing at their door. The player walks through people. New souls should start in the town instead of at the wayshrine, as the spec says.
- Time and weather only change the look. The aether shifts in the spec aren't built yet.
- Guarding spells isn't in the spec. For now a guard works on them, but only melee hits count toward Parry.
- Magic is twelve bolts. Bursts, unstable compounds, weaves of your own and Mana Sense come later. Casting borrows the guard and swing moves until there is one of its own.
- The spec doesn't say how a first spell is earned, what stability loss does in numbers, or whether dense aether lowers the cost (Magic tab) or speeds the refill (Numbers tab). The game does the second.
- Taking a skill off the bar entirely isn't possible, only changing which eight are on it.
- The leaps have only been tried by scripts and test bots. The bots never use Gust Step.
- The spec's second set of four skills uses Q, E, R and F, which the slice uses for other things.
- The Battle Will tab lists Power Strike at 10 Will. The Numbers tab's formula gives 11.6, and the game and the simulator use that.
- Crystals are only counted on screen until there are items.
- System fonts stand in for Marcellus and Figtree.
- No sound or other players yet, so nobody can answer a call for help.
- There is one soul on a computer. Old souls that were set aside can only be brought back by hand (see "Your soul is kept").
- The world waits while the game is closed. That is a rule for playing alone, and ends when worlds run on a server.
- Awakened Anchor Point doesn't bring allies yet, and Swap doesn't trade places with one. The birthright cooldowns and the price of a Birthright echo are test values.
- Choosing a turning isn't built. Neither is passing into the Drift at a shrine.
- Some numbers here are feel, not rules: movement speeds, reach, each creature's warning time and reach. Fight timings that affect the rules are in `data/config.json` under `assumed.liveCombat`.
