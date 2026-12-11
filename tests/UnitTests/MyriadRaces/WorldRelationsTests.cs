using Microsoft.VisualStudio.TestTools.UnitTesting;
using MOD_tzPClH.Object;
using System.Collections.Generic;

namespace UnitTests.MyriadRaces
{
    /// <summary>
    /// The relations of the races across the players' worlds (WorldRelations, docs/MyriadRaces/07-Race-Relations.md): the
    /// answer of the website read, the pairs of too few worlds left out, a new save started at the website, an older one
    /// pulled a little every month.
    /// </summary>
    [TestClass]
    public class WorldRelationsTests
    {
        private const string ANSWER = @"{""countedAt"":1797000000000,""worlds"":5,""relations"":{
            ""devil|human"":{""value"":-20,""worlds"":5},""demon|human"":{""value"":10,""worlds"":2},""dragon|spirit"":{""value"":150,""worlds"":4}}}";

        [TestMethod, Description("Web relations: the answer read; a pair of fewer worlds than WebMinWorlds is not followed")]
        public void Parse_AndTargets()
        {
            var r = WorldRelations.Parse(ANSWER);
            Check.True(r != null, "the answer is read");
            Check.Eq(5, r.Worlds, "camelCase keys read");
            var t = r.Targets(3);
            Check.Eq(2, t.Count, "demon|human has 2 worlds: left out");
            Check.Eq(-20f, t["devil|human"], "the median kept");
            Check.Eq(100f, t["dragon|spirit"], "held at 100");
            Check.Eq(3, r.Targets(1).Count, "one world is enough when the setting says so");
            Check.True(WorldRelations.Parse("{}") == null, "no relations: refused");
            Check.True(WorldRelations.Parse("oops") == null, "not JSON: refused");
        }

        [TestMethod, Description("Web relations: a new save starts exactly at the website")]
        public void Start_NewSave()
        {
            var own = new Dictionary<string, float> { ["devil|human"] = -60f, ["dragon|spirit"] = 10f };
            var targets = new Dictionary<string, float> { ["devil|human"] = -20f, ["dragon|spirit"] = 100f };
            var shifts = WorldRelations.StartShifts(targets, k => own[k]);
            Check.Eq(40f, shifts["devil|human"], 1e-4, "-60 + 40 = -20");
            Check.Eq(90f, shifts["dragon|spirit"], 1e-4, "10 + 90 = 100");
        }

        [TestMethod, Description("Web relations: an older save moves at most one step a month towards the website, then stays")]
        public void Pull_EveryMonth()
        {
            var own = new Dictionary<string, float> { ["devil|human"] = -60f, ["dragon|spirit"] = 10.5f };
            var targets = new Dictionary<string, float> { ["devil|human"] = -20f, ["dragon|spirit"] = 10f };
            var shifts = new Dictionary<string, float>();
            float Effective(string k) => own[k] + (shifts.TryGetValue(k, out var s) ? s : 0f);
            Check.Eq(2, WorldRelations.Pull(targets, Effective, shifts, 1f), "both pairs move");
            Check.Eq(-59f, Effective("devil|human"), 1e-4, "one point towards -20");
            Check.Eq(10f, Effective("dragon|spirit"), 1e-4, "half a point away: reached, not passed");
            for (var m = 0; m < 100; m++) WorldRelations.Pull(targets, Effective, shifts, 1f);
            Check.Eq(-20f, Effective("devil|human"), 1e-4, "after enough months the world is at the website");
            Check.Eq(0, WorldRelations.Pull(targets, Effective, shifts, 1f), "then nothing moves");
            Check.Eq(0, WorldRelations.Pull(targets, Effective, shifts, 0f), "a step of 0: the pull is off");
        }
    }
}
