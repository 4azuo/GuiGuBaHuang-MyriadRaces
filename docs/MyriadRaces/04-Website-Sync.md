# Myriad Races - Website sync (phase 2)

The mod side of the character pages of the website (`FPage`, its `docs/01-Features.md` "Characters" and
`docs/03-Anti-Cheat.md`). The server side is built in that repository; this file is the contract between the two.

## Character code `MR1:`

`MR1:` + base64 of the gzip of a JSON (Newtonsoft, PascalCase keys, nulls left out), like the `DOC1:` codes of Dao of
Creation (`Object/CharacterCode.cs`). Never the save file. Limits: at most 256 KiB of JSON (64 KiB before the state), `Name` and every journal
`Value` at most 64 characters (cut), at most 500 journal entries in a code (the rest goes with the next sync). The
website cannot trust `Grade`, `Phase`, `Race` beyond its bounds checks: it shows them as reported by the mod.

| Key | What |
|---|---|
| `Format` | 1 |
| `Mod` | version of Myriad Races (`MYRIAD_RACES_VERSION`) |
| `SaveId` | 32 hex chars, made at the first load of the save by Myriad Races and written to disk at once, before the first save of the game (one save = one character) |
| `Linked` | `birth`: the journal started with a new character; `late`: an older save, its journal started later (Unverified) |
| `Name`, `Race` | name of the character, race id (`human`, `demon`, `devil`, `spirit`, `dragon`, `ghost`; empty before the choice) |
| `Grade`, `Phase` | realm (1..10) and its phase (the game's `roleGrade`: grade, phase) |
| `Year`, `Month` | game time of the code (year from 1, month 1..12) |
| `Mods` | the loaded mods: `[{ "Id": soleID, "Workshop": Workshop id or "", "Name": name (40), "Version": version (24) }]` (Name and Version from the last export of the mod editor, `g.mod.GetModProjectData`; the Version of a signed mod from its manifest, ours from `MYRIAD_RACES_VERSION`: a build does not export again. The website puts the version of the manifest it checked); the list is public on the character page (other players can pick the same mods) |
| `State` | optional, not in the hash chain (absent: the website keeps the last one): `Stones`, `Age` / `Lifespan` (years), `HeartSlots` (the heart-method slots), `Look { Portrait: 19 ints, Model: 6 ints }` (1.0.7: ids of its looks, for its visits, [11-Visitors.md](11-Visitors.md)), `Sect { Name, Position }`, `Stats [{ Key, Name, Value, Max?, Base? }]` (30, the character window; Value and Max with every bonus in, Base the game's `baseValue` before them, of Max when there is one; Base absent before 1.0.7), `Luck [{ Id, Name, Desc?, Grade? }]` (the hidden destinies left out), `Equipment [{ Id, Name, Slot?, Grade?, Level?, Taoist? }]`, `Skills [{ Id, Name, Kind?, Grade?, Level?, Slot?, Code?, Taoist? }]` (`Taoist` of an item or an art, from TaoistApi 10 `GearJson`, absent with an older Taoist: `Refine` / `Expert { Level, Exp?, Next? }`, `Adds [{ From, Name, Value, Tier?, Need? }]`, at most 20, the stats it gives: From basic / expert / refine / slot, Tier the quality 1..7 of a refine slot, Need the refine level that unlocks it; every art learned; Code: the `DOC1:` code of an art forged with Dao of Creation (DocApi 5, at most 4096 characters, none for a fused one): the website links it to the art of its library with the same design; Kind attack (left click) / spell (right click) / step / ultimate / ability (a heart method); Slot: the slot it is equipped in, 0 for the kinds of one slot, the index of a heart-method slot; none: not equipped), `Bag [{ Id, Name, Count, Grade? }]` (kept by the website, shown to the owner of the character only), `Taoist` (what Taoist adds, from TaoistApi 6 `ProfileJson`: `Paths` / `Crafts [{ Key, Name, Value, Level, Max, Exp?, Next? }]`, `Stats [{ Key, Name, Value, Unit }]`, `Rebirth { Count, Level }`, `Family { Spouse?, Children, Grown, Clan?, ClanMembers }`, `Assets { Houses, Debt, Team, TownMaster }`, `SM { Preset, Name, Score, Tier, Title, Options? [{ Key, Group, Name, Kind, Value, Text?, Changed? }] }` (Options: TaoistApi 9, every option of the S&M window by section, at most 150; Kind `toggle` 0 / 1, `percent` 50 = +50 %, `number`, `choice` with its Text; Changed: not the default; the rest TaoistApi 7: the S&M configs of the save, the preset -1 Default / 0..10 Level n / -2 Custom and its name, the P, its tier 0..5 and title; absent before); absent with an older Taoist); names in the player's game language; bounds of the website cut by the mod (`Object/CharacterState.cs`, `Helper/CharacterStateReader.cs`). A website that refuses a code that big (`invalid_code` / `too_big`, an older one: 64 KiB) gets it again at once without the bag |
| `Journal` | the entries the server has not acknowledged yet (all of them before the first sync) |
| `Nonce` | the nonce the server gave at the last sync ("" before the first) |
| `Arts` | the names of the martial arts the character forged or was given with Dao of Creation (at most 50, 64 characters each; empty: none or no Dao of Creation) |
| `Achievements` | the achievements of Myriad Races the character unlocked: short ids (`race_human`, `bl_devour`... [09-Achievements.md](09-Achievements.md)) |
| `Bloodline` | optional (absent: no bloodline yet; not in the hash chain, its awakenings are): `{ "Level": 0..9, "Points", "Foreign": { race: tier 1..3 }, "Impurity", "Devoured", "Inherited" }` ([10-Bloodlines.md](10-Bloodlines.md)) |
| `Fortune` | optional: the tier (0..5) of the fortune of every race in the character's world (`{ "human": 3, ... }`): the seasons of the factions are counted from it |
| `Signatures` | the mods checked by ModLib (`ModSignatureHelper.Mods`): `[{ "Id": soleID, "Verdict": "confirmed" \| "warning" \| "danger", "Manifest": SHA-256 lowercase hex of the exact bytes of its ModSignature.json, "" when none }]` (`WebsiteEvent.SignaturesOf`). Verified needs Myriad Races and every loaded signed mod of the studio (ModLib, Taoist, Dao of Creation) `confirmed`, each manifest one the website checked itself; absent (a version before it): never Verified |
| `Trainer` | `true`: the cheat trainer of Taoist is on in this save (S&M configs; `TaoistBridge.TrainerOn`: its event is loaded only then): the website adds the flag `trainer`, kept, never Verified. `false`: off; absent: a version before 1.0.4 |

More keys may come (a `Format` 1 reader ignores the keys it does not know).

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
| `bloodline` | `<race>\|<level>` | an awakening of the player's bloodline (levels 3, 6, 9: [10-Bloodlines.md](10-Bloodlines.md)) |
| `boss` | `<BattleUnitAttr id>\|<name>` (the name in the language of the player, `\|` replaced, at most 40 characters; empty for some bosses before 1.0.8: now the one of the table BattleUnitAttr) | the first kill of each boss of the game by the player, in a battle that counts (not a spar, the arena: `DungeonHelper.KillCounts`; `BossesKilled` of the save) |
| `defeated_by` | the id on the website of the character of a visitor ([11-Visitors.md](11-Visitors.md)) | 1.0.8: a visitor struck the player down and the battle was lost (each time; not a spar, the arena). The website makes the name and the link from the id: no name of another player is written in the save's journal |
| `rebirth` | `<rebirth count>\|<the grade before it>` | a rebirth of Taoist (TaoistApi 5: `RebirthCount`, `RebirthLevel`; written at once by `RegisterRebirthCallback`, else at the next month), before the `realm` entry of grade 1 it brings; the rebirths before the journal started (or before this version: `LastRebirth` read once) are not written. An older Taoist: none, the grade going back is `realm_down` |

More kinds may come; the server keeps unknown kinds and does not check them.
The server checks: the chain unbroken from its last acknowledged entry, the nonces of the entries matching the nonces it
gave, game time never going back, realms one grade at a time (from grade 1 again after a `rebirth`: one more than the
last, from a grade above the last one's, else `rebirth_bad`), realm against game years (`realm_early`, review) and real
time (`too_fast`, review).

## Sync

`POST /api/integrate/tol/v1/characters/sync`, headers `X-Fouru-Client: tol/modlib@<ModLib version>`, `X-Fouru-Mod:
tol/myriad-races@<version>`, `Authorization: Bearer <access token of the account linked in ModLib>`, body
`{ "code": "MR1:..." }`.

| Answer | What the mod does |
|---|---|
| 200 `{ "acked": seq, "nonce": "...", "url": "...", "verified": bool }` | drops the entries up to `acked`, keeps the nonce, shows the url |
| 200 with `"manifests": [sha256...]` | the manifests the website has not checked yet: sent (`POST tol/v1/signatures {manifests: [{Manifest: base64 of ModSignature.json, Signature: ModSignature.sig}]}`, each once a game session: `WebsiteEvent.SendManifests`), then the code again at once (the player told by that answer) |
| 200 with `"faction": { "id", "name", "title"?, "races": [...], "members" }` or `"faction": null` (phase 3) | the faction of the character kept (`WebsiteEvent.Faction`), shown in the website and bloodline windows, a tip when it changed (joined, left, a new title), the achievement `faction`; no key `faction` (an older website): nothing changes. Name and title cut to 40 characters; cosmetic only, never power |
| 409 `{ "error": "journal_gap", "acked": seq }` | sends again from `acked` + 1, once, at once (it keeps every entry not acknowledged; when the website lost entries the mod dropped already, the character cannot be synced any more: told) |
| 409 `{ "error": "save_taken" }` | the save is the character of another account: shown to the player (delete it with that account first) |
| 400 `{ "error": "invalid_code", "reason": "..." }` (format: `prefix`, `unreadable`, `too_big`, `format`, `save_id`, `linked`, `text`, `race`, `realm`, `time`, `mods`, `journal`; checks: `chain`, `nonce`) | shown to the player, the reason in the log |
| 409 `{ "error": "too_many_characters", "max": n }` | shown to the player with `max`, the slots of the account; when the player asked this save in the place of a character: that one deleted, then sent again (Connect window) |
| 401 (account signed out: ModLib forgets its keys) / 403 `reason: client_scope` (no `characters:sync` for the mod) / 426 `client_outdated` / 429 (20 syncs a minute per account) | shown to the player |

The website reads the code strictly: `SaveId` 32 lowercase hex, `Race` "" or one of the 6 ids, `Grade` 1..10, `Phase`
0..9, `Year` >= 1, `Month` 1..12, `Kind` `[a-z_]{1,24}`, `Value` / `Name` at most 64, `Hash` 64 lowercase hex, `Prev` ""
or 64 hex, at most 500 entries and 300 mods. An entry it acknowledged already, sent again, is accepted; an older save
loaded again (its journal branching off an acknowledged `Seq`) replaces the entries after the branch (flag `reload`:
not Verified). Verified: `Linked` = `birth`, entry 1 `born`, no flag `reload`, `realm_down`, `realm_skip` (more than one
grade in an entry), `rebirth_bad`, `cheat_mod`, `fake_mod`, `trainer`, `not_born`, and every signed mod `ok` at this sync (`Signatures`). The page of the character is `<site>/tol/characters/view?id=<n>`; a code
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
The base URL is `FouruWebsite.API_BASE` (`https://fpage.site/api/integrate`), or the environment
variable `FOURU_API_BASE` (development: `http://127.0.0.1:8787/api/integrate` of `wrangler dev`).
The call itself is `FouruWebsite.Account.PostJson("tol/v1/characters/sync", json, "tol/myriad-races@<version>")`
(`WebsiteEvent.SYNC_PATH`, `WEBSITE_CLIENT`); a 401 that is not `token_expired` signs the account out in ModLib.

The Connect window (`Mod/WebsiteEvent.Window.cs`): the button "Connect" of the player's character window, a painted screen like
the choice of the race (`Helper/DuskScreen.cs`). Left: the character of this save (race, realm, date, Verified; the account
linked, the choice of the save, save id, entries waiting, faction, page). Right: the characters of the account, 5 a page (race,
realm, date, last sync, Verified, stopped), or "Link an account". Under them the last result, "Copy code", "Auto sync",
"Sync now", "Close". A failed link is told in the window, or in the game's text window when it is closed; a successful one is
not: the characters of the account are simply shown.

### This save in the place of another character

`Mod/WebsiteEvent.Replace.cs`, `Object/AccountCharacters.cs`; both calls with the scope `characters:sync`:

- `GET tol/v1/me/characters` when the window opens, after a link, a sync or a deletion while it is open (never for a monthly
  sync with the window closed).
- "Replace" on a character, only while this save is not a character of the account that syncs (`AccountCharacters.CanReplace`);
  then the old and the new one side by side, "Delete and replace" / "Cancel". Nothing is sent before the confirmation.
- Confirmed: **this save is sent first**. Taken by the website: the old character is deleted after it
  (`DELETE tol/v1/characters/{id}`). Refused with `too_many_characters` (checked last, after the code and the account): the old
  one is deleted, then this save is sent again. Any other refusal deletes nothing.
- A save whose own character was deleted on the website is sent as a new one without the question: the player just answered it.

## Journal of the mod (`MR_WebsiteEvent`, saved with the save)

`SaveId`, `Linked`, `Journal` (`Object/CharacterJournal.cs`: the entries not acknowledged, `Acked` / `AckedHash`, `Nonce`,
`LastSeq` / `LastHash`), `LastRace` / `LastRealm`, `Url`, `Verified`, `Choice` / `ChoiceUser`, `SyncedUser`, `LastResult` / `LastResultAt`,
`PortraitHash` / `PortraitLook`. The first entry at the first load of the save
(`born` when the game month is the first one, otherwise `linked`); the race and the realm compared every month (and
before a code is made): a change writes an entry.

Sync: "Sync now" of the character's Website window (linked first in the browser when not linked yet), or by itself **at the
end of every month** when the player chose so for this save.

The choice of the save (`Choice` `yes` / `no`, `ChoiceUser`; `Object/SyncChoice.cs`): a save without an answer asks once the
map is quiet after the load (a new character: after its race): yes with the account linked, yes with another account
(signed out in ModLib, for every mod of Fouru, then linked in the browser), or no. The answer is kept in the save and
changed with "Auto sync" of the Website window; "no" is not asked again.

| Answer of the save | Account linked | At the load | Every month |
|---|---|---|---|
| none | any | asks | nothing |
| no | any | nothing | nothing |
| yes, A | A | nothing | sent silently |
| yes, A | B | asks which one | nothing (asked once for B when it was linked during the game) |
| yes, A | none | asks to link again | nothing |

The browser is only opened by an answer of the player, never by a load or a month. Two monthly syncs are at least 6 s apart
(`AUTO_SECONDS`), a minute after a 429 (`BUSY_SECONDS`); a month without a sync loses nothing, the journal goes with the next
one. A failure that passes by itself (429, no answer, a server error) is not told; another one is told once, not every
month. The Website window shows the account linked, the choice and the last result (`LastResult`, `LastResultAt`). The yearly
report of the relations (`RelationHelper.Report`) follows the same choice.

A character deleted on the website (400 `invalid_code` reason `nonce`, or `journal_gap` with `acked` 0, while the mod had
entries acknowledged: `SyncChoice.IsGone`) can only start again: a new journal, `Linked` = `late` (Unverified). The player is
asked first; not when it was the character of the account before (`SyncedUser`) and the player chose another account since.
So a save moves to another account: delete the character with the old account, then choose the other one (before that the
website answers `save_taken`).

The character only goes from the game to the website: what comes back (`acked`, `nonce`, `url`, `verified`) changes no
data of the character.

Portrait: when a sync answer gives the `id` of the character (a newer website), the portrait is drawn (the game's portrait
art, `Helper/PortraitCapture.cs`, cropped to the figure, PNG 256 x 320, 4:5, about 30 KiB, at most 128 KiB) and sent
`PUT tol/v1/characters/{id}/portrait` (`image/png`, the same token, `WebAccount.CallBytes`) when its hash changed since the
last one the website took (`PortraitHash` of the save), or when the answer says the website has none (`portrait: false`:
it keeps a portrait a year, then deletes it). Nothing is drawn while the looks are the same (`PortraitLook`,
`PortraitCapture.LookOf`). Silent: no answer, 429, a server error or a portrait not drawn is tried again after 5, 20 and
60 s, a refusal (another 4xx) is not; then nothing for 10 minutes. The log gives the status and the reason.

The portrait and the icons are sent for every character, Verified or not (an older website refuses them for one not
Verified: `403 not_verified`, `not_yours`; logged only). The website keeps an icon a month, a portrait a year; it asks for them
again after. An icon it has is not asked again in the same game session (`IconUpload`).

Icons (one shared icon per game id for the whole website): after that sync, `POST tol/v1/icons/missing {item, skill,
luck}` (the ids of the state's equipment and bag, skills; at most 2000) asks which ones it lacks, then the missing ones
are drawn from the game's own sprites (an item: the icon the game draws for it, `UIIconTool.CreatePropsIcon`, its sprite
named by the item's config; a skill: `SpriteTool.GetMartialPropIcon`), PNG 64 x 64 at most 12 KiB, and sent by 50
(`POST tol/v1/icons {icons: [{Kind, Id, Data}]}`), at most 4 calls a sync (the rest goes with the next sync). The luck has
no icon in the game (a coloured label): none sent. `Helper/IconUpload.cs`; silent, an older website (404): nothing.

The state also has the battles (1.0.8, `Object/BattleStats.cs`, counted since `SinceYear` / `SinceMonth`): `Battle { SinceYear, SinceMonth,
Totals, Dealt, Taken }` (`Dealt` / `Taken`: the damage by type of ModLib, counted since the save has ModLib) and `Monsters [{ Id, Name, Kind:
common | elite | boss, Count }]` (at most 600; Id: that of `BattleUnitBase`). The game has no icon of a monster: `Helper/MonsterCapture.cs`
films its battle model off-screen, a PNG with a transparent background of at most 12 KiB, sent as an icon of the kind `monster`: one
filmed at a time, at most 50 a sync, only those the website lacks.

## Transparency: the Data page and the "?" (1.0.7)

The Connect window shows what the mod exchanges with the website, so that nobody has to take our word for it:

- **Data** (`WebsiteEvent.Data.cs`): the last 40 requests since the game was started, each with its real content, sent and received, JSON
  readable, the `MR1:` code unpacked, "Copy all". Only the pictures are shown by their size, and the id of the save is
  shortened: with it another account can remove the character of a guest from the website ("Copy code" has it in full, the website needs it). In memory only (`Object/WebTraffic.cs`).
  "What the next sync would send" is made without sending anything, without an account too.
- Every request of the mod goes through `Helper/WebCalls.cs` (as the player) or `PolicyHelper.Get` (no account), which keep it; a unit
  test (`WebTrafficTests.EveryCall_IsKept`) refuses any other. Not on the page, and said there: the requests of ModLib itself (link of the
  account, error reports). The key of the account is never kept.
- **"?" of the sync**: one way (the website changes neither the character nor the save; one exception, said: a faction joined there unlocks an
  achievement and its bonus), playable offline, and what the world downloads apart from it even without an account (policies, relations of the races).
- **"?" of the visitors**: they only imitate what other players synced, to make the world livelier; nobody plays them, nothing goes back.

A change of what is sent or downloaded changes these texts too (`data_localText.json`), and the privacy policy of the website.
