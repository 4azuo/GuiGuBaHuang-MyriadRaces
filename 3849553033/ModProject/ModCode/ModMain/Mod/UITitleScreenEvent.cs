using EGameTypeData;
using MOD_tzPClH.Const;
using MOD_tzPClH.Helper;
using ModLib.Attributes;
using ModLib.Helper;
using ModLib.Mod;
using ModLib.Object;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace MOD_tzPClH.Mod
{
    /// <summary>
    /// Title screen: version button (opens the cache folder of the mod), ModLib version check.
    /// The button is in the row of the buttons of the mods at the bottom of the title screen (ModLib TitleModHelper).
    /// </summary>
    [Cache(ModConst.UI_TITLE_SCREEN_EVENT, CacheType = CacheAttribute.CType.Global, WorkOn = CacheAttribute.WType.Global)]
    public class UITitleScreenEvent : ModEvent
    {
        /// <summary>Label of the version button.</summary>
        public static string VersionText => $"Myriad Races {ModConst.MYRIAD_RACES_VERSION}";

        /// <summary>The version button of the title screen (tests).</summary>
        public static UIItemButton VersionButton { get; private set; }

        /// <summary>The Steam Workshop page of the mod: its description is shown on the title screen.</summary>
        public const string WORKSHOP_URL = "https://steamcommunity.com/sharedfiles/filedetails/?id=3849553033";

        /// <summary>The description window was shown in this game start (once: when the game opens).</summary>
        public static bool IntroShown { get; private set; }
        /// <summary>
        /// No description window by itself (an autotest run: AutoTestEvent.OnRequestLoaded). It waits in the queue of the
        /// UITextInfoLong (UICustom1.WhenFree): opened after a window the runner closes, it would come up in a scenario.
        /// </summary>
        public static bool NoIntro { get; set; }

        /// <summary>The description of the Workshop page as rich text (downloaded, as Taoist); empty when not reached.</summary>
        public static string GetWorkshopDescription() => HttpHelper.GetWorkshopDescription(WORKSHOP_URL);

        /// <summary>
        /// The Workshop description of the mod (the game's UITextInfoLong, as Taoist) when the game opens; no window when
        /// it is not reached (offline, no description on the page). True when shown now (it waits for the other windows of
        /// its type: UICustom1.WhenFree).
        /// </summary>
        public static bool ShowIntro()
        {
            var desc = GetWorkshopDescription();
            if (string.IsNullOrEmpty(desc))
            {
                DebugHelper.WriteLine("MyriadRaces-Intro: no Workshop description (offline or empty page): no window");
                return false;
            }
            return UICustom1.WhenFree(() =>
            {
                var ui = g.ui.OpenUISafe<UITextInfoLong>(UIType.TextInfoLong);
                ui.InitData(VersionText, desc);
            });
        }

        /// <summary>Dao of Creation is loaded with a DocApi of at least DOC_API_REQUIRED_VERSION.</summary>
        public static bool DocReady => DocBridge.ApiVersion >= ModConst.DOC_API_REQUIRED_VERSION;

        /// <summary>
        /// Login UI: adds the version button and warns when ModLib is too old or Dao of Creation is missing.
        /// </summary>
        public override void OnOpenUIEnd(OpenUIEnd e)
        {
            base.OnOpenUIEnd(e);
            if (e.uiType.uiName == UIType.Login.uiName)
            {
                // the row of the buttons of the mods at the bottom of the title screen (ModLib TitleModHelper: side by side, centered)
                VersionButton = TitleModHelper.AddModButton(VersionText, () => Process.Start("explorer.exe", CacheHelper.GetCacheFolderName(ModId)));

                if (!CompareVersion(ModConst.MODLIB_REQUIRED_VERSION, ModMaster.ModObj.Version))
                {
                    // a UITextInfo of the game: once no other one is open (UICustom2.WhenFree)
                    UICustom2.WhenFree(() =>
                    {
                        var uiWarning = g.ui.OpenUISafe<UITextInfo>(UIType.TextInfo);
                        uiWarning.InitData(GameTool.LS("mr_ui_warning"), LocalTextHelper.LSF("mr_ui_modlib_too_old", ModConst.MYRIAD_RACES_VERSION, ModMaster.ModObj.Version, ModConst.MODLIB_REQUIRED_VERSION));
                    });
                }
                else if (!DocReady)
                {
                    // Dao of Creation (a required mod) missing or older than its API this mod needs
                    UICustom2.WhenFree(() =>
                    {
                        var uiWarning = g.ui.OpenUISafe<UITextInfo>(UIType.TextInfo);
                        uiWarning.InitData(GameTool.LS("mr_ui_warning"), LocalTextHelper.LSF("mr_ui_doc_missing", ModConst.MYRIAD_RACES_VERSION, DocBridge.ApiVersion, ModConst.DOC_API_REQUIRED_VERSION));
                    });
                }
                else if (!IntroShown && !NoIntro)
                {
                    // the description of the mod, once when the game opens
                    IntroShown = true;
                    ShowIntro();
                }
            }
        }

        /// <summary>The label of the button is set again when the title screen shows (after the character creation).</summary>
        [ErrorIgnore]
        public override void OnTimeUpdate1000ms()
        {
            base.OnTimeUpdate1000ms();
            if (!g.ui.HasUI(UIType.Login)) return;
            if (VersionButton?.ButtonLabel != null && string.IsNullOrEmpty(VersionButton.ButtonLabel.text))
                VersionButton.Set(VersionText);
        }

        /// <summary>
        /// True when curVersion &gt;= reqVersion (numeric parts).
        /// </summary>
        public static bool CompareVersion(string reqVersion, string curVersion)
        {
            var reqIndexes = Regex.Split(reqVersion, @"\D");
            var curIndexes = Regex.Split(curVersion, @"\D");
            for (int i = 0; i < reqIndexes.Length && i < curIndexes.Length; i++)
            {
                var reqIndex = reqIndexes[i].Parse<int>();
                var curIndex = curIndexes[i].Parse<int>();
                if (curIndex < reqIndex)
                    return false;
                if (curIndex > reqIndex)
                    return true;
            }
            return true;
        }
    }
}
