using Microsoft.VisualStudio.TestTools.UnitTesting;
using MOD_tzPClH.Object;
using Newtonsoft.Json;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace UnitTests.MyriadRaces
{
    /// <summary>The Data page of the Connect window (WebTraffic): what was sent and received, readable and complete.</summary>
    [TestClass]
    public class WebTrafficTests
    {
        [TestMethod, Description("A sync is shown unpacked: everything in the code, the save id and the bag too")]
        public void Code_Unpacked()
        {
            var code = new CharacterCode { SaveId = "abc123def456abc123def456", Name = "Lin", State = new CharacterState { Stones = 7 } };
            code.State.Bag.Add(new CharacterState.BagItem { Id = "1", Name = "<color=red>Pill</color>", Count = 3 });
            var shown = WebTraffic.Readable(JsonConvert.SerializeObject(new { code = code.Encode() }));
            foreach (var x in new[] { "\"SaveId\": \"abc123de...\"", "\"Stones\": 7", "<color=red>Pill</color>" }) Check.True(shown.Contains(x), x);
            Check.True(!shown.Contains("abc123def"), "the id of the save shortened: it must not be shared");
            Check.True(!WebTraffic.Readable("{\"saveId\":\"abc123def456\",\"a\":[{\"save_id\":\"abc123def456\"}]}").Contains("abc123def"), "everywhere");
            code.SaveId = WebTraffic.ShortId(code.SaveId);
            Check.True(shown.Split('\n').Any(l => l.Contains("\"Id\": \"1\"") && l.Contains("\"Count\": 3")), "an item on one line");
            Check.True(Newtonsoft.Json.Linq.JToken.DeepEquals(Newtonsoft.Json.Linq.JObject.Parse(shown)["code"], Newtonsoft.Json.Linq.JObject.Parse(JsonConvert.SerializeObject(code, new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore }))), "nothing left out: the same JSON");
            Check.True(!shown.Contains(CharacterCode.PREFIX), "not the packed code");
        }

        [TestMethod, Description("Long texts (icons) by their length, what is not JSON as it is, nothing: empty; lines wrapped without a loss")]
        public void Readable_AndLines()
        {
            Check.True(WebTraffic.Readable("{\"Data\":\"" + new string('A', 9000) + "\"}").Contains("(9000 characters)"), "an icon");
            Check.Eq("oops", WebTraffic.Readable("oops"), "not JSON");
            Check.Eq(string.Empty, WebTraffic.Readable(null), "nothing");
            Check.True(WebTraffic.Readable("{\"at\":\"2026-12-30T10:00:00Z\"}").Contains("2026-12-30T10:00:00Z"), "a date as it came");
            var lines = WebTraffic.Lines("ab\r\n" + new string('x', 250), 100);
            Check.True(lines.All(x => x.Length <= 100) && lines.Sum(x => x.Count(c => c == 'x')) == 250, "wrapped");
            var wide = WebTraffic.Lines(new string('\u9B3C', 120), 100);
            Check.True(wide.All(x => x.Count(c => c == '\u9B3C') <= 50) && wide.Sum(x => x.Count(c => c == '\u9B3C')) == 120, "Chinese: two for one, none lost");
        }

        [TestMethod, Description("The last requests, the newest first, at most MAX; the kind by the path; an image by its size")]
        public void Kept()
        {
            WebTraffic.Clear();
            for (var i = 0; i < WebTraffic.MAX + 5; i++) WebTraffic.Add("GET", "tol/v1/policies/active?n=" + i, null, 200, "{}");
            WebTraffic.AddBytes("PUT", "tol/v1/characters/7/portrait", "image/png", 2048, 0, null);
            var all = WebTraffic.All();
            Check.Eq(WebTraffic.MAX, all.Count, "bounded");
            Check.Eq(WebTraffic.PORTRAIT, all[0].Kind, "the newest first");
            Check.Eq("2.0 KB", WebTraffic.SizeText(all[0].SentBytes), "its size");
            Check.Eq(WebTraffic.POLICIES, all[1].Kind, "policies");
            Check.Eq(WebTraffic.CHARACTER, WebTraffic.KindOf("POST", "tol/v1/characters/sync"), "sync");
            Check.Eq(WebTraffic.LIST, WebTraffic.KindOf("GET", "tol/v1/me/characters"), "list");
            Check.Eq(WebTraffic.DELETE, WebTraffic.KindOf("DELETE", "tol/v1/characters/7"), "delete");
            Check.Eq(WebTraffic.VISITORS, WebTraffic.KindOf("GET", "tol/v1/visitors?ml=1"), "visitors");
            WebTraffic.Clear();
        }

        [TestMethod, Description("Every kind of request and every \"?\" has its texts")]
        public void Texts_Exist()
        {
            var texts = File.ReadAllText(TestSetup.Repo("3849553033", "ModProject", "ModConf", "data_localText.json"));
            var keys = WebTraffic.KINDS.Select(WebTraffic.TextOf).Concat(new[] { "mr_data_help", "mr_data_help_sync", "mr_data_help_vis" }.SelectMany(x => new[] { x, x + "_t" }));
            Check.None(keys.Where(k => !texts.Contains("\"" + k + "\"")).ToList(), "texts missing");
        }

        [TestMethod, Description("No request to the website goes around the Data page: the account of ModLib is called by WebCalls only, a web request made by PolicyHelper only")]
        public void EveryCall_IsKept()
        {
            var root = TestSetup.Repo("3849553033", "ModProject", "ModCode", "ModMain");
            var around = Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains("AutoTest") && !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) && Path.GetFileName(f) != "WebCalls.cs")
                .Where(f => Regex.IsMatch(File.ReadAllText(f), @"Account\.(Post|Get|Delete|Call)(Json|Bytes)\(") || (Path.GetFileName(f) != "PolicyHelper.cs" && Regex.IsMatch(File.ReadAllText(f), @"WebRequest\.Create|new (HttpClient|WebClient)\(")))
                .Select(Path.GetFileName).ToList();
            Check.None(around, "requests not on the Data page");
        }
    }
}
