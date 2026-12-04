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
    /// The options a player may change (ModConf/mr_options.json, shown by Taoist S&amp;M Configs through ModLib
    /// ModOptionsHelper): every key is a property of ModStts, its default (mod_configs.json) within its bounds, every text
    /// exists, the chances of the races match races_configs.json.
    /// </summary>
    [TestClass]
    public class OptionsTests
    {
        private static string ModConf => TestSetup.Repo("3849553033", "ModProject", "ModConf");

        private static JObject Schema() => JObject.Parse(File.ReadAllText(Path.Combine(ModConf, "mr_options.json")));

        private static JToken Settings() => JToken.Parse(File.ReadAllText(Path.Combine(ModConf, "mod_configs.json")));

        [TestMethod, Description("mr_options.json: keys of ModStts with a default in mod_configs.json within Min..Max, known types")]
        public void Options_KeysAndDefaults()
        {
            var settings = Settings();
            var errors = new List<string>();
            foreach (var o in Schema()["Options"])
            {
                var key = (string)o["Key"];
                var type = (string)o["Type"];
                if (!new[] { "float", "int", "bool", "select" }.Contains(type)) errors.Add($"{key}: type {type}");
                var prop = typeof(ModStts);
                foreach (var part in key.Split('.'))
                {
                    var p = prop?.GetProperty(part);
                    if (p == null) { errors.Add($"{key}: not a property of ModStts"); prop = null; break; }
                    prop = p.PropertyType;
                }
                var value = settings.SelectToken(key);
                if (value == null) { errors.Add($"{key}: no default in mod_configs.json"); continue; }
                if (type == "float" || type == "int")
                {
                    var v = (double)value;
                    if (v < (double)o["Min"] || v > (double)o["Max"]) errors.Add($"{key}: default {v} outside {o["Min"]}..{o["Max"]}");
                }
            }
            Check.None(errors, "options without a property, a default or within their bounds");
        }

        [TestMethod, Description("The texts of the options page exist (options_localText.json)")]
        public void Options_TextsExist()
        {
            var keys = new HashSet<string>(JArray.Parse(File.ReadAllText(Path.Combine(ModConf, "options_localText.json"))).Select(x => (string)x["key"]));
            var s = Schema();
            var used = new[] { (string)s["Title"], (string)s["Note"] }
                .Concat(s["Options"].SelectMany(o => new[] { (string)o["Label"], (string)o["Group"], (string)o["Desc"] })).Where(x => x != null).Distinct();
            Check.None(used.Where(k => !keys.Contains(k)).ToList(), "texts of the options missing");
        }

        [TestMethod, Description("The chances of the options (mod_configs.json Races.Chance*) are those of races_configs.json, one for every race")]
        public void Options_ChancesMatchTheRaces()
        {
            var conf = JsonConvert.DeserializeObject<RaceConfigs>(File.ReadAllText(Path.Combine(ModConf, RaceConfigs.FILE)));
            var opt = Settings()["Races"].ToObject<ModStts._Races>();
            foreach (var r in conf.Races)
            {
                Check.True(opt.ChanceOf(r.Id).HasValue, $"{r.Id}: an option of its chance");
                Check.Eq((double)r.NpcChance, (double)opt.ChanceOf(r.Id).Value, 1e-6, $"{r.Id}: the same chance in both files");
            }
        }
    }
}
