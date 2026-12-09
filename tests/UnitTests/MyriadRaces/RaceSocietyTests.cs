using Microsoft.VisualStudio.TestTools.UnitTesting;
using MOD_tzPClH.Object;
using Newtonsoft.Json;
using System.IO;
using System.Linq;

namespace UnitTests.MyriadRaces
{
    /// <summary>
    /// The races in the sects (society_configs.json, RaceSociety): tension from the relations of the races of the members,
    /// the frictions it allows, the chance to win a duel by battle power.
    /// </summary>
    [TestClass]
    public class RaceSocietyTests
    {
        private static RaceSociety Conf() => JsonConvert.DeserializeObject<RaceSociety>(
            File.ReadAllText(Path.Combine(TestSetup.Repo("3849553033", "ModProject", "ModConf"), RaceSociety.FILE)));

        private static float Rel(string a, string b) => a == b ? 100f : (a + b).Contains("devil") && (a + b).Contains("human") ? -30f : 20f;

        [TestMethod, Description("Tension: hostile races mixed raise it, a small minority more, friendly races and one race only let it fade")]
        public void Tension_FromTheRacesOfTheMembers()
        {
            var c = Conf();
            var half = Enumerable.Repeat(("human", 1d), 10).Concat(Enumerable.Repeat(("devil", 1d), 10)).ToList();
            var gain = c.TensionDelta(half, Rel);
            Check.True(gain > 0d, $"humans and devils half and half (relation -30): the tension grows ({gain:0.##})");
            var one = c.TensionDelta(Enumerable.Repeat(("human", 1d), 20), Rel);
            Check.Eq(-(double)c.TensionDecay, one, 1e-9, "one race: only the decay");
            var friends = c.TensionDelta(Enumerable.Repeat(("human", 1d), 10).Concat(Enumerable.Repeat(("spirit", 1d), 10)), Rel);
            Check.True(friends < one, "friendly races calm the sect more than the decay alone");
            var few = c.TensionDelta(Enumerable.Repeat(("human", 1d), 19).Concat(Enumerable.Repeat(("devil", 1d), 1)), Rel);
            var fewNoWeight = new RaceSociety { MinorityWeight = 1f }.TensionDelta(Enumerable.Repeat(("human", 1d), 19).Concat(Enumerable.Repeat(("devil", 1d), 1)), Rel);
            Check.True(few > fewNoWeight, "a small minority among a hostile majority counts more");
            var mighty = c.TensionDelta(Enumerable.Repeat(("human", 1d), 10).Concat(new[] { ("devil", 10d) }), Rel);
            Check.True(mighty > c.TensionDelta(Enumerable.Repeat(("human", 1d), 10).Concat(new[] { ("devil", 1d) }), Rel), "the influence of the members counts, not their number: one mighty devil weighs as ten humans");
            Check.Eq(100f, RaceSociety.NextTension(99f, 5d), "at most 100");
            Check.Eq(0f, RaceSociety.NextTension(1f, -5d), "at least 0");
        }

        /// <summary>The tension of a sect after <paramref name="months"/> months of the same members (from 0).</summary>
        private static float Settle(RaceSociety c, RaceConfigs races, System.Collections.Generic.IEnumerable<(string, double)> members, int months = 600)
        {
            var delta = c.TensionDelta(members, races.PriorOf);
            var t = 0f;
            for (var i = 0; i < months; i++) t = c.MonthTension(t, delta);
            return t;
        }

        [TestMethod, Description("Tension settles (TensionFade): a sect of the world's mix stays at quarrels and insults, a sect of two hostile races half and half higher, one race at 0, never 100 by the priors")]
        public void Tension_Settles()
        {
            var c = Conf();
            var races = JsonConvert.DeserializeObject<RaceConfigs>(File.ReadAllText(Path.Combine(TestSetup.Repo("3849553033", "ModProject", "ModConf"), RaceConfigs.FILE)));
            // 100 members by the chances of the NPCs, the same influence
            var world = races.Races.SelectMany(r => Enumerable.Repeat((r.Id, 1d), (int)System.Math.Round(r.NpcChance))).ToList();
            var mixed = Settle(c, races, world);
            Check.True(mixed >= c.Thresholds[0] && mixed < c.Thresholds[2], $"a sect of the world's mix settles at quarrels / insults ({mixed:0.#})");
            Check.Eq(mixed, Settle(c, races, world, 1200), 0.01f, "settled: the same after more years");
            var hostile = Settle(c, races, Enumerable.Repeat(("human", 1d), 50).Concat(Enumerable.Repeat(("devil", 1d), 50)));
            Check.True(hostile > mixed && hostile < c.Thresholds[4], $"humans and devils half and half: more, no deaths by the priors alone ({hostile:0.#})");
            Check.Eq(0f, Settle(c, races, Enumerable.Repeat(("human", 1d), 100)), "one race: no tension");
            Check.True(c.MonthTension(80f, 0d) < 80f, "the tension fades by itself");
        }

        [TestMethod, Description("The duel of the player: down below YieldHp; an NPC down fights on more when proud, less when it likes the player")]
        public void PlayerDuel_YieldOrFightOn()
        {
            var c = Conf();
            Check.True(c.IsDown(10d, 100d) && !c.IsDown(50d, 100d), "down below YieldHp of the HP");
            Check.True(!c.IsDown(0d, 0d), "no max HP: never down");
            var plain = c.FightOnChance(0, 0d);
            Check.True(c.FightOnChance(2, 0d) > plain, "proud traits: fights on more often");
            Check.True(c.FightOnChance(0, 100d) < plain, "an NPC that likes the player yields more often");
            Check.True(c.FightOnChance(0, 1000d) >= 0.02d && c.FightOnChance(5, -1000d) <= 0.9d, "between 2 % and 90 %");
            Check.True(plain < 0.5d, $"most NPCs yield ({plain:0.##})");
        }

        [TestMethod, Description("Towns: prices and the intimacy of the player by the relation of their race to the town master's (TaoistApi 3)")]
        public void Towns_ByTheRaceOfTheMaster()
        {
            var c = Conf();
            Check.Eq(c.TownPriceBest, c.TownPrice(100f), 1e-6, "same race: the best price");
            Check.Eq(1d, c.TownPrice(0f), 1e-9, "relation 0: the price of the game");
            Check.Eq(c.TownPriceWorst, c.TownPrice(-100f), 1e-6, "relation -100: the worst price");
            Check.True(c.TownPrice(-30f) > 1d && c.TownPrice(-30f) < c.TownPriceWorst, "between: linear");
            Check.True(c.TownPriceBest >= 0.5f && c.TownPriceWorst <= 2f, "within the cut of Taoist (0.5..2)");
            Check.True(c.TownIntim(100f) > 0d && c.TownIntim(0f) == 0d && c.TownIntim(-100f) < 0d, "intimacy: more with a friendly master, less with a hostile one");
        }

        [TestMethod, Description("Frictions: none below the first threshold, only the kinds the tension allows, the milder more often")]
        public void Frictions_ByTheTension()
        {
            var c = Conf();
            Check.Eq(RaceSociety.Friction.None, c.FrictionOf(5f, 0.5d), "below the first threshold: none");
            Check.Eq(RaceSociety.Friction.Quarrel, c.FrictionOf(20f, 0.99d), "tension 20: a quarrel only");
            var kinds = Enumerable.Range(0, 1000).Select(i => c.FrictionOf(100f, (i + 0.5) / 1000)).ToList();
            Check.True(kinds.Distinct().Count() == 5, "tension 100: every kind may happen");
            Check.True(kinds.Count(k => k == RaceSociety.Friction.Quarrel) > kinds.Count(k => k == RaceSociety.Friction.Death), "quarrels more often than deaths");
            Check.True(c.FrictionChance(0f) == 0d && c.FrictionChance(100f) > c.FrictionChance(50f), "the chance of a friction grows with the tension");
        }

        [TestMethod, Description("Duels: the stronger wins more often (twice as strong: 80 % at power 2), the gear counts less than the fighter")]
        public void Duels_ByBattlePower()
        {
            var c = Conf();
            Check.Eq(0.5d, c.WinChance(100d, 100d), 1e-9, "equal: half");
            Check.Eq(0.8d, c.WinChance(200d, 100d), 1e-9, "twice as strong: 80 %");
            Check.Eq(1d, c.WinChance(1e6, 1e-3) + c.WinChance(1e-3, 1e6), 1e-9, "the two chances add up to 1");
            var geared = c.DuelPower(1_000_000d, 900_000d);
            var bare = c.DuelPower(300_000d, 0d);
            Check.True(bare > geared, $"a strong fighter beats one whose power is mostly gear ({bare} > {geared})");
        }
    }
}
