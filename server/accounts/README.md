# Accounts and souls

Part 1 of the shared server: who somebody is, and that nobody can listen in. A player signs in at the **gate**, over TLS. The gate hands out an **entry**: a number and a key. With it the game enters a **region**, and every message between the two is encrypted.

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
dotnet run -c Release --project server/played-server -- --port 7777 --database "$SOULBOUND_DATABASE"
```

`--join=` still opens the [two-player test](../played/README.md) without signing in, on a server without a gate.

| Folder | What is in it |
|---|---|
| `accounts` | What the game and the servers share: names, messages to the gate, encryption. No packages |
| `gate` | The gate, passwords, limits, and where accounts are kept (PostgreSQL, or memory for tests) |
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

## Tools

Both ask for the name instead of taking it as an option, so that it doesn't stay in the shell's history. `SOULBOUND_DATABASE` says where the database is.

- `gate-server -- delete`: deletes an account with its soul and everything known of it. Somebody who is playing is put out within about 10 seconds. Backups have to be deleted too.
- `gate-server -- unname`: takes a soul's name away. It has to choose another before it can enter again, and nobody can have the old one any more.

## What never goes into the repository

- `data/private/words.txt`: words nobody may have in a name. One in each line, `#` for a remark.
- `data/private/passwords.txt`: the most common passwords.
- The gate's certificate, which it makes itself at the first start. It lies in the user's own folder for program data, under `Soulbound/gate`.

Git ignores them, and a test checks that. Without the two lists the gate works with its built-in rules, and says so when it starts. The gate never writes down a name, a password, a key or an address.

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
- Bans and penalties come with chat, in part 6. Signing in with Steam is step 12.
