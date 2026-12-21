using Microsoft.VisualStudio.TestTools.UnitTesting;
using MOD_tzPClH.Object;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace UnitTests.MyriadRaces
{
    /// <summary>
    /// The catalogue of the policies (ModConf/policies_configs.json, imported from the website) and the offline vote of the
    /// NPCs (PolicyCouncil), the past counts of the website (PolicyHistory): docs/MyriadRaces/06-Policies.md.
    /// </summary>
    [TestClass]
    public class PolicyCouncilTests
    {
        private static string ModConf => TestSetup.Repo("3849553033", "ModProject", "ModConf");
        private static PolicyCatalogue Catalogue() => PolicyCatalogue.Parse(File.ReadAllText(Path.Combine(ModConf, PolicyCatalogue.FILE)));
        private static RaceConfigs Races() => JsonConvert.DeserializeObject<RaceConfigs>(File.ReadAllText(Path.Combine(ModConf, RaceConfigs.FILE)));
        private static RaceSociety Society() => JsonConvert.DeserializeObject<RaceSociety>(File.ReadAllText(Path.Combine(ModConf, RaceSociety.FILE)));

        [TestMethod, Description("Catalogue: every policy has its default among its options (no effect), every effect a key the mod applies, a known race")]
        public void Catalogue_EffectsAreKnown()
        {
            var cat = Catalogue();
            Check.True(cat != null && cat.Policies.Count > 0, "policies_configs.json read", cat?.Policies.Count);
            Check.True(cat.Council.YearsBetween > 0 && cat.Council.Proposals > 0 && cat.Council.MaxChanges > 0 && cat.Council.History > 0, "the numbers of the vote");
            var errors = new List<string>();
            foreach (var p in cat.Policies)
            {
                var d = p.Get(p.Default);
                if (d == null) errors.Add($"{p.Id}: default {p.Default} not an option");
                else if (d.Effects.Count > 0) errors.Add($"{p.Id}: the default has effects");
                if (p.Options.Count < 2) errors.Add($"{p.Id}: one option only");
                foreach (var o in p.Options)
                {
                    var one = new WorldPolicies { Policies = { new WorldPolicies.Policy { Id = p.Id, Option = o.Id, Effects = o.Effects } } };
                    var n = one.ApplyTo(Races()) + one.ApplyTo(Society());
                    if (n != o.Effects.Count) errors.Add($"{p.Id}={o.Id}: {o.Effects.Count - n} effects the mod does not apply");
                }
            }
            Check.None(errors, "policies of the catalogue", cat.Policies.Count);
        }

        [TestMethod, Description("Catalogue: a name and a text of every policy and option in policies_localText.json (en, ch) and vi")]
        public void Catalogue_TextsExist()
        {
            var cat = Catalogue();
            var main = JArray.Parse(File.ReadAllText(Path.Combine(ModConf, "policies_localText.json"))).ToDictionary(x => (string)x["key"], x => x);
            var vi = new HashSet<string>(JArray.Parse(File.ReadAllText(Path.Combine(ModConf, "vi", "policies_localText.json"))).Select(x => (string)x["key"]));
            var keys = cat.Policies.SelectMany(p => new[] { PolicyCatalogue.NameKey(p.Id), PolicyCatalogue.DescKey(p.Id) }
                .Concat(p.Options.SelectMany(o => new[] { PolicyCatalogue.NameKey(p.Id, o.Id), PolicyCatalogue.DescKey(p.Id, o.Id) }))).ToList();
            Check.None(keys.Where(k => !main.TryGetValue(k, out var e) || string.IsNullOrEmpty((string)e["en"]) || string.IsNullOrEmpty((string)e["ch"])).ToList(), "texts missing (en, ch)", keys.Count);
            Check.None(keys.Where(k => !vi.Contains(k)).ToList(), "texts missing (vi)");
        }

        [TestMethod, Description("Offline: the world at its options (missing, unknown: the default), its version as the website's")]
        public void Catalogue_ToWorld()
        {
            var cat = Catalogue();
            var w = cat.ToWorld(new Dictionary<string, string> { ["births-dragon"] = "many", ["grudges"] = "no-such-option" });
            Check.Eq(cat.Policies.Count, w.Policies.Count, "every policy");
            Check.Eq("many", w.Policies.First(p => p.Id == "births-dragon").Option, "the option of the world");
            Check.Eq("normal", w.Policies.First(p => p.Id == "grudges").Option, "an unknown option: the default");
            Check.True(w.Version.Contains("births-dragon=many;"), "version id=option;...", w.Version);
            var races = Races();
            var dragon = races.Get("dragon").NpcChance;
            w.ApplyTo(races);
            Check.Eq(dragon * 2f, races.Get("dragon").NpcChance, 1e-4, "the dragons x2");
            Check.Eq(0, cat.ToWorld(null).ApplyTo(Races()), "no option chosen: no effect");
        }

        private static PolicyCatalogue Small(int proposals = 2, int maxChanges = 1) => new PolicyCatalogue
        {
            Council = new PolicyCatalogue._Council { Proposals = proposals, MaxChanges = maxChanges, YearsBetween = 10, History = 20 },
            Policies =
            {
                new PolicyCatalogue.Policy { Id = "a", Options = { new PolicyCatalogue.Option { Id = "normal" }, new PolicyCatalogue.Option { Id = "x" } } },
                new PolicyCatalogue.Policy { Id = "b", Options = { new PolicyCatalogue.Option { Id = "normal" }, new PolicyCatalogue.Option { Id = "y" }, new PolicyCatalogue.Option { Id = "z" } } },
                new PolicyCatalogue.Policy { Id = "one", Options = { new PolicyCatalogue.Option { Id = "normal" } } },
            },
        };

        [TestMethod, Description("Offline vote: one vote a voter, by race; at most MaxChanges changes; the winners active; a policy of one option never drawn")]
        public void Council_Hold()
        {
            var cat = Small();
            var active = new Dictionary<string, string>();
            var voters = Enumerable.Range(0, 300).Select(i => i % 3 == 0 ? "human" : "devil").ToList();
            for (var seed = 0; seed < 20; seed++)
            {
                var vote = PolicyCouncil.Hold(cat, active, voters, 100 + seed, new Random(seed));
                Check.Eq(2, vote.Ballots.Count, "two proposals");
                Check.True(vote.Ballots.All(b => b.Id != "one"), "a policy of one option is not drawn");
                Check.Eq(300, vote.Voters, "every voter");
                Check.Eq(300, vote.Ballots.Sum(b => b.Total), "one vote each");
                Check.True(vote.Ballots.Count(b => b.Changed) <= 1, "at most one change");
                Check.True(vote.Ballots.All(b => active[b.Id] == b.After), "the options after the vote are active");
                Check.True(vote.Ballots.SelectMany(b => b.Votes.Values).SelectMany(x => x.Keys).All(r => r == "human" || r == "devil"), "votes by race");
            }
            Check.Eq(0, PolicyCouncil.Hold(cat, active, new string[0], 1, new Random(1)).Ballots.Sum(b => b.Total), "no voter: no vote");
        }

        [TestMethod, Description("Offline vote: an elder of a race weighs Council.ElderWeight votes")]
        public void Council_Elders()
        {
            var cat = Small();
            Check.Eq(3, new PolicyCatalogue._Council().ElderWeight, "3 by default");
            var conf = JsonConvert.DeserializeObject<PolicyCatalogue>(File.ReadAllText(Path.Combine(TestSetup.Repo("3849553033", "ModProject", "ModConf"), "policies_configs.json")));
            Check.Eq(3, conf.Council.ElderWeight, "policies_configs.json: 3");
            var voters = Enumerable.Range(0, 100).Select(i => new PolicyCouncil.Voter { Race = "human", Weight = i < 5 ? 3 : 1 }).ToList();
            var vote = PolicyCouncil.Hold(cat, new Dictionary<string, string>(), voters, 1, new Random(7));
            Check.Eq(100, vote.Voters, "every voter");
            Check.Eq(5, vote.Elders, "five elders");
            Check.Eq(110, vote.Ballots.Sum(b => b.Total), "95 votes + 5 x 3");
        }

        [TestMethod, Description("Offline vote: the heaviest option wins, a tie keeps the active option, no vote keeps it")]
        public void Council_Winner()
        {
            var p = Small().Get("b");
            PolicyCouncil.Ballot B(int normal, int y, int z) => new PolicyCouncil.Ballot
            {
                Votes = new Dictionary<string, Dictionary<string, int>>
                {
                    ["normal"] = new Dictionary<string, int> { ["human"] = normal },
                    ["y"] = new Dictionary<string, int> { ["human"] = y },
                    ["z"] = new Dictionary<string, int> { ["devil"] = z },
                },
            };
            Check.Eq("z", PolicyCouncil.Winner(p, B(1, 2, 3), "normal"), "the most votes");
            Check.Eq("y", PolicyCouncil.Winner(p, B(1, 3, 3), "y"), "a tie with the active option: kept");
            Check.Eq("y", PolicyCouncil.Winner(p, B(1, 3, 3), "normal"), "a tie without it: the first of the policy");
            Check.Eq("z", PolicyCouncil.Winner(p, B(0, 0, 0), "z"), "no vote: the active option");
        }

        [TestMethod, Description("History: the answer of the website (an array, camelCase) and the copy kept by the mod read; broken ones refused")]
        public void History_Parse()
        {
            const string answer = @"[{""at"":1797000000000,""version"":""births=balanced;grudges=normal"",""changes"":[{""id"":""births"",""from"":""normal"",""to"":""balanced""}],
                ""totals"":[{""id"":""births"",""options"":[{""id"":""normal"",""weight"":1,""siteVotes"":0},{""id"":""balanced"",""weight"":3,""siteVotes"":1}]}]}]";
            var h = PolicyHistory.Parse(answer);
            Check.True(h != null && h.Counts.Count == 1, "one count");
            Check.Eq("balanced", h.Counts[0].Changes[0].To, "what changed");
            Check.Eq(3f, h.Counts[0].TotalOf("births").Options.First(o => o.Id == "balanced").Weight, 1e-6, "the weights");
            h.FetchedAt = 5;
            var kept = PolicyHistory.Parse(JsonConvert.SerializeObject(h));
            Check.True(kept != null && kept.Counts.Count == 1 && kept.FetchedAt == 5, "the copy of the mod read again");
            Check.True(PolicyHistory.Parse("[]")?.Counts.Count == 0, "no count yet");
            Check.True(PolicyHistory.Parse("{\"error\":\"x\"}") == null && PolicyHistory.Parse("nope") == null, "broken: refused");
        }
    }
}
