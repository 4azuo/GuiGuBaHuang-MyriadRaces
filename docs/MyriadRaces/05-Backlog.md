# Myriad Races - Backlog

Open work (no TODO notes in the code). Ideas and the roadmap: [00-Ideas.md](00-Ideas.md).

## Setup

- Open the project once in the game's mod editor (`3849553033/ModProject/ModProject.cache` was written by hand from the
  Dao of Creation one: soleID `tzPClH`, Workshop id 3849553033); `ModData.cache` (the editor's tables) and
  `ModProjectPreview.png` (the picture of the project, a real PNG: the copy in `debug/Mod_tzPClH` and in the Workshop
  folder is the one the editor exports, encrypted) do not exist yet.
- Create the BugSplat database `myriadraces-ggbh` (`ModConf/crash_reports.json`), or point it to an existing one.
- Steam Workshop page: description, pictures, required items (ModLib 3385996759, Dao of Creation 3844723387).
- Translations of `ui_localText.json` into the locale folders (`GuiGuBaHuang-ModLib/Translate/`).
- GitHub repository `4azuo/GuiGuBaHuang-MyriadRaces` (public) and its release variables (Nexus Mods, optional).

## Dao of Creation

- DocApi: give a martial art **from a design** (a `DOC1:` code) to a unit: needed only for the in-game download of the
  website library (the mod gives no race art). In the Dao of Creation repository first (`DocApi.VERSION` 4), then
  `DOC_API_REQUIRED_VERSION` here.

## Phase 1 (mod)

- Races: done (`RaceEvent`; layers A to D of [00-Ideas.md](00-Ideas.md) section 4). When TaoistApi 1 is released: Taoist a
  required mod (Workshop required items, title screen check). Balance of the special stats with the Taoist session (the
  bases of SCritChance and EvadeChance are small at low realms).
  To check in play: the balance of the stats, the share of the races among the NPCs.
- Races in the sects: done (`RaceSocietyEvent`, TG-05). Still to make ([00-Ideas.md](00-Ideas.md) 5.2): the duel of the player
  (a real battle, yield or fight to the death, the units close to both sides react), the towns (prices and intimacy by
  the race of the town lord); the duel power on ModLib BattlePowerHelper (2.4.0, with the contributors of Taoist and
  Dao of Creation). No world-wide race panel (decided 2026-12-04).
- Conflicts between races (events from the relations): v0.2.

## Later (ideas only, not before the basic mod is complete)

- Devouring blood essence ([00-Ideas.md](00-Ideas.md) 5.1): an idea, nothing to make yet.
- Bloodlines, inheritance, race fortune.

## Phase 2 (website sync of the numbers)

- The numbers of `races_configs.json` that the website may tune for every player: the NPC chances of the races
  (`Races[].NpcChance`: 45 / 15 / 12 / 12 / 11 / 5) and the starting relations of the pairs (`Relations.Prior`), maybe
  `PriorWeight` / `PostFactor`. Plan: the mod reads a newer copy downloaded from the website (signed, with a version),
  falls back to the file of the mod; a new world uses the copy of its creation (the save keeps which version it uses).

## Phase 2 (website, repository `GuiGuBaHuang-FPage`)

- Mod side only here ([00-Ideas.md](00-Ideas.md) section 6): character code export / sync, the progress journal
  (hash chain), the API token in the mod settings, the option to turn the sync off, in-game download of library arts
  (supporters, checked by the server).
