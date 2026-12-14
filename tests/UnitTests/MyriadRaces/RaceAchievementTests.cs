using Microsoft.VisualStudio.TestTools.UnitTesting;
using MOD_tzPClH.Object;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace UnitTests.MyriadRaces
{
    /// <summary>
    /// The achievements of Myriad Races (phase 4, RaceAchievements): their ids, levels and what they give, their texts in
    /// every language, the calm years of a sect.
    /// </summary>
    [TestClass]
    public class RaceAchievementTests
    {
        private static string ModConf => TestSetup.Repo("3849553033", "ModProject", "ModConf");
        private const string FILE = "achievement_localText.json";
        private static readonly string[] LOCALES = { "de", "es", "fr", "ja", "la", "ru", "th", "vi" };

        [TestMethod, Description("Unique ids, levels 1-6, a known stat each, a race achievement for every race of races_configs.json")]
        public void Specs_Valid()
        {
            var specs = RaceAchievements.Specs().ToList();
            Check.Eq(specs.Count, specs.Select(x => x.Id).Distinct().Count(), "unique ids");
            foreach (var s in specs)
            {
                Check.True(s.Level >= 1 && s.Level <= 6, $"{s.Id}: level 1-6");
                Check.True(RaceAchievements.PER_LEVEL.ContainsKey(s.Stat), $"{s.Id}: known stat {s.Stat}");
                Check.True(new[] { RaceAchievements.RACE, RaceAchievements.SOCIETY, RaceAchievements.CONFLICT, RaceAchievements.BLOOD }.Contains(s.Group), $"{s.Id}: group");
            }
            var races = JObject.Parse(File.ReadAllText(Path.Combine(ModConf, RaceConfigs.FILE)))["Races"].Select(x => (string)x["Id"]).ToList();
            CollectionAssert.AreEquivalent(races, RaceAchievements.RACES.ToList(), "the races of races_configs.json");
            foreach (var r in races) Check.True(specs.Any(x => x.Id == "race_" + r), $"an achievement for {r}");
            Check.Eq(4, RaceAchievements.Get("race_dragon").Level, "a higher level for the Dragon");
        }

        [TestMethod, Description("What they give stays small, Nullify in whole charges; the stat keys never a bare stat of Taoist")]
        public void Values_Small()
        {
            foreach (var s in RaceAchievements.Specs())
            {
                var v = RaceAchievements.ValueOf(s.Stat, s.Level);
                Check.True(v > 0d && v <= 12d, $"{s.Id}: {s.Stat} {v}");
                var key = RaceAchievements.StatKey(s.Stat);
                Check.True(key.StartsWith("mr."), $"{s.Id}: key {key} prefixed (Taoist sums the bare names itself)");
            }
            Check.Eq(1d, RaceAchievements.ValueOf("Nullify", 4), "Nullify 4 x 0.34: 1 charge");
            Check.Eq(1d, RaceAchievements.ValueOf("Nullify", 1), "at least 1");
            Check.Eq(0d, RaceAchievements.ValueOf("Unknown", 3), "unknown: 0");
            Check.Eq("mr.intim", RaceAchievements.StatKey("intim"), "intimacy");
            Check.Eq("mr.t.SkillCD", RaceAchievements.StatKey("SkillCD"), "a stat of Taoist");
        }

        [TestMethod, Description("Full and short ids")]
        public void Ids()
        {
            Check.Eq("MOD_tzPClH.race_human", RaceAchievements.FullId("race_human"), "full id");
            Check.Eq("race_human", RaceAchievements.ShortId("MOD_tzPClH.race_human"), "short id");
            Check.Eq(null, RaceAchievements.ShortId("MOD_nE7UL2.own.story_A"), "not one of Myriad Races");
        }

        [TestMethod, Description("The calm years of the player's sect: enough races and a low tension add a year, else back to 0")]
        public void CalmYears()
        {
            Check.Eq(1, RaceAchievements.NextCalmYears(0, 3, 5f), "3 races, tension 5: a year");
            Check.Eq(5, RaceAchievements.NextCalmYears(4, 4, 9.9f), "a fifth year");
            Check.Eq(0, RaceAchievements.NextCalmYears(4, 2, 0f), "2 races: back to 0");
            Check.Eq(0, RaceAchievements.NextCalmYears(4, 3, 10f), "tension 10: back to 0");
        }

        private static Dictionary<string, JObject> Texts(string path) =>
            JArray.Parse(File.ReadAllText(path)).Cast<JObject>().ToDictionary(x => (string)x["key"]);

        private static string Holes(string text) =>
            string.Join(",", Regex.Matches(text ?? string.Empty, @"\{\d\}").Cast<Match>().Select(m => m.Value).Distinct().OrderBy(x => x));

        [TestMethod, Description("Every text of the achievements exists in the main file and every locale, with the same {n} as English")]
        public void Texts_EveryLanguage()
        {
            var keys = new List<string> { "mr_ach_unlocked" };
            foreach (var s in RaceAchievements.Specs())
            {
                var (n, c) = RaceAchievements.TextKeys(s.Id);
                keys.Add(n);
                keys.Add(c);
                keys.Add(RaceAchievements.StatText(s.Stat));
                keys.Add(RaceAchievements.GroupText(s.Group));
            }
            var main = Texts(Path.Combine(ModConf, FILE));
            foreach (var k in keys.Distinct())
            {
                Check.True(main.ContainsKey(k), $"{k} in {FILE}");
                var en = (string)main[k]["en"];
                foreach (var lang in new[] { "ch", "tc", "kr" })
                    Check.Eq(Holes(en), Holes((string)main[k][lang]), $"{k} {lang}: the same arguments");
                foreach (var l in LOCALES)
                {
                    var loc = Texts(Path.Combine(ModConf, l, FILE));
                    Check.True(loc.ContainsKey(k), $"{k} in {l}/{FILE}");
                    Check.Eq(Holes(en), Holes((string)loc[k]["en|ch|tc|kr"]), $"{k} {l}: the same arguments");
                }
            }
        }
    }
}
