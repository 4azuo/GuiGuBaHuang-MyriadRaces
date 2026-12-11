using Microsoft.VisualStudio.TestTools.UnitTesting;
using MOD_tzPClH.Object;
using Newtonsoft.Json;
using System.IO;

namespace UnitTests.MyriadRaces
{
    /// <summary>
    /// The policies voted on the website (WorldPolicies, docs/MyriadRaces/06-Policies.md): the answer of the website read,
    /// its effects applied to the races, their relations and the society, within the ranges of the configs.
    /// </summary>
    [TestClass]
    public class PolicyTests
    {
        private static string ModConf => TestSetup.Repo("3849553033", "ModProject", "ModConf");
        private static RaceConfigs Races() => JsonConvert.DeserializeObject<RaceConfigs>(File.ReadAllText(Path.Combine(ModConf, RaceConfigs.FILE)));
        private static RaceSociety Society() => JsonConvert.DeserializeObject<RaceSociety>(File.ReadAllText(Path.Combine(ModConf, RaceSociety.FILE)));

        /// <summary>An answer of GET tol/v1/policies/active as the website writes it (camelCase).</summary>
        private const string ANSWER = @"{""version"":""births=beast-age;grudges=blood-feuds;sects=apart;challenges=frequent"",""since"":1797000000000,""policies"":[
            {""id"":""births"",""option"":""beast-age"",""effects"":[{""key"":""race.human.NpcChance"",""op"":""mul"",""value"":0.6},{""key"":""race.dragon.NpcChance"",""op"":""mul"",""value"":2.2},{""key"":""race.elf.NpcChance"",""op"":""mul"",""value"":9}]},
            {""id"":""grudges"",""option"":""blood-feuds"",""effects"":[{""key"":""relation.*"",""op"":""mul"",""value"":1.5},{""key"":""relation.demon|human"",""op"":""add"",""value"":-200}]},
            {""id"":""sects"",""option"":""apart"",""effects"":[{""key"":""society.ClosedShare"",""op"":""mul"",""value"":10},{""key"":""society.Thresholds"",""op"":""mul"",""value"":2}]},
            {""id"":""challenges"",""option"":""frequent"",""effects"":[{""key"":""society.ChallengeChance"",""op"":""mul"",""value"":2},{""key"":""society.RefuseReputation"",""op"":""mul"",""value"":1.5}]}]}";

        [TestMethod, Description("Policies: the answer of the website read; broken answers refused")]
        public void Parse_TheAnswerOfTheWebsite()
        {
            var p = WorldPolicies.Parse(ANSWER);
            Check.True(p != null, "the answer is read");
            Check.Eq(4, p.Policies.Count, "four policies");
            Check.Eq("beast-age", p.Policies[0].Option, "camelCase keys read");
            Check.True(WorldPolicies.Parse("not json") == null, "not JSON: refused");
            Check.True(WorldPolicies.Parse("{}") == null, "no policies: refused");
            Check.Eq(0, new WorldPolicies().ApplyTo(Races()), "no policy: nothing changed");
        }

        [TestMethod, Description("Policies: races and relations changed within -100..100, unknown keys left alone")]
        public void Apply_RacesAndRelations()
        {
            var conf = Races();
            var human = conf.Get("human").NpcChance;
            var dragon = conf.Get("dragon").NpcChance;
            var devilHuman = conf.Relations.Prior["devil|human"];
            var n = WorldPolicies.Parse(ANSWER).ApplyTo(conf);
            Check.Eq(4, n, "two race shares, all relations, one pair (the unknown race skipped)");
            Check.Eq(human * 0.6f, conf.Get("human").NpcChance, 1e-4, "humans x0.6");
            Check.Eq(dragon * 2.2f, conf.Get("dragon").NpcChance, 1e-4, "dragons x2.2");
            Check.Eq(devilHuman * 1.5f, conf.Relations.Prior["devil|human"], 1e-4, "every relation x1.5");
            Check.Eq(-100f, conf.Relations.Prior["demon|human"], 1e-4, "a pair moved past -100: held at -100");
        }

        [TestMethod, Description("Policies: the society scaled, chances held in 0..1, integers rounded, other fields left alone")]
        public void Apply_Society()
        {
            var conf = Society();
            var thresholds = string.Join(",", conf.Thresholds);
            var challenge = conf.ChallengeChance;
            var refuse = conf.RefuseReputation;
            var n = WorldPolicies.Parse(ANSWER).ApplyTo(conf);
            Check.Eq(3, n, "ClosedShare, ChallengeChance, RefuseReputation (Thresholds is not a policy field)");
            Check.Eq(1f, conf.ClosedShare, 1e-6, "a share x10: held at 1");
            Check.Eq(challenge * 2f, conf.ChallengeChance, 1e-6, "challenges x2");
            Check.Eq((int)System.Math.Round(refuse * 1.5), conf.RefuseReputation, "an integer rounded");
            Check.Eq(thresholds, string.Join(",", conf.Thresholds), "Thresholds untouched");
        }
    }
}
