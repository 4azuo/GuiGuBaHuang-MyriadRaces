using EGameTypeData;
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
    /// The Policies window (a UICustom1 drawn with UIPanelHelper), opened by the Policies button of the character window
    /// (its bottom edge, left of the Bloodline button):
    /// - top: the mode (online / offline / off) and since when the policies in force apply;
    /// - left: the policies in force that differ from the release (name, option, its text);
    /// - right: online, the past counts of the website (date, what changed); offline, the next vote and one past vote of the
    ///   world (its ballots: the options, their votes, by race), older and newer ones by the arrows; off: a line.
    /// </summary>
    public partial class PolicyEvent
    {
        /// <summary>Place of the Policies button: left of the Bloodline button, on the bottom edge of the scroll of the
        /// character window (UI units from its close button).</summary>
        public const float POLICY_BUTTON_DX = RaceBloodlineEvent.BLOOD_BUTTON_DX - WebsiteEvent.BUTTON_STEP;

        /// <summary>The past vote shown (0: the last one).</summary>
        private static int _page;

        /// <summary>The "Policies" button of the player's character window.</summary>
        public override void OnOpenUIEnd(OpenUIEnd e)
        {
            base.OnOpenUIEnd(e);
            if (e.uiType.uiName != UIType.PlayerInfo.uiName) return;
            var cover = new UICover<UIPlayerInfo>(e.ui);
            if (cover.UI?.unit == null || !cover.UI.unit.IsPlayer()) return;
            var close = cover.UI.btnClose;
            cover.AddButton(0, 0, () => { g.ui.CloseUI(UIType.PlayerInfo); _page = 0; OpenWindow(); }, GameTool.LS("mr_pol_btn")).Size(WebsiteEvent.BUTTON_W, WebsiteEvent.BUTTON_H)
                .SetParentTransform(close.transform.parent).Pos(close, POLICY_BUTTON_DX, WebsiteEvent.WEBSITE_BUTTON_DY);
        }

        /// <summary>The policies window (null: closed). Tests.</summary>
        public static UICustom1 Window { get; private set; }

        /// <summary>The policies window is shown (closed by its button or by the game: false).</summary>
        public static bool WindowOpen()
        {
            try { return Window != null && Window.UI != null && Window.UI.gameObject != null && Window.UI.gameObject.activeInHierarchy; }
            catch { return false; }
        }

        /// <summary>Opens the policies window (open already: drawn again). Public: the tests.</summary>
        public static void OpenWindow()
        {
            if (Instance == null || g.world?.playerUnit == null) return;
            if (WindowOpen()) { Draw(); return; }
            UICustom1.WhenFree(Draw);
        }

        private static void Draw()
        {
            Window = new UICustom1(GameTool.LS("mr_pol_title"), GameTool.LS("mr_pol_close"), () => Window = null);
            try { BuildWindow(Window, Instance); }
            catch (Exception ex) { DebugHelper.WriteLine(ex); }
        }

        /// <summary>The policies in force that differ from the release: (policy, option), in the order of the catalogue
        /// (then those the catalogue does not know).</summary>
        public static List<KeyValuePair<string, string>> Changed(PolicyCatalogue cat, WorldPolicies p)
        {
            var order = (cat?.Policies ?? new List<PolicyCatalogue.Policy>()).Select(x => x.Id).ToList();
            return (p?.Policies ?? new List<WorldPolicies.Policy>())
                .Where(x => x != null && x.Option != (cat?.Get(x.Id)?.Default ?? "normal"))
                .OrderBy(x => order.IndexOf(x.Id) < 0 ? int.MaxValue : order.IndexOf(x.Id))
                .Select(x => new KeyValuePair<string, string>(x.Id, x.Option)).ToList();
        }

        /// <summary>The text of the window (logs, tests): the mode, the policies in force that differ from the release, the
        /// last vote (offline) or count (online).</summary>
        public static string WindowText(string modId)
        {
            var mode = PolicyHelper.Mode;
            var lines = new List<string> { GameTool.LS(ModeKey(mode)) };
            var changed = Changed(PolicyHelper.Catalogue(modId), PolicyHelper.InForce(modId));
            lines.Add(changed.Count == 0 ? GameTool.LS("mr_pol_all_released")
                : string.Join(", ", changed.Select(c => $"{PolicyName(c.Key)}: {OptionName(c.Key, c.Value)}")));
            if (mode == PolicyHelper.MODE_OFFLINE && Instance != null)
            {
                lines.Add(LocalTextHelper.LSF("mr_pol_next_vote", Instance.NextVoteYear));
                var last = Instance.Votes.LastOrDefault();
                if (last != null) lines.Add(LocalTextHelper.LSF("mr_pol_vote_of", last.Year, last.Voters) + ": " +
                    string.Join(", ", last.Ballots.Select(b => $"{PolicyName(b.Id)} {OptionName(b.Id, b.After)} ({b.VotesOf(b.After)}/{b.Total})")));
            }
            if (mode == PolicyHelper.MODE_ONLINE)
                lines.Add(LocalTextHelper.LSF("mr_pol_counts", PolicyHelper.History(modId).Counts.Count));
            return string.Join("\n", lines);
        }

        //the localText key of a mode (+ "_desc": its text)
        private static string ModeKey(int mode) => mode == PolicyHelper.MODE_OFFLINE ? "mr_pol_mode_offline" : mode == PolicyHelper.MODE_OFF ? "mr_pol_mode_off" : "mr_pol_mode_online";

        private static string Date(long ms) => ms <= 0 ? "-" : DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime.ToString("yyyy-MM-dd");

        private static void BuildWindow(UICustom1 ui, PolicyEvent me)
        {
            var c = UIPanelHelper.Colors;
            var good = new Color(0.20f, 0.45f, 0.15f);
            var modId = me.ModId;
            var cat = PolicyHelper.Catalogue(modId);
            var mode = PolicyHelper.Mode;
            float left = UIPanelHelper.Left(ui), right = UIPanelHelper.Right(ui), top = UIPanelHelper.Top(ui), bottom = UIPanelHelper.Bottom(ui);
            var gap = 36f;
            var lw = (right - left - gap) * 0.5f;
            var rx = left + lw + gap;
            var rw = right - rx;
            // a text wrapped in a width, by its top left corner; returns the y under it
            float Para(float x, float ty, float w, float h, string text, Color color, int size = 12, FontStyle style = FontStyle.Normal)
            {
                var t = ui.AddText(x + w / 2f, ty - h / 2f, text).Format(color, size, style)
                    .Align(TextAnchor.UpperLeft, VerticalWrapMode.Overflow, HorizontalWrapMode.Wrap);
                t.Item.rectTransform.sizeDelta = new Vector2(w, h);
                return ty - h;
            }

            // ---- top: the mode, since when
            var y = Para(left, top, right - left, 20f, GameTool.LS(ModeKey(mode)), c.Highlight, 14, FontStyle.Bold);
            var since = me.AppliedYear >= 0 ? LocalTextHelper.LSF("mr_pol_since", me.AppliedYear, me.AppliedMonth) : string.Empty;
            y = Para(left, y, right - left, 34f, GameTool.LS(ModeKey(mode) + "_desc") + " " + since, c.Note, 12);
            y -= 6f;
            var colTop = y;

            // ---- left: the policies in force that differ from the release
            y = UIPanelHelper.Group(ui, left, colTop, lw, null, GameTool.LS("mr_pol_in_force"));
            var changed = mode == PolicyHelper.MODE_OFF ? new List<KeyValuePair<string, string>>() : Changed(cat, PolicyHelper.InForce(modId));
            if (changed.Count == 0) y = Para(left + 4f, y, lw - 8f, 20f, GameTool.LS("mr_pol_all_released"), c.Grey);
            for (var i = 0; i < changed.Count; i++)
            {
                if (y - 36f < bottom && i < changed.Count - 1)
                {
                    Para(left + 4f, y, lw - 8f, 18f, LocalTextHelper.LSF("mr_pol_more", changed.Count - i), c.Grey);
                    break;
                }
                var (id, opt) = (changed[i].Key, changed[i].Value);
                y = Para(left + 4f, y, lw - 8f, 18f, $"{PolicyName(id)}: {OptionName(id, opt)}", c.Text, 12, FontStyle.Bold);
                y = Para(left + 14f, y, lw - 18f, 18f, Text(PolicyCatalogue.DescKey(id, opt), string.Empty), c.Note, 11);
            }

            // ---- right
            if (mode == PolicyHelper.MODE_OFF)
            {
                y = UIPanelHelper.Group(ui, rx, colTop, rw, null, GameTool.LS("mr_pol_history"));
                Para(rx + 4f, y, rw - 8f, 40f, GameTool.LS("mr_pol_off_note"), c.Grey);
                return;
            }
            if (mode == PolicyHelper.MODE_ONLINE)
            {
                y = UIPanelHelper.Group(ui, rx, colTop, rw, null, GameTool.LS("mr_pol_history"));
                var web = PolicyHelper.Current(modId);
                y = Para(rx + 4f, y, rw - 8f, 18f, LocalTextHelper.LSF("mr_pol_fetched", Date(web.FetchedAt), Date(web.Since ?? 0)), c.Note, 11);
                if (!FouruWebsite.Account.IsOpen) y = Para(rx + 4f, y, rw - 8f, 34f, string.Format(GameTool.LS(WebAccount.TXT_ERR_NOT_OPEN), FouruWebsite.Account.DisplayName()), c.Grey, 11);
                var counts = PolicyHelper.History(modId).Counts;
                if (counts.Count == 0) y = Para(rx + 4f, y, rw - 8f, 20f, GameTool.LS("mr_pol_no_count"), c.Grey);
                foreach (var count in counts)
                {
                    if (y - 40f < bottom) break;
                    y = Para(rx + 4f, y, rw - 8f, 18f, LocalTextHelper.LSF("mr_pol_count_of", Date(count.At)), c.Text, 12, FontStyle.Bold);
                    if (count.Changes == null || count.Changes.Count == 0)
                        y = Para(rx + 14f, y, rw - 18f, 18f, GameTool.LS("mr_pol_no_change"), c.Grey, 11);
                    foreach (var ch in count.Changes ?? new List<PolicyHistory.Change>())
                    {
                        var weight = count.TotalOf(ch.Id)?.Options?.FirstOrDefault(o => o.Id == ch.To)?.Weight ?? 0f;
                        y = Para(rx + 14f, y, rw - 18f, 18f, LocalTextHelper.LSF("mr_pol_change", PolicyName(ch.Id), OptionName(ch.Id, ch.From), OptionName(ch.Id, ch.To), weight.ToString("0")), good, 11);
                    }
                }
                return;
            }

            // offline: the next vote, one past vote (the arrows: older / newer)
            y = UIPanelHelper.Group(ui, rx, colTop, rw, null, GameTool.LS("mr_pol_votes"));
            y = Para(rx + 4f, y, rw - 8f, 18f, LocalTextHelper.LSF("mr_pol_next_vote", me.NextVoteYear < 0 ? "-" : me.NextVoteYear.ToString()), c.Note, 12);
            if (me.Votes.Count == 0) { Para(rx + 4f, y, rw - 8f, 40f, LocalTextHelper.LSF("mr_pol_no_vote", cat.Council.YearsBetween), c.Grey); return; }
            _page = Math.Max(0, Math.Min(me.Votes.Count - 1, _page));
            var vote = me.Votes[me.Votes.Count - 1 - _page];
            y -= 4f;
            if (_page < me.Votes.Count - 1) ui.AddButton(rx + 30f, y - 14f, () => { _page++; OpenWindow(); }, "<").Size(44f, 26f).Align(TextAnchor.MiddleCenter);
            if (_page > 0) ui.AddButton(right - 30f, y - 14f, () => { _page--; OpenWindow(); }, ">").Size(44f, 26f).Align(TextAnchor.MiddleCenter);
            UIPanelHelper.Center(ui, rx + rw / 2f, y - 14f, LocalTextHelper.LSF("mr_pol_vote_of", vote.Year, vote.Voters), c.Title, 13, FontStyle.Bold);
            y -= 34f;
            // the elders of the races (族老) weighed more
            if (vote.Elders > 0) y = Para(rx + 4f, y, rw - 8f, 18f, LocalTextHelper.LSF("mr_pol_vote_elders", vote.Elders, Math.Max(1, cat.Council.ElderWeight)), c.Note, 12);
            foreach (var b in vote.Ballots)
            {
                if (y - 40f < bottom) break;
                var p = cat.Get(b.Id);
                y = Para(rx + 4f, y, rw - 8f, 18f, PolicyName(b.Id) + (b.Changed ? "  " + LocalTextHelper.LSF("mr_pol_now", OptionName(b.Id, b.After)) : "  " + GameTool.LS("mr_pol_kept")),
                    b.Changed ? good : c.Text, 12, FontStyle.Bold);
                var total = Math.Max(1, b.Total);
                foreach (var o in (p?.Options ?? new List<PolicyCatalogue.Option>()).Select(x => x.Id).Concat(b.Votes.Keys).Distinct())
                {
                    if (y - 22f < bottom) break;
                    var n = b.VotesOf(o);
                    var races = b.Votes.TryGetValue(o, out var by) ? string.Join(", ", by.OrderByDescending(x => x.Value).Select(x => $"{RaceEvent.RaceName(x.Key)} {x.Value}")) : string.Empty;
                    UIPanelHelper.Bar(ui, rx + 14f, y - 2f, rw * 0.42f, 16f, n / (double)total, $"{OptionName(b.Id, o)} {n}", o == b.After ? c.BarFill : c.BarBack, 11);
                    Para(rx + 22f + rw * 0.42f, y, rw * 0.58f - 26f, 18f, races, c.Note, 10);
                    y -= 20f;
                }
                y -= 4f;
            }
        }
    }
}
