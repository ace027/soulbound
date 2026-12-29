# Accounts, souls and chat

Parts 1 and 6 of the shared server: who somebody is, that nobody can listen in, and how players write to each other. A player signs in at the **gate**, over TLS. The gate hands out an **entry**: a number and a key. With it the game enters a **region**, and every message between the two is encrypted.

**Everything listens on 127.0.0.1 only.** Nobody outside this machine can reach it. Letting anyone else in needs Dyllan's yes. Before that, **somebody who knows security has to look at `Seals.cs`, or a well-known library has to take its place**, and the gate needs a real certificate.

## Try it

Without a database. The accounts are gone when the server stops:

```
dotnet run -c Release --project server/played-server -- --port 7777 --gate 7700
godot --path client/game -- --gate=127.0.0.1:7700 --race=human
```

With PostgreSQL, and the gate as a program of its own, as it will be later:

```
export SOULBOUND_DATABASE="Host=...;Username=...;Database=..."
dotnet run -c Release --project server/gate-server -- serve --port 7700 --region 127.0.0.1:7777
dotnet run -c Release --project server/played-server -- --port 7777 --database "$SOULBOUND_DATABASE" --gate-at 7700
```

`--gate-at` tells the gate who stands where, which Say and Region need. Without it, only World and Whisper work.

`--join=` still opens the [two-player test](../played/README.md) without signing in, on a server without a gate.

| Folder | What is in it |
|---|---|
| `accounts` | What the game and the servers share: names, messages to the gate, encryption. No packages |
| `gate` | The gate, passwords, limits, chat, its filter, reports and penalties, and where accounts are kept (PostgreSQL, or memory for tests) |
| `gate-server` | The gate as a program, and the tools below |

## The rules

First values, approved on 2026-12-29.

- **One soul for each account.** Whoever signs in last has it. The game before is told so, and its entry is worth nothing from that moment. The new game gets the same body, as hurt as it was.
- **Signing in** takes a name and a password. No email, no real name. So a forgotten password can't be replaced yet.
- **Passwords** have at least 12 characters and aren't easy to guess. Only a slow hash is kept: PBKDF2 with HMAC-SHA256 and 600,000 rounds.
- **A soul has one name** for all its lives: 3 to 16 letters, no spaces. Nobody can have a name that looks like another's, or like somebody's or some place's in the game.
- **Limits** within 15 minutes: 10 wrong passwords for one sign-in name, 30 from one address, 5 new accounts from one address. A wrong name and a wrong password get the same answer, take the same time, and count the same.
- **Souls from the game played alone** can't come in, because their owner can change the file.

Two things these rules can't prevent. Making an account does tell whether a sign-in name is taken, five times in 15 minutes. And somebody who knows a sign-in name can keep its owner out by guessing wrong, which is why the sign-in name is never shown to anyone.

## Chat

First values, approved on 2026-12-29. In the game, Enter opens the chat, Tab changes the channel, `/w Name` whispers, and a click on a name offers to whisper, block or report. `--join=` has no chat.

| Channel | Who hears it | How often |
|---|---|---|
| Say | Everybody within 30 m | 5 lines in 10 s |
| Region | The region | 1 line in 10 s |
| World | The world | 1 line in 60 s |
| Whisper | One soul | 5 lines in 10 s |

- **A line** has at most 200 characters. Whoever keeps writing too fast can't write for a minute.
- **The filter** puts stars over bad words, also when they are written with spaces, digits or letters that look alike. Who wants it strict doesn't get such lines at all. The worst words are never sent.
- **Whispers** come from everybody, only from souls the player wrote to, or from nobody. Whoever whispers in vain isn't told why.
- **Blocking** hides a soul everywhere, in every world. The other one isn't told.
- **Nothing is kept**, except in a report. The gate remembers lines for 10 minutes in its memory, so that they can be reported.
- **A report** keeps the line and up to 10 lines before and after it that the reporter heard. Of a whisper, only what the two wrote to each other. It is deleted when somebody has decided, and after 90 days at the latest. The game says so before a report is sent.
- **A person decides every penalty.** Nothing is ever muted or banned by itself, apart from the minute above.

The gate knows where souls stand because each region tells it once a second. A region proves itself with `region.pass`, a file the gate makes beside its certificate.

## Tools

They ask for a name instead of taking it as an option, so that it doesn't stay in the shell's history. `SOULBOUND_DATABASE` says where the database is.

- `gate-server -- reports`: shows one report after the other, with what the soul was punished for before, and asks what to do: nothing, mute for 1 hour, 1 day or 7 days, ban from this world, ban the account, take the name away, or end the penalties that hold now.
- `gate-server -- penalize`: the same choices for a soul without a report, also to take a mistake back. Somebody who is banned while playing is put out within about 30 seconds.
- `gate-server -- delete`: deletes an account with its soul and everything known of it. Somebody who is playing is put out within about 10 seconds. Backups have to be deleted too.
- `gate-server -- unname`: takes a soul's name away. It has to choose another before it can enter again, and nobody can have the old one any more.

## What never goes into the repository

- `data/private/words.txt`: words nobody may have in a name. One in each line, `#` for a remark.
- `data/private/chat-words.txt`: words for the chat's filter. `word` alone, `word*` and `*word*` also inside others, `!word` is never sent.
- `data/private/passwords.txt`: the most common passwords.
- The gate's certificate and `region.pass`, which it makes itself at the first start. They lie in the user's own folder for program data, under `Soulbound/gate`.

Git ignores them, and a test checks that. Without the lists the gate works with its built-in rules, and says so when it starts. The gate never writes a name, a password, a key, an address or a line of chat into its log.

## How the encryption works

AES-GCM with 256-bit keys, from .NET itself. `Seals.cs` begins with the layout of every packet.

- A game draws a random number when it starts, and the region draws one for every game that knocks. The keys follow from both numbers and the entry's key (HKDF), so every session and each direction has its own.
- Each message has a count that only goes up, and the count is the nonce. So none is ever used twice with the same key. The game keeps the count for every region run that ever answered, so an old answer played again can't start it anew.
- The region and the game refuse whatever was changed, came before, or is more than 64 messages old. What was recorded before a region started again is worth nothing to it.
- An entry is good for 24 hours at most. The region looks it up again every 10 seconds. While the database is away, everybody stays.
- It adds 33 bytes to a message.

**The review found a real fault in the first version:** an old answer from the region, played again, made the game use the same key and count twice. It is fixed and has a test. But a fault like that is a good reason to take a well-known library before anything goes public.

What it doesn't do: **an entry's key lies in the database while the entry is good.** Whoever can read the database and has recorded the traffic could read it afterwards.

## Not yet

- The life is still made up on entering. `IAccounts.Keep` and `Kept` can store a soul and a life, and refuse an older entry, but nothing calls them before part 4.
- A game whose region starts again finds it, but isn't let into a body again. That is part 4 as well.
- A player isn't told what became of a report.
- Party and Covenant channels come with step 9.
- Writing needs a keyboard. A gamepad can't open the chat.
- The open chat covers the place where the game shows companions and quests. Neither is on the shared server before part 5, which has to move one of them.
- Signing in with Steam is step 12.
