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
            var few = c.TensionDelta(Enumerable.Repeat(("human", 1d), 18).Concat(Enumerable.Repeat(("devil", 1d), 2)), Rel);
            var fewNoWeight = new RaceSociety { MinorityWeight = 1f }.TensionDelta(Enumerable.Repeat(("human", 1d), 18).Concat(Enumerable.Repeat(("devil", 1d), 2)), Rel);
            Check.True(few > fewNoWeight, "a small minority among a hostile majority counts more");
            var mighty = c.TensionDelta(Enumerable.Repeat(("human", 1d), 10).Concat(new[] { ("devil", 10d) }), Rel);
            Check.True(mighty > c.TensionDelta(Enumerable.Repeat(("human", 1d), 10).Concat(new[] { ("devil", 1d) }), Rel), "the influence of the members counts, not their number: one mighty devil weighs as ten humans");
            Check.Eq(100f, RaceSociety.NextTension(99f, 5d), "at most 100");
            Check.Eq(0f, RaceSociety.NextTension(1f, -5d), "at least 0");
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
