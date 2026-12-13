# Myriad Races - Policies of the world

Phase 2. The players vote on the website (`FPage`, page `/tol/policies`) for the rules of the world of
Myriad Races; the mod applies the winning options to every world. The list of the policies and their options lives
on the website (`packages/tol/src/policies.ts` of FPage): a new policy or option needs no new build of the mod as long
as it only uses the keys below.

## The vote (website)

- One vote a policy per account, changed or taken back at any time; a free account weighs **1**, a supporter **2**
  (Outer Disciple, Inner Disciple, Elder alike), by the tier on the day of the count.
- Every day at 03:00 UTC (the daily job of the website) the votes are counted: the heaviest option becomes active; a
  tie keeps the active option; no vote: nothing changes. Before the first count every policy is at its default option
  (no effect: the mod as released).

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

## In the mod

- `Helper/PolicyHelper.cs`: on the title screen, when the kept copy is a day old, downloads the active policies on a
  thread and writes them to `policies.json` in the global cache folder of the mod. No answer: the last copy stays (none
  ever: the configs as they are). The website not open yet (ApiBase empty): no call.
- `Object/WorldPolicies.cs`: reads the answer and applies the effects (`ApplyTo(RaceConfigs)`, `ApplyTo(RaceSociety)`).
- Applied at every world load, after the options of the player: `RaceEvent.LoadConf`, `RaceSocietyEvent.LoadConf`. A
  new count is used from the next world load; nothing is written to a save.
- The player may turn them off: option `Website.UsePolicies` of S&M Configs (`PolicyHelper.Used`: off, the configs as they are).
- Unit tests: `PolicyTests`; in the game: TG-09 (a copy set by `PolicyHelper.SetForTests`, put back by `ResetForTests`).
