using Microsoft.VisualStudio.TestTools.UnitTesting;
using MOD_tzPClH.Const;
using MOD_tzPClH.Mod;
using Newtonsoft.Json.Linq;
using System.IO;
using System.Text.RegularExpressions;

namespace UnitTests.MyriadRaces
{
    /// <summary>
    /// Versions: the ModLib check of the title screen and the version read by the release scripts.
    /// </summary>
    [TestClass]
    public class VersionTests
    {
        [TestMethod, Description("UITitleScreenEvent.CompareVersion: current >= required, numeric parts")]
        public void CompareVersion_NumericParts()
        {
            Check.True(UITitleScreenEvent.CompareVersion("2.2.36", "2.2.36"), "equal versions");
            Check.True(UITitleScreenEvent.CompareVersion("2.2.36", "2.2.40"), "newer patch");
            Check.True(UITitleScreenEvent.CompareVersion("2.2.36", "2.10.0"), "newer minor (10 > 2, not text order)");
            Check.False(UITitleScreenEvent.CompareVersion("2.2.36", "2.2.9"), "older patch (9 < 36)");
            Check.False(UITitleScreenEvent.CompareVersion("2.2.36", "1.9.99"), "older major");
        }

        [TestMethod, Description("The version of ModConst is found by the release scripts (3849553033/scripts/settings.json versionPattern)")]
        public void ReleaseVersion_MatchesModConst()
        {
            var settings = JObject.Parse(File.ReadAllText(TestSetup.Repo("3849553033", "scripts", "settings.json")));
            var file = TestSetup.Repo("3849553033", (string)settings["versionFile"]);
            var m = Regex.Match(File.ReadAllText(file), (string)settings["versionPattern"]);
            Check.True(m.Success, "versionPattern matches the version file", file);
            Check.Eq(ModConst.MYRIAD_RACES_VERSION, m.Groups[1].Value, "release version = ModConst.MYRIAD_RACES_VERSION");
        }

        [TestMethod, Description("ModProject.cache of the mod editor: soleID, Workshop id and version of the source code")]
        public void ModProjectCache_MatchesMod()
        {
            var cache = JObject.Parse(File.ReadAllText(TestSetup.Repo("3849553033", "ModProject", "ModProject.cache")));
            Check.Eq("tzPClH", (string)cache["soleID"], "soleID = namespace MOD_tzPClH");
            Check.Eq(3849553033L, (long)cache["publishedFileID"], 0, "Workshop id = project folder");
            Check.Eq($"v{ModConst.MYRIAD_RACES_VERSION}", (string)cache["ver"], "ver = ModConst.MYRIAD_RACES_VERSION (set by the build)");
        }

        [TestMethod, Description("ModData.cache (tables of the mod editor) exists: without it the editor says 'Mod project corrupted!'")]
        public void ModDataCache_MatchesMod()
        {
            var data = JObject.Parse(File.ReadAllText(TestSetup.Repo("3849553033", "ModProject", "ModData.cache")));
            Check.Eq("MOD_tzPClH", (string)data["modNamespace"], "modNamespace = namespace of the mod");
        }
    }
}
