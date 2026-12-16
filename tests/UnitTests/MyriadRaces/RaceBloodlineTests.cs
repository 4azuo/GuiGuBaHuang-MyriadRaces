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
    /// How each race grows (bloodline_configs.json, RaceBloodline): the levels of the bloodline and its awakenings, the
    /// realms and awakenings that raise it, devouring essences (diminishing, capped, tiers, impurity by the relation and the
    /// tolerance), the drops, the fortune of the races; the essence items; the bloodline and the faction in the character
    /// code and the website's answer.
    /// </summary>
    [TestClass]
    public class RaceBloodlineTests
    {
        private static string ModConf => TestSetup.Repo("3849553033", "ModProject", "ModConf");

        private static RaceBloodline Conf() => JsonConvert.DeserializeObject<RaceBloodline>(File.ReadAllText(Path.Combine(ModConf, RaceBloodline.FILE)));

        [TestMethod, Description("Levels 0..9 by points, the next level, the awakenings crossed, the share of the race's strengths")]
        public void Levels()
        {
            var c = Conf();
            Check.Eq(9, c.MaxLevel, "9 levels");
            Check.Eq(0, c.LevelOf(0), "0 points: level 0");
            Check.Eq(0, c.LevelOf(99), "99: level 0");
            Check.Eq(1, c.LevelOf(100), "100: level 1");
            Check.Eq(9, c.LevelOf(100000), "the highest level");
            Check.Eq(250, c.NextPoints(100), "next level at 250");
            Check.Eq(-1, c.NextPoints(5000), "none above the highest");
            CollectionAssert.AreEqual(new List<int> { 3, 6 }, c.Awakened(0, 1400), "0 -> level 6: awakenings 3 and 6");
            CollectionAssert.AreEqual(new List<int>(), c.Awakened(450, 700), "3 -> 4: none");
            for (var i = 1; i < c.LevelPoints.Count; i++) Check.True(c.LevelPoints[i] > c.LevelPoints[i - 1], $"level {i}: more points");
            Check.Eq(1.45d, System.Math.Round(c.OwnScale(9), 4), "level 9: +45 % of the strengths");
            Check.True(c.AwakenLevels.All(x => x >= 1 && x <= c.MaxLevel), "awakening levels within the levels");
        }

        [TestMethod, Description("Realm points, yearly awakenings and ancestral returns, lifespan of the bloodline")]
        public void Gains()
        {
            var c = Conf();
            Check.Eq(c.RealmPoints * (1 + 2 + 3), c.RealmGain(0, 3), "realms 1..3 at once");
            Check.Eq(c.RealmPoints * 4, c.RealmGain(3, 4), "realm 4");
            Check.Eq(0, c.RealmGain(5, 5), "no new realm");
            Check.Eq(0, c.AwakenGain(1, 0d, 0.9), "realm 1: never");
            Check.Eq(0, c.AwakenGain(10, 0.999, 0.9), "a draw above the chance: none");
            Check.Eq(c.AwakenPoints, c.AwakenGain(10, 0d, 0.9), "an awakening");
            Check.Eq(c.AwakenPoints * c.AncestralTimes, c.AwakenGain(10, 0d, 0d), "an ancestral return");
            var life = new[] { 0, 100, 200, 300 };
            Check.Eq(0, c.LifeBonus(0, life, 3), "level 0: none");
            Check.Eq((int)System.Math.Round(600 * 4 * c.LifePerLevel / 100d), c.LifeBonus(4, life, 3), "level 4, realms 1..3");
            Check.True(c.RealmGain(0, 10) < c.LevelPoints.Last(), "the realms alone never reach the highest level");
        }

        [TestMethod, Description("Devouring: diminishing returns, the cap by the realm, tiers and shares, impurity by relation and tolerance")]
        public void Devouring()
        {
            var c = Conf();
            Check.Eq(c.DevourPoints, c.DevourGain(0f, 10), "the first essence: full points");
            Check.True(c.DevourGain(300f, 10) < c.DevourGain(0f, 10), "less with more foreign blood");
            Check.Eq(0f, c.DevourGain(c.ForeignCapPerGrade, 1), "realm 1: capped");
            Check.Eq(10f, c.DevourGain(c.ForeignCapPerGrade - 10f, 1), "up to the cap only");
            Check.Eq(0, c.TierOf(99f), "below the first tier");
            Check.Eq(1, c.TierOf(100f), "tier 1");
            Check.Eq(3, c.TierOf(10000f), "tier 3");
            Check.Eq(0d, c.ShareOf(50f), "no share below tier 1");
            Check.Eq((double)c.ForeignShares[2], c.ShareOf(600f), "tier 3: its share");
            Check.True(c.ForeignShares.All(x => x > 0f && x < 1f), "a share of the strengths, never all of them");
            Check.True(c.ForeignTiers.Last() <= c.ForeignCapPerGrade * 10, "tier 3 reachable at the highest realm");
            Check.Eq(c.ImpurityPer, c.ImpurityOf("human", 20f), "friendly races: the base impurity");
            Check.Eq(c.ImpurityPer * 2f, c.ImpurityOf("human", -100f), "relation -100: twice");
            Check.True(c.ImpurityOf("devil", -50f) < c.ImpurityOf("spirit", -50f), "the devil tolerates more than the spirit");
            Check.True(c.NpcDevourOf("devil") > c.NpcDevourOf("human"), "devils devour more often");
            Check.Eq(c.CleansePrice * 5, c.CleanseCost(5), "cleansing by the realm");
        }

        [TestMethod, Description("Drops by the realm of the victim; an essence item for every race, in blood_itemProps.json with its texts")]
        public void Essences()
        {
            var c = Conf();
            Check.Eq(0, c.DropOf(4, 0.999), "above the chance: none");
            Check.Eq(1, c.DropOf(1, 0d), "realm 1: one");
            Check.Eq(1 + 10 / c.DropCountGrades, c.DropOf(10, 0d), "realm 10: more");
            var races = JObject.Parse(File.ReadAllText(Path.Combine(ModConf, RaceConfigs.FILE)))["Races"].Select(x => (string)x["Id"]).ToList();
            CollectionAssert.AreEquivalent(races, c.EssenceItems.Keys.ToList(), "an essence for every race");
            var items = JArray.Parse(File.ReadAllText(Path.Combine(ModConf, "blood_itemProps.json"))).Cast<JObject>().ToList();
            var texts = JArray.Parse(File.ReadAllText(Path.Combine(ModConf, "bloodline_localText.json"))).Select(x => (string)x["key"]).ToList();
            foreach (var kv in c.EssenceItems)
            {
                var item = items.FirstOrDefault(x => (int)x["id"] == kv.Value);
                Check.True(item != null, $"item {kv.Value} of {kv.Key}");
                Check.Eq("mr_blood_item_" + kv.Key, (string)item["name"], "its name key");
                Check.True(texts.Contains((string)item["name"]) && texts.Contains((string)item["desc"]), $"{kv.Key}: name and description texts");
                Check.Eq(kv.Key, c.RaceOfItem(kv.Value), "the race of the item");
            }
            Check.Eq(null, c.RaceOfItem(1), "not an essence");
            Check.True(c.EssenceItems.Values.All(x => x >= 384955301 && x <= 384955399), "ids of Myriad Races (384955301..)");
        }

        [TestMethod, Description("Monsters and bosses: drops by MonstType and realm, the race of the dungeon, of the boss, else of the beasts")]
        public void MonsterEssences()
        {
            var c = Conf();
            Check.True(c.EssenceItems.ContainsKey(c.MonsterRace), $"the race of the monsters has an essence ({c.MonsterRace})");
            Check.Eq(0, c.MonsterDropOf("Common", 1, 0.999), "above the chance: none");
            Check.Eq(1, c.MonsterDropOf("Common", 1, 0d), "a common monster: one");
            Check.Eq(1, c.MonsterDropOf("Elite", 10, 0d), "an elite one: one");
            Check.Eq(c.BossCount + 8 / c.DropCountGrades, c.MonsterDropOf(RaceBloodline.BOSS, 8, 0d), "a boss of realm 8: more");
            Check.Eq(0, c.MonsterDropOf("NPC", 5, 0d), "human-like monsters: none");
            Check.Eq(0, c.MonsterDropOf(null, 5, 0d), "no type: none");
            Check.True(c.MonsterChance["Common"] < c.MonsterChance["Elite"] && c.MonsterChance["Elite"] < c.MonsterChance[RaceBloodline.BOSS], "common < elite < boss");
            Check.True(c.MonsterChance["Common"] + c.MonsterPerGrade * 10 < c.DropChance, "a common monster drops less often than a cultivator of a race");
            Check.Eq(c.MonsterRace, c.MonsterRaceOf(1, 2), "no dungeon nor boss race: the beasts");
            var t = Conf();
            t.DungeonRaces = new Dictionary<string, string> { { "8002", "ghost" } };
            t.BossRaces = new Dictionary<string, string> { { "7821", "dragon" } };
            Check.Eq("ghost", t.MonsterRaceOf(8002, 7821), "the race of the dungeon first");
            Check.Eq("dragon", t.MonsterRaceOf(1, 7821), "then the race of the boss");
            var races = JObject.Parse(File.ReadAllText(Path.Combine(ModConf, RaceConfigs.FILE)))["Races"].Select(x => (string)x["Id"]).ToList();
            Check.None(c.DungeonRaces.Values.Concat(c.BossRaces.Values).Where(r => !races.Contains(r)).ToList(), "dungeon and boss races are races");
        }

        [TestMethod, Description("Traits of the bloodline: each race has some, levels within the bloodline, known stats and statuses, texts")]
        public void Traits()
        {
            var c = Conf();
            var races = JObject.Parse(File.ReadAllText(Path.Combine(ModConf, RaceConfigs.FILE)))["Races"].Select(x => (string)x["Id"]).ToList();
            Check.Eq(c.Traits.Count, c.Traits.Select(t => t.Id).Distinct().Count(), "trait ids are unique");
            Check.None(c.Traits.Where(t => !races.Contains(t.Race) || t.Level < 1 || t.Level > c.MaxLevel).Select(t => $"{t.Id}: {t.Race} {t.Level}").ToList(), "a known race, a level of the bloodline");
            Check.None(races.Where(r => c.TraitsOf(r).Count == 0).ToList(), "every race has traits");
            var stats = new HashSet<string> { "Nullify", "EvadeChance", "EvadeChanceMax", "BlockChanceMax", "BlockDmg", "SCritChance", "SCritChanceMax",
                "SCritDamage", "StealHp", "StealMp", "StealSp", "Manashield", "SkillCD", "ItemCD", "MinDamage", "SkillDamage", "RHp", "RMp", "RSp", "RDp", "SummonPower" };
            var src = File.ReadAllText(TestSetup.Repo("GuiGuBaHuang-DaoOfCreation", "3844723387", "ModProject", "ModCode", "ModMain", "Enum", "ForgeStatusEnum.cs"));
            var statuses = new HashSet<string>(System.Text.RegularExpressions.Regex.Matches(src, @"^\s*(\w+)\s*=\s*\d+", System.Text.RegularExpressions.RegexOptions.Multiline)
                .Cast<System.Text.RegularExpressions.Match>().Select(m => m.Groups[1].Value).Where(x => x != "None")) { "All" };
            Check.None(c.Traits.SelectMany(t => (t.TaoistStats ?? new Dictionary<string, RaceConfigs.TaoistStat>()).Keys.Where(k => !stats.Contains(k)).Select(k => $"{t.Id}: {k}")).ToList(), "known special stats of Taoist");
            Check.None(c.Traits.SelectMany(t => (t.StatusResist ?? new Dictionary<string, int>()).Where(s => !statuses.Contains(s.Key) || s.Value < 1 || s.Value > 100).Select(s => $"{t.Id}: {s.Key} {s.Value}")).ToList(), "known statuses, 1..100 %");
            Check.None(c.Traits.Where(t => (t.TaoistStats?.Count ?? 0) == 0 && (t.StatusResist?.Count ?? 0) == 0 && t.IntimRate == 0f).Select(t => t.Id).ToList(), "every trait gives something");
            var texts = JArray.Parse(File.ReadAllText(Path.Combine(ModConf, "bloodline_localText.json"))).Select(x => (string)x["key"]).ToList();
            Check.None(c.Traits.SelectMany(t => new[] { RaceBloodline.TraitKey(t.Id), RaceBloodline.TraitKey(t.Id) + "_desc" }).Where(k => !texts.Contains(k)).ToList(), "name and description texts");
            // opened by the levels
            var human = c.TraitsOf("human");
            Check.Eq(0, c.OpenTraits("human", human[0].Level - 1).Count, "below the first: none open");
            Check.Eq(1, c.OpenTraits("human", human[0].Level).Count, "the first at its level");
            Check.Eq(human.Count, c.OpenTraits("human", c.MaxLevel).Count, "all at the highest level");
            var opened = c.TraitsOpened("human", 0, c.LevelPoints[human[0].Level]);
            Check.Eq(human[0].Id, opened.Single().Id, "the trait opened by crossing its level");
            Check.Eq(0, c.TraitsOpened("human", c.LevelPoints[human[0].Level], c.LevelPoints[human[0].Level] + 1).Count, "none opened twice");
            Check.Eq(0, c.TraitsOf(null).Count, "no race: none");
        }

        [TestMethod, Description("The fortune of the races: an average race settles at tier 3, the strengths by influence, tiers")]
        public void Fortune()
        {
            var c = Conf();
            var f = 0f;
            for (var i = 0; i < 60; i++) f = c.NextFortune(f, 1d, 0, 0);
            Check.Eq(3, c.FortuneTierOf(f), $"an average race settles at tier 3 ({f})");
            Check.True(c.NextFortune(500f, 1d, 10, 1) > c.NextFortune(500f, 1d, 0, 0), "clashes won and the player's realms add");
            Check.Eq(0, c.FortuneTierOf(0f), "tier 0");
            Check.Eq(5, c.FortuneTierOf(99999f), "tier 5");
            var s = RaceBloodline.Strengths(new[] { "a", "b", "c" }, new Dictionary<string, double> { { "a", 50d }, { "b", 50d } });
            Check.Eq(1.5d, s["a"], "half of the influence of 3 races: 1.5");
            Check.Eq(0d, s["c"], "no unit: 0");
            Check.Eq(0d, RaceBloodline.Strengths(new[] { "a" }, new Dictionary<string, double>())["a"], "no influence at all: 0");
        }

        [TestMethod, Description("The character code keeps the bloodline, the fortune, the arts and the achievements; the answer's faction")]
        public void CodeAndFaction()
        {
            var code = new CharacterCode
            {
                SaveId = "s",
                Arts = new List<string> { "Azure Palm" },
                Achievements = new List<string> { "bl_devour" },
                Bloodline = new CharacterCode.BloodCode { Level = 3, Points = 460, Foreign = new Dictionary<string, int> { { "devil", 2 } }, Impurity = 30 },
                Fortune = new Dictionary<string, int> { { "human", 4 } },
            };
            var back = CharacterCode.Decode(code.Encode());
            Check.Eq(3, back.Bloodline.Level, "level");
            Check.Eq(2, back.Bloodline.Foreign["devil"], "foreign tier");
            Check.Eq(4, back.Fortune["human"], "fortune");
            Check.Eq("Azure Palm", back.Arts.Single(), "arts");
            Check.Eq("bl_devour", back.Achievements.Single(), "achievements");
            var none = CharacterCode.Decode(new CharacterCode { SaveId = "s" }.Encode());
            Check.Eq(null, none.Bloodline, "no bloodline: left out");

            var a = WebsiteAnswer.Read(200, "{\"acked\":1,\"nonce\":\"n\",\"faction\":{\"id\":\"f\",\"name\":\"Azure Scales\",\"title\":\"Elder\",\"races\":[\"dragon\"],\"members\":12}}");
            Check.True(a.FactionGiven, "faction told");
            Check.Eq("Azure Scales", a.Faction.Name, "name");
            Check.Eq("Elder", a.Faction.Title, "title");
            Check.Eq("dragon", a.Faction.Races.Single(), "races");
            Check.Eq(12, a.Faction.Members, "members");
            var n = WebsiteAnswer.Read(200, "{\"acked\":1,\"nonce\":\"n\",\"faction\":null}");
            Check.True(n.FactionGiven && n.Faction == null, "no faction");
            var old = WebsiteAnswer.Read(200, "{\"acked\":1,\"nonce\":\"n\"}");
            Check.True(!old.FactionGiven, "an older website tells nothing");
            Check.Eq(null, Faction.Read(JObject.Parse("{\"id\":\"f\"}")), "no name: none");
            Check.Eq(Faction.MAX_NAME, Faction.Read(JObject.Parse("{\"id\":\"f\",\"name\":\"" + new string('x', 99) + "\"}")).Name.Length, "the name cut");
        }
    }
}
