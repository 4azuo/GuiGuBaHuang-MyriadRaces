using ModLib.AutoTest;
using MOD_tzPClH.Const;
using MOD_tzPClH.Mod;
using ModLib.Helper;
using ModLib.Mod;
using System.Linq;
using static ModLib.AutoTest.AutoTestHelper;
using static ModLib.AutoTest.TownTestHelper;

namespace MOD_tzPClH.AutoTest.Scenarios.Title
{
    /// <summary>
    /// TT-01 (UITitleScreenEvent): the title screen shows the Myriad Races version button and ModLib is recent enough.
    /// </summary>
    public class TT01_TitleScreen : IScenarioDefinition
    {
        /// <summary>Scenario id (see 3849553033/tests/scenarios.json).</summary>
        public string Id => "TT-01";

        /// <summary>Builds the scenario and its steps.</summary>
        public Scenario Create()
        {
            return new Scenario { Id = "TT-01", Feature = "UITitleScreenEvent", Title = "Title screen shows the Myriad Races button and ModLib is compatible", Scope = ScenarioScope.Title, Overlay = false }
                .Step("login", c =>
                {
                    c.Info($"popups shown on the title screen (closed by the runner before the scenarios): {string.Join(", ", TitlePopups)}");
                    c.Assert(FindButtons(UIType.Login, UITitleScreenEvent.VersionText).Count == 1, $"button '{UITitleScreenEvent.VersionText}' exists");
                    c.Assert(VersionGreaterOrEqual(ModMaster.ModObj.Version, ModConst.MODLIB_REQUIRED_VERSION), $"ModLib {ModMaster.ModObj.Version} >= required {ModConst.MODLIB_REQUIRED_VERSION} (no warning popup)");
                    c.Assert(UITitleScreenEvent.DocReady, $"Dao of Creation loaded, DocApi {Helper.DocBridge.ApiVersion} >= required {ModConst.DOC_API_REQUIRED_VERSION} (no warning popup)");
                })
                .Step("title buttons", c =>
                {
                    // the popups closed: the row of the buttons of the mods at the bottom (ModLib TitleModHelper)
                    CloseAll(UIType.TextInfoLong, UIType.TextInfo, UIType.CheckPopup);
                    var b = UITitleScreenEvent.VersionButton;
                    var rt = b == null ? null : ((UnityEngine.Component)b.Component).GetComponent<UnityEngine.RectTransform>();
                    var cam = UnityEngine.Camera.main;
                    var screen = rt == null ? UnityEngine.Vector2.zero : UnityEngine.RectTransformUtility.WorldToScreenPoint(null, rt.position);
                    var canvas = rt?.GetComponentInParent<UnityEngine.Canvas>();
                    var cam2 = canvas == null || canvas.renderMode == UnityEngine.RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                    var at = rt == null ? UnityEngine.Vector2.zero : UnityEngine.RectTransformUtility.WorldToScreenPoint(cam2, rt.position);
                    c.Info($"version button: screen {at.x:0},{at.y:0} of {UnityEngine.Screen.width}x{UnityEngine.Screen.height}; row: {ModLib.Helper.TitleModHelper.Buttons.Count} button(s), {ModLib.Helper.TitleModHelper.LastLayout}");
                    c.Assert(rt != null && at.y > 0 && at.y < UnityEngine.Screen.height * 0.3f && UnityEngine.Mathf.Abs(at.x - UnityEngine.Screen.width / 2f) < UnityEngine.Screen.width * 0.25f, "the version button at the bottom, centered");
                }, 800)
                .Step("error reports window", c =>
                {
                    // the consent window of ModLib (error reports): Myriad Races listed (ModConf/crash_reports.json); the answer of
                    // the player is put back afterwards
                    var t = ModTitleEvent.Instance;
                    if (!c.Assert(t != null, "ModLib title event")) return;
                    // the ModLib loaded may be an older copy of another mod (the first one loaded wins): its window is the old one
                    if (Static("ConsentText") == null) { _consent = -1; c.Skip("the ModLib.dll loaded (the copy of another mod, loaded first) has no consent window yet"); return; }
                    _consent = (int)t.CrashReportConsent;
                    _consentKey = t.CrashReportConsentKey;
                    t.AskCrashReportConsent(null);
                    var text = Static("ConsentText")?.GetValue(null) as string ?? "";
                    c.Info(text.Replace("\n", " | "));
                    c.Assert(Static("ConsentWindow")?.GetValue(null) != null, "the window is open");
                    c.Assert(text.Contains("Myriad Races"), "Myriad Races is listed among the mods sending reports");
                    c.Assert(text.Contains("fpage.site"), "where the reports go is named (the host of the Endpoint)");
                }, 1500)
                .Step("error reports answer kept", c =>
                {
                    var t = ModTitleEvent.Instance;
                    if (t == null || _consent < 0) return;
                    // closed by its button, unless another window took its place (a notice of a mod opened directly)
                    var answer = typeof(ModTitleEvent).GetMethod("AnswerConsent");
                    var closed = answer != null && (bool)answer.Invoke(null, new object[] { false });
                    if (!closed) c.Info("the consent window was already closed (replaced by another window)");
                    t.CrashReportConsent = (ModLib.Enum.CrashReportConsentEnum)_consent;
                    t.CrashReportConsentKey = _consentKey;
                    ModLib.Helper.CacheHelper.SaveGlobalCache(t);
                    c.Info($"the player's answer put back: {t.CrashReportConsent} ({t.CrashReportConsentKey})");
                }, 800)
                .Step("support window", c =>
                {
                    // the "Support" window of ModLib on Myriad Races: its pages side by side (SUPPORT_URLS / SUPPORT_IMAGES, ModLib 2.4.8+)
                    CloseAll(UIType.TextInfoLong, UIType.TextInfo, UIType.CheckPopup);
                    _support = -1;
                    // by reflection only: a type of a newer ModLib named here would break every scenario under an older ModLib.dll
                    var pagesProp = typeof(SupportHelper.Info).GetProperty("Pages");
                    if (pagesProp == null) { c.Info("the ModLib.dll loaded (older than 2.4.8, or the copy of another mod loaded first) shows one support page only"); return; }
                    var mods = SupportHelper.Mods.ToList();
                    _support = mods.FindIndex(x => x.ModId == (ModMain.ModObj?.ModId ?? "tzPClH"));
                    if (!c.Assert(_support >= 0, "Myriad Races gives its support pages")) return;
                    var pages = ((System.Collections.IEnumerable)pagesProp.GetValue(mods[_support])).Cast<object>()
                        .Select(p => new { Url = p.GetType().GetProperty("Url").GetValue(p) as string, Image = p.GetType().GetProperty("Image").GetValue(p) as string })
                        .ToList();
                    c.Info(string.Join(" | ", pages.Select(p => $"{p.Url} ({p.Image})")));
                    c.Assert(pages.Count == 2 && pages[0].Url == "https://ko-fi.com/fouru" && pages[1].Url == "https://www.patreon.com/Fouru", "two pages: Ko-fi, Patreon");
                    c.Assert(pages.All(p => System.IO.File.Exists(SpriteHelper.GetImgFilePath(mods[_support].ModId, p.Image))), "the image of each page is in ModImg");
                    SupportHelper.OpenWindow(_support);
                }, 1500)
                .Step("support window closed", c =>
                {
                    if (_support < 0) return;
                    c.Assert(SupportHelper.Window != null, "the window was open on Myriad Races");
                    CloseAll(UIType.TextInfoLong);
                }, 800)
                .Step("description window", c =>
                {
                    // not opened by itself in a run (UITitleScreenEvent.NoIntro): opened here
                    c.Assert(!UITitleScreenEvent.IntroShown, "not opened by itself during the autotest (it would come up in a scenario)");
                    CloseAll(UIType.TextInfoLong, UIType.TextInfo);
                    c.Assert(UITitleScreenEvent.GetWorkshopDescription().Length > 0, "the description of the Workshop page is downloaded");
                    c.Assert(UITitleScreenEvent.ShowIntro(), "opened now (no other window of its type)");
                }, 1000);
        }

        /// <summary>A static property of ModTitleEvent (null: not in the ModLib loaded).</summary>
        private static System.Reflection.PropertyInfo Static(string name) => typeof(ModTitleEvent).GetProperty(name);

        // the player's answer to the error reports, put back after the window was shown
        private static int _consent;
        private static string _consentKey;

        // the index of Myriad Races in the support window (-1: not shown)
        private static int _support;
    }
}
