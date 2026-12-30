# Myriad Races - Backlog

Open work (no TODO notes in the code). Ideas and the roadmap: [00-Ideas.md](00-Ideas.md).

## Setup

- Open the project once in the game's mod editor (`3849553033/ModProject/ModProject.cache` was written by hand from the
  Dao of Creation one: soleID `tzPClH`, Workshop id 3849553033, and so was `ModData.cache`, the editor's tables, empty:
  without it the editor says "Mod project corrupted!").
  `ModProjectPreview.png` (the picture of the project, a real PNG: the copy in `debug/Mod_tzPClH` and in the Workshop
  folder is the one the editor exports, encrypted) is rendered by `marketing/preview/render.ps1`.
- Error reports: to fpage.site (`ModConf/crash_reports.json` `Endpoint` `https://fpage.site/api/public/crash`, no BugSplat
  since 2026-12-13). Release or deploy it only once FPage says its endpoint is live.
- Signing (ModLib `docs/guide/10-Signing.md`): `ModMain.SIGNATURE_KEY_URL` set (fpage.site/keys/tzPClH.json, no key yet).
  The user makes the key (VS Code task "Release: New Signing Key"), puts the public key on FPage and the secrets in the
  repository ("Release: Set Signing Secrets"); the CI then signs the releases (`package-release.ps1 -Sign`).
  `ModMain.SIGNATURE_TRUSTS` also cross-checks Taoist (nE7UL2) and Dao of Creation (rLvJjS), whose APIs it calls, each by the key of its author, else (not signed yet: a release before the signed ones) by the Steam publisher of its Workshop item `76561198246281528`; a signature by another key, a changed file: **Cross-check by** red. It holds the key of ModLib (flQrxq): deploy or release Myriad Races with it only after ModLib
  2.4.8 is released **signed** on the Workshop (else every player sees "ModLib !": not from its author).
- Steam Workshop page: make it **public** (2026-12-12 the Steam API answers `result 9` for 3849553033: hidden, so the game
  cannot download the description and TT-01-14 is NG), paste the description (`marketing/workshop-description-mr.bbcode`), required items (ModLib 3385996759, Dao of Creation 3844723387); the pictures: take them
  with `run-promo.ps1 -Deploy -ConfirmTools` (TT-01, TR-01, TR-02: `SteamImg/promo-1.0.0/`, 29 pictures taken 2026-12-20 with ModLib 2.4.14, Taoist 6.6.7; TR-01 also pictures the features shared with Taoist and Dao of Creation), check them in the promo
  viewer, upload them with `SteamImg/Preview.png` in the mod editor.
- GitHub repository `4azuo/GuiGuBaHuang-MyriadRaces`: public (done); its release variables (Nexus Mods, optional).

## Phase 1 (mod)

- Races: done (`RaceEvent`; layers A to D of [00-Ideas.md](00-Ideas.md) section 4). Taoist required: the title screen
  check is done (`TAOIST_API_REQUIRED_VERSION` 3); still to add Taoist (3161035078) to the required items of the Workshop
  page. Balance of the special stats with the Taoist session (the bases of SCritChance and EvadeChance are small at low
  realms). To check in play: the balance of the stats, the share of the races among the NPCs.
- Races in the sects and the towns: done (`RaceSocietyEvent` + `.Duel` + `.Towns`, TG-05, TG-06; the NPC duels on ModLib
  BattlePowerHelper). Reviewed 2026-12-09: the tension now settles (`TensionFade`), a duel never kills (1 health left),
  infighting sends away a member of one of the two races in the fight, the sect master never dies in a death duel,
  siding with a race wins its members. To check in play: the tension of the sects after some years (the relations move
  with the frictions), the place of the buttons in the sect window, the duel windows in a real battle, the prices of the
  town shops with Taoist 6.6.1. No world-wide race panel (decided 2026-12-04).
- Conflicts between races: done (2026-12-13, `RaceConflictEvent`, [08-Race-Conflicts.md](08-Race-Conflicts.md), TG-10): feuds,
  wars (truce), alliances, clashes of the NPCs, the towns, the ambush of the player, the news of the player's race. To
  check in play: how often feuds and wars start in a real world (the thresholds of `conflict_configs.json`), the ambush battles.

## Phase 4 (achievements)

- Done (2026-12-13, `RaceAchievementEvent`, [09-Achievements.md](09-Achievements.md), TG-11): 18 achievements (races,
  sects and duels, conflicts), each a small stat of Taoist or intimacy for the player. To check in play: how soon the
  race and duel ones come, the values next to the stats of Taoist's own achievements. Later: the achievements of the
  bloodlines, the race fortune and the factions when those exist.

## Bloodlines (how each race grows)

- Done (2026-12-14, `RaceBloodlineEvent`, `RaceFortuneEvent`, [10-Bloodlines.md](10-Bloodlines.md), TG-12): the bloodline
  (levels, awakenings, ancestral returns), the essences and devouring them (foreign blood, impurity, backlash, cleansing),
  the inheritance of an elder, the fortune of the races, the Bloodline window, 8 achievements. To check in play: how fast
  the levels come (realms, awakenings), how often essences drop and the NPCs devour, the backlash, the fortune of each race
  in a real world, the place of the Bloodline button next to Taoist's buttons. Done (2026-12-16): the traits of the
  bloodline (three a race at the levels 3, 6, 9) and the essences of the monsters and bosses. To check in play: the
  traits next to the other sources of Taoist, how often the monsters and bosses drop, which dungeons and bosses are of
  another race than the beasts (`DungeonRaces`, `BossRaces` of `bloodline_configs.json`: empty yet). Not made: mutation
  and mixed blood, the essences in the town shops.
- Done (2026-12-21, `RaceFortuneEvent.Cohesion.cs` / `.Affairs.cs`, TG-13): the cohesion of the races (内聚) in the race
  fortune, the councils of elders (族老), the Race affairs window, TaoistApi 8 (the storylines and kills of Taoist),
  the cohesion in the yearly report to the website (`race|race`). Open:
  - done the same day: the deaths in the world outside a battle of the player (Harmony patches of the game's
    `UnitActionRoleDie` and `UnitActionRoleKill`, `RaceCohesionPatches`), the elders weighing 3 votes in the offline
    policy votes; to check in play: which of the two patches sees the NPC kills of the world (the log
    `MyriadRaces-Cohesion: die / kill`), and that a natural death is never blamed on a unit;
  - Taoist 6.6.8 required (TaoistApi 8, `TAOIST_API_REQUIRED_VERSION`): its release first, then the submodule updated;
  - to check in play: how fast the cohesion moves (Kill, Drift), the council and its tips, the Race affairs window, a
    hunt (the duel of the sects against a kinslayer), the storylines of Taoist (TaoistApi 8 in its working tree,
    2026-12-21);
  - the medians of the cohesion on the website (FPage side) once deployed.

## Later (ideas only)
- NPC growth turns (postponed 2026-12-11: the monthly NPC work of Myriad Races is still small): follow the S&M
  GrowUpSpeed of Taoist through ModLib `GrowTurnHelper` (Taoist sets `PeriodOf`; no TaoistApi needed). `ApplyRace` of
  the NPCs on their turn only (`GrowTurnHelper.Turns(w) > 0`; `Ensure` stays monthly, a new NPC applied at once); later,
  if the sects grow heavy, `RaceSocietyEvent.Month` by groups of sects (`GrowTurnHelper.Group`) with the tension, its
  fading and the friction chances over `GrowTurnHelper.Months(turns)` months (TG-05, `RaceSocietyTests`).

## Phase 2 (website sync of the numbers)

- Built as the **policies** voted by the players ([06-Policies.md](06-Policies.md)). Tested in the game with a copy
  set by `PolicyHelper.SetForTests` (TG-09). Done (2026-12-21): the modes online / offline / off (`Website.PolicyMode`),
  the offline vote of the NPCs every 10 game years (random votes), the monthly sync, the Policies window. Open: a test of
  the download (active, history) once the website's new endpoints are deployed; the Policies window seen in the game
  (its layout with many policies changed); the translations of the catalogue checked when the website changes it
  (`scripts/game/import-policies.py`, then the Translate tool).

## Phase 2 (website, repository `FPage`)

- Mod side only here ([00-Ideas.md](00-Ideas.md) section 6, the contract: [04-Website-Sync.md](04-Website-Sync.md)).
  Done (2026-12-10): the save id, the progress journal (hash chain: born / linked, race, realm), the character code
  `MR1:`, the website window (Copy code, Sync now; the account linked and sync on / off in the Fouru website
  window of ModLib 2.4.6, shared by the mods), the sync client (tested against
  a local test server, TG-07).
- The website is online at `https://fpage.site` (2026-12-13: `FouruWebsite.API_BASE` = `https://fpage.site/api/integrate`;
  its policies and relations answer). To check in play: the first link in the browser (/link), a sync of a real
  character, the refresh of the keys after a day.
- Done (2026-12-29): the choice of each save (sent every month or not, with which account) and the monthly sync, instead of
  the yearly one (option `Website.YearlySync`, removed); the portrait and icons of characters not Verified, a failed portrait
  tried again. They need the new server of fpage.site (before it: 403, logged only).
- Done (2026-12-13): the bosses in the journal (kind `boss`, the first kill of each). The website shows the `boss` entries on the
  character page (FPage side).
- Done (2026-12-13): the state of the character with its code (stones, age, sect, stats, luck, equipment, skills, bag),
  its portrait (PNG after a sync that gives the id) and the icons of its items and skills (once for the whole website).
  They reach fpage.site once its new server is deployed (the old one ignores them).
- Done (2026-12-14): the awakenings of the bloodline in the journal (`bloodline`); in the code: the arts (names), the
  achievements, the bloodline, the race fortune. The faction of the character in the answer of a sync (phase 3, mod side):
  the website side (factions, seasons, titles) is FPage's. The upload / download of library arts is a feature of Dao of Creation (its repository, 2026-12-13).
- The visitors ([11-Visitors.md](11-Visitors.md), 1.0.7): deploy `FPage` with the new terms, then set `VISITORS_OPEN` 14 days later or more; until then the switch of the game brings nobody. Open: the forged arts (`DOC1:` codes) and the bloodline of a visitor.
