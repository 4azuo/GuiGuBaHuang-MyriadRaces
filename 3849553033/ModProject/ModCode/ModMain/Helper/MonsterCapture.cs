using MOD_tzPClH.Object;
using ModLib.Helper;
using ModLib.Object;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MOD_tzPClH.Helper
{
    /// <summary>
    /// The picture of a monster for the website: the game has no icon of its monsters, so the model of the battle (the
    /// prefab "Battle/Monst/&lt;model&gt;" of its line in BattleUnitBase) is placed far away, out of any battle, filmed once by a
    /// camera of its own and removed. Filmed on black and on white: the two give the colours and how opaque each pixel is,
    /// whatever the shaders of the model. Main thread only.
    /// </summary>
    public static class MonsterCapture
    {
        private const string FOLDER = "Battle/Monst/";
        private static readonly Vector3 ORIGIN = new Vector3(-36000f, -36000f, 0f);
        /// <summary>Pixels of the film, and the sizes tried for the picture (the largest within the bytes allowed).</summary>
        private const int FILM = 256;
        private static readonly int[] SIZES = { 112, 96, 80, 64, 48 };

        /// <summary>Why the last picture was not made (tests, logs).</summary>
        public static string LastError { get; private set; }

        /// <summary>The looks of a monster in the shape of a cultivator: "sex_2|body_6006|hair_102" (a third of the bosses), put together by the game.</summary>
        private static BattleModelHumanData Human(string model)
        {
            var d = new BattleModelHumanData();
            foreach (var part in model.Split('|'))
            {
                var i = part.LastIndexOf('_');
                if (i < 0 || !int.TryParse(part.Substring(i + 1), out var id)) continue;
                switch (part.Substring(0, i))
                {
                    case "sex": d.sex = id; break;
                    case "body": d.body = id; break;
                    case "hair": d.hair = id; break;
                    case "back": d.back = id; break;
                    case "hat": d.hat = id; break;
                    case "head": d.head = id; break;
                }
            }
            return d;
        }

        /// <summary>The PNG of a monster by its BattleUnitBase id, at most <paramref name="maxBytes"/> (null: none).</summary>
        public static byte[] Png(int baseId, int maxBytes)
        {
            LastError = null;
            GameObject root = null;
            RenderTexture film = null;
            try
            {
                var model = g.conf.battleUnitBase.GetItem(baseId)?.model;
                if (string.IsNullOrEmpty(model) || model == "0") return Fail("no model");
                root = new GameObject("MR_MonsterCapture");
                root.transform.position = ORIGIN;
                // made asleep: none of its scripts starts out of a battle
                root.SetActive(false);
                GameObject go;
                if (model.Contains("|"))
                {
                    go = BattleModelTool.CreateHumanDressID(Human(model));
                    if (go == null) return Fail($"no model {model}");
                    go.transform.SetParent(root.transform, false);
                }
                else
                {
                    var prefab = EffectStage.Load(FOLDER + model);
                    if (prefab == null) return Fail($"no prefab {model}");
                    go = UnityEngine.Object.Instantiate(prefab, root.transform);
                }
                EffectStage.RemoveScripts(go);
                go.transform.localPosition = Vector3.zero;
                foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = EffectStage.LAYER;
                root.SetActive(true);
                go.SetActive(true);
                foreach (var a in go.GetComponentsInChildren<Animator>(false)) { try { a.Update(0.05f); } catch { } }

                var seen = go.GetComponentsInChildren<Renderer>(false).Where(IsBody).ToList();
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) if (!seen.Any(x => x == r)) r.enabled = false;
                if (seen.Count == 0) return Fail($"{model}: nothing to draw");
                var box = seen[0].bounds;
                foreach (var r in seen.Skip(1)) box.Encapsulate(r.bounds);
                if (box.size.x <= 0.01f || box.size.y <= 0.01f) return Fail($"{model}: empty");

                film = new RenderTexture(FILM, FILM, 16, RenderTextureFormat.ARGB32);
                film.Create();
                var camObj = new GameObject("MR_MonsterCamera");
                camObj.transform.SetParent(root.transform, false);
                camObj.transform.position = new Vector3(box.center.x, box.center.y, box.min.z - 50f);
                var cam = camObj.AddComponent<Camera>();
                cam.enabled = false;
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.cullingMask = 1 << EffectStage.LAYER;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 200f + box.size.z;
                cam.targetTexture = film;
                cam.orthographicSize = Math.Max(box.size.x, box.size.y) * 0.52f;

                // the bounds hold empty parts of the sprites: filmed whole, then again closer on what is drawn
                var part = PixelBox.Of(Film(cam, film), FILM);
                if (part.IsEmpty) return Fail($"{model}: nothing seen");
                var unit = cam.orthographicSize * 2f / FILM;
                camObj.transform.position += new Vector3((part.CenterX - FILM / 2f) * unit, (part.CenterY - FILM / 2f) * unit, 0f);
                cam.orthographicSize = Math.Max(part.Width, part.Height) * unit * 0.53f;
                var px = Film(cam, film);

                foreach (var size in SIZES)
                {
                    var png = PngWriter.Encode(PngWriter.FlipRows(PixelBox.Shrink(px, FILM, size), size, size), size, size);
                    if (png.Length <= maxBytes) return png;
                }
                return Fail($"{model}: too big");
            }
            catch (Exception ex) { return Fail(ex.Message); }
            finally
            {
                try { if (root != null) UnityEngine.Object.DestroyImmediate(root); } catch { }
                try { if (film != null) { film.Release(); UnityEngine.Object.Destroy(film); } } catch { }
            }
        }

        private static byte[] Fail(string why) { LastError = why; return null; }

        //the body of the model: its sprites and meshes, not its particles, trails and lines
        private static bool IsBody(Renderer r)
        {
            if (r == null || !r.enabled) return false;
            var s = r.TryCast<SpriteRenderer>();
            if (s != null) return s.sprite != null && s.color.a > 0.05f && !r.gameObject.name.ToLowerInvariant().Contains("shadow");
            return r.TryCast<SkinnedMeshRenderer>() != null || r.TryCast<MeshRenderer>() != null;
        }

        //what the camera sees, with its transparency
        private static byte[] Film(Camera cam, RenderTexture film)
        {
            byte[] Shot(Color back)
            {
                cam.backgroundColor = back;
                cam.Render();
                return PortraitCapture.Pixels(film, FILM, FILM, Vector2.one, Vector2.zero);
            }
            return PixelBox.Unblend(Shot(Color.black), Shot(Color.white));
        }
    }
}
