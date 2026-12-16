# Myriad Races (万族 / Vạn Tộc) - Ideas

First notes (2026-12-01). Everything here is a **proposal** and may change.

## 1. Name and ids

| Item | Value |
|---|---|
| Mod name | **Myriad Races** (万族 / Vạn Tộc) |
| Repository | `GuiGuBaHuang-MyriadRaces` (public, Fouru Mod License 1.0 like every mod of Fouru; MIT before 2026-12-13) |
| Event cache id prefix | `MR_` (like `DOC_` of Dao of Creation: cache ids are shared by all loaded mods, so it must be its own) |
| localText key prefix | `mr_` |
| Steam Workshop id, soleID | `3849553033`, `tzPClH` (namespace `MOD_tzPClH`, build folder `debug/Mod_tzPClH`) |
| localText id range | `-1300000000` and down (Dao of Creation: `-1200000000` and down, Taoist: `500030000`.., ModLib: `999990000`..) |

## 2. Goals

1. **Mod (phase 1):** races in the world, for the player and the NPCs. Each race has its own martial arts and its own way to grow.
2. **Community website (phase 2):** players link their characters (save games) to a server. Each character is a member of its race.
3. **Factions (phase 3):** sects or alliances, within one race or across races.
4. **Achievements (phase 4, decided 2026-12-09; done 2026-12-13):** its own achievements in the shared window of
   ModLib (2.4.0 `AchievementHelper`, section 7.1, [09-Achievements.md](09-Achievements.md)).

## 3. Dependencies

- **ModLib** (required, as for Dao of Creation): the `GuiGuBaHuang-ModLib` submodule.
- **Dao of Creation** (required): the players make their own arts with its Dao Insight system (the mod gives no race art, section 3); the races resist its statuses.
  - Called through `MOD_rLvJjS.Helper.DocApi` (reflection, plain types). It has `IsReady`, `NpcForge`, `GiveCopy`, `BookName`, `IsForged`, `ArtsOf`, `GetEssence`, `AddEssence`; version 3 (Dao of Creation 1.1.6): `StatusNames`, `SetStatusResist` by source, `RegisterStatusResistProvider`, `GetStatusResist`, `Inflict` (the resistances of the races); version 4 (Dao of Creation 1.2.0): `IsSummoning`. Myriad Races needs version 4 (`DOC_API_REQUIRED_VERSION`; Dao of Creation 1.2.3, `DOC_REQUIRED_VERSION`).
  - Needed in DocApi (proposal, website phase): create a martial art **from a given design** (a `DOC1:` draft code or JSON) for a unit, for the in-game download of the website library.
  - Without Dao of Creation: a warning on the title screen (like the ModLib version warning).
- **Taoist** (required, decided 2026-12-04): the races use its battle pipeline (layer C of section 4) through an API of Taoist; the reference mod for features, configs, texts and tests.

## 4. Races

**Decided (2026-12-03):** version 1 has **all 6 races** below. The details of each race (stats, arts) are still a draft.

**Look:** no assets for now (horns, ears, tails come later). A race is shown by a **destiny of the game**: each race is a
destiny (`FateFeature` / `RoleCreateFeature`, see SampleConfs) given to the player and to the NPCs, so it appears in the
character panel with its name, its description and its effects.

| Race | How it grows | Signature arts (ideas) |
|---|---|---|
| Human (人族) | balanced, high insight, learns any kind of art quickly | more insight and Dao Essence |
| Demon Beast (妖族) | body, HP, close combat; takes a human form with the realm | transformation (Stance), summons its kin (Summon) |
| Devil (魔族) | trades blood for power, life steal | cheaper blood sacrifice, bleed and life steal statuses |
| Spirit (灵族) | spells, elements, the soul | Field, Trap, control statuses |
| Dragon (龙族) | rare, strong, slow cultivation | its own ultimate arts, dragon might (lowers the enemies' stats) |
| Ghost (鬼族) | stealth, curses | marks, debuffs, Clone |

**Decided (2026-12-04, reworked the same day), implemented (`RaceEvent`):** races in `ModConf/races_configs.json` (destiny,
chance for the NPCs, lifespan of the realms, social rates, relations), destinies `race_roleCreateFeature.json` + stats
`race_roleEffect.json`. Every race has strengths **and weaknesses**, in 4 layers:

- **A. Destiny of the game** (`race_roleEffect.json`): stats, resistances (`pfr` martial, `mfr` spiritual, `guard` crit RES),
  crit and crit damage, recovery (`hpRes` / `mpRes`). Percent values (mode 0) where the stat grows with the realm.
- **B. Code of Myriad Races** (`RaceEvent.ApplyRace`): lifespan = `LifePerRealm` % of the lifespan each realm reached gives
  (RoleGrade `growAddLife`; given once, the difference at each new realm: `LifeGiven`); rates of intimacy / hatred
  (`IntimRate` / `HateRate` % of the unit's own rate, a handler on the DynInt).
- **C. Battle pipeline of Taoist** (`TaoistStats`, TaoistApi 1: a provider of the source `MyriadRaces.race`, values =
  Flat + Base x the base of the stat, what a refine slot scales): nullify charges, evasion, block, super crit, life steal,
  mana shield, regeneration, cooldowns; Taoist adds the sources and caps them. Taoist required (TaoistApi 3: the title screen warns without it).
- **D. Statuses of Dao of Creation** (`StatusResist`, DocApi 3 `SetStatusResist` of the source `MyriadRaces.race`, Dao of Creation 1.1.6): a lasting resistance of the unit to some statuses of the forged arts, given again at each load.

| Race | Strengths | Weaknesses | Lifespan / realm | NPCs |
|---|---|---|---|---|
| Human | Insight +15, EXP +10%, Luck +10, intimacy +15%; (C) cooldowns -5% | Max HP -5%, ATK -5%, no resistance | 0 | 45% |
| Demon Beast | Max HP +25%, DEF +15%, martial bases +10, Martial RES +10%, HP recovery +20%; (C) block; (D) poison / bleed RES 25% | Insight -15, spirit bases -10, Max MP -10%, Spiritual RES -10% | +10% | 15% |
| Devil | ATK +20%, Crit +15%, Crit DMG +20; (C) life steal, super crit chance | DEF -15%, Max HP -10%, hatred +20% | 0 | 12% |
| Spirit | Max MP +25%, spirit bases +15, Spiritual RES +10%, MP recovery +20%; (C) mana shield; (D) chill / freeze / paralyze RES 20% | Max HP -15%, DEF -10%, martial bases -10, Martial RES -10% | +5% | 12% |
| Dragon | ATK, DEF, Max HP +10%, Martial and Spiritual RES +15%, Crit RES +15%; (C) nullify (the scales); (D) stun / knockback / root RES 30% | EXP -30%, Insight -10, hatred +10% | +30% | 5% |
| Ghost | Move speed +25%; (C) evasion and its cap, super crit damage; (D) poison / bleed RES 50% | Max HP -10%, DEF -10%, HP recovery -20%, Spiritual RES -10% | -15% | 11% |
- **No race art given**: the players make their own arts with Dao of Creation (and share them later on the website).
- **Relations** between the races: counted every year from the intimacies between units of two races, each weighted by
  the influence of the two units (realm, post in their sect, reputation), starting from a prior of each pair. Conflicts
  between races: feuds, wars, alliances (done, [08-Race-Conflicts.md](08-Race-Conflicts.md)).
- **The race never changes.** Devouring the blood essence of other races (section 5.1, done 2026-12-14) adds a share of
  their strengths, never another race.

## 5. How each race grows

**Done (2026-12-14):** the bloodline, the race fortune, the inheritance and devouring blood essence
([10-Bloodlines.md](10-Bloodlines.md), `RaceBloodlineEvent`, `RaceFortuneEvent`, TG-12); the traits of the bloodline (three a race, opened at the levels 3, 6, 9) and the essences of the monsters and
bosses (2026-12-16). Not made: mutation and mixed blood of two parents (a child takes the race of a parent), arts opened
by a level, manuals sold in the race's cities (the inheritance gives a copy of an elder's forged art).

- **Bloodline (血脉)**: a bloodline level that rises; each level opens traits or arts. Possible ancestral return, mutation, mixed blood of two races.
- **Race fortune (族运)**: points shared by the whole race in a world (the player and the NPCs of the race). A stronger race helps all its members. Later it may be synced to the server (section 6).
- **Inheritance (传承)**: manuals only that race can study. Dropped by bosses, sold in the race's cities, or taught by race elders (NPCs).
- **NPCs**: NPCs have a race (done: a random one by the chances of the races when first seen). Every year they may awaken their bloodline and gather by race.
- **Choosing a race** (done): a window after entering the game (new character or older save), once; the page of a race
  shows its lore, strengths and weaknesses before the choice.

### 5.1 Devouring blood essence (吞噬精血) - done 2026-12-14 ([10-Bloodlines.md](10-Bloodlines.md))

Made as below except: no destiny "<Race> blood" (the tiers give a share of the strengths of the race instead of an
extended feature of their own), the NPCs do not dislike the devourer one by one
(the relation of the two races falls).

The only way to change what a race can do. Ideas:

1. **Blood essence item** (one per race): dropped when the player kills a unit of **another** race (chance by the realm of
   the victim); from the monsters and bosses too (done 2026-12-16: Demon Beast essence, or the race of the dungeon / boss). Tradable, a price by realm.
2. **Devouring** an essence adds points of that race to the devourer; the points give a share of the **strengths** of
   that race (not its weaknesses), with diminishing returns and a cap by the realm of the devourer.
3. **Foreign blood tiers**: enough points of one race open a destiny "<Race> blood" (3 tiers) with an **extended feature**
   of that race: Demon Beast - a beast form (Stance); Devil - life steal; Spirit - an element affinity; Dragon - dragon
   might (lowers the enemies' stats); Ghost - a stealth step; Human - insight and faster learning of arts.
4. **Backlash (反噬)**: foreign blood raises a **blood impurity**; more from races hostile to the devourer's race (relation
   below 0). Too much: a debuff (health loss, heart demon), cleansed by seclusion or pills. Each race has its own
   tolerance (Devil high, Spirit low).
5. **Same race**: an essence of one's own race cannot be devoured (taboo), or it raises the purity of the own bloodline
   (with the bloodlines of 0.3).
6. **World**: devouring members of a race lowers the relation of that race with the devourer's race; NPCs of that race
   know it (lower intimacy); NPCs devour too (Devils more often).
### 5.2 Races in the towns and the sects (decided 2026-12-04, `RaceSocietyEvent`)

Asked by the user: races managed in the towns and the sects; friction between the races of a sect may turn into
infighting; some sects take only one race. **No world-wide race panel** for the player. Answers of the user: closed
sects ~20 % OK; NPC duels by battle power (a formula shared in ModLib: `BattlePowerHelper`, with what Taoist and Dao of
Creation add); a duel of the player is a real battle where the loser may yield or fight to the death, the units close to
both sides react; the player may close the sect they lead to one race.

- **Make-up** (every month): the races of the members of each sect (units of `data.school`), weighted by influence (as
  the relations); the ruling race = the race of the sect master.
- **Closed sects**: at the first load of a world `ClosedShare` (20 %) of the sects take only the race of their master
  (saved). A unit of another race cannot join (Harmony postfix on `UnitActionSchoolJoin.IsCreate`: refused, the player
  told why). Members of other races already in leave little by little (`LeaveChance` a month). A new master of another
  race opens the sect again. **The player as sect master** closes / opens their sect (to their race or to any race) with
  a button of the sect window.
- **Tension of a sect** (0..100, saved): every month `+ Σ pairs of members of hostile races (relation < 0) x
  |relation| / 100 x influence share x minority factor` (a small minority among a hostile majority counts most),
  `- TensionDecay - TensionFade x the tension`; members of friendly races (relation > 0) lower it. The fade by share
  (2026-12-09) makes a sect settle at (gain - calm - decay) / `TensionFade`: about 25 for a sect of the world's mix of
  races (quarrels, insults), about 60 for humans and devils half and half (duels, infighting); deaths only when the
  relations fall further. Before, a constant delta ran every mixed sect to 100.
- **Frictions** (every month, a chance by the tension, also below the threshold): two members of hostile races -
  - tension ≥ 10: **a quarrel** (their intimacy -5..-15, the relation of their races counts it),
  - tension ≥ 30: **an insult / a theft** (intimacy -20, the victim's friends dislike the other),
  - tension ≥ 50: **a duel** (NPCs: the outcome by battle power - `BattlePowerHelper.WinChance`; the loser wounded:
    HP / health down for some months, the friends and family of the loser dislike the winner),
  - tension ≥ 70: **infighting** (several duels between the two sides, a member of the weaker side leaves the sect),
  - tension ≥ 90: rarely **a death** in a duel, then the tension falls (the sect is shaken).
- **The player in a sect with tension**: the events of their sect are in the log. Sect elder or master: a drama when a
  duel / infighting happens - mediate (spirit stones and reputation by the size of the sect: tension -30), side with a
  race (the tension of that side down, members of the other leave or hate the player), let it be.
- **A duel of the player** (done: `RaceSocietyEvent.Duel.cs`; an NPC of a hostile race within `ChallengeGrades` realms
  challenges them in their sect - a duel friction, `ChallengeChance`; refused: reputation lost -, or the player
  challenges one from the sect window, a list of the rivals): a
  real battle (`BattleHelper.StartRealDuel`), both kept alive (NotDie) until one falls below `YieldHp` (15 %):
  - the NPC down: it yields or fights on by its character and its intimacy to the player; yielding, the player spares
    it (intimacy up a little, the tension down) or kills it (the NotDie taken off; its friends, family, sect and race
    hate the player);
  - the player down: a window - yield (the NPC wins: reputation and intimacy of the NPC's friends lost a little) or fight
    to the death (the NotDie taken off for both).
- **Towns** (done: `RaceSocietyEvent.Towns.cs`, the town masters of Taoist, TaoistApi 3): the relation between the race
  of a buyer and the race of the town master changes the prices of its shops (x0.9 same race .. x1 at 0 .. x1.2 at -100,
  a price provider of Taoist, which owns the price pipeline) and the intimacy rate of the player in that town
  (+20 % .. -30 %). Without Taoist the towns are as in the game.
- **What the player sees**: only their own sect (its make-up, whether it is closed, its tension: a line in the sect
  window) and the town they stand in. Nothing of the whole world.
## 6. Community website (phase 2)

The website is a project of its own: **`FPage`** (a sibling folder of this repository, its `docs/` holds
the details: features, accounts and privacy, anti-cheat, hosting, funding). Here only the summary and the **mod side**.

Summary of the decisions (2026-12-04):
- The website is a hub for several games and software; Tale of Immortal is the project at **`https://<domain>/tol`**,
  its API at `/tol/api` (base URL kept in the mod settings).
- Hosting on Cloudflare. Accounts: username + e-mail (confirmation code) + password; no other personal data; SSO and MFA later.
- No pay-to-win: **all gameplay stays free**. Ko-fi supporters unlock only server features (downloading arts from the
  library, in the game too, storage, cosmetics). Ads maybe later, website only, never in the game.
- Costs of the server and of the development of the mods are public on the website.

Mod side (in this repository):
- **Character code**: export of the character (name, race, realm, bloodline level, race arts, achievements, journal,
  loaded mods; never the save file), like the `DOC1:` code of Dao of Creation. Sync only when the player presses the button; an option turns it off.
- **Journal**: the mod writes the progress (breakthroughs, bosses, awakenings) as a hash chain with the nonce of the
  last sync, for the checks of the website (anti-cheat).
- **Website settings**: an API token (made on the website, pasted in the mod settings), never the password.
- **Supporter features in the game** call the server, which checks the token: a feature that runs only in the game is never paid.
- Faction and race rewards come back as titles or cosmetics, never as power.
## 7. Factions (phase 3)

**Mod side done (2026-12-14):** the answer of a sync tells the faction of the character (`faction`: name, title, races,
members; [04-Website-Sync.md](04-Website-Sync.md)), shown in the website and bloodline windows, a tip when it changes,
the achievement `faction`; the character code sends the race fortune (`Fortune`), the bloodline, the arts and the
achievements for the seasons. The factions themselves (making one, joining, the seasons, the titles) are made on the
website (FPage).

- A faction is a group of players on the website (a sect or an alliance), taking one race or several.
- Seasonal events: contests between races or factions, counted from the race fortune sent.
- Back into the game: rewards or titles downloaded by character code.

### 7.1 Achievements (phase 4: done 2026-12-13, [09-Achievements.md](09-Achievements.md))

ModLib 2.4.0 shares one achievements window for every mod (`AchievementHelper`, `ModChild.DeclareAchievements`, a
page a mod, the button of the title screen; Taoist `Helper/TaoistOwnAchievements.cs` is the example). Myriad Races
declares its own (`AchievementDef`: id `mr_...`, name and condition in `*_localText.json`, a level 1..6, `IsMet` checked
every month, `Stats` = what an achieved one gives while turned on in the save, read by `AchievementHelper.Active`).
Ideas: a character of each race reaching a realm (one a race, a higher level for the Dragon); duels won against a
hostile race, a rival spared, a fight to the death won; the master of a sect closed to its race, a sect of many races
kept calm (tension below 10 for years); a town whose master is of one's race; later the bloodline, the race fortune, the
factions. What they give stays small (no power that breaks the balance of the races).

## 8. Repository layout (as Dao of Creation; created 2026-12-02, see the README)

| Folder | What |
|---|---|
| `3849553033/ModProject/` | code (`ModCode/ModMain/`), configs (`ModConf/`), images (`ModImg/`, `SteamImg/`) |
| `3849553033/debug/Mod_tzPClH/` | build output |
| `GuiGuBaHuang-ModLib/` | ModLib submodule (shared build, deploy and test scripts) |
| `GuiGuBaHuang-DaoOfCreation/` | submodule (read only), the reference for DocApi |
| `GuiGuBaHuang-Taoist/` | submodule (read only), the example mod |
| `tests/UnitTests/`, `3849553033/tests/` | unit tests, autotest scenarios |
| `docs/MyriadRaces/` | documentation: ideas, features, configs, backlog |

## 9. Open questions

- ~~The final list of races~~: the 6 races in version 1 (section 4). Their stats and arts: still to balance.
- How a race changes the look of a character (horns, ears, tails: needs assets). For now: a destiny (section 4).
- Which functions DocApi needs; to be discussed and done in the Dao of Creation repository first.
- Item ids (race manuals) that do not overlap Dao of Creation (`384472301`..) and Taoist.
- Website: decided (Cloudflare, Ko-fi, accounts with e-mail); its open questions are in `FPage`.

## 10. Roadmap

1. Decide the races and the bloodline mechanics; add the needed API to DocApi.
2. ~~Create the mod project (Workshop id, soleID) and the repository skeleton; ModLib and Dao of Creation submodules.~~ Done (v0.1.0).
3. ~~Next version: the 6 races as destinies, choosing a race, race stats, NPCs with a race, relations of the races.~~ Done (no race art: players make their own).
4. ~~The races in the sects (section 5.2): closed sects, tension and frictions, the duel of the player, the towns.~~ Done (phase 1; no world-wide race panel, decided 2026-12-04). Wars between races: done (feuds, wars, alliances, ambushes: [08-Race-Conflicts.md](08-Race-Conflicts.md), 2026-12-13). Devouring blood essence (5.1), bloodlines, inheritance, race fortune: done (2026-12-14, [10-Bloodlines.md](10-Bloodlines.md)).
5. ~~Character code (export / import), then the website (phase 2).~~ Done on the mod side (the sync, the journal with the bosses, the yearly sync, the policies and the relations of the worlds); the production domain of the website is still to come.
6. Factions: the mod side done (2026-12-14: the faction in the answer of a sync, the race fortune in the code); the website side in FPage.
7. ~~Achievements (phase 4, section 7.1), once the mod is complete.~~ Done (2026-12-13, [09-Achievements.md](09-Achievements.md)).
