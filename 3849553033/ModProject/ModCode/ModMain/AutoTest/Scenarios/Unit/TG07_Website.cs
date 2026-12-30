using MOD_tzPClH.Helper;
using ModLib.AutoTest;
using ModLib.Helper;
using static ModLib.AutoTest.AutoTestHelper;
using static ModLib.AutoTest.TownTestHelper;
using MOD_tzPClH.Mod;
using MOD_tzPClH.Object;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace MOD_tzPClH.AutoTest.Scenarios.Unit
{
    /// <summary>
    /// TG-07 (WebsiteEvent): the character of the save for the website - the save id and the journal (a hash chain), a
    /// breakthrough written, the code MR1 read back, copied, the website window of the character and the Fouru website
    /// window of ModLib (the address and the token, shared by the mods), a sync with a website of the test (a
    /// local server: first a journal gap - sent again by itself -, then accepted: the entries acknowledged, the nonce kept),
    /// the choice of the save (asked, kept, the monthly sync only with its account).
    /// </summary>
    public class TG07_Website : IScenarioDefinition
    {
        public string Id => "TG-07";

        /// <summary>A website of the test: answers every request with the next answer of its list (status, JSON).</summary>
        private class FakeSite : IDisposable
        {
            private readonly TcpListener _listener = new TcpListener(IPAddress.Loopback, 0);
            private readonly Queue<(int status, string body)> _answers;
            public readonly List<(string path, string auth, string body, string mod)> Requests = new List<(string, string, string, string)>();
            /// <summary>The method and the body length of each request (same order as Requests).</summary>
            public readonly List<(string method, int length, string type)> Raw = new List<(string, int, string)>();
            public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

            /// <summary>Answers by the path of the request (null: the queue of answers).</summary>
            private readonly Func<string, (int, string)> _route;

            public FakeSite(Func<string, (int, string)> route) : this(new (int, string)[0]) { _route = route; }

            public FakeSite(IEnumerable<(int, string)> answers)
            {
                _answers = new Queue<(int, string)>(answers);
                _listener.Start();
                new Thread(Loop) { IsBackground = true }.Start();
            }

            private void Loop()
            {
                try
                {
                    while (true)
                    {
                        using (var client = _listener.AcceptTcpClient())
                        using (var s = client.GetStream())
                        {
                            var head = new StringBuilder();
                            while (!head.ToString().EndsWith("\r\n\r\n")) { var b = s.ReadByte(); if (b < 0) break; head.Append((char)b); }
                            var lines = head.ToString().Split(new[] { "\r\n" }, StringSplitOptions.None);
                            var path = lines[0].Split(' ').Skip(1).FirstOrDefault();
                            string Header(string name) => lines.Select(l => l.Split(new[] { ':' }, 2)).Where(p => p.Length == 2 && p[0].Trim().Equals(name, StringComparison.OrdinalIgnoreCase)).Select(p => p[1].Trim()).FirstOrDefault();
                            var len = int.TryParse(Header("Content-Length"), out var n) ? n : 0;
                            var body = new byte[len];
                            for (var read = 0; read < len;) { var r = s.Read(body, read, len - read); if (r <= 0) break; read += r; }
                            (int status, string json) a;
                            lock (Requests)
                            {
                                Requests.Add((path, Header("Authorization"), Encoding.UTF8.GetString(body), Header("X-Fouru-Mod")));
                                Raw.Add((lines[0].Split(' ').FirstOrDefault(), body.Length, Header("Content-Type")));
                                a = _route != null ? _route(path) : _answers.Count > 0 ? _answers.Dequeue() : (500, "{}");
                            }
                            var bytes = Encoding.UTF8.GetBytes(a.json);
                            var resp = Encoding.ASCII.GetBytes($"HTTP/1.1 {a.status} X\r\nContent-Type: application/json\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n");
                            s.Write(resp, 0, resp.Length);
                            s.Write(bytes, 0, bytes.Length);
                        }
                    }
                }
                catch (Exception) { /* stopped */ }
            }

            public void Dispose() { try { _listener.Stop(); } catch (Exception) { } }
        }

        private static string CodeOf(string body)
        {
            var m = Regex.Match(body ?? string.Empty, "\"code\"\\s*:\\s*\"([^\"]+)\"");
            return m.Success ? m.Groups[1].Value : null;
        }

        public Scenario Create()
        {
            return new Scenario { Id = "TG-07", Feature = "WebsiteEvent", Title = "Website: save id, journal chain, code MR1, window, sync" }
                .Step("journal", c =>
                {
                    var ev = WebsiteEvent.Instance;
                    c.Assert(ev != null, "the website event of the save");
                    c.Assert(Regex.IsMatch(ev.SaveId ?? string.Empty, "^[0-9a-f]{32}$"), $"a save id ({ev.SaveId})");
                    c.Assert(ev.Linked == CharacterCode.LINKED_BIRTH || ev.Linked == CharacterCode.LINKED_LATE, $"linked at birth or late ({ev.Linked})");
                    c.Assert(!ev.Journal.IsEmpty, "the journal started");
                    var file = CacheHelper.GetGameCacheFilePath(ev.ModId, ev.CacheId);
                    c.Assert(System.IO.File.Exists(file) && System.IO.File.ReadAllText(file).Contains(ev.SaveId), "the save id is on disk before the first save of the game");
                    c.Assert(JournalEntry.IsChain(ev.Journal.Entries, ev.Journal.AckedHash), "the journal is an unbroken chain");
                    if (ev.Journal.Acked == 0 && ev.Journal.Entries.Count > 0)
                        c.AssertEqual(ev.Linked == CharacterCode.LINKED_BIRTH ? JournalEntry.BORN : JournalEntry.LINKED, ev.Journal.Entries[0].Kind, "the first entry");
                    c.Info("journal: " + string.Join(", ", ev.Journal.Entries.Select(e => $"{e.Seq} {e.Year}/{e.Month} {e.Kind} {e.Value}")));
                })
                .Step("a breakthrough written", c =>
                {
                    var ev = WebsiteEvent.Instance;
                    var before = ev.Journal.LastSeq;
                    ev.LastRealm = "0.0";
                    ev.Track();
                    c.AssertEqual(before + 1, ev.Journal.LastSeq, "one entry more");
                    var last = ev.Journal.Entries.Last();
                    c.AssertEqual(JournalEntry.REALM, last.Kind, "a realm entry");
                    c.AssertEqual(WebsiteEvent.RealmOf(Player), last.Value, "the realm of the player");
                    ev.Track();
                    c.AssertEqual(before + 1, ev.Journal.LastSeq, "nothing more while nothing changes");
                })
                .Step("the code", c =>
                {
                    var ev = WebsiteEvent.Instance;
                    var code = ev.MakeCode();
                    c.AssertEqual(EventHelper.IsLoaded("TrainerEvent"), code.Trainer == true, "the code tells whether the trainer of Taoist is on");
                    var back = CharacterCode.Decode(code.Encode());
                    c.Assert(back != null, "the code read back");
                    c.AssertEqual(ev.SaveId, back.SaveId, "save id");
                    c.AssertEqual(RaceEvent.GetRaceId(Player) ?? string.Empty, back.Race, "race");
                    c.Assert(back.Mods.Any(m => m.Id == "tzPClH"), "Myriad Races in the loaded mods");
                    c.AssertEqual(MOD_tzPClH.Const.ModConst.MYRIAD_RACES_VERSION, back.Mods.First(m => m.Id == "tzPClH").Version, "its version is the one of the code, not of the last export");
                    c.Assert(JournalEntry.IsChain(back.Journal, ev.Journal.AckedHash), "the journal of the code is a chain");
                    c.Info($"code: {code.Encode().Length} chars, {back.Mods.Count} mods ({string.Join(", ", back.Mods.Select(m => m.Id + (m.Workshop.Length > 0 ? "/" + m.Workshop : "")))}), {back.Name}, {back.Grade}.{back.Phase}, {back.Year}/{back.Month}");
                    ev.CopyCode();
                    c.AssertEqual(WebsiteEvent.LastCode, UnityEngine.GUIUtility.systemCopyBuffer, "the code is in the clipboard");
                })
                .Step("the character window", c =>
                {
                    g.ui.OpenUISafe<UIPlayerInfo>(UIType.PlayerInfo);
                }, 1500)
                .Step("its Website button", c =>
                {
                    var btn = UIHelper.GetUICustomBase(UIType.PlayerInfo).SelectMany(x => x.Items).OfType<ModLib.Object.UIItemButton>()
                        .FirstOrDefault(x => x.Item != null && x.ButtonLabel?.text == GameTool.LS("mr_web_btn"));
                    c.Assert(btn != null, "a Website button in the character window of the player");
                }, 1500)
                .Step("open the website window", c =>
                {
                    CloseAll(UIType.PlayerInfo);
                    WebsiteEvent.OpenWindow();
                }, 1500)
                .Step("the window", c =>
                {
                    // checked in one step: the runner closes the windows left open between two steps
                    c.Assert(WebsiteEvent.WindowOpen(), "the website window is open");
                    c.Assert(WebsiteEvent.Window != null && !WebsiteEvent.Window.Items.OfType<ModLib.Object.UIItemButton>()
                        .Any(x => x.ButtonLabel?.text == FouruWebsite.Account.DisplayName()), "no button to a window describing the website (linked straight in the browser by Sync now)");
                    c.Snap("website-window");
                })
                .Step("close the website window", c => WebsiteEvent.CloseButton?.Item.onClick.Invoke(), 1500)
                .Step("the website window closed", c =>
                {
                    c.Assert(!WebsiteEvent.WindowOpen(), "closed by its button");
                    c.Info("windows open: " + string.Join(", ", UnityEngine.Object.FindObjectsOfType<UIBase>().ToArray().Where(x => x != null && x.gameObject.activeInHierarchy).Select(x => x.uiType?.uiName ?? x.name)));
                    c.Snap("website-window-closed");
                })
                .Step("open the Fouru website window", c =>
                {
                    FouruWebsite.Account.OpenWindow();
                }, 1500)
                .Step("the Fouru website window", c =>
                {
                    c.Assert(FouruWebsite.Account.Window != null, "the Fouru website window of ModLib is open");
                    c.Assert(FouruWebsite.Account.StatusText != null && FouruWebsite.Account.LinkButton != null && FouruWebsite.Account.ChangeButton != null
                        && FouruWebsite.Account.SignOutButton != null && FouruWebsite.Account.SyncToggle != null, "account state, link / change / sign out, sync on");
                    c.Snap("fouru-website-window");
                    g.ui.CloseUI(UIType.TextInfoLong);
                })
                .Step("sync", c =>
                {
                    var ev = WebsiteEvent.Instance;
                    c.Bag["lastSeq"] = ev.Journal.LastSeq;
                    var site = new FakeSite(new[]
                    {
                        (409, $"{{\"error\":\"journal_gap\",\"acked\":{ev.Journal.Acked}}}"),
                        (200, $"{{\"acked\":{ev.Journal.LastSeq},\"nonce\":\"n-test\",\"url\":\"http://127.0.0.1/tol/characters/test\",\"verified\":false}}"),
                    });
                    c.Bag["site"] = site;
                    c.Bag["syncOn"] = FouruWebsite.Account.SyncOn;
                    FouruWebsite.Account.SetSyncOn(true);
                    FouruWebsite.Account.SetTestSession($"http://127.0.0.1:{site.Port}/api/integrate/", "test-token");
                    c.AssertEqual($"http://127.0.0.1:{site.Port}/api/integrate", FouruWebsite.Account.BaseUrl(), "the address without its last /");
                    c.Assert(ev.Sync(), "the sync starts");
                    c.Assert(!ev.Sync(), "not twice at once");
                })
                .Wait("answered", c => !WebsiteEvent.Syncing && WebsiteEvent.LastAnswer?.Result == WebsiteAnswer.OK, 20000)
                .Step("synced", c =>
                {
                    var site = (FakeSite)c.Bag["site"];
                    var ev = WebsiteEvent.Instance;
                    List<(string path, string auth, string body, string mod)> reqs;
                    lock (site.Requests) reqs = site.Requests.ToList();
                    c.AssertEqual(2, reqs.Count, "the journal gap sent again once by itself");
                    c.Assert(reqs.All(r => r.path == "/api/integrate/tol/v1/characters/sync"), "POST to /api/integrate/tol/v1/characters/sync");
                    c.Assert(reqs.All(r => r.mod == WebsiteEvent.WEBSITE_CLIENT), "as Myriad Races (X-Fouru-Mod)");
                    c.Assert(reqs.All(r => r.auth == "Bearer test-token"), "the token in the header");
                    var sent = CharacterCode.Decode(CodeOf(reqs[1].body));
                    c.Assert(sent != null && sent.SaveId == ev.SaveId, "a code of this save was sent");
                    c.Assert(sent != null && sent.Journal.Count > 0 && sent.Journal.Last().Seq == (int)c.Bag["lastSeq"], "with the journal up to its last entry");
                    c.AssertEqual(0, ev.Journal.Entries.Count, "the acknowledged entries dropped");
                    c.AssertEqual("n-test", ev.Journal.Nonce, "the nonce of the sync kept");
                    c.AssertEqual("http://127.0.0.1/tol/characters/test", ev.Url, "the page of the character");
                    ev.LastRealm = "0.0";
                    ev.Track();
                    var next = ev.Journal.Entries.LastOrDefault();
                    c.Assert(next != null && next.Prev == ev.Journal.AckedHash && next.Nonce == "n-test", "the next entry chained to the acknowledged one, with the nonce");
                    c.Snap("website-synced");
                })
                .Step("a boss in the journal", c =>
                {
                    var ev = WebsiteEvent.Instance;
                    var before = ev.Journal.Entries.Count;
                    c.Assert(ev.WriteBoss(999001, "Test|Boss"), "a first boss written");
                    c.Assert(!ev.WriteBoss(999001, "Test|Boss"), "the same boss not written twice");
                    var e = ev.Journal.Entries.LastOrDefault();
                    c.Assert(e != null && e.Kind == JournalEntry.BOSS && e.Value == "999001|Test/Boss" && ev.Journal.Entries.Count == before + 1,
                        $"one entry: kind boss, \"id|name\" ({e?.Kind} {e?.Value})");
                    ev.BossesKilled.Remove(999001);
                    var named = WebsiteEvent.BossName("", "battle_unit_name340171");
                    c.Assert(named.Length > 0 && named != "battle_unit_name340171", $"a boss without a name of its own: the one of the game's table ({named})");
                    c.Assert(ev.WriteDefeat("42"), "a defeat by a visitor written");
                    c.Assert(!ev.WriteDefeat("x") && !ev.WriteDefeat(null), "not without the id of its character");
                    var d = ev.Journal.Entries.LastOrDefault();
                    c.Assert(d != null && d.Kind == JournalEntry.DEFEATED_BY && d.Value == "42" && ev.Journal.Entries.Count == before + 2, $"one entry: kind defeated_by, the id ({d?.Kind} {d?.Value})");
                })
                .Step("the choice of the save", c =>
                {
                    g.ui.CloseUI(UIType.TextInfo);
                    var ev = WebsiteEvent.Instance;
                    c.Bag["choice"] = (ev.Choice, ev.ChoiceUser, ev.SyncedUser);
                    var site = new FakeSite(new[] { (200, $"{{\"acked\":{ev.Journal.LastSeq},\"nonce\":\"n-month\",\"url\":\"http://127.0.0.1/tol/characters/test\",\"verified\":false}}") });
                    c.Bag["site2"] = site;
                    FouruWebsite.Account.SetTestSession($"http://127.0.0.1:{site.Port}/api/integrate/", "test-token");
                    WebsiteEvent.ResetAutoWait();
                    ev.Choose(null, null);
                    ev.OnMonthly();
                    c.Assert(!WebsiteEvent.Syncing, "no answer yet: no monthly sync");
                    ev.Choose(SyncChoice.NO, null);
                    ev.OnMonthly();
                    c.Assert(!WebsiteEvent.Syncing, "answered no: no monthly sync");
                    ev.Choose(SyncChoice.YES, "someone-else");
                    ev.OnMonthly();
                    c.Assert(!WebsiteEvent.Syncing, "another account linked than the save's: no monthly sync");
                    ev.Ask();
                }, 500)
                .Wait("the question answered: yes", c =>
                {
                    if (DramaHelper.GetOpenDrama() == null) return false;
                    if (!c.Bag.ContainsKey("askSnap"))
                    {
                        c.Snap("website-question");
                        c.Bag["askSnap"] = DateTime.Now;
                        return false;
                    }
                    // soon: the runner closes a drama left open 5 s
                    if ((DateTime.Now - (DateTime)c.Bag["askSnap"]).TotalMilliseconds < 400) return false;
                    return ChooseOption(LocalTextHelper.LSF("mr_web_ask_yes", "test"));
                }, 20000, 200)
                .Wait("the save kept the answer", c => WebsiteEvent.Instance.Choice == SyncChoice.YES && WebsiteEvent.Instance.ChoiceUser == "test", 10000)
                .Wait("first sync answered", c => !WebsiteEvent.Syncing, 20000)
                .Step("monthly sync", c =>
                {
                    var ev = WebsiteEvent.Instance;
                    c.AssertEqual("n-month", ev.Journal.Nonce, "sent at once with the account chosen, its nonce kept");
                    c.AssertEqual("test", ev.SyncedUser, "the account of the character kept");
                    c.Assert(!g.ui.HasUI(UIType.TextInfo), "silent: no message for a sync that worked");
                    // the website of the test has no answer left (HTTP 500): a failure that passes
                    ev.OnMonthly();
                    c.Assert(WebsiteEvent.Syncing, "answered yes, its account linked: sent at the end of the month");
                })
                .Wait("monthly answered", c =>
                {
                    if (WebsiteEvent.Syncing) return false;
                    // here, not in the next step: more than AUTO_SECONDS may pass between two steps
                    WebsiteEvent.Instance.OnMonthly();
                    c.Bag["syncedAgain"] = WebsiteEvent.Syncing;
                    return true;
                }, 5000, 200)
                .Step("monthly synced", c =>
                {
                    var site = (FakeSite)c.Bag["site2"];
                    int n;
                    lock (site.Requests) n = site.Requests.Count;
                    c.AssertEqual(2, n, "one request a sync");
                    c.AssertEqual(WebsiteAnswer.ERROR, WebsiteEvent.Instance.LastResult, "the failure kept for the window");
                    c.Assert(!g.ui.HasUI(UIType.TextInfo), "no message for a failure that passes");
                    c.Assert(!(bool)c.Bag["syncedAgain"], "a month passed at once after: left to the next one");
                    WebsiteEvent.OpenWindow();
                }, 1500)
                .Step("the window with the choice", c =>
                {
                    c.Assert(WebsiteEvent.WindowOpen(), "the website window is open");
                    c.Snap("website-window-choice");
                })
                .Step("close it", c => WebsiteEvent.CloseButton?.Item.onClick.Invoke(), 1500)
                .Step("the window with the choice closed", c =>
                {
                    c.Assert(!WebsiteEvent.WindowOpen(), "closed by its button");
                    c.Info("windows open: " + string.Join(", ", UnityEngine.Object.FindObjectsOfType<UIBase>().ToArray().Where(x => x != null && x.gameObject.activeInHierarchy).Select(x => x.uiType?.uiName ?? x.name)));
                    c.Snap("website-window-choice-closed");
                })
                .Step("the state of the character", c =>
                {
                    var st = WebsiteEvent.StateOf(Player, true);
                    if (!c.Assert(st != null, "the state is read")) return;
                    c.Info($"stones {st.Stones}, age {st.Age}/{st.Lifespan}, sect {st.Sect?.Name} {st.Sect?.Position}, stats {st.Stats.Count}, luck {st.Luck.Count}, equipment {st.Equipment.Count}, skills {st.Skills.Count}, bag {st.Bag.Count}");
                    c.Assert(st.Stones >= 0 && st.Age > 0 && st.Lifespan >= st.Age, "stones, age and lifespan");
                    c.Assert(st.Stats.All(x => x.Base != null), "the base of every stat");
                    c.Assert(st.Stats.Count >= 20 && st.Stats.Any(x => x.Key == "hp" && x.Max > 0 && !string.IsNullOrEmpty(x.Name)), "the stats of the character window with their names");
                    c.Assert(st.Skills.Count > 0 && st.Skills.All(x => !string.IsNullOrEmpty(x.Name) && x.Kind != null), $"the skills with a name and a kind ({string.Join(", ", st.Skills.Take(4).Select(x => x.Name + " " + x.Kind))})");
                    c.Assert(st.HeartSlots > 0 && st.Skills.Any(x => x.Slot != null) && st.Skills.All(x => x.Slot == null || x.Slot < st.HeartSlots || x.Kind != "ability"), $"the heart-method slots ({st.HeartSlots}) and the slots of the equipped arts ({string.Join(", ", st.Skills.Where(x => x.Slot != null).Take(4).Select(x => x.Kind + " " + x.Slot))})");
                    c.Assert(st.Bag.Count > 0 && st.Bag.All(x => x.Count > 0 && !string.IsNullOrEmpty(x.Name)), $"the bag ({string.Join(", ", st.Bag.Take(4).Select(x => x.Name + " x" + x.Count))})");
                    var site = (FakeSite)c.Bag["site2"];
                    string body;
                    lock (site.Requests) body = site.Requests.FirstOrDefault().body;
                    var sent = CharacterCode.Decode(CodeOf(body));
                    c.Assert(sent?.State != null && sent.State.Stats.Count == st.Stats.Count, "the sync sent the state with the code");
                })
                .Step("the portrait drawn", c =>
                {
                    c.Bag.Remove("png");
                    PortraitCapture.Capture(Player, png => c.Bag["png"] = png ?? new byte[0]);
                })
                .Wait("portrait read", c => c.Bag.ContainsKey("png"), 10000)
                .Step("the portrait", c =>
                {
                    var png = (byte[])c.Bag["png"];
                    c.Assert(png.Length > 0 && png.Length <= PortraitCapture.MAX_BYTES, $"a PNG of at most 128 KiB ({png.Length / 1024} KiB)");
                    var file = Path.Combine(Path.GetTempPath(), "mr_portrait_test.png");
                    try { File.WriteAllBytes(file, png); c.Info($"written to {file}"); } catch (Exception ex) { c.Info(ex.Message); }
                })
                .Step("the portrait sent", c =>
                {
                    var ev = WebsiteEvent.Instance;
                    c.Bag["webId"] = ev.WebsiteId;
                    c.Bag["portraitHash"] = ev.PortraitHash;
                    c.Bag["portraitLook"] = ev.PortraitLook;
                    ev.PortraitHash = ev.PortraitLook = null;
                    WebsiteEvent.ResetPortraitPause();
                    IconUpload.Forget();
                    WebsiteEvent.LastPortrait = null;
                    var portraits = 0;
                    // the icons it lacks: the first item of the bag and the first skill of the state
                    var st = WebsiteEvent.StateOf(Player, true);
                    var item = st?.Bag.FirstOrDefault()?.Id ?? "0";
                    var skill = st?.Skills.FirstOrDefault()?.Id ?? "0";
                    c.Bag["iconIds"] = (item, skill);
                    var acked = ev.Journal.LastSeq;
                    var site = new FakeSite(path =>
                        path.EndsWith("/characters/sync") ? (200, $"{{\"id\":42,\"acked\":{acked},\"nonce\":\"n-portrait\",\"url\":\"http://127.0.0.1/tol/characters/view?id=42\",\"verified\":false}}")
                        : path.EndsWith("/portrait") ? (++portraits == 1 ? (503, "{\"error\":\"test\"}") : (200, "{\"url\":\"http://127.0.0.1/portraits/42.png\"}"))
                        : path.EndsWith("/icons/missing") ? (200, $"{{\"missing\":{{\"item\":[\"{item}\"],\"skill\":[\"{skill}\"],\"luck\":[]}}}}")
                        : path.EndsWith("/icons") ? (200, "{\"stored\":2,\"kept\":0,\"refused\":[]}")
                        : (404, "{}"));
                    IconUpload.Last = null;
                    c.Bag["site3"] = site;
                    FouruWebsite.Account.SetTestSession($"http://127.0.0.1:{site.Port}/api/integrate/", "test-token");
                    c.Assert(ev.Sync(true), "a sync to a website that gives the id");
                })
                .Wait("portrait answered", c => WebsiteEvent.LastPortrait != null, 30000)
                .Step("the portrait on the website", c =>
                {
                    var site = (FakeSite)c.Bag["site3"];
                    List<(string method, int length, string type)> raw;
                    List<(string path, string auth, string body, string mod)> reqs;
                    lock (site.Requests) { raw = site.Raw.ToList(); reqs = site.Requests.ToList(); }
                    c.AssertEqual("42", WebsiteEvent.Instance.WebsiteId, "the id of the character kept");
                    c.AssertEqual("sent", WebsiteEvent.LastPortrait, "the portrait sent, after a first try the website failed (HTTP 503)");
                    var put = Enumerable.Range(0, raw.Count).FirstOrDefault(k => reqs[k].path.EndsWith("/portrait"));
                    c.Assert(raw.Count >= 2 && raw[put].method == "PUT" && reqs[put].path == "/api/integrate/tol/v1/characters/42/portrait", $"PUT /api/integrate/tol/v1/characters/42/portrait ({string.Join(" | ", reqs.Select(x => x.path))})");
                    c.Assert(raw.Count >= 2 && raw[put].type == "image/png" && raw[put].length > 0 && raw[put].length <= PortraitCapture.MAX_BYTES, $"an image/png of {raw[put].length / 1024} KiB");
                    c.Assert(!string.IsNullOrEmpty(WebsiteEvent.Instance.PortraitHash), "its hash kept");
                    WebsiteEvent.LastPortrait = null;
                    WebsiteEvent.Instance.SendPortrait();
                })
                .Wait("the same portrait", c => WebsiteEvent.LastPortrait != null, 10000)
                .Step("not sent twice", c =>
                {
                    var site = (FakeSite)c.Bag["site3"];
                    int n;
                    lock (site.Requests) n = site.Requests.Count(x => x.path.EndsWith("/portrait"));
                    c.AssertEqual("same", WebsiteEvent.LastPortrait, "the same portrait not sent again");
                    c.AssertEqual(2, n, "no new portrait request");
                })
                .Wait("icons sent", c => IconUpload.Last != null, 15000)
                .Step("the icons", c =>
                {
                    var site = (FakeSite)c.Bag["site3"];
                    List<(string path, string auth, string body, string mod)> reqs;
                    lock (site.Requests) reqs = site.Requests.ToList();
                    var (item, skill) = ((string, string))c.Bag["iconIds"];
                    var ask = reqs.FirstOrDefault(x => x.path.EndsWith("/icons/missing"));
                    c.Assert(ask.body != null && ask.body.Contains("\"" + item + "\"") && ask.body.Contains("\"skill\""), $"the website asked which icons it lacks ({(ask.body ?? "").Length} chars)");
                    var sent = reqs.FirstOrDefault(x => x.path.EndsWith("/icons"));
                    var icons = sent.body == null ? null : Newtonsoft.Json.Linq.JObject.Parse(sent.body)["icons"] as Newtonsoft.Json.Linq.JArray;
                    c.Info($"icons: {IconUpload.Last}; {string.Join(", ", (icons ?? new Newtonsoft.Json.Linq.JArray()).Select(x => (string)x["Kind"] + " " + (string)x["Id"] + " " + ((string)x["Data"]).Length))}");
                    c.Assert(icons != null && icons.Count > 0 && icons.Count <= 2, "only the missing icons sent");
                    var ok = icons != null && icons.All(x => { var png = Convert.FromBase64String((string)x["Data"]); return png.Length > 8 && png.Length <= IconUpload.MAX_BYTES && png[1] == 0x50; });
                    c.Assert(ok, "each a PNG of at most 12 KiB");
                    c.Assert(icons != null && icons.Any(x => (string)x["Kind"] == "item") && icons.Any(x => (string)x["Kind"] == "skill"), "an item icon and a skill icon");
                    foreach (var x in icons ?? new Newtonsoft.Json.Linq.JArray())
                    {
                        var file = Path.Combine(Path.GetTempPath(), "mr_icon_" + (string)x["Kind"] + ".png");
                        try { File.WriteAllBytes(file, Convert.FromBase64String((string)x["Data"])); c.Info($"written to {file}"); } catch (Exception ex) { c.Info(ex.Message); }
                    }
                    c.Assert(IconUpload.Last != null && IconUpload.Last.StartsWith("sent"), $"stored by the website ({IconUpload.Last})");
                })
                .Step("an account without a free slot", c =>
                {
                    // a website with 2 characters, no slot left until one is deleted
                    var ev = WebsiteEvent.Instance;
                    c.Bag["webId4"] = ev.WebsiteId;
                    ev.WebsiteId = null;
                    var deleted = false;
                    var synced = false;
                    string Row(int id, string name, string race) => $"{{\"id\":{id},\"name\":\"{name}\",\"race\":\"{race}\",\"grade\":3,\"phase\":2,\"year\":41,\"month\":5,\"verified\":true,\"linked\":\"birth\",\"lastSyncAt\":1767225600000,\"stopped\":false}}";
                    var acked = ev.Journal.LastSeq;
                    var site = new FakeSite(path =>
                    {
                        if (path.EndsWith("/me/characters"))
                            return (200, "{\"slots\":{\"used\":2,\"max\":2},\"characters\":[" + (synced ? Row(43, "Test", "human") + "," : "") + (deleted ? "" : Row(7, "Old Dragon", "dragon") + ",") + Row(8, "Kept Ghost", "ghost") + "]}");
                        if (path.EndsWith("/characters/7")) { deleted = true; return (200, "{\"ok\":true}"); }
                        if (path.EndsWith("/characters/sync"))
                        {
                            if (!deleted) return (409, "{\"error\":\"too_many_characters\",\"max\":2}");
                            synced = true;
                            return (200, $"{{\"id\":43,\"acked\":{acked},\"nonce\":\"n-replace\",\"url\":\"http://127.0.0.1/tol/characters/view?id=43\",\"verified\":false}}");
                        }
                        return (404, "{}");
                    });
                    c.Bag["site4"] = site;
                    FouruWebsite.Account.SetTestSession($"http://127.0.0.1:{site.Port}/api/integrate/", "test-token");
                    WebsiteEvent.OpenWindow();
                }, 2500)
                .Step("its characters in the window", c =>
                {
                    c.AssertEqual(2, WebsiteEvent.Characters?.Items.Count ?? 0, "the characters of the account read");
                    c.Assert(WebsiteEvent.ReplaceButtons.ContainsKey("7") && WebsiteEvent.ReplaceButtons.ContainsKey("8"), "a Replace button each");
                    c.Snap("connect-characters");
                    if (WebsiteEvent.ReplaceButtons.TryGetValue("7", out var b)) b.Item.onClick.Invoke();
                }, 1500)
                .Step("asked before anything is deleted", c =>
                {
                    var site = (FakeSite)c.Bag["site4"];
                    int n;
                    lock (site.Requests) n = site.Raw.Count(x => x.method != "GET");
                    c.AssertEqual(0, n, "nothing sent before the confirmation");
                    c.Assert(WebsiteEvent.ConfirmButton != null, "the confirmation is shown");
                    c.Snap("connect-replace");
                    WebsiteEvent.ConfirmButton?.Item.onClick.Invoke();
                }, 1500)
                .Wait("replaced", c => WebsiteEvent.Instance.WebsiteId == "43" && !WebsiteEvent.CharactersBusy && !WebsiteEvent.Syncing, 20000)
                .Step("the character replaced", c =>
                {
                    var site = (FakeSite)c.Bag["site4"];
                    List<string> calls;
                    lock (site.Requests) calls = Enumerable.Range(0, site.Raw.Count).Select(k => site.Raw[k].method + " " + site.Requests[k].path.Replace("/api/integrate/tol/v1/", "")).Where(x => x.EndsWith("/sync") || x.StartsWith("DELETE")).ToList();
                    c.AssertEqual("POST characters/sync, DELETE characters/7, POST characters/sync", string.Join(", ", calls), "refused for the slots, the old one deleted, sent again");
                    c.Assert(WebsiteEvent.Characters != null && WebsiteEvent.Characters.Items.All(x => x.Id != "7") && WebsiteEvent.Characters.Items.Any(x => x.Id == "8"), "the list read again: the old one gone, the other kept");
                    c.AssertEqual(0, WebsiteEvent.ReplaceButtons.Count, "this save has its slot: nothing to replace any more");
                    c.Snap("connect-replaced");
                })
                .Step("restore", c =>
                {
                    if (c.Bag.TryGetValue("site4", out var site4)) ((FakeSite)site4).Dispose();
                    if (c.Bag.ContainsKey("webId4")) WebsiteEvent.Instance.WebsiteId = (string)c.Bag["webId4"];
                    if (c.Bag.TryGetValue("site", out var site)) ((FakeSite)site).Dispose();
                    if (c.Bag.TryGetValue("site3", out var site3)) ((FakeSite)site3).Dispose();
                    if (c.Bag.ContainsKey("webId")) WebsiteEvent.Instance.WebsiteId = (string)c.Bag["webId"];
                    if (c.Bag.ContainsKey("portraitHash")) WebsiteEvent.Instance.PortraitHash = (string)c.Bag["portraitHash"];
                    if (c.Bag.TryGetValue("site2", out var site2)) ((FakeSite)site2).Dispose();
                    if (c.Bag.ContainsKey("portraitLook")) WebsiteEvent.Instance.PortraitLook = (string)c.Bag["portraitLook"];
                    if (c.Bag.TryGetValue("choice", out var choice))
                        (WebsiteEvent.Instance.Choice, WebsiteEvent.Instance.ChoiceUser, WebsiteEvent.Instance.SyncedUser) = ((string, string, string))choice;
                    FouruWebsite.Account.ClearTestSession();
                    if (c.Bag.TryGetValue("syncOn", out var on)) FouruWebsite.Account.SetSyncOn((bool)on);
                    g.ui.CloseUI(UIType.TextInfo);
                    g.ui.CloseUI(UIType.TextInfoLong);
                });
        }
    }
}
