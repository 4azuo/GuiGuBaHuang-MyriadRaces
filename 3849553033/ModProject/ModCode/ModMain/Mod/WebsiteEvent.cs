using MOD_tzPClH.Helper;
using EBattleTypeData;
using EGameTypeData;
using MOD_tzPClH.Const;
using MOD_tzPClH.Object;
using ModLib.Attributes;
using ModLib.Helper;
using ModLib.Mod;
using ModLib.Object;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;

namespace MOD_tzPClH.Mod
{
    /// <summary>
    /// The character of this save on the website (phase 2, docs/MyriadRaces/04-Website-Sync.md): the save id, the progress
    /// journal (hash chain: born / linked, race, realm), the character code "MR1:" and the sync. The website window
    /// (button of the character window): the character, copy the code, sync now, the choice of the save. The player is asked
    /// once per save whether its character is sent and with which account (SyncChoice): then it is sent by itself every
    /// month, silently, only while that account is the one linked. The account is the one linked in ModLib,
    /// shared by the mods (ModLib WebAccount, declared in Helper/FouruWebsite.cs; calls as "tol/myriad-races").
    /// </summary>
    [Cache(ModConst.WEBSITE_EVENT, CacheType = CacheAttribute.CType.Local, WorkOn = CacheAttribute.WType.Local)]
    public class WebsiteEvent : ModEvent
    {
        public static WebsiteEvent Instance { get; set; }

        /// <summary>Id of the character of this save on the website (32 hex, made at the first load).</summary>
        public string SaveId { get; set; }

        /// <summary>CharacterCode.LINKED_BIRTH (journal from a new character) or LINKED_LATE (an older save).</summary>
        public string Linked { get; set; }

        /// <summary>The journal (entries not acknowledged yet, the chain, the nonce).</summary>
        public CharacterJournal Journal { get; set; } = new CharacterJournal();

        /// <summary>Race and realm ("grade.phase") last written in the journal.</summary>
        public string LastRace { get; set; } = string.Empty;
        public string LastRealm { get; set; } = string.Empty;

        /// <summary>The rebirths of Taoist last written in the journal (null: not read yet: an older save, the rebirths
        /// before it are not written).</summary>
        public int? LastRebirth { get; set; }

        /// <summary>The page of the character on the website (from the last sync).</summary>
        public string Url { get; set; }

        /// <summary>The website marks this character Verified (last sync).</summary>
        public bool Verified { get; set; }

        /// <summary>The id of the character on the website (from a sync answer; null: an older website, not given yet).</summary>
        public string WebsiteId { get; set; }

        /// <summary>The faction of the character on the website (phase 3, from the last sync that told it; null: none).</summary>
        public Faction Faction { get; set; }

        /// <summary>The hash of the portrait the website took last (PngWriter.HashOf): a portrait is sent again only when it changed.</summary>
        public string PortraitHash { get; set; }

        /// <summary>The looks (PortraitCapture.LookOf) of that portrait: nothing is drawn while they are the same.</summary>
        public string PortraitLook { get; set; }

        /// <summary>The player's answer for this save: SyncChoice.YES / NO (null: not asked yet).</summary>
        public string Choice { get; set; }

        /// <summary>The account chosen for this save (its username; null without a yes).</summary>
        public string ChoiceUser { get; set; }

        /// <summary>The account the website last took this character for (null: never, or before this was kept).</summary>
        public string SyncedUser { get; set; }

        /// <summary>The result of the last sync (WebsiteAnswer constants; null: none) and when (local time), for the window.</summary>
        public string LastResult { get; set; }
        public DateTime? LastResultAt { get; set; }
        /// <summary>The characters the account may have, told by that result (WebsiteAnswer.Max).</summary>
        public int LastMax { get; set; }

        /// <summary>The path of the portrait of a character (PUT, image/png).</summary>
        public const string PORTRAIT_PATH = "tol/v1/characters/{0}/portrait";

        /// <summary>The last portrait: "sent", "same" (not changed), "paused" (refused a short time ago), "none" (no looks, not
        /// read, too big), "http &lt;status&gt;" (tests, logs).</summary>
        [JsonIgnore] public static string LastPortrait { get; internal set; }

        /// <summary>Seconds before each new try of a portrait that failed (no answer, a server error, not drawn).</summary>
        private static readonly int[] PORTRAIT_RETRY_SECONDS = { 5, 20, 60 };

        /// <summary>Minutes without a portrait after a refusal (4xx) or the last try.</summary>
        public const int PORTRAIT_PAUSE_MINUTES = 10;

        //a portrait being drawn, sent, or waiting for its next try (main thread; its reply comes from a thread)
        private class PortraitJob
        {
            public WebsiteEvent Owner;
            public string Id, User, Look, Hash;
            public bool Force;
            public byte[] Png;
            public int Tries;
            public DateTime Started = DateTime.UtcNow;
            public DateTime? RetryAt;
        }
        private class PortraitReply { public PortraitJob Job; public int Status; public string Error; }
        private static PortraitJob _portrait;
        private static DateTime _portraitPausedUntil;
        private static volatile PortraitReply _portraitArrived;

        /// <summary>
        /// After a sync the website answered with the id of the character: the portrait drawn when the looks changed, and
        /// sent when the image did (PUT on a thread; silent). A failure that may pass is tried again (PORTRAIT_RETRY_SECONDS),
        /// a refusal is not; both logged. <paramref name="force"/>: sent even when the same (tests).
        /// </summary>
        public void SendPortrait(bool force = false)
        {
            if (string.IsNullOrEmpty(WebsiteId) || !FouruWebsite.Account.CanSync || g.world?.playerUnit == null) return;
            // one at a time (a job never answered, its frame timer lost, is given up after some minutes)
            if (_portrait != null && ReferenceEquals(_portrait.Owner, this) && DateTime.UtcNow - _portrait.Started < TimeSpan.FromMinutes(5)) return;
            if (!force && DateTime.UtcNow < _portraitPausedUntil) { LastPortrait = "paused"; return; }
            var look = PortraitCapture.LookOf(g.world.playerUnit);
            if (!force && look != null && look == PortraitLook && !string.IsNullOrEmpty(PortraitHash)) { LastPortrait = "same"; return; }
            _portrait = new PortraitJob { Owner = this, Id = WebsiteId, User = FouruWebsite.Account.Username, Look = look, Force = force };
            DrawPortrait(_portrait);
        }

        private void DrawPortrait(PortraitJob job)
        {
            PortraitCapture.Capture(g.world.playerUnit, png =>
            {
                if (!ReferenceEquals(_portrait, job)) return;
                if (png == null) { PortraitFailed(job, "none", "not drawn", true); return; }
                job.Hash = PngWriter.HashOf(png);
                if (!job.Force && job.Hash == PortraitHash)
                {
                    PortraitLook = job.Look;
                    LastPortrait = "same";
                    _portrait = null;
                    return;
                }
                job.Png = png;
                PutPortrait(job);
            });
        }

        private static void PutPortrait(PortraitJob job)
        {
            var path = string.Format(PORTRAIT_PATH, Uri.EscapeDataString(job.Id));
            Task.Run(() =>
            {
                var r = FouruWebsite.Account.CallBytes("PUT", path, job.Png, "image/png", WEBSITE_CLIENT);
                var body = (r.Body ?? string.Empty).Replace("\r", " ").Replace("\n", " ");
                _portraitArrived = new PortraitReply { Job = job, Status = r.Status, Error = body.Length > 160 ? body.Substring(0, 160) : body };
            });
        }

        //a portrait that failed: again after a while, or given up (the next one after PORTRAIT_PAUSE_MINUTES)
        private static void PortraitFailed(PortraitJob job, string result, string why, bool again)
        {
            if (again && job.Tries < PORTRAIT_RETRY_SECONDS.Length)
            {
                var wait = PORTRAIT_RETRY_SECONDS[job.Tries++];
                job.RetryAt = DateTime.UtcNow.AddSeconds(wait);
                DebugHelper.WriteLine($"MyriadRaces-Website: portrait {result} ({why}): try {job.Tries + 1} in {wait} s");
                return;
            }
            _portrait = null;
            _portraitPausedUntil = DateTime.UtcNow.AddMinutes(PORTRAIT_PAUSE_MINUTES);
            LastPortrait = result;
            DebugHelper.WriteLine($"MyriadRaces-Website: portrait {result} ({why}): given up for {PORTRAIT_PAUSE_MINUTES} min");
        }

        //every 200 ms: the reply of a portrait, the next try of one that failed
        private void TickPortrait()
        {
            var p = _portraitArrived;
            if (p != null)
            {
                _portraitArrived = null;
                if (ReferenceEquals(p.Job, _portrait) && ReferenceEquals(p.Job.Owner, this))
                {
                    if (p.Status == 200)
                    {
                        PortraitHash = p.Job.Hash;
                        PortraitLook = p.Job.Look;
                        LastPortrait = "sent";
                        _portrait = null;
                        DebugHelper.WriteLine("MyriadRaces-Website: portrait sent");
                    }
                    else PortraitFailed(p.Job, "http " + p.Status, p.Status == 0 ? "no answer" : p.Error, SyncChoice.IsRetryable(p.Status));
                }
            }
            var job = _portrait;
            if (job?.RetryAt == null || DateTime.UtcNow < job.RetryAt.Value) return;
            job.RetryAt = null;
            // another save, or another account since: dropped
            if (!ReferenceEquals(job.Owner, this) || LinkedUser == null || !SyncChoice.SameUser(LinkedUser, job.User)) { _portrait = null; return; }
            if (job.Png == null) DrawPortrait(job);
            else PutPortrait(job);
        }

        /// <summary>Tests, a sync the player started: no pause left from a refusal.</summary>
        public static void ResetPortraitPause() => _portraitPausedUntil = DateTime.MinValue;

        //the state of the sync on its way (its icons asked after it)
        private static CharacterState _lastState;

        //the sync on its way sends the bag (false: sent again without it, the code was too big)
        private static bool _withBag = true;

        /// <summary>The state of the character for its code (the bag left out when <paramref name="withBag"/> is false).</summary>
        public static CharacterState StateOf(WorldUnitBase w, bool withBag)
        {
            var s = CharacterStateReader.Read(w);
            if (s != null && !withBag) s.Bag = null;
            return s;
        }

        /// <summary>The bosses of the game the player has killed (BattleUnitAttr ids): each written once in the journal.</summary>
        public List<int> BossesKilled { get; set; } = new List<int>();

        /// <summary>The last code made (tests, the copy button).</summary>
        [JsonIgnore] public static string LastCode { get; private set; }

        /// <summary>A sync on its way (not twice).</summary>
        [JsonIgnore] public static bool Syncing { get; private set; }

        /// <summary>The answer of the last sync (tests), and the one still to apply on the main thread.</summary>
        [JsonIgnore] public static WebsiteAnswer LastAnswer { get; private set; }
        private static volatile WebsiteAnswer _arrived;

        public override void OnLoadNewGame()
        {
            base.OnLoadNewGame();
            Prepare();
        }

        public override void OnLoadGame()
        {
            base.OnLoadGame();
            Prepare();
        }

        /// <summary>The save id and the first entry of the journal (born: a new character, at the first month; linked: an
        /// older save), then the race and the realm.</summary>
        public void Prepare()
        {
            if (string.IsNullOrEmpty(SaveId)) SaveId = Guid.NewGuid().ToString("N");
            var player = g.world?.playerUnit;
            if (player == null) return;
            if (Journal.IsEmpty) StartJournal((g.world.run?.roundMonth ?? 0) == 0);
            // a rebirth of Taoist written at once (its grade back to 1), not at the end of the month
            TaoistBridge.RegisterRebirthCallback("MyriadRaces-Website", (count, grade) => Instance?.Track());
            Track();
            // the choice of this save not made yet, or its account not the one linked now: the player is asked
            var next = NextStep;
            if (next != SyncChoice.Next.Nothing && next != SyncChoice.Next.Sync) QueueAsk();
        }

        //a new journal: born (a new character) or linked (an older save, or a character the website has no more)
        private void StartJournal(bool isNew)
        {
            var player = g.world.playerUnit;
            Journal = new CharacterJournal();
            Linked = isNew ? CharacterCode.LINKED_BIRTH : CharacterCode.LINKED_LATE;
            LastRace = RaceEvent.GetRaceId(player) ?? string.Empty;
            LastRealm = RealmOf(player);
            LastRebirth = TaoistBridge.RebirthCount;
            Add(isNew ? JournalEntry.BORN : JournalEntry.LINKED, isNew ? LastRace : LastRealm);
            DebugHelper.WriteLine($"MyriadRaces-Website: journal started ({Linked}), save {SaveId}");
        }

        //the website has this character no more (deleted there): sent again as a new one, linked late
        private void StartAgain()
        {
            StartJournal(false);
            WebsiteId = Url = PortraitHash = PortraitLook = null;
            Verified = false;
        }

        /// <summary>Every month: the changes written, then the character sent silently when the player chose so for this save and
        /// the account chosen is the one linked (never a link from here: no browser opened by a month).</summary>
        public override void OnMonthly()
        {
            base.OnMonthly();
            Track();
            AutoSync();
        }

        /// <summary>Seconds between two syncs of the game by itself at least (months passed quickly: the website takes 20 calls
        /// a minute), and without one after it answered "too many". The journal goes with the next one.</summary>
        public const int AUTO_SECONDS = 6, BUSY_SECONDS = 60;
        private static DateTime _autoAfter;

        /// <summary>Tests: the next month may sync at once.</summary>
        public static void ResetAutoWait() => _autoAfter = DateTime.MinValue;

        /// <summary>The account linked now (null: none).</summary>
        [JsonIgnore] public static string LinkedUser => FouruWebsite.Account.IsLinked ? FouruWebsite.Account.Username : null;

        /// <summary>What the player's answer for this save asks for now.</summary>
        [JsonIgnore] public SyncChoice.Next NextStep => SyncChoice.Of(Choice, ChoiceUser, LinkedUser);

        private void AutoSync()
        {
            var next = NextStep;
            // another account linked during the game (another mod, the Websites window): asked once for that account
            if (next == SyncChoice.Next.AskOther && !SyncChoice.SameUser(_askedFor, LinkedUser)) QueueAsk();
            if (next != SyncChoice.Next.Sync || DateTime.UtcNow < _autoAfter) return;
            if (!Sync(true)) return;
            _autoAfter = DateTime.UtcNow.AddSeconds(AUTO_SECONDS);
            DebugHelper.WriteLine("MyriadRaces-Website: monthly sync");
        }

        // ------------------------------------------------------------------ the choice of the save

        /// <summary>No question by itself (an autotest run: AutoTestEvent.OnRequestLoaded).</summary>
        public static bool NoAsk { get; set; }

        //a question waits for the map; the account linked when the last one was shown ("" none, null: not asked)
        private bool _askQueued;
        private string _askedFor;

        /// <summary>The question once the map is quiet, after the race of a new character is chosen.
        /// <paramref name="gone"/>: the website has the character no more.</summary>
        private void QueueAsk(bool gone = false)
        {
            var account = FouruWebsite.Account;
            if (NoAsk || _askQueued || !account.IsOpen || !account.SyncOn) return;
            _askQueued = true;
            ModDelayEvent.Instance.WhenMapIdle(this, () =>
            {
                _askQueued = false;
                if (!ReferenceEquals(Instance, this)) return; // another save since
                var next = NextStep;
                if (gone || (next != SyncChoice.Next.Nothing && next != SyncChoice.Next.Sync)) Ask(gone);
            }, () => ReferenceEquals(Instance, this) && !RaceEvent.NoChoiceWindow && RaceEvent.GetRaceId(g.world?.playerUnit) == null, 3000);
        }

        /// <summary>
        /// Asks whether the character of this save is sent every month and with which account: the linked one, another one
        /// (signed out, then linked in the browser: ModLib keeps one account for every mod of Fouru), or not at all.
        /// </summary>
        public void Ask(bool gone = false)
        {
            var linked = LinkedUser;
            _askedFor = linked ?? string.Empty;
            string text;
            if (gone) text = GameTool.LS("mr_web_ask_gone");
            else if (Choice == SyncChoice.YES && linked == null) text = LocalTextHelper.LSF("mr_web_ask_lost", ChoiceUser);
            else if (Choice == SyncChoice.YES && !SyncChoice.SameUser(ChoiceUser, linked)) text = LocalTextHelper.LSF("mr_web_ask_other", ChoiceUser, linked);
            else text = GameTool.LS("mr_web_ask");
            text += "\n" + (linked == null ? GameTool.LS("mr_web_ask_note_link") : LocalTextHelper.LSF("mr_web_ask_note_other", linked));

            var options = new List<string>();
            var actions = new List<Action>();
            void Option(string label, Action act) { options.Add(label); actions.Add(act); }
            if (linked != null)
            {
                Option(LocalTextHelper.LSF("mr_web_ask_yes", linked), () =>
                {
                    // signed out, or changed, while the question was open
                    if (!SyncChoice.SameUser(LinkedUser, linked)) { LinkAndSync(gone); return; }
                    if (gone) StartAgain();
                    Choose(SyncChoice.YES, linked);
                    Sync(true);
                });
                Option(GameTool.LS("mr_web_ask_another"), () => { FouruWebsite.Account.SignOut(); LinkAndSync(gone); });
            }
            else Option(GameTool.LS("mr_web_ask_link"), () => LinkAndSync(gone));
            Option(GameTool.LS("mr_web_ask_no"), () => Choose(SyncChoice.NO, null));
            DramaHelper.OpenDrama1(text, options, x =>
            {
                var i = x.id % 10;
                if (ReferenceEquals(Instance, this) && i >= 0 && i < actions.Count) actions[i]();
            });
        }

        /// <summary>The answer of the player kept in the save.</summary>
        public void Choose(string choice, string user)
        {
            Choice = choice;
            ChoiceUser = choice == SyncChoice.YES ? user ?? string.Empty : null;
            _told = null;
            DebugHelper.WriteLine($"MyriadRaces-Website: this save: {choice}");
        }

        //the account linked in the browser (the player's own answer), then this save sent with it
        private void LinkAndSync(bool gone)
        {
            FouruWebsite.Account.RequireLink(new WebAccount.LinkRequest
            {
                Next = CHARACTERS_PAGE,
                TipWhenLinked = false,
                OnLinked = user =>
                {
                    if (!ReferenceEquals(Instance, this)) return; // another save since: it asks for itself
                    if (gone) StartAgain();
                    Choose(SyncChoice.YES, user);
                    Sync(true);
                },
                OnFailed = reason => Tell(LinkFailure(reason)),
            });
        }

        //why the account was not linked
        private static string LinkFailure(string reason) => reason == WebAccount.REASON_STOPPED
            ? GameTool.LS("mr_web_cannot")
            : string.Format(GameTool.LS(reason), FouruWebsite.Account.DisplayName());

        /// <summary>A boss of the game killed in a battle that counts (not a spar, the arena...): written once per boss.</summary>
        public override void OnBattleUnitDie(UnitDie e)
        {
            base.OnBattleUnitDie(e);
            var dead = e?.unit;
            if (dead == null || !dead.IsBoss() || !DungeonHelper.KillCounts(dead) || g.world?.playerUnit == null) return;
            var monst = dead.data?.TryCast<UnitDataMonst>();
            WriteBoss(monst?.unitAttrItem?.id ?? 0, GameTool.LS(dead.data?.name ?? string.Empty));
        }

        /// <summary>A boss killed by the player written in the journal, the first time only (true: written). Public: the tests.</summary>
        public bool WriteBoss(int id, string name)
        {
            if (id == 0 || BossesKilled.Contains(id)) return false;
            BossesKilled.Add(id);
            Add(JournalEntry.BOSS, BossValue(id, name));
            DebugHelper.WriteLine($"MyriadRaces-Website: boss {id} ({name}) written in the journal");
            return true;
        }

        /// <summary>The journal value of a boss: "&lt;id&gt;|&lt;name&gt;" (the name without '|', cut to 40 characters).</summary>
        public static string BossValue(int id, string name)
        {
            var n = (name ?? string.Empty).Replace("|", "/").Trim();
            if (n.Length > 40) n = n.Substring(0, 40);
            return id + "|" + n;
        }

        /// <summary>The race chosen and the breakthroughs since the last entries, written in the journal.</summary>
        public void Track()
        {
            var player = g.world?.playerUnit;
            if (player == null || Journal.IsEmpty) return;
            var race = RaceEvent.GetRaceId(player) ?? string.Empty;
            if (race.Length > 0 && race != LastRace) { LastRace = race; Add(JournalEntry.RACE, race); }
            // a rebirth of Taoist (the grade back to 1): written before the realm it brings
            var rebirths = TaoistBridge.RebirthCount;
            if (LastRebirth == null) LastRebirth = rebirths;
            else if (rebirths > LastRebirth.Value)
            {
                var before = TaoistBridge.RebirthLevel;
                LastRebirth = rebirths;
                Add(JournalEntry.REBIRTH, RebirthValue(rebirths, before > 0 ? before : GradeOf(LastRealm)));
            }
            var realm = RealmOf(player);
            if (realm != LastRealm) { LastRealm = realm; Add(JournalEntry.REALM, realm); }
        }

        private void Add(string kind, string value) => Journal.Add(GameHelper.GetGameYear(), GameHelper.GetGameMonth(), kind, value);

        /// <summary>An awakening of the player's bloodline written in the journal (RaceBloodlineEvent).</summary>
        public void WriteBloodline(string race, int level)
        {
            if (Journal.IsEmpty || string.IsNullOrEmpty(race)) return;
            Add(JournalEntry.BLOODLINE, race + "|" + level);
        }

        /// <summary>The journal value of a rebirth: "&lt;rebirth count&gt;|&lt;the grade before it&gt;".</summary>
        public static string RebirthValue(int count, int grade) => count + "|" + grade;

        /// <summary>The grade of a realm "grade.phase" (0: none).</summary>
        public static int GradeOf(string realm)
        {
            var dot = (realm ?? string.Empty).IndexOf('.');
            return dot > 0 && int.TryParse(realm.Substring(0, dot), out var g) ? g : 0;
        }

        public static string RealmOf(WorldUnitBase wunit) => CharacterCode.Realm(wunit.GetGradeLvl(), wunit.GetPhaseLvl());

        /// <summary>The character code of this save now (the journal brought up to date first).</summary>
        public CharacterCode MakeCode(bool withBag = true)
        {
            Track();
            var player = g.world.playerUnit;
            return new CharacterCode
            {
                Mod = ModConst.MYRIAD_RACES_VERSION,
                SaveId = SaveId,
                Linked = Linked,
                Name = CharacterCode.Cut(player.GetName()),
                Race = RaceEvent.GetRaceId(player) ?? string.Empty,
                Grade = player.GetGradeLvl(),
                Phase = player.GetPhaseLvl(),
                Year = GameHelper.GetGameYear(),
                Month = GameHelper.GetGameMonth(),
                Mods = LoadedMods(),
                Journal = Journal.Pending(),
                Nonce = Journal.Nonce,
                // the state of the character (not in the chain); the bag left out when a website refused a code that big
                State = StateOf(player, withBag),
                Arts = ArtNames(player),
                Achievements = AchievementHelper.All().Where(d => d.ModId == RaceAchievements.MOD && AchievementHelper.IsUnlocked(d.Id))
                    .Select(d => RaceAchievements.ShortId(d.Id)).Where(x => x != null).ToList(),
                Bloodline = BloodOf(player),
                Fortune = RaceFortuneEvent.Instance == null || RaceFortuneEvent.Instance.Year < 0 ? null : RaceFortuneEvent.Tiers(),
                Signatures = SignaturesOf(),
            };
        }

        //the folders of the manifests of the last code (SHA-256 -> folder of the mod): the ones the website asks are sent
        private static readonly Dictionary<string, string> _manifestFolders = new Dictionary<string, string>();

        /// <summary>The checks of the signed mods (ModLib ModSignatureHelper): verdict and the hash of the manifest of each.</summary>
        public static List<CharacterCode.SignatureRef> SignaturesOf()
        {
            var rs = new List<CharacterCode.SignatureRef>();
            try
            {
                foreach (var info in ModSignatureHelper.Mods.OrderBy(x => x.ModId, StringComparer.Ordinal))
                {
                    var sha = string.Empty;
                    try
                    {
                        var path = string.IsNullOrEmpty(info.Folder) ? null : Path.Combine(info.Folder, ModSignatureHelper.MANIFEST_FILE);
                        if (path != null && File.Exists(path))
                        {
                            sha = ModSignatureHelper.Sha256Hex(File.ReadAllBytes(path));
                            lock (_manifestFolders) _manifestFolders[sha] = info.Folder;
                        }
                    }
                    catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Website: manifest of {info.ModId} not read: {ex.Message}"); }
                    rs.Add(new CharacterCode.SignatureRef
                    {
                        Id = info.ModId,
                        Verdict = ModSignatureHelper.VerdictOf(info.ModId).ToString().ToLowerInvariant(),
                        Manifest = sha,
                    });
                }
            }
            catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Website: signatures not read: {ex.Message}"); }
            return rs;
        }

        /// <summary>The path of the manifests of signed mods sent to the website (it checks their signature itself).</summary>
        public const string MANIFESTS_PATH = "tol/v1/signatures";

        //the manifests sent in this game session (each once), and a sync to make again once they were taken
        private static readonly HashSet<string> _manifestsSent = new HashSet<string>();
        private static volatile bool _resync;

        /// <summary>
        /// Sends the manifests the website asked (ModSignature.json as it is, in base64, with its ModSignature.sig), each
        /// once a game session, on a thread; then the character is synced again (its signatures counted then). False:
        /// nothing to send.
        /// </summary>
        public static bool SendManifests(IEnumerable<string> asked)
        {
            var list = new List<object>();
            foreach (var sha in asked ?? Enumerable.Empty<string>())
            {
                if (!_manifestsSent.Add(sha)) continue;
                string folder;
                lock (_manifestFolders) if (!_manifestFolders.TryGetValue(sha, out folder)) continue;
                try
                {
                    var bytes = File.ReadAllBytes(Path.Combine(folder, ModSignatureHelper.MANIFEST_FILE));
                    var sig = Path.Combine(folder, ModSignatureHelper.SIGNATURE_FILE);
                    if (ModSignatureHelper.Sha256Hex(bytes) != sha || !File.Exists(sig)) continue;
                    list.Add(new { Manifest = Convert.ToBase64String(bytes), Signature = File.ReadAllText(sig).Trim() });
                }
                catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Website: manifest {sha} not sent: {ex.Message}"); }
            }
            if (list.Count == 0) return false;
            var json = JsonConvert.SerializeObject(new { manifests = list });
            DebugHelper.WriteLine($"MyriadRaces-Website: {list.Count} manifest(s) sent");
            Task.Run(() =>
            {
                var r = FouruWebsite.Account.PostJson(MANIFESTS_PATH, json, WEBSITE_CLIENT);
                DebugHelper.WriteLine($"MyriadRaces-Website: manifests HTTP {r.Status}");
                // synced again even when refused: the website asks the same ones again, not sent twice, so the answer is told
                _resync = true;
            });
            return true;
        }

        /// <summary>The names of the forged martial arts of a unit (Dao of Creation; empty: none or not ready).</summary>
        public static List<string> ArtNames(WorldUnitBase w)
        {
            try
            {
                return DocBridge.ArtsOf(w.GetUnitId()).Select(DocBridge.BookName).Where(x => !string.IsNullOrWhiteSpace(x))
                    .Select(CharacterCode.Cut).Distinct().Take(CharacterCode.MAX_ARTS).ToList();
            }
            catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Website: arts not read: {ex.Message}"); return new List<string>(); }
        }

        /// <summary>The bloodline of a unit for its code (null: none yet).</summary>
        public static CharacterCode.BloodCode BloodOf(WorldUnitBase w)
        {
            var s = RaceBloodlineEvent.Of(w.GetUnitId());
            if (s == null) return null;
            var c = RaceBloodlineEvent.Conf;
            return new CharacterCode.BloodCode
            {
                Level = c.LevelOf(s.Points),
                Points = s.Points,
                Foreign = s.Foreign.Where(x => c.TierOf(x.Value) > 0).ToDictionary(x => x.Key, x => c.TierOf(x.Value)),
                Impurity = (int)Math.Round(s.Impurity),
                Devoured = s.Devoured,
                Inherited = w.IsPlayer() ? RaceBloodlineEvent.Instance?.Inherited ?? 0 : 0,
            };
        }

        private static readonly Regex WORKSHOP_ID = new Regex(@"[\\/]1468810[\\/](\d+)[\\/]", RegexOptions.Compiled);

        /// <summary>The loaded mods: soleID and Workshop id (from the folder of the mod, "" when not a Workshop one).</summary>
        public static List<CharacterCode.ModRef> LoadedMods()
        {
            var rs = new List<CharacterCode.ModRef>();
            foreach (var mod in g.mod.allModPaths)
            {
                if (!g.mod.IsLoadMod(mod.t1)) continue;
                var workshop = string.Empty;
                try { var m = WORKSHOP_ID.Match(AssemblyHelper.GetModPathRootFolderAssembly(mod.t1) ?? string.Empty); if (m.Success) workshop = m.Groups[1].Value; }
                catch (Exception) { workshop = string.Empty; }
                // its name and version: the project of the mod editor (ModProject.cache)
                string name = null, version = null;
                try
                {
                    var project = g.mod.GetModProjectData(mod.t1);
                    name = string.IsNullOrWhiteSpace(project?.name) ? null : CharacterState.Cut(project.name.Trim(), CharacterState.MAX_NAME);
                    version = string.IsNullOrWhiteSpace(project?.ver) ? null : CharacterState.Cut(project.ver.Trim(), CharacterState.MAX_KEY);
                }
                catch (Exception) { name = version = null; }
                rs.Add(new CharacterCode.ModRef { Id = mod.t1, Workshop = workshop, Name = name, Version = version });
            }
            return rs;
        }

        // ------------------------------------------------------------------ sync

        /// <summary>The code copied to the clipboard (for the website's form, or to keep).</summary>
        public void CopyCode()
        {
            LastCode = MakeCode().Encode();
            try { GUIUtility.systemCopyBuffer = LastCode; } catch (Exception ex) { DebugHelper.WriteLine(ex); }
        }

        /// <summary>The path of the sync, after the address of the API (/api/integrate).</summary>
        public const string SYNC_PATH = "tol/v1/characters/sync";

        /// <summary>The page of the website shown once the account is linked from "Sync now": the characters of the account.</summary>
        public const string CHARACTERS_PAGE = "/tol/characters";

        /// <summary>Myriad Races on the website (header X-Fouru-Mod: the website checks its permissions).</summary>
        public const string WEBSITE_CLIENT = "tol/myriad-races@" + ModConst.MYRIAD_RACES_VERSION;

        //the sync on its way is silent (the monthly one): its success is not told, a failure once (not one that passes)
        private static bool _silent;

        //the save and the account of the sync on its way: its answer is for them only
        private static WebsiteEvent _syncOwner;
        private static string _syncUser;

        //the failure of the monthly syncs told last (null: none): the same one is not told every month
        private string _told;

        /// <summary>Sends the code (a thread: the game is not held); the answer is applied by OnTimeUpdate200ms.
        /// <paramref name="silent"/>: a success not told (the monthly sync).</summary>
        public bool Sync(bool silent = false, bool withBag = true)
        {
            if (Syncing || !FouruWebsite.Account.CanSync) return false;
            _silent = silent;
            _withBag = withBag;
            _syncOwner = this;
            _syncUser = LinkedUser;
            var made = MakeCode(withBag);
            _lastState = made.State;
            var code = made.Encode();
            LastCode = code;
            Syncing = true;
            DebugHelper.WriteLine($"MyriadRaces-Website: sync to {FouruWebsite.Account.BaseUrl()}/{SYNC_PATH} ({Journal.Pending().Count} entries)");
            var json = JsonConvert.SerializeObject(new { code });
            Task.Run(() =>
            {
                var reply = FouruWebsite.Account.PostJson(SYNC_PATH, json, WEBSITE_CLIENT);
                _arrived = WebsiteAnswer.Read(reply.Status, reply.Body);
            });
            return true;
        }

        /// <summary>The answer of a sync, on the main thread: the journal in step, the player told.</summary>
        [ErrorIgnore]
        public override void OnTimeUpdate200ms()
        {
            base.OnTimeUpdate200ms();
            IconUpload.Tick();
            TickPortrait();
            if (_resync && !Syncing)
            {
                _resync = false;
                if (SameSync()) Sync(_silent, _withBag);
            }
            var a = _arrived;
            if (a == null) return;
            _arrived = null;
            // another save (or this one loaded again) since: not its answer, the next sync sends the same entries again
            if (!ReferenceEquals(_syncOwner, this)) { Syncing = false; return; }
            Apply(a);
        }

        //the sync goes on (sent again at once): still this save and the account it started with
        private bool SameSync() => ReferenceEquals(_syncOwner, this) && LinkedUser != null && SyncChoice.SameUser(_syncUser, LinkedUser);

        /// <summary>An answer applied (public: the tests give one). A journal gap is sent again once, at once.</summary>
        public void Apply(WebsiteAnswer a)
        {
            Syncing = false;
            // no answer because the website signed the account out (the keys refused): said so
            if (a.Result == WebsiteAnswer.UNREACHABLE && !FouruWebsite.Account.IsLinked) a.Result = WebsiteAnswer.TOKEN;
            LastAnswer = a;
            LastResult = a.Result;
            LastResultAt = DateTime.Now;
            LastMax = a.Max;
            var gone = SyncChoice.IsGone(a, Journal);
            var inStep = Journal.Apply(a);
            DebugHelper.WriteLine($"MyriadRaces-Website: answer {a.Result}{(a.Reason == null ? "" : " (" + a.Reason + ")")} (HTTP {a.Status}, acked {a.Acked}, in step {inStep})");
            if (a.Result == WebsiteAnswer.OK)
            {
                Url = a.Url;
                Verified = a.Verified;
                SyncedUser = _syncUser;
                _told = null;
                if (!string.IsNullOrEmpty(a.Id)) WebsiteId = a.Id;
                if (a.FactionGiven) SetFaction(a.Faction);
                // manifests of signed mods the website does not know yet: sent, then the character again (told then)
                if (a.Manifests.Count > 0 && SendManifests(a.Manifests)) return;
                // a newer website (it gives the id): the portrait when it changed or the website has none (it keeps one a
                // year), the icons it lacks; an older website refuses them for a character not Verified (403: logged only)
                if (a.Portrait == false) PortraitHash = null;
                if (!string.IsNullOrEmpty(a.Id))
                {
                    if (!_silent) { ResetPortraitPause(); IconUpload.Forget(); }
                    SendPortrait();
                    IconUpload.Start(_lastState, WEBSITE_CLIENT);
                }
            }
            else if (gone)
            {
                // deleted on the website. Of the account before, and the player chose another one since: sent as a new
                // character of that one; else the player is asked first (it may have been deleted on purpose)
                if (!string.IsNullOrEmpty(SyncedUser) && !SyncChoice.SameUser(SyncedUser, _syncUser) && SameSync())
                {
                    StartAgain();
                    if (Sync(_silent, _withBag)) return;
                }
                else if (!NoAsk)
                {
                    if (WindowOpen()) CloseWindow();
                    QueueAsk(true);
                    return;
                }
            }
            else if (a.Result == WebsiteAnswer.JOURNAL_GAP && inStep && SameSync() && Sync(_silent, _withBag)) return;
            // an older website takes codes of 64 KiB only: sent again at once without the bag
            else if (a.Result == WebsiteAnswer.INVALID_CODE && a.Reason == "too_big" && _withBag && SameSync() && Sync(_silent, false)) return;
            if (a.Result == WebsiteAnswer.BUSY) _autoAfter = DateTime.UtcNow.AddSeconds(BUSY_SECONDS);
            if (_silent)
            {
                if (a.Result == WebsiteAnswer.OK || SyncChoice.IsQuiet(a.Result) || _told == a.Result) return;
                _told = a.Result;
            }
            var text = a.Result == WebsiteAnswer.OK
                ? LocalTextHelper.LSF("mr_web_synced", GameTool.LS(a.Verified ? "mr_web_verified" : "mr_web_unverified"), a.Url ?? string.Empty)
                : ErrorText(a.Result, a.Max);
            Tell(text);
        }

        /// <summary>The faction the website told (null: none): a tip when it changed (joined, left, a new title).</summary>
        public void SetFaction(Faction f)
        {
            var before = Faction;
            Faction = f;
            if (f != null && (before == null || before.Id != f.Id || before.Title != f.Title))
                UITipItem.AddTip(LocalTextHelper.LSF("mr_web_faction_joined", f.Name, f.Title ?? "-"));
            else if (f == null && before != null)
                UITipItem.AddTip(LocalTextHelper.LSF("mr_web_faction_left", before.Name));
            if (f != null) AchievementHelper.CheckAll();
        }

        /// <summary>The text of a failed sync (<paramref name="max"/>: the characters the account may have).</summary>
        public static string ErrorText(string result, int max) =>
            result == WebsiteAnswer.TOO_MANY ? LocalTextHelper.LSF("mr_web_err_too_many", max) : GameTool.LS(ErrorKey(result));

        /// <summary>The text key of a failed sync.</summary>
        public static string ErrorKey(string result)
        {
            switch (result)
            {
                case WebsiteAnswer.JOURNAL_GAP: return "mr_web_err_journal_gap";
                case WebsiteAnswer.SAVE_TAKEN: return "mr_web_err_save_taken";
                case WebsiteAnswer.INVALID_CODE: return "mr_web_err_invalid_code";
                case WebsiteAnswer.TOKEN: return "mr_web_err_token";
                case WebsiteAnswer.UNREACHABLE: return "mr_web_err_unreachable";
                case WebsiteAnswer.TOO_MANY: return "mr_web_err_too_many";
                case WebsiteAnswer.PERMISSION: return "mr_web_err_permission";
                case WebsiteAnswer.OUTDATED: return "mr_web_err_outdated";
                case WebsiteAnswer.BUSY: return "mr_web_err_busy";
                default: return "mr_web_err_error";
            }
        }

        // ------------------------------------------------------------------ window

        /// <summary>The website window (null: closed). Tests.</summary>
        public static UICustom2 Window { get; private set; }

        /// <summary>
        /// The website window of the character (in a game): save id, linked at birth or late, entries waiting, its page, the
        /// account linked, the choice of the save, the last sync; Copy the code, Auto sync (the question again), Sync now (not
        /// linked: the account linked straight in the browser first, WebAccount.RequireLink;
        /// no window describing the website, no "linked" notice, a failed link told).
        /// </summary>
        public static void OpenWindow()
        {
            if (Instance == null || g.world?.playerUnit == null) return;
            UICustom2.WhenFree(() =>
            {
                var title = GameTool.LS("mr_web_title");
                Window = new UICustom2(title, string.Empty, () => { Window = null; _windowResult = null; });
                try
                {
                    ShowTitle(Window, title);
                    BuildWindow(Window, Instance);
                }
                catch (Exception ex) { DebugHelper.WriteLine(ex); }
            });
        }

        //the line of result of the open website window (null: closed)
        private static Action<string> _windowResult;

        //the title shown whole: the title text of the small window is narrow (the game wraps it, then cuts what does not fit)
        private static void ShowTitle(UICustom2 ui, string title)
        {
            foreach (var t in ui.UI.GetComponentsInChildren<UnityEngine.UI.Text>(true))
            {
                if (t.text != title) continue;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.verticalOverflow = VerticalWrapMode.Overflow;
            }
        }

        /// <summary>The save id shortened for the window (its first 8 characters).</summary>
        public static string ShortId(string saveId) => string.IsNullOrEmpty(saveId) || saveId.Length <= 8 ? saveId ?? string.Empty : saveId.Substring(0, 8);

        //a small window (UICustom2): the intro, the character, its page, the accounts, the three buttons, one line of result under them
        private static void BuildWindow(UICustom2 ui, WebsiteEvent me)
        {
            float left = ui.MinWidth + 10f, right = ui.MaxWidth - 10f, top = ui.MinHeight - 4f;
            var width = right - left;
            var cx = (left + right) / 2f;
            var brown = new Color(0.35f, 0.24f, 0.13f);
            UIItemText Line(float y0, string text, int size, float height)
            {
                var t = ui.AddText(cx, y0 - height / 2f, text);
                t.Align(TextAnchor.UpperLeft, VerticalWrapMode.Overflow, HorizontalWrapMode.Wrap).Format(brown, size);
                t.Item.rectTransform.sizeDelta = new Vector2(width, height);
                return t;
            }
            var y = top;
            Line(y, GameTool.LS("mr_web_intro"), 13, 50f);
            y -= 52f;
            Line(y, LocalTextHelper.LSF("mr_web_character", ShortId(me.SaveId), GameTool.LS(me.Linked == CharacterCode.LINKED_BIRTH ? "mr_web_linked_birth" : "mr_web_linked_late"), me.Journal.Entries.Count), 13, 20f);
            y -= 20f;
            if (!string.IsNullOrEmpty(me.Url))
            {
                Line(y, LocalTextHelper.LSF("mr_web_page", me.Url, GameTool.LS(me.Verified ? "mr_web_verified" : "mr_web_unverified")), 13, 20f);
                y -= 20f;
            }
            if (me.Faction != null)
            {
                Line(y, LocalTextHelper.LSF("mr_web_faction", me.Faction.Name, me.Faction.Title ?? "-"), 13, 20f);
                y -= 20f;
            }
            var linked = LinkedUser;
            Line(y, linked == null ? GameTool.LS("mr_web_account_none") : LocalTextHelper.LSF("mr_web_account", linked), 13, 20f);
            y -= 20f;
            Line(y, me.Choice == SyncChoice.YES ? LocalTextHelper.LSF("mr_web_choice_yes", me.ChoiceUser)
                : GameTool.LS(me.Choice == SyncChoice.NO ? "mr_web_choice_no" : "mr_web_choice_none"), 13, 20f);
            y -= 20f;
            y -= 20f;
            // the result of a button, one line under the buttons (replaced by the next one)
            UIItemText result = null;
            var resultY = y - 24f;
            void Result(string text)
            {
                if (result == null) result = Line(resultY, text, 13, 36f);
                else result.Set(text);
            }
            _windowResult = Result;
            // the last sync (the monthly ones tell nothing by themselves)
            if (me.LastResult != null)
                Result(LocalTextHelper.LSF("mr_web_last", me.LastResultAt?.ToString("yyyy-MM-dd HH:mm") ?? "-", me.LastResult == WebsiteAnswer.OK ? GameTool.LS("mr_web_last_ok") : ErrorText(me.LastResult, me.LastMax)));
            // the website not open yet (no address): said at once, no link, no call
            if (!FouruWebsite.Account.IsOpen)
                Result(string.Format(GameTool.LS(WebAccount.TXT_ERR_NOT_OPEN), FouruWebsite.Account.DisplayName()));
            var bw = Math.Min(150f, (width - 20f) / 3f);
            ui.AddButton(cx - bw - 10f, y, () => { me.CopyCode(); Result(GameTool.LS("mr_web_copied")); }, GameTool.LS("mr_web_copy"))
                .Size(bw, 32f).Align(TextAnchor.MiddleCenter);
            ui.AddButton(cx, y, () =>
            {
                if (!FouruWebsite.Account.IsOpen || !FouruWebsite.Account.SyncOn) { Result(GameTool.LS("mr_web_cannot")); return; }
                CloseWindow();
                me.Ask();
            }, GameTool.LS("mr_web_change")).Size(bw, 32f).Align(TextAnchor.MiddleCenter);
            ui.AddButton(cx + bw + 10f, y, () =>
            {
                // the save is another account's: asked, never sent to the wrong one
                if (me.NextStep == SyncChoice.Next.AskOther) { CloseWindow(); me.Ask(); return; }
                if (!FouruWebsite.Account.IsLinked)
                {
                    // the account is needed only now: linked straight in the browser (no window of the game, ModLib 2.4.8),
                    // then the character sent as usual (no "linked" notice); a failed link is told here (in the window when it
                    // is still open, else in the game's text window)
                    FouruWebsite.Account.RequireLink(new WebAccount.LinkRequest
                    {
                        Next = CHARACTERS_PAGE,
                        TipWhenLinked = false,
                        OnWaiting = (url, code) => Result(GameTool.LS("mr_web_linking")),
                        OnLinked = user => me.Sync(),
                        OnFailed = reason =>
                        {
                            var text = LinkFailure(reason);
                            if (WindowOpen()) Result(text); else Tell(text);
                        },
                    });
                    return;
                }
                var started = me.Sync();
                Result(GameTool.LS(started ? "mr_web_sending" : "mr_web_cannot"));
            }, GameTool.LS("mr_web_sync")).Size(bw, 32f).Align(TextAnchor.MiddleCenter);
        }

        //the website window and the character window under it closed (the question opens on the map)
        private static void CloseWindow()
        {
            Window = null;
            _windowResult = null;
            g.ui.CloseUI(UIType.TextInfo);
            g.ui.CloseUI(UIType.PlayerInfo);
        }

        /// <summary>A message of the website (a result, a failed link or sync): in the website window when it is open, else
        /// in the game's text window.</summary>
        private static void Tell(string text)
        {
            // the website window open: the line of its result; else the game's text window
            if (WindowOpen() && _windowResult != null) { _windowResult(text); return; }
            UICustom2.WhenFree(() => g.ui.OpenUISafe<UITextInfo>(UIType.TextInfo).InitData(GameTool.LS("mr_web_title"), text));
        }

        /// <summary>The website window is shown (closed by its button or by the game: false).</summary>
        public static bool WindowOpen()
        {
            try { return Window != null && Window.UI != null && Window.UI.gameObject != null && Window.UI.gameObject.activeInHierarchy; }
            catch { return false; }
        }

        /// <summary>Place of the Website button: on the bottom edge of the scroll of the character window, at its right (UI
        /// units from the close button: under Taoist's stats, clear of its buttons on the top edge). Same size and spacing
        /// as Taoist's buttons on the top edge (170 x 32, 185 apart): under its Damage Calc button.</summary>
        public const float WEBSITE_BUTTON_DX = -190f, WEBSITE_BUTTON_DY = -760f, BUTTON_W = 170f, BUTTON_H = 32f, BUTTON_STEP = 185f;

        /// <summary>The "Website" button of the player's character window.</summary>
        public override void OnOpenUIEnd(OpenUIEnd e)
        {
            base.OnOpenUIEnd(e);
            if (e.uiType.uiName != UIType.PlayerInfo.uiName) return;
            var cover = new UICover<UIPlayerInfo>(e.ui);
            if (cover.UI?.unit == null || !cover.UI.unit.IsPlayer()) return;
            // on the bottom edge of the scroll, at its right (the top edge holds Taoist's buttons)
            var close = cover.UI.btnClose;
            cover.AddButton(0, 0, OpenWindow, GameTool.LS("mr_web_btn")).Size(BUTTON_W, BUTTON_H)
                .SetParentTransform(close.transform.parent).Pos(close, WEBSITE_BUTTON_DX, WEBSITE_BUTTON_DY);
        }
    }
}
