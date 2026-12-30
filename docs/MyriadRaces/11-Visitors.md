# Myriad Races - Visitors (characters of other players as NPCs)

**Status: built in Myriad Races 1.0.7 and in `FPage` (2026-12-30); the website gives nobody before its opening date
(`VISITORS_OPEN`, below).** A Verified character of the website can appear as an NPC in the world of
another player. The first data of the website that changes a save, so both sides must agree: the owner of the character and
the player of the save. The website side is built in `FPage`; this file is the contract between the two.

## Who can come

Every rule must hold. The website filters first; the mod checks again what it receives.

| Rule | Checked with | Side |
|---|---|---|
| The character is Verified, its owner not banned | `verified`, `user_bans` | website |
| Its owner allows it ("It may visit the worlds of other players") | column `visits` of `tol_characters`, **on** by default (decided 2026-12-30) | website |
| The save allows visitors | `VisitorEvent.Enabled` of the save, **off** by default (decided 2026-12-30) | mod |
| The four mods are loaded on both sides: ModLib `flQrxq`, Taoist `nE7UL2`, Dao of Creation `rLvJjS`, Myriad Races `tzPClH` | `Mods` of the code | both |
| Version of each of the four: **the save's >= the character's**. A newer game reads an older character; an older one may lack its items and arts | `Mods[].Version` (from the signed manifest), compared as numbers, `v` dropped; unreadable: refused | both |
| Other mods: **allowed** on both sides (decided 2026-12-30). What they add and this game does not have is skipped; its stats are those of this world (below) | - | - |
| Any realm, not only the player's (decided 2026-12-30), up to the highest realm the NPCs of the world have reached | `Grade` | mod |
| Not a character of the player's own account, not already in this save (dead ones included) | character id | both |

A save without the four mods is told which ones are missing in the Connect window, and asks the website for nothing.

## Balance: the averages of the world

Decided 2026-12-30: the stats of the character are **not used**. The visitor gets the stats of an NPC of its realm in this world.

1. **Averages.** For every realm (grade and phase), the mean of each base stat (the saved property of the unit: before
   equipment, luck, race and Taoist) of the living NPCs. Left out: the player, the visitors (they would push their own average up every year), and the
   top and bottom 5 % of a realm of 20 NPCs or more. Worked out once a year, before the visitors.
2. **Few NPCs** (under 5 in a phase): the mean of the whole grade; still under 5: between the grades below and above. A realm
   above the highest of the world has no average: such a character does not come yet.
3. **Roll.** Each stat = the average x a random factor of **0.8 to 1.5**. The factors are rolled once, at the arrival, and kept in
   the save: rolled again every year, the same visitor could lose half its strength for no reason.
4. **Roots and masteries** (12) are averaged by rank: the best one of every NPC together, the second ones, and so on. The best root
   of the character gets the average of the best roots. By name, every visitor would be mediocre at all twelve.
5. Not taken from the averages (those of the new NPC stay): the speeds, talent, luck, mood, health and energy.

**The S&M configs of Taoist** are in the averages already: the NPCs of a save grew under its own configs. So the configs of the
character are not compared, and a character from an easy or a hard save fits either way. Nothing of the Taoist paths (Qi, body, merit...)
is copied, so a system turned off in the save stays off. A character played with the trainer on is never Verified, so it never comes.

The band and the limits are in `visitors_configs.json`.

## Every year: brought up to date

Decided 2026-12-30. Once a game year each living visitor is read again from the website:

| Part | What happens |
|---|---|
| Realm | as on the website, up or down (a rebirth of its owner's character), at most the highest realm of the world |
| Stats | the average of its realm *this* year x its kept factors: never the numbers of the website |
| Arts, destinies, race, looks | those of the website: of each kind of art given, what it learned here in between is forgotten; the destinies it was given and no longer has are taken back |
| Equipment | new pieces are given, those the character no longer has are taken back. A piece it **lost here** (robbed, sold, broken) is not given again: else one visitor could be robbed of the same treasure every year |
| Name | as on the website |
| Relations, sect, position, home, bag, stones | of this world: never touched |

- Dead here: stays dead, never read again.
- No longer readable (deleted, switched off by its owner, not Verified any more, a mod newer than the save's, or no answer):
  left as it is, an ordinary NPC growing by itself, asked again the next year. So an owner who turns the switch off stops the updates, not the copy.
- Applied on the quiet map after the end of the turn, one visitor at a time, after the averages ("Threads" below).
- A visitor whose character did not change since the last time (`syncedAt`): only its stats follow the average. The same for all of them when the
  website was asked less than 10 minutes ago (years pass fast): nobody new comes that year.

## What is taken from the character

| Part | Taken |
|---|---|
| Name, race, sex, realm, age | yes; the age at the arrival only, at most two thirds of its lifespan |
| Looks | yes: `State.Look` of the code (`VisitorBuilder.LookOf`: ids of the parts of the portrait and of the battle model). A part this game does not have: the one of the new NPC. A character synced before 1.0.7 has none: a random face |
| Battle stats | no: the averages of the world (above); the bonuses come from its equipment, destinies and race in this world |
| Equipped arts, equipment, destinies | by id, only ids this game has. An art the game refuses to equip (a heart method that asks for more) is learned only. Arts get their grade, but their affixes are rolled again (the code does not have them). Destinies: those of the game itself, for life, visible; not those of the mods (a race, a constitution: states their mod gives) |
| Bloodline | no: the website does not have it; it starts as any NPC of its race |
| Arts forged with Dao of Creation | no: the website leaves them out (their base alone would be another art) |
| Bag, spirit stones, sect, family, houses, debt, rebirths, Taoist paths | no (nothing to rob, no link to a world it is not in) |

Between two updates it is an ordinary NPC: it grows, joins a sect, can be befriended or killed. Nothing goes back to the website: what
happens to it here never touches the character of its owner (the journal of the *player* has a line when a visitor defeats them, `defeated_by`: 04-Website-Sync.md). Its info shows "Visitor: a character of <username>".

## In the game (mod)

- `Object/WorldVisitors.cs`: the rules without any game type (versions, the answer, averages, factors, who is picked), unit-tested.
  `Helper/VisitorBuilder.cs`: what touches the game (stats read, a visitor made or changed). `Mod/VisitorEvent.cs` (`MR_VisitorEvent`,
  Save): `Enabled`, `Seen` (character ids), `Living` (unit id -> character id, owner, `SyncedAt`, factors, roots, equipment and destinies given), the steps.
- The switch: Connect window, "Visitors" (`Mod/WebsiteEvent.Visitors.cs`), with the visitors living here. No account is needed. Turned off: nobody new comes, those already here stay.
- **Warning before it is turned on** (Turn on / Cancel): the visitors are written into this save for good, turning it
  off later stops the updates and does not remove them; keep a copy of the save to go back. The page also tells the player that
  their own characters may visit others, and where to switch that off.
- Turned on, it works at once, then once a game year. The living visitors are updated first, then new ones come.
- At most 2 a year and 10 living at once (`visitors_configs.json`). Every arrival is told once ("A traveller from another world...").
- Creation: `g.world.run.npc.AddUnit(grade, 1)`, then the realm, name, looks, race, destinies, stats, arts, equipment. The realm or the stats
  failed: the unit is removed; another part failed: left out and logged.
- The answer is data of other people: bounds and lengths checked again, no rich text in the names.

### Threads: the end of the turn never waits

The game's objects (`WorldUnitBase`, `g.world`, `g.conf`: Il2Cpp / Unity) are read and written on the **main thread only**: from
another one the game can crash or break the save. Everything else goes to a background thread.

| Work | Where |
|---|---|
| The calls to the website, the JSON, the checks (versions, bounds, lengths), what changed since the last time | background thread |
| Reading the base stats of the NPCs | main thread, a slice of NPCs every 100 ms, copied into plain numbers |
| The averages from that copy, the factors, the list of changes of each visitor | background thread |
| Making or updating one visitor | main thread, one visitor every 100 ms |

- The end of the turn only starts the request. The rest waits for a quiet map (`GameHelper.IsMapIdle`), and stops while a turn, a save, a
  battle or a drama runs; it goes on afterwards.
- A budget of 2 ms a slice (`SliceMs`). Making an NPC (`AddUnit`) is one call that cannot be cut: 57 to 95 ms measured (2026-12-30,
  1566 NPCs), once for each arrival; an update takes 2 to 8 ms.
- One visitor is changed whole in one step: a save made in between holds each of them either before or after, never half done.
  The queue is not saved: after a load, a year not done starts again with the next month.
- An answer that comes after another save was loaded, or after a return to the title, is dropped.

## On the website (FPage)

- `apps/api/src/projects/tol/visitors.service.ts`; the requests: `docs/12-API.md`. Migration `0033_tol_visits`: `tol_characters.visits` (**1**) and its index.
- `GET /api/integrate/tol/v1/visitors?ml=&ta=&doc=&mr=` + `&ids=` (those already there) or `&not=` (at most 60 not wanted): at most 8 new ones
  from a random place of the list, `{ open, visitors: [{ id, owner, name, race, grade, phase, mods, state, syncedAt }] }`. `state`: only what is taken
  (above). Never the save id: it is what ties a save to an account.
- The page of the character, its owner only: the switch and what it means. `PATCH /api/private/tol/v1/characters/{id} {visits}`, on the website only.
- **The warning, before the feature opens.** On by default means an owner may never touch the switch, so the warning cannot wait for it: the terms
  and the privacy policy say it (`TERMS_VERSION` raised: every account is asked to accept them again), beside the switch and in the Connect window too.
  **The endpoint gives nobody before `VISITORS_OPEN`** (a var of the API, unset: never): set it to a date at least 14 days after these terms are online.
- `packages/tol/src/character.ts` reads `State.Look`.

## Tests

- `tests/UnitTests/MyriadRaces/VisitorTests.cs`: versions, the answer, averages, factors, who is picked, the config file.
- TG-14 (in the game, no website): a visitor in a high realm, the year after, a piece of equipment lost, its info, the switch and its warning.
- FPage: `apps/api/test/visitors.test.ts`.
