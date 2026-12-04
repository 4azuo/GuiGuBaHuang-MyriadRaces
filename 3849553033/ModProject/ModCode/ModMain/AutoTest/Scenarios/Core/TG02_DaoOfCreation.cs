using ModLib.AutoTest;
using MOD_tzPClH.Const;
using MOD_tzPClH.Helper;
using ModLib.Helper;
using static MOD_tzPClH.AutoTest.AutoTestHelper;

namespace MOD_tzPClH.AutoTest.Scenarios.Core
{
    /// <summary>
    /// TG-02 (DocBridge): Dao of Creation is reached through its DocApi in the save.
    /// </summary>
    public class TG02_DaoOfCreation : IScenarioDefinition
    {
        /// <summary>Scenario id (see 3849553033/tests/scenarios.json).</summary>
        public string Id => "TG-02";

        /// <summary>Builds the scenario and its steps.</summary>
        public Scenario Create()
        {
            return new Scenario { Id = "TG-02", Feature = "DocBridge", Title = "Dao of Creation is reached through its DocApi" }
                .Step("api", c =>
                {
                    c.Assert(DocBridge.IsLoaded, $"type {DocBridge.API_TYPE} found");
                    c.Assert(DocBridge.ApiVersion >= ModConst.DOC_API_REQUIRED_VERSION, $"DocApi {DocBridge.ApiVersion} >= required {ModConst.DOC_API_REQUIRED_VERSION}");
                    c.Assert(DocBridge.IsReady, "DocApi.IsReady in the save");
                    var id = Player?.GetUnitId();
                    c.Info($"player {id}: Dao Essence {DocBridge.GetEssence(id)}, forged arts {DocBridge.ArtsOf(id).Length}");
                });
        }
    }
}
