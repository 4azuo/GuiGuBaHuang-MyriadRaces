using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;

namespace MOD_tzPClH.Object
{
    /// <summary>
    /// The characters of the linked account on the website (GET tol/v1/me/characters), for the Connect window: the player
    /// sees them and may put the character of this save in the place of one. Pure code: the unit tests read it.
    /// </summary>
    public class AccountCharacters
    {
        public class Item
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public string Race { get; set; }
            public int Grade { get; set; }
            public int Phase { get; set; }
            public int Year { get; set; }
            public int Month { get; set; }
            public bool Verified { get; set; }
            /// <summary>Past the slots of the account: kept by the website, not synced any more.</summary>
            public bool Stopped { get; set; }
            /// <summary>Its last sync (local time; null: not given).</summary>
            public DateTime? SyncedAt { get; set; }
        }

        /// <summary>The characters, the last synced first.</summary>
        public List<Item> Items { get; private set; } = new List<Item>();
        /// <summary>The characters the account may have.</summary>
        public int Max { get; private set; }

        /// <summary>The list of an answer (null: not a list).</summary>
        public static AccountCharacters Read(int status, string body)
        {
            if (status != 200) return null;
            try
            {
                var j = JObject.Parse(body);
                if (!(j["characters"] is JArray list)) return null;
                return new AccountCharacters
                {
                    Max = j["slots"]?.Value<int?>("max") ?? 0,
                    Items = list.OfType<JObject>().Select(x => new Item
                    {
                        Id = x["id"]?.ToString(),
                        Name = CharacterCode.Cut(x.Value<string>("name")),
                        Race = x.Value<string>("race") ?? string.Empty,
                        Grade = x.Value<int?>("grade") ?? 0,
                        Phase = x.Value<int?>("phase") ?? 0,
                        Year = x.Value<int?>("year") ?? 0,
                        Month = x.Value<int?>("month") ?? 0,
                        Verified = x.Value<bool?>("verified") ?? false,
                        Stopped = x.Value<bool?>("stopped") ?? false,
                        SyncedAt = TimeOf(x["lastSyncAt"]),
                    }).Where(x => !string.IsNullOrEmpty(x.Id) && x.Id.All(char.IsDigit)).ToList(),
                };
            }
            catch { return null; }
        }

        //milliseconds since 1970
        private static DateTime? TimeOf(JToken t) =>
            t != null && t.Type == JTokenType.Integer ? new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMilliseconds((long)t).ToLocalTime() : (DateTime?)null;

        /// <summary>
        /// This save may take the place of a character: not of itself, and only while it is not a character of the account
        /// that syncs (then there is nothing to replace: the website deletes the others).
        /// </summary>
        public bool CanReplace(Item old, string websiteId)
        {
            if (old == null || old.Id == websiteId) return false;
            var mine = Items.FirstOrDefault(x => x.Id == websiteId);
            return mine == null || mine.Stopped;
        }
    }
}
