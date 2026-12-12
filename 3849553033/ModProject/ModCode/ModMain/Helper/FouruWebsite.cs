using ModLib.Helper;

namespace MOD_tzPClH.Helper
{
    /// <summary>
    /// The Fouru website (repository FPage), declared by Myriad Races for ModLib's website accounts (WebAccount, ModLib
    /// 2.4.8): its address, its sign-in client "tol/modlib" (shared by the mods of Fouru: a mod declaring the id "fouru"
    /// gets this same account, one link for all) and its headers. The account is linked when the player first uses a
    /// feature that needs it ("Sync now" of the character's Website window: WebAccount.RequireLink, no window of the game);
    /// the keys of ModLib 2.4.6 - 2.4.7 are taken over (TakesOldKeys). No game type here: the unit tests read it.
    /// </summary>
    public static class FouruWebsite
    {
        /// <summary>Its id (the key of its keys in ModLib's global cache, the id of its page in the Websites window).</summary>
        public const string ID = "fouru";

        /// <summary>The address of its /api/integrate; empty until the website has its domain (then no call, no link).</summary>
        public const string API_BASE = "";

        /// <summary>Environment variable: another address of /api/integrate (development: http://127.0.0.1:8787/api/integrate).</summary>
        public const string API_BASE_ENV = "FOURU_API_BASE";

        /// <summary>The sign-in client of the game on the website (FPage packages/core/src/spaces.ts).</summary>
        public const string CLIENT_ID = "tol/modlib";

        /// <summary>The account (declared once; another mod declaring "fouru" shares it).</summary>
        public static readonly WebAccount Account = WebAccount.Register(new WebAccount
        {
            Id = ID,
            Name = () => GameTool.LS("mr_fouru_name"),
            Intro = () => GameTool.LS("mr_fouru_intro"),
            ApiBase = API_BASE,
            ApiBaseEnv = API_BASE_ENV,
            ClientId = CLIENT_ID,
            ClientHeaderName = "X-Fouru-Client",
            ModHeaderName = "X-Fouru-Mod",
            TakesOldKeys = true,
            Order = int.MinValue,
        });
    }
}
