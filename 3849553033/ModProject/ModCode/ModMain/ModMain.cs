using MOD_tzPClH.Const;
using MOD_tzPClH.Object;
using ModLib.Attributes;
using ModLib.Helper;
using ModLib.Mod;
using Newtonsoft.Json;

namespace MOD_tzPClH
{
    /// <summary>
    /// Myriad Races entry class (ModChild, CacheId tzPClH). Event order comes from _EventOrderIndex.json.
    /// </summary>
    [ModOrder("_EventOrderIndex.json")]
    [Cache("tzPClH", CacheType = CacheAttribute.CType.Global, OrderIndex = 0)]
    public class ModMain : ModChild
    {
        /// <summary>The support pages of the mod (ModLib SupportHelper; the arrays 2.4.8+, an older ModLib ignores them): the
        /// pages (Ko-fi, Patreon) side by side, their images (ModImg: QR code, banner) and the name of the mod in its window
        /// (the Support button of the title screen is off since ModLib 2.4.8; the window opens from code only).</summary>
        public static readonly string[] SUPPORT_URLS = { "https://ko-fi.com/fouru", "https://www.patreon.com/Fouru" };
        public static readonly string[] SUPPORT_IMAGES = { "fouru-kofi-qr.png", "fouru-patreon.png" };
        public const string SUPPORT_NAME = "Myriad Races";
        public const string SUPPORT_INFO = "mr_ui_support_info";

        /// <summary>The source of the public keys of the signature of the mod (ModLib ModSignatureHelper,
        /// docs/guide/10-Signing.md of ModLib): a JSON of FPage by the mod id.</summary>
        public const string SIGNATURE_KEY_URL = "https://fpage.site/keys/tzPClH.json";

        /// <summary>The mods whose signature Myriad Races checks (ModLib ModSignatureHelper): ModLib (flQrxq) by the public
        /// key of its author; other anchors separated by ';'. An unsigned ModLib shows "ModLib !" on the title screen.</summary>
        public const string SIGNATURE_TRUSTS = "flQrxq=key:prtuJXb-f6R53OvIMtdMV_aRWw6rsaWZGfLBlhDpJCTzhbAcUGwiUvabu9HcBJyFgCtluBaJ620Hs6-g18Qdemsabxu_SiHeqHvRbuyu7dluFJaP-nPqOpZ4T5TJyY3EPiOtITfYl4MBgclNbV6UpTrhITDrWY7Q8R5xuKgKouqAaPuVSb7UHh9A5gUT6U8WGOUpdYhIr_li7_ysHSAAsxVoEZMLU9dKlgXQOi3-zuUcVAWi7YEQs88SMuNSV4ZXjim9TUmkOMy8C1fuiXIf16D0eP0suRh-kOKakXbQl4gTseSlTnQg70MVJIE_2ADjhloPbaUravbS4GoGfdB3nQ";

        /// <summary>Settings of ModConf/mod_configs.json.</summary>
        public ModStts ModSettings { get; private set; }

        /// <summary>The loaded entry object (null before OnLoadClass).</summary>
        public static ModMain ModObj { get; private set; }

        /// <summary>Harmony patches of Myriad Races, made once.</summary>
        public static HarmonyLib.Harmony Harmony { get; private set; }

        /// <summary>World lists (units, towns, schools): the store of the mod when set, else the one of ModLib.</summary>
        public static ModLib.Object.ParameterStore Store => ModObj?.ParameterStore ?? ModLib.Mod.ModMaster.ModObj?.ParameterStore;

        /// <summary>
        /// mod_configs.json, then the options the player chose (ModConf/mr_options.json: Taoist S&amp;M Configs, or the values
        /// file of the global cache folder: ModOptionsHelper.ValuesFilePath). Again at every world load: the options may have
        /// been changed on the title screen.
        /// </summary>
        public void LoadSettings(string modId)
        {
            ModSettings = JsonConvert.DeserializeObject<ModStts>(ConfHelper.ReadConfData(modId, "mod_configs.json")) ?? new ModStts();
            try { DebugHelper.WriteLine($"MyriadRaces-Options: {ApplyOptions(modId)}"); }
            catch (System.Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Options: not applied ({ex.GetType().Name}: {ex.Message})"); }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private string ApplyOptions(string modId)
        {
            var values = ModOptionsHelper.Load(modId, ModSettings);
            return $"{values.Count} ({ModOptionsHelper.ValuesFilePath(modId)})";
        }

        /// <summary>The achievements of Myriad Races (phase 4: RaceAchievementEvent, ModLib AchievementHelper).</summary>
        public override System.Collections.Generic.IEnumerable<ModLib.Object.AchievementDef> DeclareAchievements() =>
            MOD_tzPClH.Mod.RaceAchievementEvent.Declare();

        public override void OnLoadGame()
        {
            base.OnLoadGame();
            LoadSettings(ModId);
        }

        public override void OnLoadClass(bool isNew, string modId, CacheAttribute attr)
        {
            base.OnLoadClass(isNew, modId, attr);
            ModObj = this;
            DebugHelper.WriteLine($"MyriadRaces-Version: {ModConst.MYRIAD_RACES_VERSION}");
            LoadSettings(modId);
            //version of the error reports of the mod
            CrashReportHelper.SetModVersion(modId, ModConst.MYRIAD_RACES_VERSION);
            //patches of the mod (ModLib patches only its own assembly)
            if (Harmony == null)
            {
                Harmony = new HarmonyLib.Harmony("MyriadRaces." + modId);
                Harmony.PatchAll(typeof(ModMain).Assembly);
                DebugHelper.WriteLine($"MyriadRaces-Patches: {string.Join(", ", Harmony.GetPatchedMethods())}");
            }
        }
    }
}
