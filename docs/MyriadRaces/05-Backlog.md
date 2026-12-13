# Myriad Races - Backlog

Open work (no TODO notes in the code). Ideas and the roadmap: [00-Ideas.md](00-Ideas.md).

## Setup

- Open the project once in the game's mod editor (`3849553033/ModProject/ModProject.cache` was written by hand from the
  Dao of Creation one: soleID `tzPClH`, Workshop id 3849553033); `ModData.cache` (the editor's tables) does not exist yet.
  `ModProjectPreview.png` (the picture of the project, a real PNG: the copy in `debug/Mod_tzPClH` and in the Workshop
  folder is the one the editor exports, encrypted) is rendered by `marketing/preview/render.ps1`.
- Create the BugSplat database `myriadraces-ggbh` (`ModConf/crash_reports.json`), or point it to an existing one.
- Steam Workshop page: make it **public** (2026-12-12 the Steam API answers `result 9` for 3849553033: hidden, so the game
  cannot download the description and TT-01-14 is NG), paste the description (`marketing/workshop-description-mr.bbcode`), required items (ModLib 3385996759, Dao of Creation 3844723387); the pictures: take them
  with `run-promo.ps1 -Deploy -ConfirmTools` (TT-01, TR-01: `SteamImg/promo-0.1.0/`, not taken yet), check them in the promo
  viewer, upload them with `SteamImg/Preview.png` in the mod editor.
- GitHub repository `4azuo/GuiGuBaHuang-MyriadRaces`: public (done); its release variables (Nexus Mods, optional).

## Dao of Creation

- DocApi: give a martial art **from a design** (a `DOC1:` code) to a unit: needed only for the in-game download of the
  website library (the mod gives no race art). In the Dao of Creation repository first (the next `DocApi.VERSION`: 5, DocApi 4 is `IsSummoning`), then
  `DOC_API_REQUIRED_VERSION` here.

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

## Phase 4 (achievements, after the mod is complete; decided 2026-12-09)

- The achievements of Myriad Races in the shared window of ModLib 2.4.0 (`ModChild.DeclareAchievements`,
  `AchievementHelper`; example: Taoist `Helper/TaoistOwnAchievements.cs`): ideas in [00-Ideas.md](00-Ideas.md) 7.1.
  Starts when phase 1 (and the later ideas kept for the basic mod) is done.

## Later (ideas only, not before the basic mod is complete)

- Devouring blood essence ([00-Ideas.md](00-Ideas.md) 5.1): an idea, nothing to make yet.
- Bloodlines, inheritance, race fortune.
- NPC growth turns (postponed 2026-12-11: the monthly NPC work of Myriad Races is still small): follow the S&M
  GrowUpSpeed of Taoist through ModLib `GrowTurnHelper` (Taoist sets `PeriodOf`; no TaoistApi needed). `ApplyRace` of
  the NPCs on their turn only (`GrowTurnHelper.Turns(w) > 0`; `Ensure` stays monthly, a new NPC applied at once); later,
  if the sects grow heavy, `RaceSocietyEvent.Month` by groups of sects (`GrowTurnHelper.Group`) with the tension, its
  fading and the friction chances over `GrowTurnHelper.Months(turns)` months (TG-05, `RaceSocietyTests`).

## Phase 2 (website sync of the numbers)

- Built as the **policies** voted by the players ([06-Policies.md](06-Policies.md)). Tested in the game with a copy
  set by `PolicyHelper.SetForTests` (TG-09); the option of the player to turn them off: done (`Website.UsePolicies`). Open:
  a test of the download once the website is online; maybe a world keeping the policies of its creation (now: those of
  the day it loads).

## Phase 2 (website, repository `FPage`)

- Mod side only here ([00-Ideas.md](00-Ideas.md) section 6, the contract: [04-Website-Sync.md](04-Website-Sync.md)).
  Done (2026-12-10): the save id, the progress journal (hash chain: born / linked, race, realm), the character code
  `MR1:`, the website window (Copy code, Sync now; the account linked and sync on / off in the Fouru website
  window of ModLib 2.4.6, shared by the mods), the sync client (tested against
  a local test server, TG-07).
- Waiting for the website (`FPage`): the refresh of the keys (`POST /api/integrate/device/refresh`, keys of
  24 h, refresh token used once), the header `X-Fouru-Mod`, the endpoint `POST /api/integrate/tol/v1/characters/sync`, the
  production domain (then `FouruWebsite.API_BASE` of Myriad Races). Then a test against `wrangler dev` (`FOURU_API_BASE`).
- Done (2026-12-13): the bosses in the journal (kind `boss`, the first kill of each), the yearly sync (option
  `Website.YearlySync`, off by default, linked in the browser when turned on). The website shows the `boss` entries on the
  character page (FPage side).
- Later in the journal: awakenings of the bloodline; in the code: the arts (Dao of Creation designs), the achievements
  (phase 4). The upload / download of library arts is a feature of Dao of Creation (its repository, 2026-12-13).
