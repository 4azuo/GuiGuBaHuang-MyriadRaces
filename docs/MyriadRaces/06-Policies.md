# Myriad Races - Policies of the world

Phase 2. Rules of the world of Myriad Races (more dragons, calmer sects, harsher duels...): a list of policies, each with
a few options; an option changes some numbers of the configs. Three modes, by the player's option `Website.PolicyMode`
of S&M Configs:

- **Online** (default): the players vote on the website (`FPage`, page `/tol/policies`); every world follows the
  winning options. The list lives on the website (`packages/tol/src/policies.ts` of FPage): a new policy or option needs
  no new build of the mod as long as it only uses the keys below.
- **Offline**: the NPCs of each world vote every 10 game years (each save has its own policies and history).
- **Off**: the numbers of the mod as released.

The Policies window of the character shows the mode, the policies in force and the past counts (online) or votes
(offline).

## The vote (website)

- An account votes on at most **2** policies (`MAX_VOTED_POLICIES`), one option each, changed or taken back at any
  time. Weights by the tier on the day of the count: free **1**, Outer Disciple **1**, Inner Disciple **2**, Elder **2**.
- The website casts **3** random votes of weight 1 at each count (`SITE_VOTES`), each for an option that is not active.
- Every day at 03:00 UTC (`COUNT_HOUR` of `packages/tol/src/policies.ts`, once a UTC day) the votes are counted: the
  heaviest option of a policy wins; a tie keeps the active option. A count changes at most **3** policies
  (`MAX_CHANGES_PER_COUNT`): those with the most votes whose winner is not the active option. Before the first count
  every policy is at its default option (no effect: the mod as released; `since` is null).

## The contract (mod)

`GET <ApiBase>/tol/v1/policies/active` (ApiBase: the `/api/integrate` of ModLib, `X-Fouru-Client: tol/modlib@…`; no
account needed: also on `/api/public`):

```json
{ "version": "births=normal;grudges=blood-feuds;sects=normal;challenges=normal;towns=normal", "since": 1797000000000,
  "policies": [{ "id": "grudges", "option": "blood-feuds", "effects": [{ "key": "relation.*", "op": "mul", "value": 1.5 }] }] }
```

| Key | Op | What |
|---|---|---|
| `race.<race>.NpcChance` | mul | the share of a race among the new NPCs (after the player's `Chance<Race>` options) |
| `relation.*` | mul | every starting relation (`Relations.Prior`), held in -100..100 |
| `relation.<a>\|<b>` | add | the starting relation of one pair (ids in the order of `races_configs.json`), held in -100..100 |
| `society.<Field>` | mul | a number of `society_configs.json`: `ClosedShare`, `LeaveChance`, `TensionGain`, `TensionCalm`, `FrictionRate`, `ChallengeChance`, `RefuseReputation`, `TownPriceBest`, `TownPriceWorst`, `TownIntimBest`, `TownIntimWorst`; and the behaviour of the NPCs: `TensionDecay`, `TensionFade`, `MinorityShare`, `MinorityWeight`, `QuarrelIntim`, `InsultIntim`, `DuelWound`, `GearWeight`, `WinPower`, `AfterDeath`, `MediateTension`, `MediateCostPerMember`, `ChallengeGrades`, `YieldHp`, `FightOnBase`, `FightOnProud`, `SpareIntim`, `SpareTension`, `YieldReputation`, `KillRaceIntim` (shares and chances held in 0..1, integers rounded; an older mod leaves the fields it does not know alone) |

Any other key, or another op for a key, is ignored by the mod (the website's test refuses it too).

`GET <ApiBase>/tol/v1/policies/history?limit=20` (1..100, newest first; empty before the first count after it was
deployed): `[{ "at": ms, "version": "id=option;...", "changes": [{ "id", "from", "to" }], "totals": [{ "id", "options":
[{ "id", "weight", "siteVotes" }] }] }]` (weight includes the website's vote, siteVotes 0 or 1).

`GET <ApiBase>/tol/v1/policies/catalogue`: `{ "version": "<FNV-1a hash>", "policies": [{ "id", "name": {en,vi,zh},
"desc": {en,vi,zh}, "default", "options": [{ "id", "name", "desc", "effects" }] }] }`: imported into the mod by
`python scripts/game/import-policies.py` (or `--file <saved answer>`), for the offline mode and the names of the window.

## The offline vote (mod)

The catalogue of the mod (`ModConf/policies_configs.json`, its `Council` section):

- Every `YearsBetween` (10) game years, the first time that long after the mode is chosen, `Proposals` (4) policies are
  drawn at random (those with more than one option).
- Every living NPC with a race votes once, at random, for one option of one of them (one NPC, one vote: no bias). An
  elder of its race (its council of elders, 族老: [10-Bloodlines.md](10-Bloodlines.md)) weighs `Council.ElderWeight` (3)
  votes; the Policies window tells how many elders voted (`mr_pol_vote_elders`).
- The rules of the website: the option with the most votes wins, a tie keeps the active option, a vote changes at most
  `MaxChanges` (3) policies (the most voted first).
- The winners apply at once; the player gets a tip of what changed; the last `History` (20) votes are kept in the save
  (the options, their votes by race).

## In the mod

- `Helper/PolicyHelper.cs`: the mode (`Mode`, `MODE_ONLINE` / `MODE_OFFLINE` / `MODE_OFF`); the policies in force
  (`InForce`: the website's copy, the world's options, none); online, when the kept copy is a day old (on the title
  screen and every game month), downloads the active policies and the past counts on a thread into `policies.json` and
  `policies_history.json` of the global cache folder. No answer: the last copy stays (none ever: the configs as they
  are). The website not open yet (ApiBase empty): no call. A values file of an older version: its `Website.UsePolicies`
  false becomes the mode off (`MigrateOption`).
- `Object/WorldPolicies.cs`: reads the answer and applies the effects (`ApplyTo(RaceConfigs)`, `ApplyTo(RaceSociety)`);
  `Object/PolicyCatalogue.cs` (the catalogue, `ToWorld`: the options of a world as the website's answer),
  `Object/PolicyCouncil.cs` (the offline vote), `Object/PolicyHistory.cs` (the past counts).
- `Mod/PolicyEvent.cs` (`MR_PolicyEvent`, in the save: `Active`, `Votes`, `NextVoteYear`, `Applied*`): every game month the
  download (online) or the vote when its year came (offline); when the policies in force changed (a download, a vote,
  the mode), `RaceEvent.ReloadConf` and `RaceSocietyEvent.ReloadConf` read the configs again at once (the new NPCs and the
  next events of the sects follow them; races and relations already in the world stay).
- Applied at every world load too, after the options of the player: `RaceEvent.LoadConf`, `RaceSocietyEvent.LoadConf`.
- `Mod/PolicyEvent.Window.cs`: the Policies button of the character window (left of Bloodline), its window: the mode and
  since when, the policies in force that differ from the release, the past counts of the website (online) or the votes
  of the world, one at a time with arrows (offline).
- Unit tests: `PolicyTests`, `PolicyCouncilTests`; in the game: TG-09 (a copy set by `PolicyHelper.SetForTests`, the modes
  by `ModeForTests`, an offline vote; all put back by `ResetForTests`).
