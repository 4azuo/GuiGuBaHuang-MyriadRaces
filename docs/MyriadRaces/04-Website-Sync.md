# Myriad Races - Website sync (phase 2)

The mod side of the character pages of the website (`GuiGuBaHuang-FPage`, its `docs/01-Features.md` "Characters" and
`docs/03-Anti-Cheat.md`). The server side is built in that repository; this file is the contract between the two.

## Character code `MR1:`

`MR1:` + base64 of the gzip of a JSON (Newtonsoft, PascalCase keys, nulls left out), like the `DOC1:` codes of Dao of
Creation (`Object/CharacterCode.cs`). Never the save file. Limits: at most 64 KiB of JSON, `Name` and every journal
`Value` at most 64 characters (cut), at most 500 journal entries in a code (the rest goes with the next sync). The
website cannot trust `Grade`, `Phase`, `Race` beyond its bounds checks: it shows them as reported by the mod.

| Key | What |
|---|---|
| `Format` | 1 |
| `Mod` | version of Myriad Races (`MYRIAD_RACES_VERSION`) |
| `SaveId` | 32 hex chars, made at the first load of the save by Myriad Races (one save = one character) |
| `Linked` | `birth`: the journal started with a new character; `late`: an older save, its journal started later (Unverified) |
| `Name`, `Race` | name of the character, race id (`human`, `demon`, `devil`, `spirit`, `dragon`, `ghost`; empty before the choice) |
| `Grade`, `Phase` | realm (1..10) and its phase (the game's `roleGrade`: grade, phase) |
| `Year`, `Month` | game time of the code (year from 1, month 1..12) |
| `Mods` | the loaded mods: `[{ "Id": soleID, "Workshop": Workshop id or "" }]` |
| `Journal` | the entries the server has not acknowledged yet (all of them before the first sync) |
| `Nonce` | the nonce the server gave at the last sync ("" before the first) |

Kept for later (sent empty): `Arts` (Dao of Creation designs), `Achievements` (phase 4); more keys may come (a `Format` 1 reader ignores the keys it does not know).

## Journal (hash chain)

Every entry: `Seq` (1, 2, ...), `Year`, `Month`, `Kind`, `Value`, `Nonce` (the nonce of the last sync when the entry was
written, "" before), `Prev` (the `Hash` of the entry before, "" for the first), `Hash` = lowercase hex SHA-256 of the
UTF-8 text `Prev|Seq|Year|Month|Kind|Value|Nonce` (`Object/CharacterCode.cs` `JournalEntry`). Test vector: the first
entry of a new character before its race is chosen, `|1|1|1|born||`, has the hash
`11bc6cc1de880d4fed2840b91af06696433a184b7d0901e48b477ed71385f0e8` (unit test `WebsiteTests.Hash_KnownValue`).

| Kind | Value | When |
|---|---|---|
| `born` | race id ("" before the choice) | the first entry of a new character (first month of the game) |
| `linked` | `grade.phase` | the first entry of an older save (the character existed before Myriad Races) |
| `race` | race id | the player chose a race |
| `realm` | `grade.phase` | a breakthrough (grade or phase up) |

More kinds come later (bosses, awakenings of the bloodline); the server keeps unknown kinds and does not check them.
The server checks: the chain unbroken from its last acknowledged entry, the nonces of the entries matching the nonces it
gave, game time never going back, realm against game years and real time (its own rules).

## Sync

`POST /tol/api/v1/characters/sync`, header `Authorization: Bearer <API token, scope tol>`, body `{ "code": "MR1:..." }`.

| Answer | What the mod does |
|---|---|
| 200 `{ "acked": seq, "nonce": "...", "url": "...", "verified": bool }` | drops the entries up to `acked`, keeps the nonce, shows the url |
| 409 `{ "error": "journal_gap", "acked": seq }` | sends again from `acked` + 1, once, at once (it keeps every entry not acknowledged; when the website lost entries the mod dropped already, the character cannot be synced any more: told) |
| 409 `{ "error": "save_taken" }` | the save is the character of another account: shown to the player |
| 400 `invalid_code`, 401 / 403 (token) | shown to the player |

The sync runs on a thread (the game is not held), its answer is applied on the main thread (`WebsiteEvent.Apply`).

## Settings of the player (ModLib `FouruWebsiteHelper`, 2.4.6)

The settings belong to ModLib: one account on the Fouru website for every mod of Fouru, kept in the global cache of
ModLib (`ModTitleEvent.WebsiteApiBase` / `WebsiteToken` / `WebsiteSyncOn`). The base URL (empty by default: no sync
until the website has a domain; in development `http://127.0.0.1:8787/tol/api/v1` of `wrangler dev`), the API token
(made on the account page of the website, pasted in the game; never the password), sync on / off (off: no call to the
server; the code can still be copied by hand). They are set in the "Fouru website" window of ModLib: its button in the
bottom-right corner of the title screen (left of Support), or the same button in the website window of the character.
The call itself is `FouruWebsiteHelper.PostJson("characters/sync", json)` (the Bearer token added by ModLib).

The website window of Myriad Races: the button "Website" of the player's character window (the character: save id,
linked at birth or late, entries waiting, its page; "Copy code", "Sync now", "Fouru website").

## Journal of the mod (`MR_WebsiteEvent`, saved with the save)

`SaveId`, `Linked`, `Journal` (`Object/CharacterJournal.cs`: the entries not acknowledged, `Acked` / `AckedHash`, `Nonce`,
`LastSeq` / `LastHash`), `LastRace` / `LastRealm`, `Url`, `Verified`. The first entry at the first load of the save
(`born` when the game month is the first one, otherwise `linked`); the race and the realm compared every month (and
before a code is made): a change writes an entry.
