# Myriad Races (万族 / Vạn Tộc) - Ideas

First notes (2026-12-01). Everything here is a **proposal** and may change.

## 1. Name and ids

| Item | Value |
|---|---|
| Mod name | **Myriad Races** (万族 / Vạn Tộc) |
| Repository | `GuiGuBaHuang-MyriadRaces` (public, MIT like Dao of Creation) |
| Event cache id prefix | `MR_` (like `DOC_` of Dao of Creation: cache ids are shared by all loaded mods, so it must be its own) |
| localText key prefix | `mr_` |
| Steam Workshop id, soleID | `3849553033`, `tzPClH` (namespace `MOD_tzPClH`, build folder `debug/Mod_tzPClH`) |
| localText id range | `-1300000000` and down (Dao of Creation: `-1200000000` and down, Taoist: `500030000`.., ModLib: `999990000`..) |

## 2. Goals

1. **Mod (phase 1):** races in the world, for the player and the NPCs. Each race has its own martial arts and its own way to grow.
2. **Community website (phase 2):** players link their characters (save games) to a server. Each character is a member of its race.
3. **Factions (phase 3):** sects or alliances, within one race or across races.

## 3. Dependencies

- **ModLib** (required, as for Dao of Creation): the `GuiGuBaHuang-ModLib` submodule.
- **Dao of Creation** (required): the race arts are made with its Dao Insight system (effects, kinds, patterns, statuses, flaws).
  - Called through `MOD_rLvJjS.Helper.DocApi` (reflection, plain types). It has `IsReady`, `NpcForge`, `GiveCopy`, `BookName`, `IsForged`, `ArtsOf`, `GetEssence`, `AddEssence`; version 2 (Dao of Creation 1.1.6): `StatusNames`, `SetStatusResist`, `GetStatusResist` (the resistances of the races).
  - Needed in DocApi (proposal): create a martial art **from a given design** (a `DOC1:` draft code or JSON) for a unit. Each race can then define its arts in a config.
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
  mana shield, regeneration, cooldowns; Taoist adds the sources and caps them. Taoist optional until TaoistApi is released.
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
  between races (events, wars) come in a later version.
- **The race never changes.** (Devouring the blood essence of other races, section 5.1, is an idea for later.)

## 5. How each race grows

- **Bloodline (血脉)**: a bloodline level that rises; each level opens traits or arts. Possible ancestral return, mutation, mixed blood of two races.
- **Race fortune (族运)**: points shared by the whole race in a world (the player and the NPCs of the race). A stronger race helps all its members. Later it may be synced to the server (section 6).
- **Inheritance (传承)**: manuals only that race can study. Dropped by bosses, sold in the race's cities, or taught by race elders (NPCs).
- **NPCs**: NPCs have a race (done: a random one by the chances of the races when first seen). Every year they may awaken their bloodline and gather by race.
- **Choosing a race** (done): a window after entering the game (new character or older save), once; the page of a race
  shows its lore, strengths and weaknesses before the choice.

### 5.1 Devouring blood essence (吞噬精血) - idea only (not before the basic mod is complete)

The only way to change what a race can do. Ideas:

1. **Blood essence item** (one per race): dropped when the player kills a unit of **another** race (chance by the realm of
   the victim); later from race bosses and from monsters (beasts: Demon Beast essence...). Tradable, a price by realm.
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
### 5.2 Races in the towns and the sects (proposal, 2026-12-04)

Asked by the user: races managed in the towns and the sects; friction between the races of a sect may turn into
infighting; some sects take only one race. **No world-wide race panel** for the player.

- **Make-up** (every month, `RaceSocietyEvent`): the races of the members of each sect and of the people of each town,
  weighted by influence (as the relations); the ruling race = the race of the sect master / the town lord.
- **Closed sects**: at the first load of a world a share of the sects (`ClosedShare`, ~20 %) take only the race of their
  master. Their members of other races are not driven out at once: they leave little by little. An NPC of another race
  never joins; the player is refused (a message), as for the other conditions of a sect. A closed sect may open again
  when its master changes race (a new master).
- **Tension of a sect** (0..100): from its members of different races, by the relation of their races (only below 0
  counts), the influence of each side, the share of the minority (a small minority among a hostile majority is the
  worst). It grows every month, slowly falls back without friction.
- **Infighting** (tension above a threshold, a chance a month): an event between two members of hostile races, by the
  tension: quarrel (their intimacy and the relation of the races down), duel (the weaker is wounded), a member leaves the
  sect, rarely a death. A sect with the player: told in the log; the player of a post (elder, sect master) gets a drama
  with choices - mediate (spirit stones / reputation, the tension down), take the side of a race (the tension of that
  side down, members of the other may leave), let it be.
- **Towns**: the relation between the race of the player and the ruling race of a town changes the prices of its shops
  (about -10 % .. +20 %) and the attitude of its people (intimacy gained in that town); a town of a hostile race may
  refuse some services. NPCs of a race hostile to a town drift away from it.
- **What the player sees**: only where they are - the race make-up and the tension of their own sect (sect window) and
  of the town they stand in (a line in the town window). Nothing of the whole world.
- Questions: the shares and thresholds above; whether a duel is a real battle the player may watch or only an outcome;
  whether the player as sect master may close / open the sect.
## 6. Community website (phase 2)

The website is a project of its own: **`GuiGuBaHuang-FPage`** (a sibling folder of this repository, its `docs/` holds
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

- A faction is a group of players on the website (a sect or an alliance), taking one race or several.
- Seasonal events: contests between races or factions, counted from the race fortune sent.
- Back into the game: rewards or titles downloaded by character code.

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
- Website: decided (Cloudflare, Ko-fi, accounts with e-mail); its open questions are in `GuiGuBaHuang-FPage`.

## 10. Roadmap

1. Decide the races and the bloodline mechanics; add the needed API to DocApi.
2. ~~Create the mod project (Workshop id, soleID) and the repository skeleton; ModLib and Dao of Creation submodules.~~ Done (v0.1.0).
3. ~~Next version: the 6 races as destinies, choosing a race, race stats, NPCs with a race, relations of the races.~~ Done (no race art: players make their own).
4. Next: devouring blood essence (5.1), a race panel (relations); then bloodlines, inheritance, race fortune, conflicts between races.
5. Character code (export / import), then the website (phase 2).
6. Factions.
