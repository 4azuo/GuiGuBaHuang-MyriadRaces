using Microsoft.VisualStudio.TestTools.UnitTesting;
using MOD_tzPClH.Object;
using Newtonsoft.Json;
using System.IO;
using K = MOD_tzPClH.Object.RaceConflicts.Kind;

namespace UnitTests.MyriadRaces
{
    /// <summary>
    /// The conflicts between the races (conflict_configs.json, RaceConflicts): feuds, wars and alliances from the relation
    /// of a pair, their minimum and maximum years, the truce, what they bring every month, the news.
    /// </summary>
    [TestClass]
    public class RaceConflictTests
    {
        private static RaceConflicts Conf() => JsonConvert.DeserializeObject<RaceConflicts>(
            File.ReadAllText(Path.Combine(TestSetup.Repo("3849553033", "ModProject", "ModConf"), RaceConflicts.FILE)));

        private static RaceConflicts.State S(K kind, int since, int until = 0) => new RaceConflicts.State { Kind = kind, Since = since, Until = until };

        [TestMethod, Description("Next: a feud at -50, a war at -80, an alliance at +50; nothing in between")]
        public void Next_Starts()
        {
            var c = Conf();
            Check.Eq(K.None, c.Next(null, -49f, 10, 0.5).Kind, "-49: nothing");
            Check.Eq(K.Feud, c.Next(null, -50f, 10, 0.5).Kind, "-50: a feud");
            Check.Eq(10, c.Next(null, -50f, 10, 0.5).Since, "since this year");
            Check.Eq(K.War, c.Next(null, -80f, 10, 0.5).Kind, "-80: a war at once");
            Check.Eq(K.War, c.Next(S(K.Feud, 5), -85f, 10, 0.5).Kind, "a feud turns into a war");
            Check.Eq(K.Alliance, c.Next(null, 50f, 10, 0.5).Kind, "+50: an alliance");
            Check.Eq(K.None, c.Next(S(K.None, 3), 0f, 10, 0.5).Kind, "0: nothing");
        }

        [TestMethod, Description("Next: a feud ends above -35 after its minimum years only; an alliance ends below +35")]
        public void Next_EndsWithHysteresis()
        {
            var c = Conf();
            Check.Eq(K.Feud, c.Next(S(K.Feud, 10), -40f, 11, 0.5).Kind, "-40: the feud goes on (it ends above -35 only)");
            Check.Eq(K.Feud, c.Next(S(K.Feud, 10), -20f, 11, 0.5).Kind, "-20 but only one year: the feud goes on (FeudMinYears 2)");
            Check.Eq(K.None, c.Next(S(K.Feud, 10), -20f, 12, 0.5).Kind, "-20 after two years: the feud ends");
            Check.Eq(K.Alliance, c.Next(S(K.Alliance, 10), 40f, 11, 0.5).Kind, "+40: the alliance stays (ends below +35)");
            Check.Eq(K.None, c.Next(S(K.Alliance, 10), 30f, 11, 0.5).Kind, "+30: the alliance ends");
        }

        [TestMethod, Description("Next: a war lasts WarMinYears..WarMaxYears by the roll, ends early when the relation rose, back to a feud when still hostile")]
        public void Next_WarYears()
        {
            var c = Conf();
            var shortWar = c.Next(null, -90f, 10, 0.0);
            var longWar = c.Next(null, -90f, 10, 0.99);
            Check.Eq(10 + c.WarMinYears, shortWar.Until, "roll 0: the shortest war");
            Check.Eq(10 + c.WarMaxYears, longWar.Until, "roll 0.99: the longest war");
            Check.Eq(K.War, c.Next(longWar, -90f, 11, 0.5).Kind, "before its end: still at war");
            Check.Eq(K.Feud, c.Next(longWar, -70f, 13, 0.5).Kind, "at its end, still at -70: back to a feud");
            Check.Eq(K.None, c.Next(longWar, -30f, 13, 0.5).Kind, "at its end, -30: peace");
            Check.Eq(K.None, c.Next(longWar, -40f, 11, 0.5).Kind, "the relation rose above WarEnd after the minimum: ended early");
            Check.Eq(K.War, c.Next(S(K.War, 10, 13), -40f, 10, 0.5).Kind, "risen the same year: not before WarMinYears");
        }

        [TestMethod, Description("The truce, the clashes, deaths, ambushes and prices of each kind; the news of a change")]
        public void Effects_AndNews()
        {
            var c = Conf();
            Check.True(RaceConflicts.IsTruce(K.War, K.Feud) && RaceConflicts.IsTruce(K.War, K.None), "a war that ends is a truce");
            Check.True(!RaceConflicts.IsTruce(K.Feud, K.War) && !RaceConflicts.IsTruce(K.War, K.War), "no truce otherwise");
            Check.True(c.ClashesOf(K.War) > c.ClashesOf(K.Feud) && c.ClashesOf(K.Feud) > 0 && c.ClashesOf(K.Alliance) == 0, "more clashes at war than in a feud, none in an alliance");
            Check.True(c.DeathOf(K.War) > c.DeathOf(K.Feud) && c.DeathOf(K.None) == 0d, "more deaths at war");
            Check.True(c.AmbushOf(K.War) > c.AmbushOf(K.Feud) && c.AmbushOf(K.Alliance) == 0d, "ambushes only in a feud or a war, more at war");
            Check.True(c.PriceOf(K.War) > 1d && c.PriceOf(K.Alliance) < 1d && c.PriceOf(K.Feud) == 1d, "dearer at war, cheaper in an alliance");
            Check.Eq("mr_conf_war_start", RaceConflicts.NewsKey(K.Feud, K.War), "war");
            Check.Eq("mr_conf_truce_feud", RaceConflicts.NewsKey(K.War, K.Feud), "truce, the feud goes on");
            Check.Eq("mr_conf_war_end", RaceConflicts.NewsKey(K.War, K.None), "truce");
            Check.Eq("mr_conf_feud_start", RaceConflicts.NewsKey(K.None, K.Feud), "feud");
            Check.Eq("mr_conf_alliance_end", RaceConflicts.NewsKey(K.Alliance, K.None), "alliance over");
            Check.Eq(null, RaceConflicts.NewsKey(K.Feud, K.Feud), "no change: no news");
        }

        [TestMethod, Description("Every news key and line of the conflicts has a text in conflict_localText.json")]
        public void Texts_Exist()
        {
            var json = File.ReadAllText(Path.Combine(TestSetup.Repo("3849553033", "ModProject", "ModConf"), "conflict_localText.json"));
            foreach (var k in new[] { "mr_conf_feud_start", "mr_conf_feud_end", "mr_conf_war_start", "mr_conf_war_end", "mr_conf_truce_feud",
                "mr_conf_alliance_start", "mr_conf_alliance_end", "mr_conf_clash", "mr_conf_clash_death", "mr_conf_ambush", "mr_conf_ambush_fight" })
                Check.True(json.Contains("\"" + k + "\""), k);
        }
    }
}
