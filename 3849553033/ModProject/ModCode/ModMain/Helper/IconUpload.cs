using MOD_tzPClH.Object;
using ModLib.Helper;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace MOD_tzPClH.Helper
{
    /// <summary>
    /// The icons of the items and the skills of the state for the website, one shared icon per game id for the whole
    /// website (FPage: POST tol/v1/icons/missing, then POST tol/v1/icons): after a sync that sent a state, the website is
    /// asked which ids have no icon yet, the missing ones are drawn from the game's own sprites (an item: the icon the game
    /// draws for it, UIIconTool; a skill: SpriteTool.GetMartialPropIcon), PNG of 64 x 64 at most (12 KiB), sent by 50, at
    /// most MAX_BATCHES calls a sync (the website counts them against its limit of syncs; the rest goes with the next
    /// sync). The luck of the game has no icon (a coloured label): none sent. Silent; an older website (404): nothing.
    /// </summary>
    public static class IconUpload
    {
        public const string MISSING_PATH = "tol/v1/icons/missing";
        public const string ICONS_PATH = "tol/v1/icons";
        /// <summary>Ids a call may ask (ICON_ASK_MAX), icons a call may send (ICON_BATCH), bytes of an icon (ICON_MAX_BYTES).</summary>
        public const int ASK_MAX = 2000, BATCH = 50, MAX_BYTES = 12 * 1024;
        /// <summary>Calls of icons a sync makes at most.</summary>
        public const int MAX_BATCHES = 4;
        /// <summary>The sizes tried for an icon, the largest first.</summary>
        private static readonly int[] SIZES = { 64, 48, 32 };
        private static readonly Regex ID = new Regex("^[A-Za-z0-9_.:-]{1,40}$", RegexOptions.Compiled);

        /// <summary>The last upload: "none" (nothing missing), "sent &lt;n&gt;", "http &lt;status&gt;", "skipped" (tests, logs).</summary>
        public static string Last { get; internal set; }

        private class Answer { public int Status; public Dictionary<string, List<string>> Missing; }
        private static volatile Answer _missingArrived;
        private static volatile string _sentArrived;
        private static string _modClient;

        /// <summary>The ids of a state to ask about: items (equipment and bag) and skills, valid ids only, once each.</summary>
        public static Dictionary<string, List<string>> IdsOf(CharacterState s)
        {
            var items = (s?.Equipment ?? new List<CharacterState.Item>()).Select(x => x.Id)
                .Concat((s?.Bag ?? new List<CharacterState.BagItem>()).Select(x => x.Id));
            var skills = (s?.Skills ?? new List<CharacterState.Skill>()).Select(x => x.Id);
            List<string> Clean(IEnumerable<string> ids) => ids.Where(x => x != null && ID.IsMatch(x)).Distinct().Take(ASK_MAX).ToList();
            return new Dictionary<string, List<string>> { ["item"] = Clean(items), ["skill"] = Clean(skills), ["luck"] = new List<string>() };
        }

        /// <summary>After a sync that sent <paramref name="state"/>: the website asked which icons it lacks (on a thread; the
        /// answer goes on in Tick, on the main thread).</summary>
        public static void Start(CharacterState state, string modClient)
        {
            if (state == null || !FouruWebsite.Account.CanSync) return;
            _modClient = modClient;
            var ids = IdsOf(state);
            if (ids["item"].Count + ids["skill"].Count == 0) { Last = "none"; return; }
            var json = JsonConvert.SerializeObject(ids);
            Task.Run(() =>
            {
                var r = FouruWebsite.Account.PostJson(MISSING_PATH, json, modClient);
                Dictionary<string, List<string>> missing = null;
                if (r.Status == 200)
                {
                    try
                    {
                        var m = JObject.Parse(r.Body)["missing"];
                        missing = new Dictionary<string, List<string>>();
                        foreach (var kind in new[] { "item", "skill" })
                            missing[kind] = m?[kind]?.ToObject<List<string>>() ?? new List<string>();
                    }
                    catch (Exception) { missing = null; }
                }
                _missingArrived = new Answer { Status = r.Status, Missing = missing };
            });
        }

        /// <summary>Every 200 ms on the main thread (WebsiteEvent): the missing icons drawn and sent, the results logged.</summary>
        public static void Tick()
        {
            var sent = _sentArrived;
            if (sent != null)
            {
                _sentArrived = null;
                Last = sent;
                DebugHelper.WriteLine($"MyriadRaces-Icons: {sent}");
            }
            var a = _missingArrived;
            if (a == null) return;
            _missingArrived = null;
            if (a.Status != 200 || a.Missing == null)
            {
                Last = a.Status == 404 ? "skipped" : "http " + a.Status;
                DebugHelper.WriteLine($"MyriadRaces-Icons: missing not asked ({Last})");
                return;
            }
            var icons = new List<object>();
            foreach (var id in a.Missing["item"])
            {
                if (icons.Count >= BATCH * MAX_BATCHES) break;
                var png = int.TryParse(id, out var propId) ? ItemIcon(propId) : null;
                if (png != null) icons.Add(new { Kind = "item", Id = id, Data = Convert.ToBase64String(png) });
            }
            foreach (var id in a.Missing["skill"])
            {
                if (icons.Count >= BATCH * MAX_BATCHES) break;
                var png = CharacterStateReader.LastSkillIcons.TryGetValue(id, out var sk) ? Png(SafeSprite(() => SpriteTool.GetMartialPropIcon(sk.BaseId, (MartialType)sk.Type, sk.Level))) : null;
                if (png != null) icons.Add(new { Kind = "skill", Id = id, Data = Convert.ToBase64String(png) });
            }
            if (icons.Count == 0) { Last = "none"; return; }
            var batches = Enumerable.Range(0, (icons.Count + BATCH - 1) / BATCH).Select(k => icons.Skip(k * BATCH).Take(BATCH).ToList()).ToList();
            var modClient = _modClient;
            Task.Run(() =>
            {
                int stored = 0, status = 200;
                foreach (var batch in batches)
                {
                    var r = FouruWebsite.Account.PostJson(ICONS_PATH, JsonConvert.SerializeObject(new { icons = batch }), modClient);
                    if (r.Status != 200) { status = r.Status; break; }
                    try { stored += (int?)JObject.Parse(r.Body)["stored"] ?? 0; } catch (Exception) { }
                }
                _sentArrived = status == 200 ? $"sent {stored} of {icons.Count}" : "http " + status;
            });
        }

        private static Sprite SafeSprite(Func<Sprite> get)
        {
            try { return get(); }
            catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Icons: no sprite: {ex.Message}"); return null; }
        }

        //the icon the game draws for an item (its own sprite, the one named by the item's config), as a PNG
        private static byte[] ItemIcon(int propId)
        {
            GameObject holder = null;
            try
            {
                var conf = g.conf.itemProps.GetItem(propId);
                if (conf == null || string.IsNullOrEmpty(conf.icon) || conf.icon == "0") return null;
                holder = new GameObject("MR_IconCapture");
                var props = DataProps.PropsData.NewProps(propId, 1);
                var icon = UIIconTool.CreatePropsIcon(g.world.playerUnit, props, holder.transform, 1f, true, false, false);
                Sprite sprite = null;
                var seen = new List<string>();
                if (icon != null)
                    foreach (var img in icon.GetComponentsInChildren<Image>(true))
                    {
                        if (img.sprite == null) continue;
                        seen.Add(img.gameObject.name + ":" + img.sprite.name);
                        // the game draws a copy of the sprite ("lingshi(Clone)")
                        if (img.sprite.name.Replace("(Clone)", string.Empty).Trim() == conf.icon) { sprite = img.sprite; break; }
                    }
                if (sprite == null) DebugHelper.WriteLine($"MyriadRaces-Icons: item {propId}: no sprite {conf.icon} among {string.Join(", ", seen)}");
                return Png(sprite);
            }
            catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Icons: item {propId}: {ex.Message}"); return null; }
            finally { try { if (holder != null) UnityEngine.Object.Destroy(holder); } catch { } }
        }

        //a sprite (a part of its atlas) as a square PNG of the largest size within MAX_BYTES (null: none)
        private static byte[] Png(Sprite sprite)
        {
            if (sprite == null || sprite.texture == null) return null;
            var tex = sprite.texture;
            var r = sprite.textureRect;
            var scale = new Vector2(r.width / tex.width, r.height / tex.height);
            var offset = new Vector2(r.x / tex.width, r.y / tex.height);
            foreach (var size in SIZES)
            {
                var png = PngWriter.Encode(PngWriter.FlipRows(PortraitCapture.Pixels(tex, size, size, scale, offset), size, size), size, size);
                if (png.Length <= MAX_BYTES) return png;
            }
            return null;
        }
    }
}
