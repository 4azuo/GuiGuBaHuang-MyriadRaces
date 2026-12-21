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
    /// The Race affairs window of an elder (a UICustom1 drawn with UIPanelHelper), opened by the Race affairs button of the
    /// bloodline window, shown only to a player who sits on the council of their race (族老):
    /// - left: the cohesion of the race (a bar from -100 to 100, its label, its trend over the year, what it does to the
    ///   fortune and the births), the Mediate button; the council of elders;
    /// - right: what moved the cohesion (the log), the kinslayers of the race with the Expel and Hunt buttons.
    /// Every action draws the window again.
    /// </summary>
    public partial class RaceFortuneEvent
    {
        /// <summary>The key of the label of a cohesion (civil war, divided, stable, united).</summary>
        public static string LabelKey(float cohesion)
        {
            switch (CConf.LabelOf(cohesion))
            {
                case 0: return "mr_coh_label_war";
                case 1: return "mr_coh_label_divided";
                case 2: return "mr_coh_label_stable";
                default: return "mr_coh_label_united";
            }
        }

        /// <summary>The text of the Race affairs of the player's race (logs, tests).</summary>
        public static string AffairsText(WorldUnitBase p)
        {
            var race = RaceEvent.GetRaceId(p);
            var c = CohesionOf(race);
            var lines = new List<string>
            {
                LocalTextHelper.LSF("mr_coh_value", RaceEvent.RaceName(race), c.ToString("0.#"), GameTool.LS(LabelKey(c))),
                LocalTextHelper.LSF("mr_coh_effects", CConf.FortuneFactor(c).ToString("0.00"), TierOf(race), CConf.BirthFactor(c).ToString("0.00")),
            };
            var council = Instance != null && race != null && Instance.Council.TryGetValue(race, out var ids) ? ids : new List<string>();
            lines.Add(GameTool.LS("mr_coh_council_t") + ": " + string.Join(", ", council.Select(id => g.world?.unit?.GetUnit(id)?.GetName() ?? id)));
            var log = Instance != null && race != null && Instance.CohesionLog.TryGetValue(race, out var l) ? l : new List<CohesionEntry>();
            lines.AddRange(log.Take(5).Select(LogLine));
            lines.AddRange(KinslayersOf(race).Select(k => LocalTextHelper.LSF("mr_coh_kin_line", k.Unit.GetName(), k.Info.Kills, k.Info.LastVictim ?? "?", k.Info.Year)));
            return string.Join("\n", lines);
        }

        /// <summary>A line of the log.</summary>
        public static string LogLine(CohesionEntry e) =>
            LocalTextHelper.LSF("mr_coh_log_line", e.Year, e.Month, CauseText(e), e.Delta.ToString("+0.#;-0.#;0"));

        /// <summary>The Race affairs window (null: closed). Tests.</summary>
        public static UICustom1 AffairsWindow { get; private set; }

        /// <summary>The Race affairs window is shown.</summary>
        public static bool AffairsOpen()
        {
            try { return AffairsWindow != null && AffairsWindow.UI != null && AffairsWindow.UI.gameObject != null && AffairsWindow.UI.gameObject.activeInHierarchy; }
            catch { return false; }
        }

        /// <summary>Opens the Race affairs window (an elder only; open already: drawn again). Public: the tests.</summary>
        public static void OpenAffairs()
        {
            var p = g.world?.playerUnit;
            if (p == null || !IsElder(p)) return;
            if (AffairsOpen()) { DrawAffairs(p); return; }
            UICustom1.WhenFree(() => DrawAffairs(p));
        }

        private static void DrawAffairs(WorldUnitBase p)
        {
            AffairsWindow = new UICustom1(LocalTextHelper.LSF("mr_coh_title", RaceEvent.RaceName(RaceEvent.GetRaceId(p))), GameTool.LS("mr_coh_close"), () => AffairsWindow = null);
            try { BuildAffairs(AffairsWindow, p); }
            catch (Exception ex) { DebugHelper.WriteLine(ex); }
        }

        private static void BuildAffairs(UICustom1 ui, WorldUnitBase p)
        {
            var col = UIPanelHelper.Colors;
            var war = new Color(0.70f, 0.10f, 0.08f, 0.90f);
            var unity = new Color(0.20f, 0.55f, 0.30f, 0.90f);
            var calm = new Color(0.86f, 0.56f, 0.12f, 0.90f);
            var race = RaceEvent.GetRaceId(p);
            var pid = p.GetUnitId();
            float left = UIPanelHelper.Left(ui), right = UIPanelHelper.Right(ui), top = UIPanelHelper.Top(ui);
            var gap = 36f;
            var lw = (right - left - gap) * 0.46f;
            var rx = left + lw + gap;
            var rw = right - rx;
            float Para(float x, float ty, float w, float h, string text, Color color, int size = 13, FontStyle style = FontStyle.Normal)
            {
                var t = ui.AddText(x + w / 2f, ty - h / 2f, text).Format(color, size, style)
                    .Align(TextAnchor.UpperLeft, VerticalWrapMode.Overflow, HorizontalWrapMode.Wrap);
                t.Item.rectTransform.sizeDelta = new Vector2(w, h);
                return ty - h;
            }

            // ---- left: the cohesion
            var c = CohesionOf(race);
            var y = UIPanelHelper.Group(ui, left, top, lw, null, GameTool.LS("mr_coh_cohesion_t"));
            UIPanelHelper.Bar(ui, left, y, lw, 22f, (c - RaceCohesion.MIN) / (RaceCohesion.MAX - RaceCohesion.MIN),
                LocalTextHelper.LSF("mr_coh_value", RaceEvent.RaceName(race), c.ToString("0.#"), GameTool.LS(LabelKey(c))),
                c < CConf.Labels.FirstOrDefault() ? war : c >= CConf.Labels.LastOrDefault() ? unity : calm);
            y -= 30f;
            var before = Instance != null && Instance.CohesionBefore.TryGetValue(race, out var b) ? b : c;
            UIPanelHelper.Text(ui, left + 4f, y - 10f, LocalTextHelper.LSF("mr_coh_trend", before.ToString("0.#"), (c - before).ToString("+0.#;-0.#;0")), col.Text, 13);
            y -= 24f;
            y = Para(left + 4f, y, lw - 8f, 40f, LocalTextHelper.LSF("mr_coh_effects", CConf.FortuneFactor(c).ToString("0.00"), TierOf(race), CConf.BirthFactor(c).ToString("0.00")), col.Note, 12);
            var wait = MediateWait(race);
            var label = wait > 0 ? LocalTextHelper.LSF("mr_coh_mediate_wait", wait)
                : LocalTextHelper.LSF("mr_coh_mediate", CConf.MediateCost(p.GetGradeLvl()), CConf.MediateGain.ToString("0.#"));
            ui.AddButton(left + lw / 2f, y - 20f, () =>
            {
                var why = Mediate(p);
                if (why != null) UITipItem.AddTip(GameTool.LS(why));
                OpenAffairs();
            }, label).Size(Math.Min(lw, 340f), 34f).Align(TextAnchor.MiddleCenter);
            y -= 54f;

            // the council of elders
            y = UIPanelHelper.Group(ui, left, y, lw, null, GameTool.LS("mr_coh_council_t"));
            var council = Instance != null && Instance.Council.TryGetValue(race, out var ids) ? ids : new List<string>();
            for (var i = 0; i < council.Count; i++)
            {
                var w = g.world?.unit?.GetUnit(council[i]);
                if (w == null) continue;
                var you = council[i] == pid;
                UIPanelHelper.Text(ui, left + 4f, y - 10f, LocalTextHelper.LSF("mr_coh_member", i + 1, w.GetName(), w.GetGradeLvl(), RaceBloodlineEvent.LevelOf(council[i]))
                    + (you ? " " + GameTool.LS("mr_coh_you") : string.Empty), you ? col.Highlight : col.Text, 13, you ? FontStyle.Bold : FontStyle.Normal);
                y -= 24f;
            }

            // ---- right: the log
            var ry = UIPanelHelper.Group(ui, rx, top, rw, null, GameTool.LS("mr_coh_log_t"));
            var log = Instance != null && Instance.CohesionLog.TryGetValue(race, out var l) ? l : new List<CohesionEntry>();
            if (log.Count == 0) { UIPanelHelper.Text(ui, rx + 4f, ry - 10f, GameTool.LS("mr_coh_no_log"), col.Note, 13); ry -= 24f; }
            foreach (var e in log.Take(10))
            {
                UIPanelHelper.Text(ui, rx + 4f, ry - 10f, LogLine(e), e.Delta < 0f ? war : e.Delta > 0f ? unity : col.Text, 12);
                ry -= 22f;
            }
            ry -= 10f;

            // the kinslayers: Expel, Hunt
            ry = UIPanelHelper.Group(ui, rx, ry, rw, null, GameTool.LS("mr_coh_kin_t"));
            var kin = KinslayersOf(race).Take(5).ToList();
            if (kin.Count == 0) ry = Para(rx + 4f, ry - 4f, rw - 8f, 30f, GameTool.LS("mr_coh_no_kin"), col.Note, 13);
            foreach (var k in kin)
            {
                var id = k.Unit.GetUnitId();
                Para(rx + 4f, ry, rw - 200f, 34f, LocalTextHelper.LSF("mr_coh_kin_line", k.Unit.GetName(), k.Info.Kills, k.Info.LastVictim ?? "?", k.Info.Year), col.Text, 12);
                ui.AddButton(right - 140f, ry - 16f, () => { Expel(p, id); OpenAffairs(); }, GameTool.LS("mr_coh_expel")).Size(84f, 28f).Align(TextAnchor.MiddleCenter);
                ui.AddButton(right - 46f, ry - 16f, () =>
                {
                    if (Hunt(p, id, false))
                    {
                        if (g.ui.HasUI(UIType.TextInfoLong)) g.ui.CloseUI(UIType.TextInfoLong);
                        AffairsWindow = null;
                        RaceSocietyEvent.Begin(k.Unit, null);
                    }
                    else UITipItem.AddTip(GameTool.LS("mr_coh_hunt_no"));
                }, GameTool.LS("mr_coh_hunt")).Size(84f, 28f).Align(TextAnchor.MiddleCenter);
                ry -= 40f;
            }
        }
    }
}
