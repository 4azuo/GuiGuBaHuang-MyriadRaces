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
    /// sync). A monster killed has no icon in the game: its model is filmed (MonsterCapture), one every 200 ms so the game is
    /// not held, at most MAX_MONSTERS a sync, the rest with the next ones. The luck of the game has no icon (a coloured label): none sent. Silent; an older website (404): nothing.
    /// The character is sent every month: an id the website has (or got) is not asked again in the same game session, and
    /// after a refusal nothing is asked for PAUSE_MINUTES.
    /// </summary>
    public static class IconUpload
    {
        public const string MISSING_PATH = "tol/v1/icons/missing";
        public const string ICONS_PATH = "tol/v1/icons";
        /// <summary>Ids a call may ask (ICON_ASK_MAX), icons a call may send (ICON_BATCH), bytes of an icon (ICON_MAX_BYTES).</summary>
        public const int ASK_MAX = 2000, BATCH = 50, MAX_BYTES = 12 * 1024;
        /// <summary>Calls of icons a sync makes at most.</summary>
        public const int MAX_BATCHES = 4;
        /// <summary>Pictures of monsters made after a sync at most (one call).</summary>
        public const int MAX_MONSTERS = 50;
        /// <summary>The sizes tried for an icon, the largest first.</summary>
        private static readonly int[] SIZES = { 64, 48, 32 };
        private static readonly Regex ID = new Regex("^[A-Za-z0-9_.:-]{1,40}$", RegexOptions.Compiled);

        /// <summary>The last upload: "none" (nothing missing), "sent &lt;n&gt;", "http &lt;status&gt;", "skipped" (tests, logs).</summary>
        public static string Last { get; internal set; }

        /// <summary>Minutes without a call after the website refused one (4xx).</summary>
        public const int PAUSE_MINUTES = 10;
        private static DateTime _pausedUntil;
        //"kind:id" the website has, in this game session (main thread only)
        private static readonly HashSet<string> _known = new HashSet<string>();

        /// <summary>Everything asked again at the next sync (tests; a sync the player started).</summary>
        public static void Forget() { _known.Clear(); _pausedUntil = DateTime.MinValue; }

        private class Answer { public int Status; public Dictionary<string, List<string>> Asked, Missing; }
        private static volatile Answer _missingArrived;
        private class Sent { public int Status; public string Text; public List<string> Keys; }
        private static volatile Sent _sentArrived;
        private static string _modClient;
        //the monsters still to film (their ids), the pictures made and not sent yet (main thread only)
        private static readonly Queue<string> _toFilm = new Queue<string>();
        private static readonly List<object> _films = new List<object>();
        private static readonly List<string> _filmKeys = new List<string>();

        /// <summary>The ids of a state to ask about: items (equipment and bag), skills and monsters, valid ids only, once each.</summary>
        public static Dictionary<string, List<string>> IdsOf(CharacterState s)
        {
            var items = (s?.Equipment ?? new List<CharacterState.Item>()).Select(x => x.Id)
                .Concat((s?.Bag ?? new List<CharacterState.BagItem>()).Select(x => x.Id));
            var skills = (s?.Skills ?? new List<CharacterState.Skill>()).Select(x => x.Id);
            var monsters = (s?.Monsters ?? new List<CharacterState.MonsterItem>()).Select(x => x.Id);
            List<string> Clean(IEnumerable<string> ids) => ids.Where(x => x != null && ID.IsMatch(x)).Distinct().Take(ASK_MAX).ToList();
            return new Dictionary<string, List<string>> { ["item"] = Clean(items), ["skill"] = Clean(skills), ["luck"] = new List<string>(), ["monster"] = Clean(monsters) };
        }

        /// <summary>After a sync that sent <paramref name="state"/>: the website asked which icons it lacks (on a thread; the
        /// answer goes on in Tick, on the main thread).</summary>
        public static void Start(CharacterState state, string modClient)
        {
            if (state == null || !FouruWebsite.Account.CanSync) return;
            _modClient = modClient;
            if (DateTime.UtcNow < _pausedUntil) { Last = "paused"; return; }
            var ids = IdsOf(state);
            foreach (var kind in ids.Keys.ToList()) ids[kind] = ids[kind].Where(x => !_known.Contains(kind + ":" + x)).ToList();
            if (ids.Values.All(x => x.Count == 0)) { Last = "none"; return; }
            var json = JsonConvert.SerializeObject(ids);
            Task.Run(() =>
            {
                var r = WebCalls.PostJson(MISSING_PATH, json, modClient);
                Dictionary<string, List<string>> missing = null;
                if (r.Status == 200)
                {
                    try
                    {
                        var m = JObject.Parse(r.Body)["missing"];
                        missing = new Dictionary<string, List<string>>();
                        foreach (var kind in new[] { "item", "skill", "monster" })
                            missing[kind] = m?[kind]?.ToObject<List<string>>() ?? new List<string>();
                    }
                    catch (Exception) { missing = null; }
                }
                _missingArrived = new Answer { Status = r.Status, Asked = ids, Missing = missing };
            });
        }

        /// <summary>Every 200 ms on the main thread (WebsiteEvent): the missing icons drawn and sent, the results logged.</summary>
        public static void Tick()
        {
            var sent = _sentArrived;
            if (sent != null)
            {
                _sentArrived = null;
                Last = sent.Text;
                foreach (var key in sent.Keys) _known.Add(key);
                if (!SyncChoice.IsRetryable(sent.Status) && sent.Status != 200) _pausedUntil = DateTime.UtcNow.AddMinutes(PAUSE_MINUTES);
                DebugHelper.WriteLine($"MyriadRaces-Icons: {sent.Text}");
            }
            FilmOne();
            var a = _missingArrived;
            if (a == null) return;
            _missingArrived = null;
            if (a.Status != 200 || a.Missing == null)
            {
                Last = a.Status == 404 ? "skipped" : "http " + a.Status;
                if (!SyncChoice.IsRetryable(a.Status)) _pausedUntil = DateTime.UtcNow.AddMinutes(PAUSE_MINUTES);
                DebugHelper.WriteLine($"MyriadRaces-Icons: missing not asked ({Last})");
                return;
            }
            foreach (var kind in a.Asked.Keys)
            {
                var lacks = a.Missing.TryGetValue(kind, out var m) ? m : new List<string>();
                foreach (var id in a.Asked[kind].Except(lacks)) _known.Add(kind + ":" + id);
            }
            var icons = new List<object>();
            var keys = new List<string>();
            foreach (var id in a.Missing["item"])
            {
                if (icons.Count >= BATCH * MAX_BATCHES) break;
                var png = int.TryParse(id, out var propId) ? ItemIcon(propId) : null;
                // no icon to draw: not tried again every month
                if (png == null) { _known.Add("item:" + id); continue; }
                icons.Add(new { Kind = "item", Id = id, Data = Convert.ToBase64String(png) });
                keys.Add("item:" + id);
            }
            foreach (var id in a.Missing["skill"])
            {
                if (icons.Count >= BATCH * MAX_BATCHES) break;
                var png = CharacterStateReader.LastSkillIcons.TryGetValue(id, out var sk) ? Png(SafeSprite(() => SpriteTool.GetMartialPropIcon(sk.BaseId, (MartialType)sk.Type, sk.Level))) : null;
                if (png == null) { _known.Add("skill:" + id); continue; }
                icons.Add(new { Kind = "skill", Id = id, Data = Convert.ToBase64String(png) });
                keys.Add("skill:" + id);
            }
            _toFilm.Clear();
            _films.Clear();
            _filmKeys.Clear();
            foreach (var id in a.Missing["monster"].Take(MAX_MONSTERS)) _toFilm.Enqueue(id);
            if (icons.Count == 0) { Last = _toFilm.Count > 0 ? "filming" : "none"; return; }
            Send(icons, keys);
        }

        //one monster filmed; the last one: all of them sent
        private static void FilmOne()
        {
            if (_toFilm.Count == 0) return;
            var id = _toFilm.Dequeue();
            var png = int.TryParse(id, out var baseId) ? MonsterCapture.Png(baseId, MAX_BYTES) : null;
            if (png == null)
            {
                _known.Add("monster:" + id);   // nothing to draw: not tried again every month
                DebugHelper.WriteLine($"MyriadRaces-Icons: monster {id}: {MonsterCapture.LastError}");
            }
            else
            {
                _films.Add(new { Kind = "monster", Id = id, Data = Convert.ToBase64String(png) });
                _filmKeys.Add("monster:" + id);
            }
            if (_toFilm.Count > 0 || _films.Count == 0) return;
            Send(_films.ToList(), _filmKeys.ToList());
            _films.Clear();
            _filmKeys.Clear();
        }

        //the icons sent by BATCH on a thread; the result is read by Tick
        private static void Send(List<object> icons, List<string> keys)
        {
            var batches = Enumerable.Range(0, (icons.Count + BATCH - 1) / BATCH).Select(k => icons.Skip(k * BATCH).Take(BATCH).ToList()).ToList();
            var modClient = _modClient;
            Task.Run(() =>
            {
                int stored = 0, status = 200, done = 0;
                foreach (var batch in batches)
                {
                    var r = WebCalls.PostJson(ICONS_PATH, JsonConvert.SerializeObject(new { icons = batch }), modClient);
                    if (r.Status != 200) { status = r.Status; break; }
                    done += batch.Count;
                    try { stored += (int?)JObject.Parse(r.Body)["stored"] ?? 0; } catch (Exception) { }
                }
                _sentArrived = new Sent { Status = status, Text = status == 200 ? $"sent {stored} of {icons.Count}" : "http " + status, Keys = keys.Take(done).ToList() };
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
