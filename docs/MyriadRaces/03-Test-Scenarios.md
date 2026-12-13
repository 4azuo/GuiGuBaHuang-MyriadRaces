# Myriad Races - Test scenarios

Source of truth: `3849553033/tests/scenarios.json` (this page is generated from it: `python scripts/game/export-scenarios-doc.py`).
Latest OK/NG result of every id: `3849553033/tests/scenario-status.json` (updated by `run-autotest.ps1`, manual results with `set-scenario-status.ps1`; view: `logs/test-viewer/index.html`, tab Scenario status).

## Ids

| Prefix | Kind | Executed by |
|---|---|---|
| `TT-nn` | auto, title screen | `AutoTestEvent` before the save is loaded |
| `TP-nn` | auto, pre-test | creates the new character used by the run (Common, Sparse NPCs); skipped with an existing save |
| `TG-nn` | auto, in game | `AutoTestEvent` after the save is loaded |
| `TB-01/02` | watch, battle | `AutoTestEvent` while you play battles (`-WatchBattles`) |
| `TB-03+` | auto, battle | `AutoTestEvent` starts the battle by code, hits/kills units, ends it and goes back to the map |
| `TX-nn` | auto, time-changing | `AutoTestEvent` last (skip time, currency reform, rebirth); the save is restored after the run |
| `TZ-nn` | auto, very last | ends the character (one-life); the save is restored after the run |
| `TR-nn` | tool | promotion pictures (`run-promo.ps1`), only when asked by id |

Each automatic check also gets an id `<scenario id>-<nn>` (e.g. `TG-04-02`) in `results.json`, the report and the status file, so a NG can be traced to the exact assertion.
Automatic scenario code: `3849553033/ModProject/ModCode/ModMain/AutoTest/Scenarios/<Group>/<Id>_<Feature>.cs` (one file per id).

**Test data**: use a dedicated copy of a save (mid game, in or near a town, a few NPCs around, some items in storage). The scenarios call mod functions on it (most changes are reverted, NPC exp is not).

## Automatic scenarios (13)

Field `replaces`: former manual ids now covered by the scenario.

| Id | Feature | Title | Preconditions | Expected | Code |
|---|---|---|---|---|---|
| TT-01 | UITitleScreenEvent | Title screen shows the Myriad Races button, ModLib and Dao of Creation are compatible | Game started with ModLib, Dao of Creation and Myriad Races enabled | 1. Button 'Myriad Races &lt;version&gt;' exists<br>2. No 'not supported in ModLib' warning (ModLib &gt;= MODLIB_REQUIRED_VERSION)<br>3. No 'needs Dao of Creation' warning (DocApi &gt;= DOC_API_REQUIRED_VERSION)<br>4. The Support window shows the two pages of Myriad Races side by side: Ko-fi (QR code) and Patreon (picture), each with its address and its button (an older ModLib loaded: one page, not checked)<br>5. The description window does not open by itself during an autotest; opened, it shows the description of the Steam Workshop page | `Title/TT01_TitleScreen.cs` |
| TP-01 | Pre-test (new character) | Create a new character (Common, Sparse NPCs, intro dismissed) | Title screen, a free save slot | 1. New save loaded on the map<br>2. Grade 1, difficulty Common<br>3. Save index of ModLib: save folder -&gt; player id | `Title/TP01_NewCharacter.cs` |
| TG-01 | ModMain | Myriad Races settings and events are loaded in the save | Test save loaded (map screen) | 1. mod_configs.json deserialized<br>2. Events of the save loaded (ModMain, MR_AutoTestEvent); the title screen event unloaded | `Core/TG01_ModMain.cs` |
| TG-02 | DocBridge | Dao of Creation is reached through its DocApi | Test save loaded (map screen), Dao of Creation enabled | 1. DocApi found, VERSION &gt;= DOC_API_REQUIRED_VERSION<br>2. IsReady is true | `Core/TG02_DaoOfCreation.cs` |
| TG-03 | RaceEvent | Races of the NPCs and of the player, relations of the races | Test save loaded (map screen) | 1. Every living NPC has a race, the destiny of its race and no destiny of another race<br>2. Every NPC got LifePerRealm % of the lifespan of its realms (LifeGiven); a human's rate of intimacy and a devil's rate of hatred are raised<br>3. The 6 races are listed in one window; a race page shows the strengths and weaknesses of the race; nothing is chosen before the confirmation<br>4. The player is a demon beast with its destiny; a second choice changes nothing<br>5. 15 relations (one per pair of races), within -100..100 | `Unit/TG03_Races.cs` |
| TG-04 | RaceEvent | Races over time: loads, a race changed, new NPCs, the lifespan floor, the options | Test save loaded (map screen), Dao of Creation 1.1.6+ (DocApi 3), Taoist with TaoistApi | 1. The same lifespan and rate of intimacy after two loads<br>2. Dragon: + the lifespan of the dragons for its realms, its destiny only, stun resistance 30 %, nullify, no human cooldowns; human again: the lifespan of before, no stun resistance, cooldowns 5<br>3. The NPC gets a race and its destiny<br>4. 30 months left: nothing taken (held); 90 months left: taken down to MinLifeLeft<br>5. No special stat at x0, twice at x2; a random race for the player without a window; the relations at their starting values | `Unit/TG04_RaceLifecycle.cs` |
| TG-05 | RaceSocietyEvent | Races in the sects: closed sects, joining refused, tension, frictions | Test save loaded (map screen) | 1. The closed sects were drawn, each one takes the race of its master<br>2. The outsider may not join (the game's joining refused), the unit of the race may<br>3. A tension for the sects within 0..100<br>4. The quarrel noted; the loser of the duel wounded, nobody killed<br>5. The make-up, closed or open, the tension (no missing text) | `Unit/TG05_RaceSociety.cs` |
| TG-06 | RaceSocietyEvent | The duel of the player (yield, spare), the towns by the race of their master | Test save loaded (map screen) | 1. The duel starts, both fighters kept alive (NotDie)<br>2. The NPC yields: the battle is won<br>3. The spare-or-kill window; spared, it likes the player more<br>4. The player is asked: yield or fight to the death<br>5. Back on the map, both alive, reputation lost<br>6. The price multiplier of the town is the one of the relation of the races (Taoist's combined multiplier) | `Unit/TG06_PlayerDuelTowns.cs` |
| TG-07 | WebsiteEvent | Website: save id, journal chain, code MR1, window, sync | Test save loaded (map screen) | 1. A 32-hex save id, a journal starting with born / linked, an unbroken chain<br>2. One realm entry, none more while nothing changes<br>3. The code read back has the save id, the race, the loaded mods and the chain; it is in the clipboard<br>4. The website window of the character has no button to the website's window; the account page has the state, link / change / sign out and the sync toggle<br>5. Two requests to /tol/api/v1/characters/sync with the Bearer token; the entries acknowledged, the nonce kept, the next entry chained to the acknowledged one<br>6. One journal entry of kind boss, "id|name" ('|' of the name replaced); the same boss not written again<br>7. Off: no sync; turned on while linked: no link started; on and linked: one request at the new year, accepted, no message shown | `Unit/TG07_Website.cs` |
| TG-08 | Core | Myriad Races with its required mods only | Test save loaded (map screen), the game started with the required mods only | 1. No other mod; DocApi and TaoistApi at the required versions; every provider accepted; the player has a race (given one when a new save has none)<br>2. The events of Myriad Races loaded; the website window open<br>3. The month counter moves, the month ends, the player alive with the race | `Core/TG08_Standalone.cs` |
| TG-09 | PolicyHelper | Policies of the world applied at a world load (a test copy, no website) | Test save loaded (map screen) | 1. races_configs.json read (dragons, starting relations)<br>2. The dragons' share doubled, the other races unchanged; every starting relation halved; demon|human halved then +5; the unknown key changes nothing<br>3. TensionGain doubled, ChallengeGrades x3 (an integer), ClosedShare held at 1, FrictionRate unchanged (wrong op)<br>4. The races of the world load follow the policies<br>5. The share of the dragons and the numbers of the sects of the configs (no policy applied)<br>6. Online again; with no kept policy the share of the dragons of the configs | `Unit/TG09_Policies.cs` |
| TG-10 | RaceConflictEvent | Conflicts between races: war, clashes, prices, truce, alliance, ambush | Test save loaded (map screen), the player has a race | 1. A war of the pair; the news of the war in the events<br>2. 1..WarClashes clashes between NPCs of the two races; the price factor of the enemy race above 1<br>3. Peace; the relation lifted by WarTruce<br>4. An alliance; the price factor below 1; no clash<br>5. The ambush noted; its drama opens on the map<br>6. The world as before the test | `Unit/TG10_RaceConflicts.cs` |
| TG-11 | RaceAchievementEvent | Achievements: declared, conditions, unlocked by a duel, what they give, the window | Test save loaded (map screen), NPCs with a race | 1. Every achievement declared, texts (not keys), the page named by the race group<br>2. The race achievement met by the realm; sect_calm at CALM_YEARS; duel_ten not yet<br>3. duel_first, duel_death, ambush_won, duel_ten, duel_spare achieved; the record names the player<br>4. SCritChance 0.5 x 7 and intimacy 4 % for the player only, seen by Taoist; gone when turned off<br>5. The window shows every card of Myriad Races<br>6. The achievements as before the test | `Unit/TG11_Achievements.cs` |

## Tools (run only when asked) (1)

| Id | Feature | Title | Preconditions | Expected | Code |
|---|---|---|---|---|---|
| TR-01 | Promo | Promotion pictures: Myriad Races 0.1 | Test save loaded (map screen), NPCs of several races | 1. One picture per window, no tooltip, no check panel<br>2. The player has the race of before the run | `Tool/TR01_Promo.cs` |
