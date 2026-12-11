using System.Collections.Generic;
using System.Linq;

namespace MOD_tzPClH.Object
{
    /// <summary>
    /// The progress journal of a character (saved with the save, WebsiteEvent): the entries the website has not
    /// acknowledged yet, the last one it has (number and hash, to chain the next ones), the nonce of the last sync.
    /// Pure code: the unit tests read it.
    /// </summary>
    public class CharacterJournal
    {
        /// <summary>Entries not acknowledged by the website yet (in order).</summary>
        public List<JournalEntry> Entries { get; set; } = new List<JournalEntry>();
        /// <summary>Number of the last entry the website keeps (0: none).</summary>
        public int Acked { get; set; }
        /// <summary>Hash of that entry ("" when none).</summary>
        public string AckedHash { get; set; } = string.Empty;
        /// <summary>The nonce of the last sync ("" before the first).</summary>
        public string Nonce { get; set; } = string.Empty;
        /// <summary>Number and hash of the last entry ever written (kept when the entries are acknowledged).</summary>
        public int LastSeq { get; set; }
        public string LastHash { get; set; } = string.Empty;

        /// <summary>Nothing written yet.</summary>
        public bool IsEmpty => LastSeq == 0;

        /// <summary>A new entry at the end of the chain.</summary>
        public JournalEntry Add(int year, int month, string kind, string value)
        {
            var last = LastSeq == 0 ? null : new JournalEntry { Seq = LastSeq, Hash = LastHash };
            var e = JournalEntry.Next(last, year, month, kind, value, Nonce);
            Entries.Add(e);
            LastSeq = e.Seq;
            LastHash = e.Hash;
            return e;
        }

        /// <summary>The entries for the next code (at most CharacterCode.MAX_ENTRIES, the oldest first).</summary>
        public List<JournalEntry> Pending() => Entries.Take(CharacterCode.MAX_ENTRIES).ToList();

        /// <summary>
        /// The answer of a sync applied: ok - the entries up to Acked dropped, the new nonce kept; journal_gap - the website
        /// keeps less than the mod thought: the entries after its Acked are sent again (the ones it has lost cannot be,
        /// when they were dropped already: false). True when the journal is in step with the website.
        /// </summary>
        public bool Apply(WebsiteAnswer a)
        {
            if (a == null) return false;
            if (a.Result == WebsiteAnswer.OK)
            {
                var acked = Entries.LastOrDefault(e => e.Seq == a.Acked);
                if (acked != null) AckedHash = acked.Hash;
                else if (a.Acked == LastSeq) AckedHash = LastHash;
                Entries.RemoveAll(e => e.Seq <= a.Acked);
                Acked = a.Acked;
                Nonce = a.Nonce ?? string.Empty;
                return true;
            }
            if (a.Result == WebsiteAnswer.JOURNAL_GAP)
            {
                // the next sends start after what the website keeps: possible only when those entries are still here
                if (a.Acked < Acked) return false;
                var acked = Entries.FirstOrDefault(e => e.Seq == a.Acked);
                Entries.RemoveAll(e => e.Seq <= a.Acked);
                if (acked != null) { Acked = a.Acked; AckedHash = acked.Hash; }
                return true;
            }
            return false;
        }
    }
}
