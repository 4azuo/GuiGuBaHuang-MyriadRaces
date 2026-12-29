using MOD_tzPClH.Helper;
using MOD_tzPClH.Object;
using ModLib.Helper;
using ModLib.Object;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace MOD_tzPClH.Mod
{
    /// <summary>
    /// The screen where the player chooses a race (RaceEvent.AskPlayer): a UICustom1 whose parchment, title and buttons are
    /// hidden under a painted backdrop; a picture card a race (ModImg race_&lt;id&gt;.jpg, made by marketing/race-cards), a
    /// click on one shows its lore, strengths and weaknesses under the cards and the button that takes it. It has no close
    /// button: the race is chosen once; closed in another way (Esc), it is opened again (RaceEvent.Watch).
    /// A race without a picture (a config changed by the player) has a plain card.
    /// </summary>
    public static class RaceChoiceWindow
    {
        /// <summary>Cards on one page (more races: "other races" goes to the next page).</summary>
        public const int CARDS = 6;

        /// <summary>Pages of the window.</summary>
        public static int Pages => Math.Max(1, (RaceEvent.Conf.Races.Count + CARDS - 1) / CARDS);

        /// <summary>The window (null: closed), its page, the race looked at (null: none yet).</summary>
        public static UICustom1 Window { get; private set; }
        public static int Page { get; private set; }
        public static string Selected { get; private set; }

        /// <summary>What the window shows of the race looked at (tests).</summary>
        public static RaceTips Tips { get; private set; }

        /// <summary>The cards of the page (race id -> its click) and the button that takes the race (tests).</summary>
        public static Dictionary<string, Button> Cards { get; } = new Dictionary<string, Button>();
        public static Button ConfirmButton => _confirm?.Item;

        private class Card { public string Race; public UIItemImage Frame, Picture; }
        private static readonly List<Card> _cards = new List<Card>();
        private static UIItemText _name, _lore, _good, _bad, _goodTitle, _badTitle, _taoist, _hint;
        private static UIItemButton _confirm;

        /// <summary>The window is shown.</summary>
        public static bool IsOpen()
        {
            try { return Window != null && Window.UI != null && Window.UI.gameObject != null && Window.UI.gameObject.activeInHierarchy; }
            catch { return false; }
        }

        /// <summary>Opens the window (after a window of its type open now); open already: nothing.</summary>
        public static void Open()
        {
            if (IsOpen()) return;
            Window = null;
            Selected = null;
            UICustom1.WhenFree(() => { if (RaceEvent.Choosing && !IsOpen()) Draw(0); });
        }

        /// <summary>Closes the window (nothing chosen).</summary>
        public static void Close()
        {
            var open = IsOpen();
            Window = null;
            Selected = null;
            Tips = null;
            Cards.Clear();
            _cards.Clear();
            if (open) g.ui.CloseUI(UIType.TextInfoLong);
        }

        private static void Draw(int page)
        {
            Page = ((page % Pages) + Pages) % Pages;
            Selected = null;
            Window = new UICustom1(GameTool.LS("mr_race"));
            try { Build(Window); }
            catch (Exception ex) { DebugHelper.WriteLine(ex); }
        }

        private static void Build(UICustom1 ui)
        {
            Cards.Clear();
            _cards.Clear();
            var d = new DuskScreen(ui);
            var k = d.K;
            Color gold = d.Gold, ivory = d.Ivory, rose = d.Rose, green = d.Green;

            // the question, and that it is for good (the second line of the text)
            var ask = GameTool.LS("mr_race_choose_text").Replace("\r", string.Empty).Split(new[] { '\n' }, 2);
            d.Text(-700f, 442f, 1400f, 44f, ask[0].Trim(), gold, 22, FontStyle.Bold, TextAnchor.MiddleCenter);
            if (ask.Length > 1) d.Text(-700f, 398f, 1400f, 28f, ask[1].Trim(), rose, 17, FontStyle.Normal, TextAnchor.MiddleCenter);

            // the cards
            const float cw = 222f, ch = 338f, gap = 20f, cy = 190f;
            var races = RaceEvent.Conf.Races.Skip(Page * CARDS).Take(CARDS).ToList();
            var x0 = -(races.Count * cw + (races.Count - 1) * gap) / 2f + cw / 2f;
            for (var i = 0; i < races.Count; i++)
            {
                var id = races[i].Id;
                var x = x0 + i * (cw + gap);
                var card = new Card { Race = id };
                card.Frame = d.Picture(x, cy, cw + 12f, ch + 12f, null, gold);
                card.Frame.Item.gameObject.SetActive(false);
                card.Picture = d.Race(id, x, cy, cw, ch);
                d.Text(x - cw / 2f, cy - ch / 2f + 50f, cw, 44f, RaceEvent.RaceName(id), ivory, RaceEvent.RaceName(id).Length > 14 ? 17 : 22, FontStyle.Bold, TextAnchor.MiddleCenter);
                Cards[id] = DuskScreen.Click(card.Picture, () => Select(id));
                _cards.Add(card);
            }

            // the race looked at
            d.Picture(0f, -158f, 1432f, 296f, null, d.Panel);
            _hint = d.Text(-690f, -20f, 1380f, 276f, GameTool.LS("mr_race_hint"), ivory, 20, FontStyle.Italic, TextAnchor.MiddleCenter);
            _name = d.Text(-690f, -20f, 1380f, 36f, string.Empty, gold, 26, FontStyle.Bold, TextAnchor.MiddleCenter);
            _lore = d.Text(-690f, -58f, 1380f, 50f, string.Empty, ivory, 18, FontStyle.Italic, TextAnchor.MiddleCenter);
            _goodTitle = d.Text(-690f, -116f, 670f, 26f, string.Empty, green, 19, FontStyle.Bold);
            _badTitle = d.Text(20f, -116f, 670f, 26f, string.Empty, rose, 19, FontStyle.Bold);
            _good = d.Text(-690f, -144f, 670f, 100f, string.Empty, ivory, 18);
            _bad = d.Text(20f, -144f, 670f, 100f, string.Empty, ivory, 18);
            _taoist = d.Text(-690f, -250f, 1380f, 48f, string.Empty, gold, 17, FontStyle.Normal, TextAnchor.MiddleCenter);

            _confirm = ui.AddButton(0f, -368f * k, Confirm, string.Empty).Size(540f * k, 56f * k).Align(TextAnchor.MiddleCenter);
            _confirm.Format(Color.black, Mathf.RoundToInt(22 * k), FontStyle.Bold);
            _confirm.Item.gameObject.SetActive(false);
            if (Pages > 1)
                ui.AddButton(600f * k, -368f * k, () => Draw(Page + 1), GameTool.LS("mr_race_more")).Size(200f * k, 44f * k).Align(TextAnchor.MiddleCenter);
        }

        /// <summary>A race looked at (nothing is chosen yet): its card lit, its texts, the button that takes it.</summary>
        public static void Select(string raceId)
        {
            if (!IsOpen() || _cards.All(x => x.Race != raceId)) return;
            Selected = raceId;
            foreach (var card in _cards)
            {
                var on = card.Race == raceId;
                card.Frame.Item.gameObject.SetActive(on);
                if (card.Picture.Item.sprite != null) card.Picture.Item.color = on ? Color.white : new Color(0.55f, 0.55f, 0.6f, 1f);
            }
            var name = RaceEvent.RaceName(raceId);
            Tips = RaceTips.Of(GameTool.LS(RaceEvent.RaceText(raceId, "_tips")), name);
            _hint.Set(string.Empty);
            _name.Set(name);
            _lore.Set(GameTool.LS(RaceEvent.RaceText(raceId, "_lore")));
            _goodTitle.Set(GameTool.LS("mr_race_strengths"));
            _good.Set(Tips.Strengths);
            _badTitle.Set(Tips.Weaknesses.Length > 0 ? GameTool.LS("mr_race_weaknesses") : string.Empty);
            _bad.Set(Tips.Weaknesses);
            _taoist.Set(Tips.Taoist);
            _confirm.Set(LocalTextHelper.LSF("mr_race_confirm", name));
            _confirm.Item.gameObject.SetActive(true);
        }

        /// <summary>The race looked at is taken.</summary>
        public static void Confirm()
        {
            var race = Selected;
            if (race == null || !IsOpen()) return;
            Close();
            RaceEvent.Choose(race);
        }
    }
}
