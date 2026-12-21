using Microsoft.VisualStudio.TestTools.UnitTesting;
using MOD_tzPClH.Object;
using Newtonsoft.Json;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace UnitTests.MyriadRaces
{
    /// <summary>
    /// The cohesion of the races (内聚, "Cohesion" of bloodline_configs.json, RaceCohesion): its baseline from the intimacies
    /// within a race, the yearly drift, what it does to the fortune and the births, its labels, the council of elders, the
    /// mediation; the births drawn by the cohesion (RaceConfigs.Pick); the same-race keys of the website not followed.
    /// </summary>
    [TestClass]
    public class RaceCohesionTests
    {
        private static string ModConf => TestSetup.Repo("3849553033", "ModProject", "ModConf");

        private static RaceCohesion Conf() =>
            JsonConvert.DeserializeObject<RaceBloodline>(File.ReadAllText(Path.Combine(ModConf, RaceBloodline.FILE))).Cohesion;

        [TestMethod, Description("The config is read; the baseline, the drift, the clamp")]
        public void Drift_AndBaseline()
        {
            var c = Conf();
            Check.True(c != null && c.Seats == 5, "read from bloodline_configs.json");
            Check.Eq(20f, c.Baseline(null), "no intimacy known: the base");
            Check.Eq(30f, c.Baseline(20d), "members liking each other 20 more: +10");
            Check.Eq(-100f, c.Baseline(-1000d), "clamped");
            var next = c.NextYear(-60f, 20f, 0);
            Check.Eq(-48f, next, "15 % of the way back to the baseline");
            Check.Eq(-47f, c.NextYear(-60f, 20f, 2), "+0.5 a clash won");
            Check.Eq(100f, RaceCohesion.Clamp(140d), "at most 100");
        }

        [TestMethod, Description("The fortune and the births by the cohesion; the labels")]
        public void Effects_AndLabels()
        {
            var c = Conf();
            Check.Eq(1d, c.FortuneFactor(0f), "0: the fortune as it is");
            Check.Eq(0.7d, System.Math.Round(c.FortuneFactor(-100f), 4), "civil war: x0.7");
            Check.Eq(1.3d, System.Math.Round(c.FortuneFactor(100f), 4), "united: x1.3");
            Check.Eq(1d, c.BirthFactor(80f), "a high cohesion does not raise the births");
            Check.Eq(0.75d, System.Math.Round(c.BirthFactor(-50f), 4), "-50: x0.75");
            Check.Eq(0, c.LabelOf(-80f), "civil war");
            Check.Eq(1, c.LabelOf(-10f), "divided");
            Check.Eq(2, c.LabelOf(10f), "stable");
            Check.Eq(3, c.LabelOf(50f), "united");
            Check.Eq(4500, c.MediateCost(3), "the price x the realm");
            Check.True(c.MayMediate(-1, 5), "never mediated: now");
            Check.True(!c.MayMediate(10, 21), "11 months later: not yet");
            Check.True(c.MayMediate(10, 22), "12 months later: again");
        }

        [TestMethod, Description("The council: the strongest by realm, bloodline, fame; the player by the other way")]
        public void Council()
        {
            var c = Conf();
            var units = Enumerable.Range(1, 8).Select(i => new RaceCohesion.Candidate { Id = "u" + i, Grade = i, Bloodline = 0, Fame = 0 }).ToList();
            units.Add(new RaceCohesion.Candidate { Id = "p", Grade = 2, Bloodline = 6, Fame = 0, IsPlayer = true });
            CollectionAssert.AreEqual(new List<string> { "u8", "u7", "u6", "u5", "u4" }, c.Council(units, 0f), "the five highest realms");
            CollectionAssert.AreEqual(new List<string> { "u8", "u7", "u6", "u5", "p" }, c.Council(units, 60f), "bloodline 6 and a contribution: the last seat");
            units.Last().Bloodline = 5;
            Check.True(!c.Council(units, 100f).Contains("p"), "bloodline 5: no seat");
            var tie = new List<RaceCohesion.Candidate>
            {
                new RaceCohesion.Candidate { Id = "a", Grade = 5, Bloodline = 1, Fame = 10 },
                new RaceCohesion.Candidate { Id = "b", Grade = 5, Bloodline = 2, Fame = 0 },
                new RaceCohesion.Candidate { Id = "c", Grade = 5, Bloodline = 1, Fame = 20 },
            };
            CollectionAssert.AreEqual(new List<string> { "b", "c", "a" }, c.Council(tie, 0f), "same realm: bloodline, then fame");
        }

        [TestMethod, Description("The members of a race liking each other more than the world does")]
        public void Kin()
        {
            var samples = new List<(string, string, double, double, double)>
            {
                ("human", "human", 50d, 1d, 1d),
                ("human", "demon", -10d, 1d, 1d),
                ("demon", "demon", 0d, 1d, 1d),
            };
            var k = RaceCohesion.KinOf(samples);
            Check.Eq(36.7d, k["human"], "50 - the mean 13.3");
            Check.Eq(-13.3d, k["demon"], "0 - the mean");
            Check.True(!k.ContainsKey("devil"), "no sample: unknown");
        }

        [TestMethod, Description("The births: a race of low cohesion drawn less often; the same-race keys of the website not followed")]
        public void Births_AndWebKeys()
        {
            var conf = new RaceConfigs { Races = new List<RaceConfigs.Race> { new RaceConfigs.Race { Id = "a", NpcChance = 1f }, new RaceConfigs.Race { Id = "b", NpcChance = 1f } } };
            Check.Eq("a", conf.Pick(0.49d).Id, "even: a below the half");
            Check.Eq("b", conf.Pick(0.49d, r => r == "a" ? 0.5d : 1d).Id, "a born half as often: b from a third");
            Check.Eq("a", conf.Pick(0.3d, r => r == "a" ? 0.5d : 1d).Id, "a below a third");
            var web = WorldRelations.Parse("{\"relations\":{\"demon|human\":{\"value\":-20,\"worlds\":5},\"human|human\":{\"value\":42.5,\"worlds\":5}}}");
            Check.True(WorldRelations.IsSameRace("human|human") && !WorldRelations.IsSameRace("demon|human"), "a race with itself");
            Check.True(web.Targets(3).ContainsKey("demon|human") && !web.Targets(3).ContainsKey("human|human"), "the cohesion of the website is never followed");
        }
    }
}
