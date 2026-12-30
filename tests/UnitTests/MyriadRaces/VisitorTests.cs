using Microsoft.VisualStudio.TestTools.UnitTesting;
using MOD_tzPClH.Object;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace UnitTests.MyriadRaces
{
    /// <summary>
    /// The visitors (WorldVisitors, docs/MyriadRaces/11-Visitors.md): the versions of the mods, the answer of the website,
    /// the averages of the world, the stats of a visitor. No game.
    /// </summary>
    [TestClass]
    public class VisitorTests
    {
        private static readonly WorldVisitors.Configs Conf = new WorldVisitors.Configs();

        private static Dictionary<string, string> Mods(string v) => WorldVisitors.MODS.Keys.ToDictionary(x => x, x => v);

        private static WorldVisitors.Sample Npc(int grade, int phase, double attack, params double[] roots)
        {
            var s = new WorldVisitors.Sample { Grade = grade, Phase = phase, Stats = new Dictionary<string, double> { ["attack"] = attack } };
            for (var i = 0; i < roots.Length; i++) s.Stats[WorldVisitors.BASIS + "r" + i] = roots[i];
            return s;
        }

        [TestMethod, Description("The save needs the four mods in the version of the character or a newer one; other mods do not matter")]
        public void Versions()
        {
            Check.True(WorldVisitors.AtLeast("v1.0.10", "1.0.9"), "numbers, not text");
            Check.True(WorldVisitors.AtLeast("1.0", "1.0.0"), "missing parts are 0");
            Check.True(!WorldVisitors.AtLeast("1.0.6", "1.0.7"), "an older save");
            Check.True(!WorldVisitors.AtLeast("1.0.7", null) && !WorldVisitors.AtLeast("1.0.7", "beta"), "not readable: refused");
            var save = Mods("2.0.0");
            save["other"] = "1.0";
            Check.True(WorldVisitors.Fits(save, Mods("1.9.9")), "fits");
            var old = Mods("1.9.9");
            old["rLvJjS"] = "2.0.1";
            Check.True(!WorldVisitors.Fits(save, old), "one mod newer than the save's");
            save.Remove("nE7UL2");
            Check.Eq("nE7UL2", string.Join(",", WorldVisitors.Missing(save)), "the mod missing");
        }

        [TestMethod, Description("The answer of the website: bounded, cleaned of rich text, what is not a character left out; no answer: null")]
        public void Parse_Bounds()
        {
            Check.Eq(null, WorldVisitors.Parse(null), "no answer");
            Check.Eq(null, WorldVisitors.Parse("<html>"), "not JSON");
            var body = "{\"visitors\":["
                + "{\"id\":7,\"owner\":\"bob\",\"name\":\"<color=red>Li\\n Wei</color>\",\"race\":\"dragon\",\"grade\":3,\"phase\":2,\"syncedAt\":5,\"mods\":[{\"Id\":\"tzPClH\",\"Version\":\"1.0.7\"},{\"Id\":\"zzz\",\"Version\":\"1\"}],\"state\":{\"Skills\":[],\"Look\":{\"Portrait\":[1,2],\"Model\":[1]}}},"
                + "{\"id\":\"8; drop\",\"name\":\"x\",\"grade\":1,\"phase\":1,\"state\":{}},"
                + "{\"id\":9,\"name\":\"x\",\"grade\":11,\"phase\":1,\"state\":{}},"
                + "{\"id\":10,\"name\":\"no state\",\"grade\":1,\"phase\":1},"
                + "{\"id\":11,\"name\":\"x\",\"grade\":\"high\",\"state\":{}}]}";
            var rs = WorldVisitors.Parse(body);
            Check.Eq(1, rs.Count, "the one good character");
            Check.True(!rs[0].Name.Contains("<") && !rs[0].Name.Contains("\n"), "no rich text in " + rs[0].Name);
            Check.Eq(null, rs[0].State.Look, "looks of a wrong size dropped");
            Check.Eq(1, rs[0].Mods.Count, "the four mods only");
        }

        [TestMethod, Description("Averages: of the phase, else the grade, else between the grades around; nothing above the world; the extremes cut; roots by rank")]
        public void Averages_ByRealm()
        {
            var npcs = Enumerable.Range(0, 5).Select(i => Npc(1, 1, 10 + i, 1, 9)).ToList();
            npcs.AddRange(Enumerable.Range(0, 5).Select(i => Npc(1, 2, 20, 9, 1)));
            npcs.Add(Npc(2, 1, 9999));
            npcs.AddRange(Enumerable.Range(0, 6).Select(i => Npc(3, 1 + i % 3, 100)));
            var a = WorldVisitors.Averages.Of(npcs, Conf);
            Check.Eq(3, a.MaxGrade, "the highest grade");
            Check.Eq(12d, a.At(1, 1)["attack"], "the phase");
            Check.Eq(9d, a.At(1, 1)[WorldVisitors.BASIS + "0"], "the best root of each NPC, whatever its name");
            Check.Eq(16d, a.At(1, 3)["attack"], "no NPC in the phase: the grade");
            Check.Eq(58d, a.At(2, 1)["attack"], "one NPC in the grade: between those around");
            Check.Eq(null, a.At(4, 1), "above the world");
            Check.Eq(null, WorldVisitors.Averages.Of(new WorldVisitors.Sample[0], Conf).At(1, 1), "an empty world");
            var crowd = Enumerable.Range(0, 38).Select(i => Npc(1, 1, 10)).Concat(new[] { Npc(1, 1, 1e9), Npc(1, 1, 0) });
            Check.Eq(10d, WorldVisitors.Averages.Of(crowd, Conf).At(1, 1)["attack"], "the extremes cut");
        }

        [TestMethod, Description("Stats of a visitor: within 0.8 to 1.5 of the averages, its factors kept the next year, its best root from the best average")]
        public void Stats_BandAndFactors()
        {
            var avg = new Dictionary<string, double> { ["attack"] = 1000, [WorldVisitors.BASIS + "0"] = 100, [WorldVisitors.BASIS + "1"] = 10 };
            for (var seed = 0; seed < 200; seed++)
            {
                var v = new WorldVisitors.Visitor { Roots = new List<string> { "fire", "sword" } };
                var s = WorldVisitors.Stats(v, avg, Conf, new Random(seed));
                Check.True(s["attack"] >= 800 && s["attack"] <= 1500, "in the band: " + s["attack"]);
                Check.True(s[WorldVisitors.BASIS + "fire"] >= 80 && s[WorldVisitors.BASIS + "sword"] <= 15, "the best root is fire");
                var again = WorldVisitors.Stats(v, avg.ToDictionary(x => x.Key, x => x.Value * 2), Conf, new Random(seed + 1));
                Check.True(Math.Abs(again["attack"] - 2 * s["attack"]) <= 1, "the same factor the year after");
            }
            Check.Eq(0, WorldVisitors.Stats(new WorldVisitors.Visitor(), null, Conf, new Random(1)).Count, "no average: no stat");
        }

        [TestMethod, Description("Pick: not the player's own, not seen, not above the world, not in newer mods; the names as the game keeps them")]
        public void Pick_AndNames()
        {
            WorldVisitors.Item It(string id, int grade, string owner, string v) => new WorldVisitors.Item { Id = id, Grade = grade, Owner = owner, Mods = Mods(v) };
            var items = new[] { It("1", 1, "me", "1.0"), It("2", 1, "a", "1.0"), It("3", 1, "a", "1.0"), It("4", 9, "a", "1.0"), It("5", 1, "a", "3.0"), It("6", 2, "a", "1.0"), It("6", 2, "a", "1.0"), It("7", 1, "a", "1.0") };
            var rs = WorldVisitors.Pick(items, Mods("2.0"), new[] { "2" }, "3", "ME", 3, 5);
            Check.Eq("6,7", string.Join(",", rs.Select(x => x.Id)), "picked");
            Check.Eq(0, WorldVisitors.Pick(null, Mods("2.0"), new string[0], null, null, 3, 5).Count, "no answer");
            Check.Eq("Li|Wei Lin", string.Join("|", WorldVisitors.NameParts("Li  Wei Lin")), "latin");
            Check.Eq("\u6797|\u5CF0", string.Join("|", WorldVisitors.NameParts("\u6797\u5CF0")), "Chinese");
        }

        [TestMethod, Description("visitors_configs.json has every number of the class, a band around the average")]
        public void ConfigFile()
        {
            var json = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(TestSetup.Repo("3849553033", "ModProject", "ModConf", WorldVisitors.Configs.FILE)));
            var names = typeof(WorldVisitors.Configs).GetProperties().Select(p => p.Name).OrderBy(x => x).ToList();
            Check.Eq(string.Join(",", names), string.Join(",", json.Properties().Select(p => p.Name).OrderBy(x => x)), "keys");
            var c = json.ToObject<WorldVisitors.Configs>();
            Check.True(c.BandMin > 0 && c.BandMin <= 1 && c.BandMax >= 1 && c.PerYear >= 0, "band");
        }
    }
}
