using ModLib.AutoTest;
using ModLib.Helper;
using ModLib.Object;
using System;
using System.Linq;
using static ModLib.AutoTest.AutoTestHelper;

namespace MOD_tzPClH.AutoTest.Scenarios.Tool
{
    /// <summary>
    /// TR-02 (tool, title screen, GuiGuBaHuang-ModLib/scripts/game/run-promo.ps1): the options of Myriad Races in the
    /// S&amp;M Configs window of Taoist (its pages of the other mods' options, ModLib ModOptionsHelper: ModConf/mr_options.json).
    /// The window is opened by its button on the title screen, as a player does, then turned page by page to the one of
    /// Myriad Races, pictured and closed without a change. Not a test: no Taoist, no button or no page only skips the picture.
    /// </summary>
    public class TR02_PromoTitle : IScenarioDefinition
    {
        /// <summary>Scenario id (see 3849553033/tests/scenarios.json).</summary>
        public string Id => "TR-02";

        /// <summary>The text of Taoist's button on the title screen (SMGlobalConfigsEvent.TITLE).</summary>
        private const string SM_BUTTON = "S&M Configs";

        private const int RENDER_MS = 2500;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetCursorPos(int x, int y);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);

        /// <summary>The mouse out of the game window: no hover tooltip in the picture.</summary>
        private static void MoveCursorAway()
        {
            try { SetCursorPos(GetSystemMetrics(0) - 1, GetSystemMetrics(1) - 1); }
            catch (Exception ex) { DebugHelper.WriteLine($"TR-02: cursor not moved: {ex.Message}"); }
        }

        private static UICustomBase Window => UIHelper.GetUICustomBase(UIType.TextInfoLong).LastOrDefault();

        /// <summary>The page shown is the one of Myriad Races: the label of its first option on the screen (its title is
        /// also in the rail of the pages, on every page).</summary>
        private static bool OnOurPage()
        {
            var label = GameTool.LS("mr_opt_ask");
            return !string.IsNullOrEmpty(label) && label != "mr_opt_ask" && ScreenTexts().Any(x => x != null && x.Contains(label));
        }

        /// <summary>Builds the scenario and its steps.</summary>
        public Scenario Create()
        {
            return new Scenario { Id = "TR-02", Feature = "Promo", Title = "Promotion pictures: the options of Myriad Races in Taoist's S&M Configs", Scope = ScenarioScope.Title, Kind = ScenarioKind.Tool, Overlay = false, SnapSteps = false }
                .Step("open S&M Configs", c =>
                {
                    var btn = FindButtons(UIType.Login, SM_BUTTON).FirstOrDefault();
                    if (btn == null) { c.Info("no S&M Configs button (Taoist): no picture"); return; }
                    // a window of the title screen (a notice of a new version) holds TextInfoLong: closed first
                    if (g.ui.HasUI(UIType.TextInfoLong)) g.ui.CloseUI(UIType.TextInfoLong);
                    MoveCursorAway();
                    btn.Item.onClick.Invoke();
                    c.Bag["opened"] = true;
                    c.Bag["turns"] = 0;
                }, 2000)
                // one page a tick: the pages of the other mods come after the pages of Taoist
                .Wait("the page of Myriad Races", c =>
                {
                    if (!c.Bag.ContainsKey("opened")) return true;
                    var w = Window;
                    if (w == null) return false;
                    if (OnOurPage()) { c.Bag["found"] = DateTime.Now; return true; }
                    var turns = (int)c.Bag["turns"];
                    if (turns >= w.Pages.Count) { c.Info("no page of Myriad Races in S&M Configs: no picture"); return true; }
                    c.Bag["turns"] = turns + 1;
                    w.NextPage();
                    return false;
                }, 30000, 400, 800)
                .Step("drawn", c => MoveCursorAway(), RENDER_MS)
                .Step("picture", c => { if (c.Bag.ContainsKey("found")) c.Snap("promo-sm-options"); }, AutoTestRunner.SHOT_WAIT_MS + 400)
                // closed without saving: the cancel of the window (the values of the player are left alone)
                .Step("close", c => { if (g.ui.HasUI(UIType.TextInfoLong)) g.ui.CloseUI(UIType.TextInfoLong); }, 1000);
        }
    }
}
