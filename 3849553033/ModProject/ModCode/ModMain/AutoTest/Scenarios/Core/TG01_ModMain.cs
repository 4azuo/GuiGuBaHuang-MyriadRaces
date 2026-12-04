using ModLib.AutoTest;
using MOD_tzPClH.Const;
using ModLib.Helper;
using System.Linq;
using static MOD_tzPClH.AutoTest.AutoTestHelper;

namespace MOD_tzPClH.AutoTest.Scenarios.Core
{
    /// <summary>
    /// TG-01 (ModMain): Myriad Races settings and events are loaded in the save.
    /// </summary>
    public class TG01_ModMain : IScenarioDefinition
    {
        /// <summary>Scenario id (see 3849553033/tests/scenarios.json).</summary>
        public string Id => "TG-01";

        /// <summary>Builds the scenario and its steps.</summary>
        public Scenario Create()
        {
            return new Scenario { Id = "TG-01", Feature = "ModMain", Title = "Myriad Races settings and events are loaded in the save" }
                .Step("load", c =>
                {
                    c.Assert(ModMain.ModObj?.ModSettings != null, "mod_configs.json loaded (ModSettings)");
                    var events = EventHelper.GetEvents().Where(x => x.ModId == ModMain.ModObj.ModId).Select(x => x.CacheId).ToList();
                    c.Info($"loaded Myriad Races events ({events.Count}): {string.Join(", ", events)}");
                    // in a save: the events of the save (WorkOn All / Local); the title screen events (WorkOn Global) are
                    // removed by ModLib when the save is entered (CacheHelper.RemoveUnuseGlobalCaches)
                    foreach (var id in new[] { ModMain.ModObj.ModId, ModConst.AUTOTEST_EVENT })
                        c.Assert(events.Contains(id), $"event {id} loaded");
                    c.Assert(!events.Contains(ModConst.UI_TITLE_SCREEN_EVENT), $"title screen event {ModConst.UI_TITLE_SCREEN_EVENT} unloaded in the save (WorkOn Global)");
                    c.Info($"player {Player?.GetName()}, year {GameHelper.GetGameYear()}/{GameHelper.GetGameMonth()}");
                });
        }
    }
}
