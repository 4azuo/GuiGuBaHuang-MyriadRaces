using MOD_tzPClH.Mod;
using ModLib.Helper;
using ModLib.Object;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MOD_tzPClH.Helper
{
    /// <summary>
    /// The painted screens of Myriad Races (RaceChoiceWindow, the Connect window): a UICustom1 whose parchment, title and
    /// buttons are hidden under the backdrop race_back.jpg (1600 x 940), drawn in units of a canvas 1080 high, the centre of
    /// the screen at 0, 0 (y up). The pictures: ModImg race_*.jpg, painted by marketing/race-cards.
    /// </summary>
    public class DuskScreen
    {
        public const string BACK_IMAGE = "race_back.jpg";

        /// <summary>The picture of a race (420 x 640).</summary>
        public static string ImageOf(string raceId) => $"race_{raceId}.jpg";

        public UICustom1 Ui { get; }

        /// <summary>Units of the canvas for one unit of the screen.</summary>
        public float K { get; }

        // the colors: of the instance (a static field of a Unity struct would load Unity in the unit tests)
        public Color Gold = new Color(0.95f, 0.78f, 0.45f);
        public Color Ivory = new Color(0.95f, 0.92f, 0.84f);
        public Color Dim = new Color(0.70f, 0.66f, 0.74f);
        public Color Rose = new Color(0.93f, 0.55f, 0.58f);
        public Color Green = new Color(0.62f, 0.88f, 0.55f);
        public Color Panel = new Color(0.03f, 0.015f, 0.06f, 0.78f);
        public Color Bronze = new Color(0.42f, 0.29f, 0.14f, 1f);

        public DuskScreen(UICustom1 ui)
        {
            Ui = ui;
            K = UIHelper.GetUIBoxHeight() / 1080f;
            // the parchment, the title and the buttons of the game's window (the items of ModLib are not in Root)
            var root = ui.UI.transform.Find("Root");
            if (root != null) root.gameObject.SetActive(false);
            // the map behind darkened (it takes the clicks), the backdrop
            Picture(0f, 0f, 6000f, 4000f, null, new Color(0f, 0f, 0f, 0.6f)).Item.raycastTarget = true;
            var back = Pictures.Get(BACK_IMAGE);
            Picture(0f, 0f, 1600f, 940f, back, back != null ? Color.white : new Color(0.10f, 0.06f, 0.15f, 1f));
        }

        /// <summary>A picture (null: a plain colour) by its centre; it takes no click.</summary>
        public UIItemImage Picture(float x, float y, float w, float h, Sprite s, Color color)
        {
            var img = Ui.AddImage(x * K, y * K, s);
            img.Size(w * K, h * K);
            img.Item.color = color;
            img.Item.raycastTarget = false;
            return img;
        }

        /// <summary>The picture of a race in a bronze edge (a plain one for a race without a picture).</summary>
        public UIItemImage Race(string raceId, float x, float y, float w, float h)
        {
            Picture(x, y, w + 4f, h + 4f, null, Bronze);
            var art = string.IsNullOrEmpty(raceId) ? null : Pictures.Get(ImageOf(raceId));
            return Picture(x, y, w, h, art, art != null ? Color.white : new Color(0.22f, 0.14f, 0.30f, 1f));
        }

        /// <summary>A text wrapped in a box, by its top left corner.</summary>
        public UIItemText Text(float left, float top, float w, float h, string text, Color color, int size, FontStyle style = FontStyle.Normal, TextAnchor anchor = TextAnchor.UpperLeft)
        {
            var t = Ui.AddText((left + w / 2f) * K, (top - h / 2f) * K, text).Format(color, Mathf.RoundToInt(size * K), style)
                .Align(anchor, VerticalWrapMode.Overflow, HorizontalWrapMode.Wrap);
            t.Item.rectTransform.sizeDelta = new Vector2(w * K, h * K);
            t.Item.raycastTarget = false;
            return t;
        }

        /// <summary>A button by its centre.</summary>
        public UIItemButton Button(float x, float y, float w, float h, string text, Action act, int size = 18)
        {
            var b = Ui.AddButton(x * K, y * K, act, text).Size(w * K, h * K).Align(TextAnchor.MiddleCenter);
            b.Format(Color.black, Mathf.RoundToInt(size * K));
            return b;
        }

        /// <summary>A click on a picture.</summary>
        public static Button Click(UIItemImage img, Action act)
        {
            img.Item.raycastTarget = true;
            var click = img.Item.gameObject.AddComponent<Button>();
            click.onClick.AddListener(ActionHelper.TracedUnityAction(act));
            return click;
        }

        //the pictures read once; a nested class: its Unity types load only with a window (not in the unit tests)
        private static class Pictures
        {
            private static readonly Dictionary<string, Sprite> Loaded = new Dictionary<string, Sprite>();
            public static Sprite Get(string file)
            {
                // the game frees the pictures it does not show when a scene changes: read again then
                if (Loaded.TryGetValue(file, out var s) && s != null && s.texture != null) return s;
                try { s = SpriteHelper.GetImage(ModMain.ModObj.ModId, file); }
                catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces: picture {file}: {ex.Message}"); s = null; }
                Loaded[file] = s;
                return s;
            }
        }
    }
}
