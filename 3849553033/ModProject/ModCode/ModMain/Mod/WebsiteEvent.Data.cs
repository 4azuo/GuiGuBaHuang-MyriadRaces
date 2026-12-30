using MOD_tzPClH.Helper;
using MOD_tzPClH.Object;
using ModLib.Helper;
using ModLib.Object;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MOD_tzPClH.Mod
{
    /// <summary>
    /// The Data page of the Connect window: every request of the mod to the website since the game was started, what it sent and
    /// what came back, as it was (WebTraffic); and what the next sync would send, before anything is sent. The "?" buttons
    /// of the window (their text at the right: longer than the message box of the game holds) are here too.
    /// </summary>
    public partial class WebsiteEvent
    {
        /// <summary>Characters a line of a content (a Chinese one: two); the font of a line.</summary>
        public const int CONTENT_WIDTH = 130, LINE_FONT = 14;
        /// <summary>Height of the scrolled content, of one line, its width.</summary>
        private const float CONTENT_H = 508f, LINE_H = 20f, LINE_W = 846f;
        /// <summary>The lines in view: one text item a line (items of several lines ran over each other), moved as it scrolls.</summary>
        public static List<UIItemText> DataRows { get; } = new List<UIItemText>();

        private static bool _data;               // the page is shown
        private static WebTraffic.Call _call;    // the request shown (null: the list)
        private static bool _received;           // its answer is shown (false: what was sent)
        private static float _listAt, _contentAt; // how far the list and the content are scrolled: kept when the window is drawn again

        /// <summary>The scrolled list or content shown (tests).</summary>
        public static UIItemScroll DataScroll { get; private set; }

        /// <summary>The buttons of the page (tests): to it, the first View (the next sync), those of the requests, Received.</summary>
        public static UIItemButton DataButton { get; private set; }
        public static UIItemButton DataNext { get; private set; }
        public static List<UIItemButton> DataViews { get; } = new List<UIItemButton>();
        public static UIItemButton DataReceived { get; private set; }
        public static UIItemButton DataCopy { get; private set; }

        /// <summary>The "?" of the window (tests): the sync, the visitors, the data.</summary>
        public static UIItemButton SyncHelp { get; private set; }
        public static UIItemButton VisitorsHelp { get; private set; }
        public static UIItemButton DataHelp { get; private set; }

        /// <summary>The content shown (tests).</summary>
        public static string DataShown { get; private set; }

        private static UIItemButton Help(DuskScreen d, float x, float y, string key)
        {
            return d.Button(x, y, 32f, 32f, UICustomExtHelper.LABEL, () => { _help = _help == key ? null : key; _redraw = true; });
        }

        private static string _help;             // the text of a "?" is shown (its key)

        //the text of a "?" at the right: too long for the message box of the game
        private static void BuildHelp(DuskScreen d)
        {
            d.Text(-174f, 326f, 870f, 30f, GameTool.LS(_help + "_t"), d.Gold, 20, FontStyle.Bold);
            d.Text(-174f, 280f, 870f, 480f, GameTool.LS(_help), d.Ivory, 18);
            HelpBack = d.Button(605f, -256f, 170f, 40f, GameTool.LS("mr_data_back"), () => { _help = null; _redraw = true; }, 16);
        }

        public static UIItemButton HelpBack { get; private set; }

        private static void ToggleData()
        {
            var on = !_data;
            ShowCharacters();
            _data = on;
        }

        //the page of the characters again: every other page closed
        private static void ShowCharacters()
        {
            _data = _visitors = _visitorsAsk = _received = false;
            _asked = null;
            _call = null;
            _help = null;
            _listAt = _contentAt = 0f;
            _redraw = true;
        }

        private static void BuildData(DuskScreen d, WebsiteEvent me)
        {
            DataViews.Clear();
            DataNext = DataReceived = null;
            DataScroll = null;
            DataShown = null;
            if (_call != null) { BuildContent(d); return; }
            d.Text(-174f, 326f, 700f, 30f, GameTool.LS("mr_data_title"), d.Gold, 20, FontStyle.Bold);
            DataHelp = Help(d, 676f, 311f, "mr_data_help");
            var calls = WebTraffic.All();
            // what a sync would send now, without sending it
            d.Picture(261f, 258f, 874f, 54f, null, new Color(0.95f, 0.78f, 0.45f, 0.20f));
            d.Text(-160f, 271f, 660f, 28f, GameTool.LS("mr_data_next"), d.Gold, 18, FontStyle.Bold);
            DataNext = d.Button(610f, 258f, 150f, 38f, GameTool.LS("mr_data_view"), () => { View(NextSync(me)); }, 16);
            if (calls.Count == 0)
                d.Text(-150f, 80f, 822f, 60f, GameTool.LS("mr_data_none"), d.Ivory, 18, FontStyle.Normal, TextAnchor.MiddleCenter);
            const float ROW = 57f;
            var scroll = Scrolled(d, 226f, 500f, calls.Count * ROW);
            var y = ROW / 2f;
            foreach (var c in calls)
            {
                Put(d, scroll, d.Picture(0f, 0f, 854f, 52f, null, new Color(1f, 1f, 1f, 0.06f)), -10f, y);
                Put(d, scroll, d.Text(0f, 0f, 680f, 24f, GameTool.LS(WebTraffic.TextOf(c.Kind)), d.Ivory, 17, FontStyle.Bold), -81f, y - 11f);
                var state = c.Status == 0 ? GameTool.LS("mr_data_failed") : "HTTP " + c.Status;
                Put(d, scroll, d.Text(0f, 0f, 680f, 22f, $"{c.At:HH:mm:ss}  \u00B7  " + LocalTextHelper.LSF("mr_data_sizes", WebTraffic.SizeText(c.SentBytes), WebTraffic.SizeText(c.GotBytes)) + "  \u00B7  " + state, c.Status == 200 ? d.Dim : d.Rose, 14), -81f, y + 12f);
                var view = d.Button(0f, 0f, 150f, 38f, GameTool.LS("mr_data_view"), () => { View(c); }, 16);
                Put(d, scroll, view, 333f, y);
                DataViews.Add(view);
                y += ROW;
            }
            KeepPlace(scroll, _listAt, v => _listAt = v);
        }

        private static void View(WebTraffic.Call c)
        {
            _call = c;
            _received = false;
            _contentAt = 0f;
            _redraw = true;
        }

        private static WebTraffic.Call NextSync(WebsiteEvent me)
        {
            var json = JsonConvert.SerializeObject(new { code = me.MakeCode().Encode() });
            return new WebTraffic.Call { At = DateTime.Now, Method = "POST", Path = SYNC_PATH, Sent = WebTraffic.Readable(json), Got = string.Empty };
        }

        //one request: what was sent, or what came back
        private static void BuildContent(DuskScreen d)
        {
            var c = _call;
            var next = c.Kind == null;
            var body = _received ? c.Got : c.Sent;
            DataShown = $"{c.Method} {c.Path}\n{(string.IsNullOrEmpty(body) ? GameTool.LS("mr_data_empty") : body)}";
            var lines = WebTraffic.Lines(DataShown, CONTENT_WIDTH);
            d.Text(-174f, 326f, 700f, 30f, next ? GameTool.LS("mr_data_next") : GameTool.LS(WebTraffic.TextOf(c.Kind)) + $"  \u00B7  {c.At:HH:mm:ss}", d.Gold, 20, FontStyle.Bold);
            var scroll = Scrolled(d, 288f, CONTENT_H, lines.Count * LINE_H + 8f);
            KeepPlace(scroll, _contentAt, v => { _contentAt = v; ShowLines(d, scroll, lines); });
            DataRows.Clear();
            for (var i = 0; i < (int)(CONTENT_H / LINE_H) + 2; i++)
            {
                var row = d.Text(0f, 0f, LINE_W, LINE_H, string.Empty, d.Ivory, LINE_FONT, FontStyle.Normal, TextAnchor.MiddleLeft);
                // the texts as they are: a colour tag in a name is shown, not applied
                row.Item.supportRichText = false;
                row.Item.horizontalOverflow = HorizontalWrapMode.Overflow;
                Put(d, scroll, row, -10f, 0f);
                DataRows.Add(row);
            }
            ShowLines(d, scroll, lines);
            const float y = -256f;
            if (!next)
            {
                d.Button(-90f, y, 170f, 40f, (_received ? string.Empty : "\u25CF ") + GameTool.LS("mr_data_sent"), () => { _received = false; _contentAt = 0f; _redraw = true; }, 16);
                DataReceived = d.Button(95f, y, 170f, 40f, (_received ? "\u25CF " : string.Empty) + GameTool.LS("mr_data_got"), () => { _received = true; _contentAt = 0f; _redraw = true; }, 16);
            }
            var all = DataShown;
            DataCopy = d.Button(420f, y, 170f, 40f, GameTool.LS("mr_data_copy"), () => { GUIUtility.systemCopyBuffer = all; Result(GameTool.LS("mr_data_copied")); }, 16);
            d.Button(605f, y, 170f, 40f, GameTool.LS("mr_data_back"), () => { _call = null; _redraw = true; }, 16);
        }

        //the lines in view put in the items, each at its own place: the length of the content does not matter
        private static void ShowLines(DuskScreen d, UIItemScroll s, List<string> lines)
        {
            var first = Math.Max(0, (int)(s.Content.anchoredPosition.y / (LINE_H * d.K)));
            for (var i = 0; i < DataRows.Count; i++)
            {
                var n = first + i;
                var item = DataRows[i].Item;
                var line = n < lines.Count ? lines[n] : string.Empty;
                s.Move(DataRows[i], -10f * d.K, (n + 0.5f) * LINE_H * d.K);
                if (item.text == line) continue;
                item.fontSize = Mathf.RoundToInt(LINE_FONT * d.K);
                // by the item: the window writes its own text back every refresh
                DataRows[i].Set(line);
                // a line of wide letters: smaller, nothing cut at the edge
                var wide = item.preferredWidth / (LINE_W * d.K);
                if (wide > 1f) item.fontSize = Math.Max(6, (int)(item.fontSize / wide));
            }
        }

        //a scrolled area as wide as the panel, by its top; its thumb light on the dark panel
        private static UIItemScroll Scrolled(DuskScreen d, float top, float h, float content)
        {
            var s = d.Ui.AddScroll(261f * d.K, (top - h / 2f) * d.K, 874f * d.K, h * d.K);
            s.Thumb.Item.color = new Color(0.95f, 0.78f, 0.45f, 0.75f);
            s.ContentHeight = content * d.K;
            DataScroll = s;
            return s;
        }

        //an item in the scrolled area: x from its middle, y down from the top, in units of the screen
        private static void Put(DuskScreen d, UIItemScroll s, UIItemBase item, float x, float y) => s.Attach(item, x * d.K, y * d.K);

        //the area where it was before the window was drawn again (the copy of a content draws it again)
        private static void KeepPlace(UIItemScroll s, float at, Action<float> keep)
        {
            s.Content.anchoredPosition = new Vector2(0f, Math.Max(0f, Math.Min(s.ContentHeight - s.Height, at)));
            s.UpdateThumb();
            s.Scroll.onValueChanged.AddListener(ActionHelper.TracedUnityAction<Vector2>(_ => keep(s.Content.anchoredPosition.y)));
        }
    }
}
