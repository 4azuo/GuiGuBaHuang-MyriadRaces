using EGameTypeData;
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
    /// The bloodline window of the player (a UICustom1 drawn with UIPanelHelper), opened by the Bloodline button of the
    /// character window (its bottom right, left of the Website button):
    /// - left: the level of the bloodline (a pip a level, the awakenings framed), the points to the next level, the strengths
    ///   of the race it gives, the traits of the race (open or the level that opens them); the impurity (a bar, its backlash, the Cleanse button); the fortune of the race, the faction;
    /// - right: the foreign blood (a bar a race: its tier and share of the strengths); the blood essences in the bag (a card
    ///   each: the game's icon of the item, its count, a Devour button).
    /// Every action draws the window again.
    /// </summary>
    public partial class RaceBloodlineEvent
    {
        /// <summary>Place of the Bloodline button: left of the Website button, on the bottom edge of the scroll of the
        /// character window (UI units from its close button): under Taoist's Rebirth button.</summary>
        public const float BLOOD_BUTTON_DX = WebsiteEvent.WEBSITE_BUTTON_DX - WebsiteEvent.BUTTON_STEP;

        /// <summary>The "Bloodline" button of the player's character window.</summary>
        public override void OnOpenUIEnd(OpenUIEnd e)
        {
            base.OnOpenUIEnd(e);
            if (e.uiType.uiName != UIType.PlayerInfo.uiName) return;
            var cover = new UICover<UIPlayerInfo>(e.ui);
            if (cover.UI?.unit == null || !cover.UI.unit.IsPlayer() || RaceEvent.GetRaceId(cover.UI.unit) == null) return;
            var close = cover.UI.btnClose;
            cover.AddButton(0, 0, () => { g.ui.CloseUI(UIType.PlayerInfo); OpenWindow(); }, GameTool.LS("mr_blood_btn")).Size(WebsiteEvent.BUTTON_W, WebsiteEvent.BUTTON_H)
                .SetParentTransform(close.transform.parent).Pos(close, BLOOD_BUTTON_DX, WebsiteEvent.WEBSITE_BUTTON_DY);
        }

        /// <summary>The text of the bloodline state (logs, tests): the race, the level and its points, the foreign blood,
        /// the impurity, the fortune of the race, the faction.</summary>
        public static string WindowText(WorldUnitBase p)
        {
            var id = p.GetUnitId();
            var race = RaceEvent.GetRaceId(p);
            var s = Of(id) ?? new BloodState();
            var level = Conf.LevelOf(s.Points);
            var next = Conf.NextPoints(s.Points);
            var lines = new List<string>
            {
                LocalTextHelper.LSF("mr_blood_w_level", RaceEvent.RaceName(race), level, s.Points, next < 0 ? "-" : next.ToString(),
                    ((Conf.OwnScale(level) - 1d) * 100d).ToString("0")),
            };
            var traits = Conf.OpenTraits(race, level);
            lines.Add(traits.Count == 0 ? GameTool.LS("mr_blood_w_no_trait")
                : LocalTextHelper.LSF("mr_blood_w_traits", string.Join(", ", traits.Select(t => GameTool.LS(RaceBloodline.TraitKey(t.Id))))));
            var foreign = s.Foreign.Where(x => x.Value > 0f).ToList();
            lines.Add(foreign.Count == 0 ? GameTool.LS("mr_blood_w_no_foreign")
                : LocalTextHelper.LSF("mr_blood_w_foreign", string.Join(", ", foreign.Select(f =>
                    $"{RaceEvent.RaceName(f.Key)} {f.Value:0} ({Conf.TierOf(f.Value)}, {Conf.ShareOf(f.Value) * 100d:0}%)"))));
            lines.Add(LocalTextHelper.LSF(s.Impurity >= Conf.ImpurityMax ? "mr_blood_w_impurity_high" : "mr_blood_w_impurity", s.Impurity.ToString("0"), Conf.ImpurityMax.ToString("0")));
            lines.Add(LocalTextHelper.LSF("mr_blood_w_fortune", RaceEvent.RaceName(race), RaceFortuneEvent.TierOf(race), RaceFortuneEvent.FortuneOf(race).ToString("0")));
            var faction = WebsiteEvent.Instance?.Faction;
            if (faction != null) lines.Add(LocalTextHelper.LSF("mr_blood_w_faction", faction.Name, faction.Title ?? "-"));
            return string.Join("\n", lines);
        }

        /// <summary>The bloodline window (null: closed). Tests.</summary>
        public static UICustom1 Window { get; private set; }

        /// <summary>The bloodline window is shown (closed by its button or by the game: false).</summary>
        public static bool WindowOpen()
        {
            try { return Window != null && Window.UI != null && Window.UI.gameObject != null && Window.UI.gameObject.activeInHierarchy; }
            catch { return false; }
        }

        /// <summary>Opens the bloodline window of the player (open already: drawn again). Public: the tests.</summary>
        public static void OpenWindow()
        {
            var p = g.world?.playerUnit;
            if (p == null || RaceEvent.GetRaceId(p) == null) return;
            if (WindowOpen()) { Draw(p); return; }
            UICustom1.WhenFree(() => Draw(p));
        }

        //a new UICustom1 (the last one, this window when open, is closed by it), then its content
        private static void Draw(WorldUnitBase p)
        {
            Window = new UICustom1(GameTool.LS("mr_blood_btn"), GameTool.LS("mr_blood_w_close"), () => Window = null);
            try { BuildWindow(Window, p); }
            catch (Exception ex) { DebugHelper.WriteLine(ex); }
        }

        private static void BuildWindow(UICustom1 ui, WorldUnitBase p)
        {
            var c = UIPanelHelper.Colors;
            // colors of the window (the parchment of the game: UIPanelHelper.Colors for the rest); locals: a static field of a
            // Unity struct would keep the event type from loading without the game (unit tests)
            var bloodRed = new Color(0.62f, 0.10f, 0.08f, 0.90f);
            var bloodGold = new Color(0.86f, 0.56f, 0.12f, 0.90f);
            var pipOff = new Color(0f, 0f, 0f, 0.12f);
            var foreignFill = new Color(0.45f, 0.20f, 0.55f, 0.80f);
            var impurityLow = new Color(0.80f, 0.55f, 0.15f, 0.85f);
            var danger = new Color(0.70f, 0.08f, 0.05f);
            var race = RaceEvent.GetRaceId(p);
            var s = Of(p.GetUnitId()) ?? new BloodState();
            float left = UIPanelHelper.Left(ui), right = UIPanelHelper.Right(ui), top = UIPanelHelper.Top(ui);
            var gap = 36f;
            var lw = (right - left - gap) * 0.44f;
            var rx = left + lw + gap;
            var rw = right - rx;
            // a text wrapped in a width, by its top left corner; returns the y under it
            float Para(float x, float ty, float w, float h, string text, Color color, int size = 13, FontStyle style = FontStyle.Normal)
            {
                var t = ui.AddText(x + w / 2f, ty - h / 2f, text).Format(color, size, style)
                    .Align(TextAnchor.UpperLeft, VerticalWrapMode.Overflow, HorizontalWrapMode.Wrap);
                t.Item.rectTransform.sizeDelta = new Vector2(w, h);
                return ty - h;
            }

            // ---- left: the bloodline
            var level = Conf.LevelOf(s.Points);
            var max = Conf.MaxLevel;
            var y = UIPanelHelper.Group(ui, left, top, lw, null, LocalTextHelper.LSF("mr_blood_w_race", RaceEvent.RaceName(race)));
            UIPanelHelper.Text(ui, left + 6f, y - 16f, LocalTextHelper.LSF("mr_blood_w_lv", level, max), c.Highlight, 22, FontStyle.Bold);
            y -= 40f;
            // a pip a level, the awakenings framed in red
            if (max > 0)
            {
                const float pipGap = 6f, pipH = 22f;
                var pw = (lw - pipGap * (max - 1)) / max;
                for (var i = 1; i <= max; i++)
                {
                    var x = left + (i - 1) * (pw + pipGap);
                    var awaken = Conf.AwakenLevels.Contains(i);
                    if (awaken) UIPanelHelper.Box(ui, x - 2f, y + 2f, pw + 4f, pipH + 4f, bloodRed);
                    UIPanelHelper.Box(ui, x, y, pw, pipH, i <= level ? (awaken ? bloodRed : bloodGold) : pipOff);
                    UIPanelHelper.Center(ui, x + pw / 2f, y - pipH / 2f, i.ToString(), i <= level ? Color.white : c.Grey, 12, FontStyle.Bold);
                }
                y -= pipH + 12f;
            }
            var next = Conf.NextPoints(s.Points);
            if (next < 0) UIPanelHelper.Bar(ui, left, y, lw, 20f, 1d, LocalTextHelper.LSF("mr_blood_w_max", s.Points), bloodGold);
            else
            {
                var from = Conf.LevelPoints[Math.Min(level, Conf.LevelPoints.Count - 1)];
                UIPanelHelper.Bar(ui, left, y, lw, 20f, next > from ? (s.Points - from) / (double)(next - from) : 0d,
                    LocalTextHelper.LSF("mr_blood_w_points", s.Points, next), bloodGold);
            }
            y -= 30f;
            UIPanelHelper.Text(ui, left + 4f, y - 10f, LocalTextHelper.LSF("mr_blood_w_own", ((Conf.OwnScale(level) - 1d) * 100d).ToString("0")), c.Text, 14);
            y -= 24f;
            // the traits of the race: open ones in color, the others with the level that opens them
            var traits = Conf.TraitsOf(race);
            if (traits.Count == 0)
            {
                var awakenNext = Conf.AwakenLevels.Where(a => a > level).DefaultIfEmpty(0).Min();
                if (awakenNext > 0)
                {
                    UIPanelHelper.Text(ui, left + 4f, y - 10f, LocalTextHelper.LSF("mr_blood_w_next_awaken", awakenNext), c.Note, 13);
                    y -= 24f;
                }
            }
            foreach (var t in traits)
            {
                var open = t.Level <= level;
                var key = RaceBloodline.TraitKey(t.Id);
                y = Para(left + 4f, y, lw - 8f, 34f, LocalTextHelper.LSF(open ? "mr_blood_w_trait" : "mr_blood_w_trait_locked", t.Level, GameTool.LS(key), GameTool.LS(key + "_desc")),
                    open ? c.Highlight : c.Grey, 12, open ? FontStyle.Bold : FontStyle.Normal);
            }
            y -= 10f;

            // impurity: its bar, what it does, the Cleanse button
            y = UIPanelHelper.Group(ui, left, y, lw, null, GameTool.LS("mr_blood_w_impurity_t"));
            var high = s.Impurity >= Conf.ImpurityMax;
            UIPanelHelper.Bar(ui, left, y, lw, 20f, Conf.ImpurityMax > 0f ? s.Impurity / Conf.ImpurityMax : 0d,
                $"{s.Impurity:0} / {Conf.ImpurityMax:0}", high ? bloodRed : impurityLow);
            y -= 26f;
            y = high
                ? Para(left, y, lw, 22f, GameTool.LS("mr_blood_w_backlash"), danger, 13, FontStyle.Bold)
                : Para(left, y, lw, 40f, LocalTextHelper.LSF("mr_blood_w_fades", Conf.ImpurityDecay.ToString("0.#"), Conf.ImpurityMax.ToString("0")), c.Note, 12);
            if (s.Impurity > 0f)
            {
                ui.AddButton(left + lw / 2f, y - 20f, () =>
                {
                    if (!Cleanse(p)) UITipItem.AddTip(GameTool.LS("mr_blood_no_stones"));
                    OpenWindow();
                }, LocalTextHelper.LSF("mr_blood_w_cleanse", Conf.CleanseCost(p.GetGradeLvl()), Conf.CleanseAmount.ToString("0")))
                    .Size(Math.Min(lw, 320f), 34f).Align(TextAnchor.MiddleCenter);
                y -= 44f;
            }
            y -= 10f;

            // fortune of the race (a pip a tier) and the faction
            y = UIPanelHelper.Group(ui, left, y, lw, null, GameTool.LS("mr_blood_w_fortune_t"));
            var tier = RaceFortuneEvent.TierOf(race);
            const int tiers = 5;
            var fw = (lw * 0.5f - 4f * (tiers - 1)) / tiers;
            for (var i = 1; i <= tiers; i++)
                UIPanelHelper.Box(ui, left + (i - 1) * (fw + 4f), y, fw, 14f, i <= tier ? bloodGold : pipOff);
            y -= 22f;
            UIPanelHelper.Text(ui, left + 4f, y - 10f, LocalTextHelper.LSF("mr_blood_w_fortune", RaceEvent.RaceName(race), tier, RaceFortuneEvent.FortuneOf(race).ToString("0")), c.Text, 13);
            y -= 24f;
            // an elder of the race (族老): the Race affairs window
            if (RaceFortuneEvent.IsElder(p))
            {
                ui.AddButton(left + lw / 2f, y - 18f, () =>
                {
                    // the bloodline window closed first: the affairs window waits for its UI to be free
                    if (g.ui.HasUI(UIType.TextInfoLong)) g.ui.CloseUI(UIType.TextInfoLong);
                    Window = null;
                    RaceFortuneEvent.OpenAffairs();
                }, GameTool.LS("mr_coh_btn"))
                    .Size(Math.Min(lw, 260f), 32f).Align(TextAnchor.MiddleCenter);
                y -= 42f;
            }
            var faction = WebsiteEvent.Instance?.Faction;
            if (faction != null)
                UIPanelHelper.Text(ui, left + 4f, y - 10f, LocalTextHelper.LSF("mr_blood_w_faction", faction.Name, faction.Title ?? "-"), c.Text, 13);

            // ---- right: the foreign blood
            y = UIPanelHelper.Group(ui, rx, top, rw, null, GameTool.LS("mr_blood_w_foreign_t"));
            var foreign = s.Foreign.Where(x => x.Value > 0f).OrderByDescending(x => x.Value).ToList();
            if (foreign.Count == 0)
            {
                UIPanelHelper.Text(ui, rx + 4f, y - 12f, GameTool.LS("mr_blood_w_no_foreign"), c.Note, 13);
                y -= 30f;
            }
            var topTier = Conf.ForeignTiers.Count == 0 ? 1f : Conf.ForeignTiers.Last();
            const float nameW = 110f;
            foreach (var f in foreign)
            {
                UIPanelHelper.Text(ui, rx + 4f, y - 11f, RaceEvent.RaceName(f.Key), c.Text, 14, FontStyle.Bold);
                UIPanelHelper.Bar(ui, rx + nameW, y, rw - nameW, 22f, f.Value / topTier,
                    LocalTextHelper.LSF("mr_blood_w_tier", Conf.TierOf(f.Value), (Conf.ShareOf(f.Value) * 100d).ToString("0")), foreignFill);
                y -= 30f;
            }
            y -= 10f;

            // the blood essences in the bag: a card each (icon, name, count, Devour)
            y = UIPanelHelper.Group(ui, rx, y, rw, null, GameTool.LS("mr_blood_w_essences_t"));
            var essences = EssencesOf(p).OrderByDescending(x => x.Key == race).ThenBy(x => x.Key, StringComparer.Ordinal).ToList();
            if (essences.Count == 0)
                y = Para(rx + 4f, y - 4f, rw - 8f, 40f, GameTool.LS("mr_blood_w_no_essence"), c.Note, 13);
            else
            {
                const float cardH = 66f, cardGap = 8f;
                var cards = UIPanelHelper.Grid(essences.Count, 2, rx, y, rw, cardH, cardGap, out var cardW);
                for (var i = 0; i < essences.Count; i++)
                {
                    var e = essences[i];
                    var own = e.Key == race;
                    var at = cards[i];
                    UIPanelHelper.Box(ui, at.x, at.y, cardW, cardH, own ? c.CardOn : c.Card);
                    ui.AddPropIcon(at.x + 36f, at.y - cardH / 2f, Conf.EssenceItems[e.Key], 50f);
                    UIPanelHelper.Text(ui, at.x + 70f, at.y - 20f, RaceEvent.RaceName(e.Key), own ? c.Highlight : c.Text, 14, FontStyle.Bold);
                    UIPanelHelper.Text(ui, at.x + 70f, at.y - 44f, "x" + e.Value + (own ? "  " + GameTool.LS("mr_blood_w_own_race") : string.Empty), c.Note, 12);
                    var raceId = e.Key;
                    ui.AddButton(at.x + cardW - 50f, at.y - cardH / 2f, () => { Devour(p, raceId); OpenWindow(); }, GameTool.LS("mr_blood_w_eat"))
                        .Size(84f, 30f).Align(TextAnchor.MiddleCenter);
                }
                y = UIPanelHelper.GridBottom(essences.Count, 2, y, cardH, cardGap);
                y = Para(rx + 4f, y - 6f, rw - 8f, 54f, GameTool.LS("mr_blood_w_devour_text"), c.Note, 12);
            }
        }
    }
}
