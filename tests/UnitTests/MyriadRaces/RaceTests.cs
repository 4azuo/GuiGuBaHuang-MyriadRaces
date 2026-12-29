using Microsoft.VisualStudio.TestTools.UnitTesting;
using MOD_tzPClH.Object;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace UnitTests.MyriadRaces
{
    /// <summary>
    /// The races (races_configs.json, race_roleCreateFeature.json, race_roleEffect.json, race_localText.json) and the
    /// formulas of RaceConfigs (random race, influence, relations between the races).
    /// </summary>
    [TestClass]
    public class RaceTests
    {
        private static string ModConf => TestSetup.Repo("3849553033", "ModProject", "ModConf");

        private static RaceConfigs Conf() => JsonConvert.DeserializeObject<RaceConfigs>(File.ReadAllText(Path.Combine(ModConf, RaceConfigs.FILE)));

        private static JArray Json(string file) => JArray.Parse(File.ReadAllText(Path.Combine(ModConf, file)));

        [TestMethod, Description("races_configs.json: the 6 races, unique ids and destinies, chances > 0, priors of known races")]
        public void RacesConfig_IsComplete()
        {
            var c = Conf();
            Check.SetEq(new[] { "human", "demon", "devil", "spirit", "dragon", "ghost" }, c.Races.Select(x => x.Id).ToList(), "the 6 races of version 1");
            Check.Eq(c.Races.Count, c.Races.Select(x => x.Destiny).Distinct().Count(), "one destiny a race");
            Check.True(c.Races.All(x => x.NpcChance > 0), "every race can be drawn for an NPC");
            var ids = new HashSet<string>(c.Races.Select(x => x.Id));
            Check.None(c.Relations.Prior.Keys.Where(k => k.Split('|').Length != 2 || !k.Split('|').All(ids.Contains) || k.Split('|')[0] == k.Split('|')[1]).ToList(), "priors of unknown races or of one race");
            Check.True(c.Relations.Prior.Values.All(v => v >= -100 && v <= 100), "priors within -100..100");
        }

        [TestMethod, Description("The stats of a race cut into strengths, weaknesses and Taoist: every race, every language")]
        public void RaceTips_EveryLanguage()
        {
            var conf = TestSetup.Repo("3849553033", "ModProject", "ModConf");
            var n = 0;
            foreach (var f in System.IO.Directory.GetFiles(conf, "race_localText.json", System.IO.SearchOption.AllDirectories))
            {
                var rows = Newtonsoft.Json.Linq.JArray.Parse(System.IO.File.ReadAllText(f)).OfType<Newtonsoft.Json.Linq.JObject>().ToDictionary(x => (string)x["key"]);
                foreach (var race in new[] { "human", "demon", "devil", "spirit", "dragon", "ghost" })
                    foreach (var lang in rows["mr_race_human"].Properties().Select(x => x.Name).Where(x => x != "id" && x != "key"))
                    {
                        var name = (string)rows["mr_race_" + race][lang];
                        var text = (string)rows["mr_race_" + race + "_tips"][lang];
                        var t = RaceTips.Of(text, name);
                        var at = $"{f.Substring(conf.Length)} {race} {lang}: {t.Strengths} | {t.Weaknesses} | {t.Taoist}";
                        Assert.IsTrue(t.Strengths.Contains("+") && t.Strengths.IndexOfAny(new[] { ':', '\uFF1A' }) < 0, at);
                        Assert.IsTrue(t.Weaknesses.Contains("-") && !t.Weaknesses.Contains("Taoist"), at);
                        Assert.IsTrue(t.Taoist.Contains("Taoist") && !t.Taoist.Contains("%") || race == "human", at);
                        n++;
                    }
            }
            Assert.IsTrue(n >= 6 * 17, $"{n} texts");
            Assert.AreEqual("a plain text", RaceTips.Of("a plain text", "Human").Strengths, "a text written otherwise stays whole");
        }

        [TestMethod, Description("Every race has its destiny (race_roleCreateFeature.json), effects that exist (race_roleEffect.json) and its texts (name, tips, lore)")]
        public void RaceDestinies_AndTexts_Exist()
        {
            var c = Conf();
            var features = Json("race_roleCreateFeature.json").ToDictionary(x => (int)x["id"]);
            var effects = new HashSet<string>(Json("race_roleEffect.json").Select(x => (string)x["id"]));
            var keys = new HashSet<string>(Json("race_localText.json").Select(x => (string)x["key"]));
            var errors = new List<string>();
            foreach (var r in c.Races)
            {
                if (!features.TryGetValue(r.Destiny, out var f)) { errors.Add($"{r.Id}: destiny {r.Destiny} missing"); continue; }
                errors.AddRange(((string)f["effect"]).Split('|').Where(e => !effects.Contains(e)).Select(e => $"{r.Id}: effect {e} missing"));
                foreach (var k in new[] { (string)f["name"], (string)f["tips"], $"mr_race_{r.Id}", $"mr_race_{r.Id}_tips", $"mr_race_{r.Id}_lore" })
                    if (!keys.Contains(k)) errors.Add($"{r.Id}: text {k} missing");
            }
            Check.None(errors, "races without destiny, effects or texts", c.Races.Count);
            Check.True(features.Values.All(x => (string)x["duration"] == "-1"), "race destinies are permanent");
        }

        [TestMethod, Description("Pick: the draws follow the NpcChance weights; the ends of [0, 1) give the first and the last race")]
        public void Pick_FollowsChances()
        {
            var c = Conf();
            Check.Eq("human", c.Pick(0d).Id, "r = 0: the first race");
            Check.Eq(c.Races.Last().Id, c.Pick(0.9999999d).Id, "r -> 1: the last race");
            var counts = c.Races.ToDictionary(x => x.Id, x => 0);
            const int n = 10000;
            for (var i = 0; i < n; i++) counts[c.Pick((i + 0.5d) / n).Id]++;
            var total = c.Races.Sum(x => x.NpcChance);
            foreach (var r in c.Races)
                Check.True(System.Math.Abs(counts[r.Id] / (double)n - r.NpcChance / total) < 0.002, $"{r.Id}: share {counts[r.Id] / (double)n:P1} ~ {r.NpcChance / total:P1}");
        }

        [TestMethod, Description("LifeBonus: LifePerRealm % of the lifespan of every realm reached; dragons gain, ghosts lose, humans nothing")]
        public void LifeBonus_FollowsTheRealms()
        {
            var c = Conf();
            var byGrade = new[] { 0, 0, 480, 480, 480, 960, 1440, 4320, 3360, 6000, 12000 };
            Check.Eq(0, RaceConfigs.LifeBonus(c.Get("human"), byGrade, 10), "humans: nothing");
            Check.Eq(0, RaceConfigs.LifeBonus(c.Get("dragon"), byGrade, 1), "realm 1 gives no lifespan");
            Check.Eq(144, RaceConfigs.LifeBonus(c.Get("dragon"), byGrade, 2), "dragon, realm 2: 30% of 480 months");
            Check.True(RaceConfigs.LifeBonus(c.Get("dragon"), byGrade, 6) > RaceConfigs.LifeBonus(c.Get("dragon"), byGrade, 5), "more with every realm");
            Check.True(RaceConfigs.LifeBonus(c.Get("ghost"), byGrade, 5) < 0, "ghosts lose lifespan");
            Check.Eq(0, RaceConfigs.LifeBonus(null, byGrade, 5), "no race: nothing");
        }

        [TestMethod, Description("StatusResist: names of the statuses of Dao of Creation (ForgeStatusEnum of the submodule) or All, 1..100 %")]
        public void StatusResist_KnownStatuses()
        {
            var src = File.ReadAllText(TestSetup.Repo("GuiGuBaHuang-DaoOfCreation", "3844723387", "ModProject", "ModCode", "ModMain", "Enum", "ForgeStatusEnum.cs"));
            var names = new HashSet<string>(System.Text.RegularExpressions.Regex.Matches(src, @"^\s*(\w+)\s*=\s*\d+", System.Text.RegularExpressions.RegexOptions.Multiline)
                .Cast<System.Text.RegularExpressions.Match>().Select(m => m.Groups[1].Value).Where(x => x != "None")) { "All" };
            Check.True(names.Contains("Poison") && names.Contains("Stun"), $"statuses read from Dao of Creation: {string.Join(", ", names)}");
            var errors = Conf().Races.SelectMany(r => (r.StatusResist ?? new Dictionary<string, int>())
                .Where(s => !names.Contains(s.Key) || s.Value < 1 || s.Value > 100).Select(s => $"{r.Id}: {s.Key} {s.Value}")).ToList();
            Check.None(errors, "unknown statuses or values out of 1..100");
        }

        [TestMethod, Description("TaoistStats: names of the special stats of TaoistApi 1, values from the base of the stat (Flat, Base, Floor, Min)")]
        public void TaoistStats_KnownStatsAndValues()
        {
            var names = new HashSet<string> { "Nullify", "EvadeChance", "EvadeChanceMax", "BlockChanceMax", "BlockDmg", "SCritChance", "SCritChanceMax",
                "SCritDamage", "StealHp", "StealMp", "StealSp", "Manashield", "SkillCD", "ItemCD", "MinDamage", "SkillDamage", "RHp", "RMp", "RSp", "RDp", "SummonPower" };
            var c = Conf();
            Check.None(c.Races.SelectMany(r => (r.TaoistStats ?? new Dictionary<string, RaceConfigs.TaoistStat>()).Keys.Where(k => !names.Contains(k)).Select(k => $"{r.Id}: {k}")).ToList(), "unknown special stats of Taoist");
            Check.True(c.Races.All(r => r.TaoistStats != null && r.TaoistStats.Count > 0), "every race has special stats of Taoist");
            var nullify = c.Get("dragon").TaoistStats["Nullify"];
            Check.Eq(1d, RaceConfigs.TaoistValue(nullify, 4), "dragon, realm 1 (base 4): floor(0.6) held at 1 charge");
            Check.Eq(6d, RaceConfigs.TaoistValue(nullify, 40), "dragon, realm 10 (base 40): 6 charges");
            Check.Eq(5d, RaceConfigs.TaoistValue(c.Get("human").TaoistStats["SkillCD"], 999), "human cooldowns: flat 5, whatever the base");
            Check.Eq(-2.4d, RaceConfigs.TaoistValue(c.Get("demon").TaoistStats["EvadeChance"], 12), 1e-9, "a weakness: below 0, no minimum");
            Check.Eq(1.5d, RaceConfigs.TaoistValue(c.Get("spirit").TaoistStats["RMp"], 1d, 10), 1e-9, "spirit MP regeneration: the base + 0.05 a realm");
            Check.Eq(2d, RaceConfigs.TaoistValue(c.Get("ghost").TaoistStats["EvadeChance"], 0d), 1e-9, "ghost evasion with no wind basis: the flat 2 points");
        }

        [TestMethod, Description("Births (TaoistApi 2): a gestation of 1..120 months for every race, only the gestation set; a child of a parent's race")]
        public void Births_GestationAndChildRace()
        {
            var c = Conf();
            foreach (var r in c.Races)
            {
                Check.True(r.Gestation >= 1 && r.Gestation <= 120, $"{r.Id}: gestation {r.Gestation} in 1..120");
                var b = RaceConfigs.BirthOf(r);
                Check.True(b.Length == 3 && b[0] == 0d && b[2] == 0d && b[1] == r.Gestation, $"{r.Id}: chance and twins unchanged, gestation {b[1]}");
            }
            Check.True(c.Get("dragon").Gestation > c.Get("human").Gestation && c.Get("ghost").Gestation < c.Get("human").Gestation, "dragons carry longer, ghosts shorter than humans");
            Check.Eq(120d, RaceConfigs.BirthOf(new RaceConfigs.Race { Gestation = 500 })[1], "cut to 120");
            Check.Eq(0d, RaceConfigs.BirthOf(null)[1], "no race: unchanged");
            Check.Eq("dragon", RaceConfigs.ChildRace(null, "dragon", 0.9d), "one parent known: its race");
            Check.Eq("ghost", RaceConfigs.ChildRace("ghost", null, 0.1d), "the father only");
            Check.Eq<string>(null, RaceConfigs.ChildRace(null, null, 0.5d), "none known: null (a race as any NPC)");
            Check.Eq("human", RaceConfigs.ChildRace("devil", "human", 0.2d), "mixed: the mother below 0.5");
            Check.Eq("devil", RaceConfigs.ChildRace("devil", "human", 0.7d), "mixed: the father above");
        }

        [TestMethod, Description("Influence grows with the realm, the post in the sect and the reputation (capped)")]
        public void Influence_GrowsWithRealmPostReputation()
        {
            var c = Conf();
            Check.True(c.Influence(5, null, 0) > c.Influence(1, null, 0), "higher realm, more influence");
            Check.True(c.Influence(3, "SchoolMain", 0) > c.Influence(3, "Elders", 0) && c.Influence(3, "Elders", 0) > c.Influence(3, "Out", 0), "sect master > elder > outer disciple");
            Check.True(c.Influence(3, null, 1000) > c.Influence(3, null, 0), "reputation adds influence");
            Check.Eq(c.Influence(3, null, c.Relations.ReputationCap), c.Influence(3, null, c.Relations.ReputationCap * 10), "reputation capped");
            Check.Eq(c.Influence(3, "None", 0), c.Influence(3, null, 0), "no post: factor 1");
        }

        [TestMethod, Description("CountRelations: the prior without samples, pulled toward the intimacies, the weight of influential units, within -100..100")]
        public void CountRelations_WeightsIntimacies()
        {
            var c = Conf();
            var none = c.CountRelations(new (string, string, double, double, double)[0]);
            Check.Eq(c.Races.Count * (c.Races.Count - 1) / 2, none.Count, "one relation a pair of races");
            Check.Eq((float)c.PriorOf("human", "devil"), none[RaceConfigs.PairKey("human", "devil")], "no sample: the prior");

            // the world likes itself at 20 (samples within one race): what counts is the difference to it
            var world = Enumerable.Range(0, 400).Select(_ => ("human", "human", 20d, 10d, 10d)).ToList();
            var asUsual = c.CountRelations(world.Concat(Enumerable.Range(0, 200).Select(_ => ("human", "devil", 20d, 10d, 10d))))[RaceConfigs.PairKey("devil", "human")];
            Check.Eq(c.PriorOf("human", "devil"), asUsual, 0.11, "two races who like each other as much as the world does: the prior");
            var v = c.CountRelations(world.Concat(Enumerable.Range(0, 200).Select(_ => ("human", "devil", 80d, 10d, 10d))))[RaceConfigs.PairKey("devil", "human")];
            Check.True(v > c.PriorOf("human", "devil") + 30f && v <= c.PriorOf("human", "devil") + 60f, $"many samples friendlier than the world pull the relation up: {v}");
            var few = c.CountRelations(world.Concat(new[] { ("human", "devil", 80d, 1d, 1d) }))[RaceConfigs.PairKey("devil", "human")];
            Check.True(few > c.PriorOf("human", "devil") && few < c.PriorOf("human", "devil") + 3f, $"one weak sample barely moves the prior: {few}");

            // one sect master who hates against five weak units who like: the master weighs more than the five
            var mixed = world.ToList();
            mixed.Add(("spirit", "ghost", -100d, c.Influence(10, "SchoolMain", 5000), c.Influence(10, "SchoolMain", 5000)));
            mixed.AddRange(Enumerable.Range(0, 5).Select(_ => ("spirit", "ghost", 100d, c.Influence(1, null, 0), c.Influence(1, null, 0))));
            Check.True(c.CountRelations(mixed)[RaceConfigs.PairKey("spirit", "ghost")] < c.PriorOf("spirit", "ghost"), "the influence of a sect master outweighs five weak units");

            var same = c.CountRelations(new[] { ("human", "human", -100d, 10d, 10d) });
            Check.Eq(none[RaceConfigs.PairKey("human", "demon")], same[RaceConfigs.PairKey("human", "demon")], "samples of one race alone change no relation");
            var extreme = c.CountRelations(Enumerable.Range(0, 100).Select(_ => ("human", "dragon", -1000d, 50d, 50d)));
            Check.True(extreme.Values.All(x => x >= -100f && x <= 100f), "relations within -100..100");
        }

        [TestMethod, Description("Shifted: a relation moved by the shift of a storyline (TaoistApi 4), within -100..100")]
        public void Shifted_ClampsRelations()
        {
            Check.Eq(-5f, RaceConfigs.Shifted(-30f, 25f), "a shift added to the counted relation");
            Check.Eq(100f, RaceConfigs.Shifted(90f, 40f), "never above 100");
            Check.Eq(-100f, RaceConfigs.Shifted(-80f, -40f), "never below -100");
            Check.Eq(-30f, RaceConfigs.Shifted(-30f, 0f), "no shift: the counted relation");
        }
    }
}
