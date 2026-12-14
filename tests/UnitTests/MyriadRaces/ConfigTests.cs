using Microsoft.VisualStudio.TestTools.UnitTesting;
using MOD_tzPClH;
using MOD_tzPClH.AutoTest;
using ModLib.AutoTest;
using MOD_tzPClH.Object;
using ModLib.Attributes;
using ModLib.Helper;
using ModLib.Mod;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace UnitTests.MyriadRaces
{
    /// <summary>
    /// Static checks of the Myriad Races configs and code/config consistency (catch broken JSON, unknown event ids,
    /// missing LocalText keys and scenario id mismatches before starting the game).
    /// </summary>
    [TestClass]
    public class ConfigTests
    {
        private static string ModConf => TestSetup.Repo("3849553033", "ModProject", "ModConf");
        private static string ModCode => TestSetup.Repo("3849553033", "ModProject", "ModCode", "ModMain");
        /// <summary>The ModLib project (ModConf, SampleConfs) of the submodule GuiGuBaHuang-ModLib/3385996759.</summary>
        private static string ModLibProject(params string[] parts) =>
            TestSetup.Repo(new[] { "GuiGuBaHuang-ModLib", "3385996759" }.Concat(parts).ToArray());
        private static Assembly Mod => typeof(ModMain).Assembly;

        /// <summary>LocalText ids of Myriad Races: -1300000000 and down (Dao of Creation: -1200000000 and down, Taoist:
        /// 500030000 and up, ModLib: 999990000 and up).</summary>
        public const long LOCALTEXT_FIRST_ID = -1300000000;
        public const long LOCALTEXT_LAST_ID = -1300999999;

        private static List<(Type Type, CacheAttribute Attr)> CacheTypes() =>
            Mod.GetLoadableTypes().Where(t => t.IsClass && typeof(ModEvent).IsAssignableFrom(t))
                .Select(t => (t, t.GetCustomAttribute<CacheAttribute>())).Where(x => x.Item2 != null).ToList();

        [TestMethod, Description("Every JSON file under 3849553033/ModProject/ModConf parses")]
        public void AllModConfJson_AreValid()
        {
            var files = Directory.GetFiles(ModConf, "*.json", SearchOption.AllDirectories);
            var errors = new List<string>();
            foreach (var f in files)
            {
                try { JToken.Parse(File.ReadAllText(f)); }
                catch (Exception ex) { errors.Add($"{f.Substring(ModConf.Length + 1)}: {ex.Message}"); }
            }
            Check.None(errors, "invalid JSON files", files.Length);
        }

        [TestMethod, Description("mod_configs.json sections/keys = ModStts properties (no typo, nothing missing)")]
        public void ModConfigs_SectionsMatchModStts()
        {
            var json = JObject.Parse(File.ReadAllText(Path.Combine(ModConf, "mod_configs.json")));
            var props = typeof(ModStts).GetProperties().ToDictionary(p => p.Name, p => p);
            var unknown = json.Properties().Select(p => p.Name).Where(n => !n.StartsWith("__") && !props.ContainsKey(n)).ToList();   // "__xxx" = editor metadata
            var missing = props.Keys.Where(n => json[n] == null).ToList();
            Check.Info($"{json.Properties().Count()} sections in mod_configs.json, {props.Count} properties in ModStts");
            Check.None(unknown, "sections not in ModStts");
            Check.None(missing, "ModStts sections missing in mod_configs.json");
            var errors = new List<string>();
            foreach (var section in json.Properties().Where(p => p.Value is JObject && props.ContainsKey(p.Name)))
            {
                var names = props[section.Name].PropertyType.GetProperties().Select(p => p.Name).ToList();
                errors.AddRange(((JObject)section.Value).Properties().Where(p => !p.Name.StartsWith("__") && !names.Contains(p.Name)).Select(p => $"{section.Name}.{p.Name}"));
            }
            Check.None(errors, "keys ignored by ModStts (typo?)");
        }

        [TestMethod, Description("Every [Cache] id of the Myriad Races events is unique and prefixed MR_ (the cache ids are shared by all mods: Dao of Creation and Taoist have their own AutoTestEvent, UITitleScreenEvent...)")]
        public void CacheIds_AreUniqueAndPrefixed()
        {
            var types = CacheTypes();
            var dups = types.GroupBy(x => x.Attr.CacheId).Where(g => g.Count() > 1).Select(g => $"{g.Key}: {string.Join(", ", g.Select(x => x.Type.Name))}").ToList();
            Check.None(dups, "duplicated cache ids", types.Count);
            var notPrefixed = types.Where(x => !typeof(ModChild).IsAssignableFrom(x.Type) && !x.Attr.CacheId.StartsWith("MR_")).Select(x => $"{x.Type.Name}: {x.Attr.CacheId}").ToList();
            Check.None(notPrefixed, "event cache ids without the MR_ prefix");
        }

        [TestMethod, Description("_EventOrderIndex.json: every id is an event, every event has an order, orders > 0")]
        public void EventOrderIndex_MatchesEvents()
        {
            var order = JsonConvert.DeserializeObject<Dictionary<string, int>>(File.ReadAllText(Path.Combine(ModConf, "_EventOrderIndex.json")));
            var ids = CacheTypes().Where(x => !typeof(ModChild).IsAssignableFrom(x.Type)).Select(x => x.Attr.CacheId).ToList();
            var knownNotOrdered = KnownIssues.EventsWithoutOrder;
            Check.Info($"{order.Count} ids in _EventOrderIndex.json, {ids.Count} events");
            Check.None(order.Keys.Where(k => !ids.Contains(k)).ToList(), "ids in _EventOrderIndex.json without event");
            Check.None(ids.Where(i => !order.ContainsKey(i) && !knownNotOrdered.Contains(i)).ToList(), "events without order (get 9000+)");
            Check.True(order.Values.All(v => v > 0), "order index > 0", $"min {order.Values.Min()}, max {order.Values.Max()}");
        }

        [TestMethod, Description("Every GameTool.LS(\"key\") / LocalTextHelper.LSF(\"key\") literal in the code exists in *localText.json (mod, ModLib or game)")]
        public void LocalTextKeys_UsedInCode_Exist()
        {
            var keys = new HashSet<string>();
            var libConf = ModLibProject("ModProject", "ModConf");
            var gameTexts = ModLibProject("SampleConfs", "LocalText.json");
            Check.True(Directory.Exists(libConf) && File.Exists(gameTexts), "ModLib submodule (3385996759): its texts and the game's texts are checked too", libConf);
            foreach (var f in Directory.GetFiles(ModConf, "*localText.json", SearchOption.TopDirectoryOnly)
                         .Concat(Directory.Exists(libConf) ? Directory.GetFiles(libConf, "*localText.json", SearchOption.TopDirectoryOnly) : new string[0]))
                foreach (var t in JArray.Parse(File.ReadAllText(f)))
                    keys.Add((string)t["key"]);
            if (File.Exists(gameTexts))
                foreach (var t in JArray.Parse(File.ReadAllText(gameTexts)))
                    keys.Add((string)t["key"]);
            var used = Directory.GetFiles(ModCode, "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
                .SelectMany(f => File.ReadAllLines(f).Where(l => !l.TrimStart().StartsWith("//"))
                    .SelectMany(l => Regex.Matches(l, @"(?:GameTool\.LS|LocalTextHelper\.LSF)\(""([^""{}]+)""").Cast<Match>().Select(m => (File: Path.GetFileName(f), Key: m.Groups[1].Value))))
                .ToList();
            Check.Info($"{keys.Count} LocalText keys, {used.Select(x => x.Key).Distinct().Count()} distinct keys used in code");
            var missing = used.Where(x => !keys.Contains(x.Key)).Select(x => $"{x.File}: {x.Key}").Distinct()
                .Where(x => !KnownIssues.MissingLocalTextKeys.Contains(x)).ToList();
            Check.None(missing, "keys missing in *localText.json");
        }

        [TestMethod, Description("LocalText ids and keys are unique, in the range of Myriad Races, keys prefixed mr_; every locale file has the ids/keys of the main files")]
        public void LocalTextIds_AreUnique()
        {
            var all = Directory.GetFiles(ModConf, "*localText.json", SearchOption.TopDirectoryOnly)
                .SelectMany(f => JArray.Parse(File.ReadAllText(f)).Select(t => (File: Path.GetFileName(f), Id: (string)t["id"], Key: (string)t["key"])))
                .ToList();
            var dupIds = all.GroupBy(x => x.Id).Where(g => g.Count() > 1).Select(g => $"id {g.Key}: {string.Join(", ", g.Select(x => $"{x.File}/{x.Key}"))}").ToList();
            var dupKeys = all.GroupBy(x => x.Key).Where(g => g.Count() > 1).Select(g => $"key {g.Key}: {string.Join(", ", g.Select(x => x.File))}").ToList();
            Check.None(dupIds.Concat(dupKeys).ToList(), "duplicated LocalText ids/keys", all.Count);
            var outside = all.Where(x => !long.TryParse(x.Id, out var id) || id > LOCALTEXT_FIRST_ID || id < LOCALTEXT_LAST_ID || !x.Key.StartsWith("mr_"))
                .Select(x => $"{x.File}: {x.Id} {x.Key}").ToList();
            Check.None(outside, $"ids outside {LOCALTEXT_FIRST_ID}..{LOCALTEXT_LAST_ID} or keys without mr_");
            var main = new HashSet<string>(all.Select(x => $"{x.Id}|{x.Key}"));
            var unknown = Directory.GetDirectories(ModConf)
                .SelectMany(d => Directory.GetFiles(d, "*localText.json").SelectMany(f => JArray.Parse(File.ReadAllText(f))
                    .Select(t => $"{(string)t["id"]}|{(string)t["key"]}").Where(k => !main.Contains(k)).Select(k => $"{Path.GetFileName(d)}/{Path.GetFileName(f)}: {k}")))
                .ToList();
            Check.None(unknown, "locale texts whose id/key is not in the main files");
        }

        [TestMethod, Description("tests/scenarios.json auto/watch ids = scenario classes (AutoTest/Scenarios); kinds and triggers match")]
        public void Scenarios_JsonMatchesScenarioClasses()
        {
            var defs = JObject.Parse(File.ReadAllText(TestSetup.Repo("3849553033", "tests", "scenarios.json")))["scenarios"]
                .Select(x => (Id: (string)x["id"], Kind: (string)x["kind"])).ToList();
            Check.Eq(defs.Count, defs.Select(x => x.Id).Distinct().Count(), "scenario ids are unique (distinct count = count)");
            // Create() of every definition must not touch game (Il2Cpp) types: it runs before the steps
            var failed = new List<string>();
            foreach (var t in typeof(AutoTestScenarios).Assembly.GetLoadableTypes().Where(t => t.IsClass && !t.IsAbstract && typeof(IScenarioDefinition).IsAssignableFrom(t)))
            {
                try { ((IScenarioDefinition)Activator.CreateInstance(t)).Create(); }
                catch (Exception ex) { failed.Add($"{t.Name}.Create(): {ex.GetType().Name}: {ex.Message}"); }
            }
            Check.None(failed, "scenario definitions whose Create() fails outside the game");
            var scenarios = AutoTestScenarios.Create();   // also checks class Id == scenario Id and no duplicates
            var codeIds = scenarios.Select(x => x.Id).ToList();
            var jsonAuto = defs.Where(x => x.Kind != "manual").Select(x => x.Id).ToList();
            Check.Info($"scenarios.json: {defs.Count} ids ({jsonAuto.Count} auto/watch, {defs.Count - jsonAuto.Count} manual); classes: {codeIds.Count}; run order: {string.Join(" ", codeIds)}");
            Check.SetEq(jsonAuto, codeIds, "auto/watch ids in scenarios.json = scenario classes");
            foreach (var s in scenarios)
            {
                Assert.IsTrue(s.Steps.Count > 0, $"{s.Id} has steps");
                var kind = defs.First(x => x.Id == s.Id).Kind;
                Assert.AreEqual(kind == "watch", s.Kind == ScenarioKind.Watch, $"{s.Id} kind");
                Assert.AreEqual(kind == "tool", s.Kind == ScenarioKind.Tool, $"{s.Id} kind (tool)");
                Assert.AreEqual(kind == "watch", s.Trigger != null, $"{s.Id} trigger");
            }
        }

        [TestMethod, Description("DocBridge reads the API of Dao of Creation by the name of its type: the type and its members exist in the submodule source")]
        public void DocBridge_MatchesDocApiSource()
        {
            var src = TestSetup.Repo("GuiGuBaHuang-DaoOfCreation", "3844723387", "ModProject", "ModCode", "ModMain", "Helper", "DocApi.cs");
            Check.True(File.Exists(src), "DocApi.cs in the GuiGuBaHuang-DaoOfCreation submodule", src);
            var text = File.ReadAllText(src);
            Check.True(text.Contains("namespace MOD_rLvJjS.Helper") && text.Contains("public static class DocApi"), "type " + MOD_tzPClH.Helper.DocBridge.API_TYPE);
            var members = new[] { "VERSION", "IsReady", "ArtsOf", "GetEssence", "GiveCopy", "BookName" };
            Check.None(members.Where(m => !Regex.IsMatch(text, $@"public (static|const) [^=;(]*\b{m}\b")).ToList(), "members used by DocBridge missing in DocApi");
            var ver = Regex.Match(text, @"public const int VERSION = (\d+);");
            Check.True(ver.Success && int.Parse(ver.Groups[1].Value) >= MOD_tzPClH.Const.ModConst.DOC_API_REQUIRED_VERSION, "DocApi.VERSION of the submodule >= DOC_API_REQUIRED_VERSION", ver.Value);
        }
    }
}
