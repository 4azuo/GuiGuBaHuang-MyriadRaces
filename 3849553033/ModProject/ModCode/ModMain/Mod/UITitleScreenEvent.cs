using EGameTypeData;
using MOD_tzPClH.Const;
using MOD_tzPClH.Helper;
using ModLib.Attributes;
using ModLib.Helper;
using ModLib.Mod;
using ModLib.Object;

namespace MOD_tzPClH.Mod
{
    /// <summary>
    /// Title screen (ModLib TitleScreenKit): the version button in the row of the mods (opens the cache folder of the mod),
    /// the warnings (ModLib too old, Dao of Creation or Taoist missing or older than the API this mod needs), the description of the
    /// Steam Workshop page once per game start.
    /// </summary>
    [Cache(ModConst.UI_TITLE_SCREEN_EVENT, CacheType = CacheAttribute.CType.Global, WorkOn = CacheAttribute.WType.Global)]
    public class UITitleScreenEvent : ModEvent
    {
        /// <summary>The Steam Workshop page of the mod: its description is shown on the title screen.</summary>
        public const string WORKSHOP_URL = "https://steamcommunity.com/sharedfiles/filedetails/?id=3849553033";

        /// <summary>Label of the version button.</summary>
        public static string VersionText => $"Myriad Races {ModConst.MYRIAD_RACES_VERSION}";

        private static TitleScreenKit _kit;

        /// <summary>The title screen kit of the mod (ModLib 2.3.17).</summary>
        public static TitleScreenKit Kit => _kit ?? (_kit = new TitleScreenKit(ModMain.ModObj?.ModId ?? "tzPClH", () => VersionText, ModConst.MODLIB_REQUIRED_VERSION, WORKSHOP_URL)
        {
            WarningTitle = () => GameTool.LS("mr_ui_warning"),
            ModLibTooOld = (cur, req) => LocalTextHelper.LSF("mr_ui_modlib_too_old", ModConst.MYRIAD_RACES_VERSION, cur, req),
        });

        /// <summary>The version button of the title screen (tests).</summary>
        public static UIItemButton VersionButton => Kit.VersionButton;

        /// <summary>The description window was shown in this game start (once: when the game opens).</summary>
        public static bool IntroShown => Kit.IntroShown;

        /// <summary>No description window by itself (an autotest run: AutoTestEvent.OnRequestLoaded).</summary>
        public static bool NoIntro { get => Kit.NoIntro; set => Kit.NoIntro = value; }

        /// <summary>The description of the Workshop page as rich text; empty when not reached.</summary>
        public static string GetWorkshopDescription() => Kit.WorkshopDescription();

        /// <summary>The Workshop description in a window (after the window of its type open now). True when shown now.</summary>
        public static bool ShowIntro() => Kit.ShowIntro();

        /// <summary>Dao of Creation is loaded with a DocApi of at least DOC_API_REQUIRED_VERSION.</summary>
        public static bool DocReady => DocBridge.ApiVersion >= ModConst.DOC_API_REQUIRED_VERSION;

        /// <summary>Taoist is loaded with a TaoistApi of at least TAOIST_API_REQUIRED_VERSION.</summary>
        public static bool TaoistReady => TaoistBridge.ApiVersion >= ModConst.TAOIST_API_REQUIRED_VERSION;

        /// <summary>Login UI: the version button, the warnings, the description.</summary>
        public override void OnOpenUIEnd(OpenUIEnd e)
        {
            base.OnOpenUIEnd(e);
            if (e.uiType.uiName == UIType.Login.uiName)
            {
                // the policies of the world voted on the website (online mode): downloaded once a day, used by the next world
                // load (in a game: PolicyEvent, every game month)
                PolicyHelper.RefreshIfOld(ModMain.ModObj?.ModId ?? "tzPClH");
                // the relations of the races across the players' worlds: the same, pulled into the world every game month
                RelationHelper.RefreshIfOld(ModMain.ModObj?.ModId ?? "tzPClH");
                Kit.OnLogin(
                    (() => !DocReady, () => LocalTextHelper.LSF("mr_ui_doc_missing", ModConst.MYRIAD_RACES_VERSION, DocBridge.ApiVersion, ModConst.DOC_API_REQUIRED_VERSION, ModConst.DOC_REQUIRED_VERSION)),
                    (() => !TaoistReady, () => LocalTextHelper.LSF("mr_ui_taoist_missing", ModConst.MYRIAD_RACES_VERSION, TaoistBridge.ApiVersion, ModConst.TAOIST_API_REQUIRED_VERSION, ModConst.TAOIST_REQUIRED_VERSION)));
            }
        }

        /// <summary>The label of the button is set again when the title screen shows (after the character creation).</summary>
        [ErrorIgnore]
        public override void OnTimeUpdate1000ms()
        {
            base.OnTimeUpdate1000ms();
            Kit.Tick();
            // the yearly sync just turned on by the player: the account linked in the browser (WebsiteEvent)
            WebsiteEvent.WatchOptions();
        }

        /// <summary>True when curVersion &gt;= reqVersion (numeric parts).</summary>
        public static bool CompareVersion(string reqVersion, string curVersion) => TitleScreenKit.CompareVersion(reqVersion, curVersion);
    }
}
