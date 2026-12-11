using ModLib.AutoTest;
using ModLib.Helper;
using ModLib.Mod;
using MOD_tzPClH.Const;
using MOD_tzPClH.Helper;
using MOD_tzPClH.Mod;
using System;
using System.Linq;
using static ModLib.AutoTest.AutoTestHelper;
using static ModLib.AutoTest.TownTestHelper;

namespace MOD_tzPClH.AutoTest.Scenarios.Core
{
    /// <summary>
    /// TG-08 (Myriad Races alone): the game started with the required mods only (the runner's switch for the required mods:
    /// ModLib, Dao of Creation, Taoist and Myriad Races; Myriad Races has no optional mod). The two required mods are reached
    /// through their APIs (no fallback), every provider is given to Taoist, the events of Myriad Races are up, a window opens
    /// and a month runs to its end with nothing thrown. With any other mod loaded (a normal run) the scenario is skipped.
    /// </summary>
    public class TG08_Standalone : IScenarioDefinition
    {
        /// <summary>Scenario id (see 3849553033/tests/scenarios.json).</summary>
        public string Id => "TG-08";

        /// <summary>The mods of a standalone run: ModLib, Dao of Creation, Taoist, Myriad Races (assemblies MOD_&lt;id&gt;).</summary>
        public static readonly string[] REQUIRED = { "flQrxq", "rLvJjS", "nE7UL2", "tzPClH" };

        /// <summary>The providers / callbacks Myriad Races gives to Taoist (TaoistBridge.Registered).</summary>
        public static readonly string[] PROVIDERS = { "RegisterStatProvider", "RegisterBirthProvider", "RegisterChildCallback", "RegisterPriceProvider", "RegisterRaceRelationProvider" };

        /// <summary>The loaded mod assemblies (MOD_...) other than the required ones.</summary>
        public static string[] OtherMods() =>
            AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name)
                .Where(n => n.StartsWith("MOD_") && !REQUIRED.Any(id => n == "MOD_" + id)).Distinct().ToArray();

        /// <summary>Builds the scenario and its steps.</summary>
        public Scenario Create()
        {
            var standalone = false;
            var month0 = 0;
            var at = DateTime.MinValue;
            var clicked = false;
            return new Scenario { Id = "TG-08", Feature = "Core", Title = "Myriad Races with its required mods only", Overlay = false }
                .Step("only the required mods", c =>
                {
                    var others = OtherMods();
                    if (others.Length > 0)
                    {
                        c.Skip($"other mods loaded ({string.Join(", ", others)}): run with the runner's switch for the required mods only");
                        return;
                    }
                    standalone = true;
                    c.Assert(true, "no other mod loaded: " + string.Join(", ", REQUIRED.Select(x => "MOD_" + x)));
                    c.Assert(DocBridge.IsLoaded && DocBridge.ApiVersion >= ModConst.DOC_API_REQUIRED_VERSION && DocBridge.IsReady,
                        $"Dao of Creation: DocApi {DocBridge.ApiVersion} >= {ModConst.DOC_API_REQUIRED_VERSION}, ready");
                    c.Assert(TaoistBridge.ApiVersion >= ModConst.TAOIST_API_REQUIRED_VERSION,
                        $"Taoist: TaoistApi {TaoistBridge.ApiVersion} >= {ModConst.TAOIST_API_REQUIRED_VERSION}");
                    foreach (var p in PROVIDERS.Where(p => p != "RegisterRaceRelationProvider" || TaoistBridge.ApiVersion >= 4))
                        c.Assert(TaoistBridge.Registered.Contains(p), $"Taoist: {p} accepted");
                    // a new save of the autotests has no choice window (RaceEvent.NoChoiceWindow): the player may have no race yet
                    if (RaceEvent.GetRaceId(Player) == null)
                    {
                        RaceEvent.SetRace(Player, RaceEvent.Conf.Races[0].Id);
                        c.Info($"the player had no race (no choice window in the autotests): {RaceEvent.GetRaceId(Player)} given");
                    }
                    c.Assert(RaceEvent.GetRaceId(Player) != null, $"the player has a race ({RaceEvent.GetRaceId(Player)})");
                })
                .Step("events and the website window", c =>
                {
                    if (!standalone) return;
                    foreach (var id in new[] { ModConst.RACE_EVENT, ModConst.RACE_SOCIETY_EVENT, ModConst.WEBSITE_EVENT, ModConst.AUTOTEST_EVENT })
                        c.Assert(IsLoaded(id), $"event {id} loaded");
                    c.Assert(RaceEvent.Instance != null && RaceSocietyEvent.Instance != null && WebsiteEvent.Instance != null, "the events of Myriad Races cached");
                    WebsiteEvent.OpenWindow();
                }, 1500)
                .Step("the website window opened", c =>
                {
                    if (!standalone) return;
                    c.Assert(WebsiteEvent.Window != null, "the website window is open");
                    CloseAll();
                })
                .Step("a month passes", c =>
                {
                    if (!standalone) return;
                    DismissDramas();
                    CloseAll();
                    month0 = GameHelper.GetGameTotalMonth();
                    at = DateTime.Now;
                    var btn = g.ui.GetUI<UIMapMain>(UIType.MapMain)?.uiPlayerInfo?.btnNextMonth;
                    if (!c.Assert(btn != null && btn.gameObject.activeInHierarchy, "the next month button")) { standalone = false; return; }
                    btn.onClick.Invoke();
                })
                .Wait("the month done", c =>
                {
                    if (!standalone) return true;
                    DismissDramas();
                    if (g.world.run.isRunning || g.ui.HasUI(UIType.LoadingBar)) return false;
                    ClickButton(CONFIRM);
                    if (!clicked && GameHelper.GetGameTotalMonth() == month0 && (DateTime.Now - at).TotalSeconds > 8)
                    {
                        clicked = true;
                        CloseAll();
                        g.ui.GetUI<UIMapMain>(UIType.MapMain)?.uiPlayerInfo?.btnNextMonth?.onClick.Invoke();
                    }
                    return GameHelper.GetGameTotalMonth() > month0 && !ModMaster.MonthInProgress && !GameHelper.IsSaveInProgress;
                }, 180000, 1000)
                .Step("after the month", c =>
                {
                    if (!standalone) return;
                    c.Assert(GameHelper.GetGameTotalMonth() > month0, $"month {month0} -> {GameHelper.GetGameTotalMonth()}");
                    c.Assert(!Player.isDie, "the player alive");
                    c.Assert(RaceEvent.GetRaceId(Player) != null, "the player keeps the race");
                });
        }
    }
}
