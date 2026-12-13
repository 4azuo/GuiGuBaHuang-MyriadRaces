# Myriad Races - Website sync (phase 2)

The mod side of the character pages of the website (`FPage`, its `docs/01-Features.md` "Characters" and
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
| `boss` | `<BattleUnitAttr id>\|<name>` (the name in the language of the player, `\|` replaced, at most 40 characters) | the first kill of each boss of the game by the player, in a battle that counts (not a spar, the arena: `DungeonHelper.KillCounts`; `BossesKilled` of the save) |

More kinds come later (awakenings of the bloodline); the server keeps unknown kinds and does not check them.
The server checks: the chain unbroken from its last acknowledged entry, the nonces of the entries matching the nonces it
gave, game time never going back, realm against game years and real time (its own rules).

## Sync

`POST /api/integrate/tol/v1/characters/sync`, headers `X-Fouru-Client: tol/modlib@<ModLib version>`, `X-Fouru-Mod:
tol/myriad-races@<version>`, `Authorization: Bearer <access token of the account linked in ModLib>`, body
`{ "code": "MR1:..." }`.

| Answer | What the mod does |
|---|---|
| 200 `{ "acked": seq, "nonce": "...", "url": "...", "verified": bool }` | drops the entries up to `acked`, keeps the nonce, shows the url |
| 409 `{ "error": "journal_gap", "acked": seq }` | sends again from `acked` + 1, once, at once (it keeps every entry not acknowledged; when the website lost entries the mod dropped already, the character cannot be synced any more: told) |
| 409 `{ "error": "save_taken" }` | the save is the character of another account: shown to the player |
| 400 `{ "error": "invalid_code", "reason": "..." }` (format: `prefix`, `unreadable`, `too_big`, `format`, `save_id`, `linked`, `text`, `race`, `realm`, `time`, `mods`, `journal`; checks: `chain`, `nonce`) | shown to the player, the reason in the log |
| 409 `{ "error": "too_many_characters", "max": 200 }` | shown to the player (a character to remove on the website) |
| 401 (account signed out: ModLib forgets its keys) / 403 `reason: client_scope` (no `characters:sync` for the mod) / 426 `client_outdated` / 429 (20 syncs a minute per account) | shown to the player |

The website reads the code strictly: `SaveId` 32 lowercase hex, `Race` "" or one of the 6 ids, `Grade` 1..10, `Phase`
0..9, `Year` >= 1, `Month` 1..12, `Kind` `[a-z_]{1,24}`, `Value` / `Name` at most 64, `Hash` 64 lowercase hex, `Prev` ""
or 64 hex, at most 500 entries and 300 mods. An entry it acknowledged already, sent again, is accepted; an older save
loaded again (its journal branching off an acknowledged `Seq`) replaces the entries after the branch (flag `reload`:
not Verified). Verified: `Linked` = `birth`, entry 1 `born`, no flag `reload`, `realm_down`, `realm_skip` (more than one
grade in an entry), `cheat_mod`, `not_born`. The page of the character is `<site>/tol/characters/view?id=<n>`; a code
can also be pasted by hand on `/tol/characters/sync` (its nonce does not come back to the mod: the next sync of the mod
still works).

The sync runs on a thread (the game is not held), its answer is applied on the main thread (`WebsiteEvent.Apply`).

## The account (ModLib `WebAccount`, 2.4.8; declared in `Helper/FouruWebsite.cs`)

The Fouru website is declared by Myriad Races (`FouruWebsite.Account`: id `fouru`, its address, the client `tol/modlib`, the
headers `X-Fouru-Client` / `X-Fouru-Mod`); ModLib only makes the link and keeps the keys, and a mod declaring the same id
shares the account (one link for every mod of Fouru). ModLib signs in as the client
`tol/modlib` with the device sign-in of the website (FPage `docs/12-API.md`): the first "Sync now" of the website window of the
character, not linked yet, asks a code (no window of the game describes the website or the account; the title-screen
button of ModLib is off since 2.4.8), opens the /link page of the website in the browser, and the player allows it there; no
password or token is typed in the game. Keys: an access token of 24 h and a refresh token used once, changed every day
(at the title screen once 20 h old, on 401 `token_expired`); a refresh token used twice makes the website sign the
account out (link again). They are kept in the global cache of ModLib (`ModTitleEvent.WebAccounts["fouru"]`; the keys of ModLib 2.4.6 - 2.4.7
taken over once) encrypted with Windows DPAPI. Not linked yet, "Sync now" links the account first with no window of the
game (`RequireLink`: the /link page in the browser, sign in or create an account there, allow the code; then the
character is sent and the website shows `/tol/characters`). Sync on / off (off: no call to the server; the code can still be copied by hand) is in the same window.
The base URL is `FouruWebsite.API_BASE` (empty until the website has its domain: no sync), or the environment
variable `FOURU_API_BASE` (development: `http://127.0.0.1:8787/api/integrate` of `wrangler dev`).
The call itself is `FouruWebsite.Account.PostJson("tol/v1/characters/sync", json, "tol/myriad-races@<version>")`
(`WebsiteEvent.SYNC_PATH`, `WEBSITE_CLIENT`); a 401 that is not `token_expired` signs the account out in ModLib.

The website window of Myriad Races: the button "Website" of the player's character window (the character: save id,
linked at birth or late, entries waiting, its page; "Copy code", "Sync now"; a failed link is told in the game's text window, a
successful one is not: the character is simply sent).

## Journal of the mod (`MR_WebsiteEvent`, saved with the save)

`SaveId`, `Linked`, `Journal` (`Object/CharacterJournal.cs`: the entries not acknowledged, `Acked` / `AckedHash`, `Nonce`,
`LastSeq` / `LastHash`), `LastRace` / `LastRealm`, `Url`, `Verified`. The first entry at the first load of the save
(`born` when the game month is the first one, otherwise `linked`); the race and the realm compared every month (and
before a code is made): a change writes an entry.

Sync: "Sync now" of the character's Website window (linked first in the browser when not linked yet), or **once a game
year** by itself when the player turned on the option `Website.YearlySync` of S&M Configs (off by default): silent when
it works, a failure told. Turning the option on links the account in the browser when it is not linked
(`WebsiteEvent.WatchOptions`, every second, the player's own action); a game year never opens the browser. The
character only goes from the game to the website: what comes back (`acked`, `nonce`, `url`, `verified`) changes no
data of the character.
