using MOD_tzPClH.Helper;
using MOD_tzPClH.Object;
using ModLib.Helper;
using ModLib.Object;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MOD_tzPClH.Mod
{
    /// <summary>
    /// The Connect window (button of the character window), a painted screen (DuskScreen):
    /// - left: the character of this save (its race, realm, date), the account linked, the choice of the save, the last sync,
    ///   its page;
    /// - right: the characters of the account on the website (race, realm, date, last sync), each with a button to put this
    ///   save in its place, asked again before; no account linked: a button to link one, straight in the browser;
    /// - under them: copy the code, auto sync (the question again), sync now, the visitors (WebsiteEvent.Visitors), the data sent and received (WebsiteEvent.Data), close.
    /// </summary>
    public partial class WebsiteEvent
    {
        /// <summary>The window (null: closed). Tests.</summary>
        public static UICustom1 Window { get; private set; }

        /// <summary>Characters on one page of the list.</summary>
        public const int ROWS = 5;

        /// <summary>The Replace button of each character shown, the button that confirms it (tests).</summary>
        public static Dictionary<string, UIItemButton> ReplaceButtons { get; } = new Dictionary<string, UIItemButton>();
        public static UIItemButton ConfirmButton { get; private set; }
        public static UIItemButton CloseButton { get; private set; }

        private static int _page;
        private static AccountCharacters.Item _asked;   // the character the player is asked about
        private static string _result;                  // the line above the buttons
        private static UIItemText _resultText;

        /// <summary>Opens the window (in a game), after a window of its type open now; the characters of the account asked.</summary>
        public static void OpenWindow()
        {
            if (Instance == null || g.world?.playerUnit == null) return;
            UICustom1.WhenFree(() =>
            {
                _page = 0;
                _asked = null;
                _result = null;
                ShowCharacters();
                Window = new UICustom1(GameTool.LS("mr_web_title"));
                LoadCharacters();
                Refresh();
            });
        }

        /// <summary>The window is shown (closed by its button or by the game: false).</summary>
        public static bool WindowOpen()
        {
            try { return Window != null && Window.UI != null && Window.UI.gameObject != null && Window.UI.gameObject.activeInHierarchy; }
            catch { return false; }
        }

        //the window drawn again in place (nothing when closed)
        private static void Refresh()
        {
            if (!WindowOpen() || Instance == null) return;
            try
            {
                Window.Clear();
                Build(new DuskScreen(Window), Instance);
            }
            catch (Exception ex) { DebugHelper.WriteLine(ex); }
        }

        private static void Result(string text)
        {
            _result = text;
            if (WindowOpen()) _resultText?.Set(text ?? string.Empty);
        }

        /// <summary>A realm in the language of the game ("Golden Core Early"); the numbers when the game does not know it.</summary>
        public static string RealmName(int grade, int phase)
        {
            foreach (var x in g.conf.roleGrade._allConfList.ToArray())
                if (x.grade == grade && x.phase == phase) return (GameTool.LS(x.gradeName) + " " + GameTool.LS(x.phaseName)).Trim();
            return CharacterCode.Realm(grade, phase);
        }

        //the game keeps spaces between the family name and the given name: one
        private static string NameOf(WorldUnitBase u) => string.Join(" ", (u.GetName() ?? string.Empty).Split((char[])null, StringSplitOptions.RemoveEmptyEntries));

        private static string About(string race, int grade, int phase, int year, int month) => string.Join("  \u00B7  ", new[]
        {
            string.IsNullOrEmpty(race) ? null : RaceEvent.RaceName(race), RealmName(grade, phase), LocalTextHelper.LSF("mr_web_date", year, month),
        }.Where(x => x != null));

        private static void Build(DuskScreen d, WebsiteEvent me)
        {
            ReplaceButtons.Clear();
            ConfirmButton = null;
            d.Text(-700f, 440f, 1400f, 40f, GameTool.LS("mr_web_title"), d.Gold, 26, FontStyle.Bold, TextAnchor.MiddleCenter);
            d.Text(-640f, 398f, 1280f, 48f, GameTool.LS("mr_web_intro"), d.Ivory, 16, FontStyle.Normal, TextAnchor.MiddleCenter);
            d.Picture(-466f, 28f, 500f, 620f, null, d.Panel);
            d.Picture(261f, 28f, 910f, 620f, null, d.Panel);
            BuildSave(d, me);
            VisitorsSwitch = VisitorsConfirm = null;
            SyncHelp = Help(d, 216f, 420f, "mr_data_help_sync");
            HelpBack = null;
            if (_help != null) BuildHelp(d);
            else if (_data) BuildData(d, me);
            else if (_visitors && VisitorEvent.Instance != null) BuildVisitors(d);
            else if (LinkedUser == null) BuildLink(d);
            else if (_asked != null) BuildAsk(d, me);
            else BuildList(d, me);

            if (_result == null && me.LastResult != null)
                _result = LocalTextHelper.LSF("mr_web_last", me.LastResultAt?.ToString("yyyy-MM-dd HH:mm") ?? "-", me.LastResult == WebsiteAnswer.OK ? GameTool.LS("mr_web_last_ok") : ErrorText(me.LastResult, me.LastMax));
            // the website not open yet (no address): said at once, no link, no call
            if (!FouruWebsite.Account.IsOpen) _result = string.Format(GameTool.LS(WebAccount.TXT_ERR_NOT_OPEN), FouruWebsite.Account.DisplayName());
            _resultText = d.Text(-700f, -290f, 1400f, 44f, _result ?? string.Empty, d.Gold, 16, FontStyle.Normal, TextAnchor.MiddleCenter);
            const float y = -366f, w = 226f, h = 50f, step = 243f;
            d.Button(-2.5f * step, y, w, h, GameTool.LS("mr_web_copy"), () => { me.CopyCode(); Result(GameTool.LS("mr_web_copied")); });
            d.Button(-1.5f * step, y, w, h, GameTool.LS("mr_web_change"), () =>
            {
                if (!FouruWebsite.Account.IsOpen || !FouruWebsite.Account.SyncOn) { Result(GameTool.LS("mr_web_cannot")); return; }
                CloseWindow();
                me.Ask();
            });
            d.Button(-0.5f * step, y, w, h, GameTool.LS("mr_web_sync"), () => SyncNow(me));
            VisitorsButton = d.Button(0.5f * step, y, w, h, GameTool.LS(_visitors ? "mr_vis_back" : "mr_vis_btn"), ToggleVisitors);
            DataButton = d.Button(1.5f * step, y, w, h, GameTool.LS(_data ? "mr_vis_back" : "mr_data_btn"), ToggleData);
            CloseButton = d.Button(2.5f * step, y, w, h, GameTool.LS("mr_blood_w_close"), () => { Window = null; g.ui.CloseUI(UIType.TextInfoLong); });
        }

        //left: the character of this save
        private static void BuildSave(DuskScreen d, WebsiteEvent me)
        {
            var p = g.world.playerUnit;
            var race = RaceEvent.GetRaceId(p);
            d.Race(race, -604f, 184f, 184f, 280f);
            const float x = -496f, w = 270f;
            d.Text(x, 324f, w, 24f, GameTool.LS("mr_web_this_save"), d.Dim, 15);
            d.Text(x, 298f, w, 62f, NameOf(p), d.Gold, 24, FontStyle.Bold);
            d.Text(x, 232f, w, 26f, race == null ? string.Empty : RaceEvent.RaceName(race), d.Ivory, 18);
            d.Text(x, 204f, w, 48f, RealmName(p.GetGradeLvl(), p.GetPhaseLvl()), d.Ivory, 18);
            d.Text(x, 154f, w, 26f, LocalTextHelper.LSF("mr_web_date", GameHelper.GetGameYear(), GameHelper.GetGameMonth()), d.Ivory, 18);
            if (!string.IsNullOrEmpty(me.Url))
                d.Text(x, 122f, w, 26f, GameTool.LS(me.Verified ? "mr_web_verified" : "mr_web_unverified"), me.Verified ? d.Green : d.Rose, 18, FontStyle.Bold);

            // the account, the choice, the journal, the page, the faction
            var linked = LinkedUser;
            var y = 22f;
            void Line(string text, Color color, float height)
            {
                d.Text(-696f, y, 460f, height, text, color, 16);
                y -= height + 8f;
            }
            Line(linked == null ? GameTool.LS("mr_web_account_none") : LocalTextHelper.LSF("mr_web_account", linked), linked == null ? d.Rose : d.Green, 22f);
            Line(me.Choice == SyncChoice.YES ? LocalTextHelper.LSF("mr_web_choice_yes", me.ChoiceUser)
                : GameTool.LS(me.Choice == SyncChoice.NO ? "mr_web_choice_no" : "mr_web_choice_none"), d.Ivory, 42f);
            Line(LocalTextHelper.LSF("mr_web_character", ShortId(me.SaveId), GameTool.LS(me.Linked == CharacterCode.LINKED_BIRTH ? "mr_web_linked_birth" : "mr_web_linked_late"), me.Journal.Entries.Count), d.Dim, 42f);
            if (me.Faction != null) Line(LocalTextHelper.LSF("mr_web_faction", me.Faction.Name, me.Faction.Title ?? "-"), d.Ivory, 42f);
            if (!string.IsNullOrEmpty(me.Url))
                Line(LocalTextHelper.LSF("mr_web_page", me.Url, GameTool.LS(me.Verified ? "mr_web_verified" : "mr_web_unverified")), d.Dim, 42f);
        }

        //right, no account: a button that links one
        private static void BuildLink(DuskScreen d)
        {
            d.Text(-150f, 120f, 822f, 80f, GameTool.LS("mr_web_list_none"), d.Ivory, 20, FontStyle.Normal, TextAnchor.MiddleCenter);
            if (FouruWebsite.Account.IsOpen && FouruWebsite.Account.SyncOn)
                d.Button(261f, -10f, 340f, 56f, GameTool.LS("mr_web_link"), () => Link(null), 20);
        }

        //right: the characters of the account
        private static void BuildList(DuskScreen d, WebsiteEvent me)
        {
            var list = Characters;
            var title = list == null ? LocalTextHelper.LSF("mr_web_account", LinkedUser) : LocalTextHelper.LSF("mr_web_list_title", LinkedUser, list.Items.Count, list.Max);
            d.Text(-174f, 326f, 870f, 30f, title, d.Gold, 20, FontStyle.Bold);
            if (list == null || list.Items.Count == 0)
            {
                d.Text(-150f, 100f, 822f, 80f, GameTool.LS(list != null ? "mr_web_list_empty" : _listFailed ? "mr_web_err_unreachable" : "mr_web_list_loading"), d.Ivory, 20, FontStyle.Normal, TextAnchor.MiddleCenter);
                return;
            }
            var pages = (list.Items.Count + ROWS - 1) / ROWS;
            _page = Math.Max(0, Math.Min(pages - 1, _page));
            var top = 284f;
            foreach (var c in list.Items.Skip(_page * ROWS).Take(ROWS))
            {
                var mine = c.Id == me.WebsiteId;
                d.Picture(261f, top - 48f, 874f, 96f, null, mine ? new Color(0.95f, 0.78f, 0.45f, 0.20f) : new Color(1f, 1f, 1f, 0.06f));
                d.Race(c.Race, -138f, top - 48f, 56f, 85f);
                d.Text(-92f, top - 6f, 580f, 28f, c.Name, d.Gold, 20, FontStyle.Bold);
                d.Text(-92f, top - 36f, 580f, 24f, About(c.Race, c.Grade, c.Phase, c.Year, c.Month), d.Ivory, 16);
                var state = GameTool.LS(c.Verified ? "mr_web_verified" : "mr_web_unverified");
                if (c.SyncedAt != null) state += "  \u00B7  " + LocalTextHelper.LSF("mr_web_synced_at", c.SyncedAt.Value.ToString("yyyy-MM-dd HH:mm"));
                if (c.Stopped) state += "  \u00B7  " + GameTool.LS("mr_web_stopped");
                d.Text(-92f, top - 64f, 580f, 24f, state, d.Dim, 15);
                if (mine) d.Text(510f, top - 28f, 180f, 40f, GameTool.LS("mr_web_this_save"), d.Green, 17, FontStyle.Bold, TextAnchor.MiddleCenter);
                else if (list.CanReplace(c, me.WebsiteId))
                    ReplaceButtons[c.Id] = d.Button(600f, top - 48f, 170f, 42f, GameTool.LS("mr_web_replace"), () => { _asked = c; _redraw = true; }, 17);
                top -= 102f;
            }
            if (pages < 2) return;
            // the pages, on the line of the title
            d.Button(560f, 311f, 44f, 34f, "<", () => { _page--; _redraw = true; });
            d.Text(584f, 326f, 70f, 30f, $"{_page + 1}/{pages}", d.Ivory, 17, FontStyle.Normal, TextAnchor.MiddleCenter);
            d.Button(678f, 311f, 44f, 34f, ">", () => { _page++; _redraw = true; });
        }

        //right: the character to replace, asked again (it is deleted for good)
        private static void BuildAsk(DuskScreen d, WebsiteEvent me)
        {
            var c = _asked;
            var p = g.world.playerUnit;
            void Side(float x, string race, string name, string about, string note, Color color)
            {
                d.Race(race, x, 176f, 150f, 228f);
                d.Text(x - 190f, 52f, 380f, 30f, name, color, 20, FontStyle.Bold, TextAnchor.MiddleCenter);
                d.Text(x - 190f, 22f, 380f, 44f, about, d.Ivory, 15, FontStyle.Normal, TextAnchor.MiddleCenter);
                d.Text(x - 190f, -24f, 380f, 24f, note, d.Dim, 15, FontStyle.Normal, TextAnchor.MiddleCenter);
            }
            Side(40f, c.Race, c.Name, About(c.Race, c.Grade, c.Phase, c.Year, c.Month), c.SyncedAt == null ? string.Empty : LocalTextHelper.LSF("mr_web_synced_at", c.SyncedAt.Value.ToString("yyyy-MM-dd HH:mm")), d.Rose);
            d.Text(221f, 206f, 80f, 60f, "\u2192", d.Gold, 40, FontStyle.Bold, TextAnchor.MiddleCenter);
            Side(482f, RaceEvent.GetRaceId(p), NameOf(p), About(RaceEvent.GetRaceId(p), p.GetGradeLvl(), p.GetPhaseLvl(), GameHelper.GetGameYear(), GameHelper.GetGameMonth()), GameTool.LS("mr_web_this_save"), d.Green);
            d.Text(-160f, -62f, 842f, 110f, LocalTextHelper.LSF("mr_web_replace_ask", c.Name, NameOf(p)), d.Ivory, 18, FontStyle.Normal, TextAnchor.MiddleCenter);
            ConfirmButton = d.Button(110f, -222f, 280f, 50f, GameTool.LS("mr_web_replace_yes"), () =>
            {
                _asked = null;
                Result(GameTool.LS(me.Replace(c) ? "mr_web_sending" : "mr_web_cannot"));
                _redraw = true;
            });
            d.Button(412f, -222f, 280f, 50f, GameTool.LS("mr_web_cancel"), () => { _asked = null; _redraw = true; });
        }

        private static void SyncNow(WebsiteEvent me)
        {
            // the save is another account's: asked, never sent to the wrong one
            if (me.NextStep == SyncChoice.Next.AskOther) { CloseWindow(); me.Ask(); return; }
            if (!FouruWebsite.Account.IsLinked) { Link(() => me.Sync()); return; }
            Result(GameTool.LS(me.Sync() ? "mr_web_sending" : "mr_web_cannot"));
        }

        //the account linked straight in the browser (WebAccount.RequireLink: no window describing the website, no "linked"
        //notice), then its characters shown; a failed link told in the window when it is still open, else in the game's one
        private static void Link(Action then)
        {
            FouruWebsite.Account.RequireLink(new WebAccount.LinkRequest
            {
                Next = CHARACTERS_PAGE,
                TipWhenLinked = false,
                OnWaiting = (url, code) => Result(GameTool.LS("mr_web_linking")),
                OnLinked = user => { _result = null; LoadCharacters(); then?.Invoke(); _redraw = true; },
                OnFailed = reason => Tell(LinkFailure(reason)),
            });
        }

        //the window and the character window under it closed (the question opens on the map)
        private static void CloseWindow()
        {
            Window = null;
            g.ui.CloseUI(UIType.TextInfoLong);
            g.ui.CloseUI(UIType.PlayerInfo);
        }

        /// <summary>A message of the website (a result, a failed link or sync): in the window when it is open, else in the
        /// game's text window.</summary>
        private static void Tell(string text)
        {
            if (WindowOpen()) { Result(text); return; }
            UICustom2.WhenFree(() => g.ui.OpenUISafe<UITextInfo>(UIType.TextInfo).InitData(GameTool.LS("mr_web_title"), text));
        }

        /// <summary>The save id shortened for the window (its first 8 characters).</summary>
        public static string ShortId(string saveId) => string.IsNullOrEmpty(saveId) || saveId.Length <= 8 ? saveId ?? string.Empty : saveId.Substring(0, 8);
    }
}
