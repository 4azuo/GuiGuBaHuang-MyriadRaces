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
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;

namespace MOD_tzPClH.Mod
{
    /// <summary>
    /// The character of this save on the website (phase 2, docs/MyriadRaces/04-Website-Sync.md): the save id, the progress
    /// journal (hash chain: born / linked, race, realm), the character code "MR1:" and the sync. The website window
    /// (button of the character window): the character, copy the code, sync now. The account is the one linked in ModLib,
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

        /// <summary>The page of the character on the website (from the last sync).</summary>
        public string Url { get; set; }

        /// <summary>The website marks this character Verified (last sync).</summary>
        public bool Verified { get; set; }

        /// <summary>The bosses of the game the player has killed (BattleUnitAttr ids): each written once in the journal.</summary>
        public List<int> BossesKilled { get; set; } = new List<int>();

        /// <summary>The options of the website (ModConf/mr_options.json).</summary>
        public static ModStts._Website Options => ModMain.ModObj?.ModSettings?.Website ?? new ModStts._Website();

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
            if (Journal.IsEmpty)
            {
                var isNew = (g.world.run?.roundMonth ?? 0) == 0;
                Linked = isNew ? CharacterCode.LINKED_BIRTH : CharacterCode.LINKED_LATE;
                LastRace = RaceEvent.GetRaceId(player) ?? string.Empty;
                LastRealm = RealmOf(player);
                Add(isNew ? JournalEntry.BORN : JournalEntry.LINKED, isNew ? LastRace : LastRealm);
                DebugHelper.WriteLine($"MyriadRaces-Website: journal started ({Linked}), save {SaveId}");
            }
            Track();
        }

        public override void OnMonthly()
        {
            base.OnMonthly();
            Track();
        }

        /// <summary>Once a game year: the character sent silently when the player turned the yearly sync on and the account
        /// is linked (never a link from here: no browser opened by a game year).</summary>
        public override void OnYearly()
        {
            base.OnYearly();
            if (!Options.YearlySync || !FouruWebsite.Account.CanSync) return;
            if (Sync(true)) DebugHelper.WriteLine("MyriadRaces-Website: yearly sync");
        }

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
            var realm = RealmOf(player);
            if (realm != LastRealm) { LastRealm = realm; Add(JournalEntry.REALM, realm); }
        }

        private void Add(string kind, string value) => Journal.Add(GameHelper.GetGameYear(), GameHelper.GetGameMonth(), kind, value);

        public static string RealmOf(WorldUnitBase wunit) => CharacterCode.Realm(wunit.GetGradeLvl(), wunit.GetPhaseLvl());

        /// <summary>The character code of this save now (the journal brought up to date first).</summary>
        public CharacterCode MakeCode()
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
                rs.Add(new CharacterCode.ModRef { Id = mod.t1, Workshop = workshop });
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

        //the sync on its way is silent (the yearly one): its success is not told, a failure is
        private static bool _silent;

        /// <summary>Sends the code (a thread: the game is not held); the answer is applied by OnTimeUpdate200ms.
        /// <paramref name="silent"/>: a success not told (the yearly sync).</summary>
        public bool Sync(bool silent = false)
        {
            if (Syncing || !FouruWebsite.Account.CanSync) return false;
            _silent = silent;
            var code = MakeCode().Encode();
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
            var a = _arrived;
            if (a == null) return;
            _arrived = null;
            Apply(a);
        }

        /// <summary>An answer applied (public: the tests give one). A journal gap is sent again once, at once.</summary>
        public void Apply(WebsiteAnswer a)
        {
            Syncing = false;
            LastAnswer = a;
            var inStep = Journal.Apply(a);
            DebugHelper.WriteLine($"MyriadRaces-Website: answer {a.Result}{(a.Reason == null ? "" : " (" + a.Reason + ")")} (HTTP {a.Status}, acked {a.Acked}, in step {inStep})");
            if (a.Result == WebsiteAnswer.OK)
            {
                Url = a.Url;
                Verified = a.Verified;
            }
            else if (a.Result == WebsiteAnswer.JOURNAL_GAP && inStep && Sync(_silent)) return;
            if (a.Result == WebsiteAnswer.OK && _silent) return;
            var text = a.Result == WebsiteAnswer.OK
                ? LocalTextHelper.LSF("mr_web_synced", GameTool.LS(a.Verified ? "mr_web_verified" : "mr_web_unverified"), a.Url ?? string.Empty)
                : GameTool.LS(ErrorKey(a.Result));
            Tell(text);
        }

        /// <summary>The text of a failed sync.</summary>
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
        public static UICustom1 Window { get; private set; }

        /// <summary>
        /// The website window of the character (in a game): save id, linked at birth or late, entries waiting, its page;
        /// Copy the code, Sync now (not linked: the account linked straight in the browser first, WebAccount.RequireLink;
        /// no window describing the website, no "linked" notice, a failed link told).
        /// </summary>
        public static void OpenWindow()
        {
            if (Instance == null || g.world?.playerUnit == null) return;
            UICustom1.WhenFree(() =>
            {
                Window = new UICustom1(GameTool.LS("mr_web_title"), string.Empty, () => Window = null);
                try { BuildWindow(Window, Instance); }
                catch (Exception ex) { DebugHelper.WriteLine(ex); }
            });
        }

        private static void BuildWindow(UICustom1 ui, WebsiteEvent me)
        {
            float left = ui.MinWidth + 30f, right = ui.MaxWidth - 30f, top = ui.MinHeight - 20f;
            var width = right - left;
            var cx = (left + right) / 2f;
            var brown = new Color(0.35f, 0.24f, 0.13f);
            UIItemText Line(float y0, string text, int size = 16)
            {
                var t = ui.AddText(cx, y0, text);
                t.Align(TextAnchor.MiddleLeft, VerticalWrapMode.Overflow, HorizontalWrapMode.Wrap).Format(brown, size);
                t.Item.rectTransform.sizeDelta = new Vector2(width, 26f);
                return t;
            }
            var y = top;
            Line(y, GameTool.LS("mr_web_intro"), 15);
            y -= 60f;
            Line(y, LocalTextHelper.LSF("mr_web_character", me.SaveId, GameTool.LS(me.Linked == CharacterCode.LINKED_BIRTH ? "mr_web_linked_birth" : "mr_web_linked_late"), me.Journal.Entries.Count), 15);
            y -= 30f;
            if (!string.IsNullOrEmpty(me.Url))
            {
                Line(y, LocalTextHelper.LSF("mr_web_page", me.Url, GameTool.LS(me.Verified ? "mr_web_verified" : "mr_web_unverified")), 15);
                y -= 30f;
            }
            y -= 16f;
            ui.AddButton(left + 95f, y, () => { me.CopyCode(); Line(y - 36f, GameTool.LS("mr_web_copied"), 14); }, GameTool.LS("mr_web_copy"))
                .Size(180f, 36f).Align(TextAnchor.MiddleCenter);
            ui.AddButton(left + 295f, y, () =>
            {
                if (!FouruWebsite.Account.IsLinked)
                {
                    // the account is needed only now: linked straight in the browser (no window of the game, ModLib 2.4.8),
                    // then the character sent as usual (no "linked" notice); a failed link is told, as a failed sync is
                    FouruWebsite.Account.RequireLink(new WebAccount.LinkRequest
                    {
                        Next = CHARACTERS_PAGE,
                        TipWhenLinked = false,
                        OnWaiting = (url, code) => Line(y - 36f, GameTool.LS("mr_web_linking"), 14),
                        OnLinked = user => me.Sync(),
                        OnFailed = reason => Tell(reason == WebAccount.REASON_STOPPED
                            ? GameTool.LS("mr_web_cannot")
                            : string.Format(GameTool.LS(reason), FouruWebsite.Account.DisplayName())),
                    });
                    return;
                }
                var started = me.Sync();
                Line(y - 36f, GameTool.LS(started ? "mr_web_sending" : "mr_web_cannot"), 14);
            }, GameTool.LS("mr_web_sync")).Size(180f, 36f).Align(TextAnchor.MiddleCenter);
        }

        //the yearly sync option as last seen (null: not read yet): turned on by the player, the account is linked then
        private static bool? _yearlySeen;

        /// <summary>
        /// Every second (UITitleScreenEvent, title screen and game): when the player has just turned the yearly sync on (S&amp;M
        /// Configs) and the account is not linked, the account is linked straight in the browser (that is the player's own
        /// action); once linked, nothing is told (in a game the character is sent at once, silently); a failed link is told
        /// and the option stays on (turn it off and on to try again). Public: the tests call it.
        /// </summary>
        public static void WatchOptions()
        {
            var on = Options.YearlySync;
            var was = _yearlySeen;
            _yearlySeen = on;
            if (was != false || !on || FouruWebsite.Account.IsLinked) return;
            FouruWebsite.Account.RequireLink(new WebAccount.LinkRequest
            {
                Next = CHARACTERS_PAGE,
                TipWhenLinked = false,
                OnLinked = user => Instance?.Sync(true),
                OnFailed = reason => Tell(reason == WebAccount.REASON_STOPPED
                    ? GameTool.LS("mr_web_cannot")
                    : string.Format(GameTool.LS(reason), FouruWebsite.Account.DisplayName())),
            });
        }

        /// <summary>Tests: the option seen again from scratch (no link at the next WatchOptions).</summary>
        public static void ResetOptionsWatch() => _yearlySeen = null;

        /// <summary>A message of the website in the game's text window (a failed link or sync).</summary>
        private static void Tell(string text) =>
            UICustom1.WhenFree(() => g.ui.OpenUISafe<UITextInfo>(UIType.TextInfo).InitData(GameTool.LS("mr_web_title"), text));

        /// <summary>Place of the Website button: right of the close button of the character window (UI units).</summary>
        public const float WEBSITE_BUTTON_DX = -800f;

        /// <summary>The "Website" button of the player's character window.</summary>
        public override void OnOpenUIEnd(OpenUIEnd e)
        {
            base.OnOpenUIEnd(e);
            if (e.uiType.uiName != UIType.PlayerInfo.uiName) return;
            var cover = new UICover<UIPlayerInfo>(e.ui);
            if (cover.UI?.unit == null || !cover.UI.unit.IsPlayer()) return;
            // on the top edge of the scroll, left of Taoist's buttons (Constitutions at -620 of the close button)
            var close = cover.UI.btnClose;
            cover.AddButton(0, 0, OpenWindow, GameTool.LS("mr_web_btn")).Size(140, 32)
                .SetParentTransform(close.transform.parent).Pos(close, WEBSITE_BUTTON_DX, 0);
        }
    }
}
