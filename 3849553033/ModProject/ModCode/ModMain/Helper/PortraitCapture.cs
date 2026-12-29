using MOD_tzPClH.Object;
using ModLib.Helper;
using System;
using UnityEngine;
using UnityEngine.UI;

namespace MOD_tzPClH.Helper
{
    /// <summary>
    /// The portrait of a character for the website: the game's portrait art (ModLib PortraitHelper, the art of the NPC info
    /// and the dramas, from the head to the thighs) drawn on a canvas of its own outside the screen, read after a few
    /// frames (the art is drawn into a texture), encoded as a PNG of 4:5 (PngWriter: compressed). Smaller sizes are tried
    /// when the PNG is over the website's limit.
    /// </summary>
    public static class PortraitCapture
    {
        /// <summary>The largest portrait the website takes (FPage PORTRAIT_MAX_BYTES).</summary>
        public const int MAX_BYTES = 128 * 1024;
        /// <summary>The sizes tried, the largest first (4:5).</summary>
        private static readonly (int W, int H)[] SIZES = { (256, 320), (200, 250), (160, 200), (128, 160) };
        /// <summary>The size the art is drawn at (larger than the portrait: a part of it is kept).</summary>
        public const int DRAW_W = 440, DRAW_H = 550;
        /// <summary>The part of the drawing kept (UV, from the bottom left): the art fills the top middle of the texture
        /// (about its top 55 %), the 4:5 box around it (same share of width and height: the drawing is 4:5 too).</summary>
        public const float CROP = 0.58f, CROP_X = 0.21f, CROP_Y = 0.41f;
        /// <summary>Frames waited before the texture of the art is read.</summary>
        public const int WAIT_FRAMES = 10;

        /// <summary>The looks of a unit as a short text (the parts of its art and their places; null: no looks): the portrait is
        /// drawn again only when it changed.</summary>
        public static string LookOf(WorldUnitBase w)
        {
            try
            {
                var m = w?.GetModelData();
                if (m == null) return null;
                return string.Join(",", m.sex, m.GetHat(), m.GetHair(), m.GetHairFront(), m.GetHead(), m.GetEyebrows(), m.GetEyes(), m.GetNose(), m.GetMouth(),
                    m.GetBody(), m.GetBack(), m.GetForehead(), m.GetFaceFull(), m.GetFaceLeft(), m.GetFaceRight(),
                    m.eyebrowsOffsetY, m.eyesOffsetY, m.noseOffsetY, m.mouthOffsetY);
            }
            catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Portrait: looks not read: {ex.Message}"); return null; }
        }

        /// <summary>Draws the portrait of a unit and calls <paramref name="done"/> on the main thread with the PNG (null: no
        /// looks, or it could not be read).</summary>
        public static void Capture(WorldUnitBase w, Action<byte[]> done)
        {
            var data = w?.GetModelData();
            if (data == null) { done(null); return; }
            GameObject root = null;
            RawImage img = null;
            int cw = DRAW_W, ch = DRAW_H;
            try
            {
                root = new GameObject("MR_PortraitCapture");
                var canvas = root.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = -32000;
                // outside the screen: drawn, never seen
                img = PortraitHelper.Draw(root.transform, data, new Vector2(cw, ch), new Vector2(-cw * 4f, -ch * 4f));
            }
            catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Portrait: not drawn: {ex.Message}"); }
            if (img == null) { Destroy(root); done(null); return; }
            g.timer.Frame(ActionHelper.TracedIl2Action(() =>
            {
                byte[] png = null;
                try { png = Read(img.texture); }
                catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Portrait: not read: {ex.Message}"); }
                Destroy(root);
                done(png);
            }), WAIT_FRAMES, false);
        }

        //the texture as a PNG of the largest size within MAX_BYTES (null: too big at every size)
        private static byte[] Read(Texture tex)
        {
            if (tex == null) return null;
            foreach (var (w, h) in SIZES)
            {
                var png = PngWriter.Encode(PngWriter.FlipRows(Pixels(tex, w, h, new Vector2(CROP, CROP), new Vector2(CROP_X, CROP_Y)), w, h), w, h);
                DebugHelper.WriteLine($"MyriadRaces-Portrait: {w} x {h}: {png.Length / 1024} KiB");
                if (png.Length <= MAX_BYTES) return png;
            }
            return null;
        }

        /// <summary>The RGBA pixels of a part of a texture (UV <paramref name="scale"/> and <paramref name="offset"/>, from the
        /// bottom left) scaled to w x h (rows from the bottom, as Unity reads them). Also the icons (IconUpload).</summary>
        public static byte[] Pixels(Texture tex, int w, int h, Vector2 scale, Vector2 offset)
        {
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            var prev = RenderTexture.active;
            try
            {
                // the part of the drawing with the art, scaled to the portrait
                Graphics.Blit(tex, rt, scale, offset);
                RenderTexture.active = rt;
                var t2 = new Texture2D(w, h, TextureFormat.RGBA32, false);
                t2.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                t2.Apply();
                // GetPixels32 (not the generic GetRawTextureData<byte>: no AOT code for it in the game)
                var px = t2.GetPixels32();
                var bytes = new byte[w * h * 4];
                for (var i = 0; i < px.Length && i < w * h; i++)
                {
                    var c = px[i];
                    bytes[i * 4] = c.r;
                    bytes[i * 4 + 1] = c.g;
                    bytes[i * 4 + 2] = c.b;
                    bytes[i * 4 + 3] = c.a;
                }
                UnityEngine.Object.Destroy(t2);
                return bytes;
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        private static void Destroy(GameObject go)
        {
            try { if (go != null) UnityEngine.Object.Destroy(go); } catch { }
        }
    }
}
