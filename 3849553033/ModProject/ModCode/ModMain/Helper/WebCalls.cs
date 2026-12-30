using MOD_tzPClH.Mod;
using MOD_tzPClH.Object;
using ModLib.Helper;

namespace MOD_tzPClH.Helper
{
    /// <summary>
    /// The requests of Myriad Races to the website as the player: each one goes through here (or PolicyHelper.Get, without an
    /// account), so the Data page of the Connect window shows them all (WebTraffic). Blocking: on a thread.
    /// The key of the account is in a header of ModLib: never kept here.
    /// </summary>
    public static class WebCalls
    {
        public static WebAccount.Reply PostJson(string path, string json, string modClient = WebsiteEvent.WEBSITE_CLIENT) =>
            Kept("POST", path, json, FouruWebsite.Account.PostJson(path, json, modClient));

        public static WebAccount.Reply GetJson(string path) => Kept("GET", path, null, FouruWebsite.Account.GetJson(path, WebsiteEvent.WEBSITE_CLIENT));

        public static WebAccount.Reply DeleteJson(string path) => Kept("DELETE", path, null, FouruWebsite.Account.DeleteJson(path, WebsiteEvent.WEBSITE_CLIENT));

        public static WebAccount.Reply PutBytes(string path, byte[] body, string type)
        {
            var r = FouruWebsite.Account.CallBytes("PUT", path, body, type, WebsiteEvent.WEBSITE_CLIENT);
            WebTraffic.AddBytes("PUT", path, type, body?.Length ?? 0, r.Status, r.Body);
            return r;
        }

        private static WebAccount.Reply Kept(string method, string path, string json, WebAccount.Reply r)
        {
            WebTraffic.Add(method, path, json, r.Status, r.Body);
            return r;
        }
    }
}
