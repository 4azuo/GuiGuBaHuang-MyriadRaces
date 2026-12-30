using Microsoft.VisualStudio.TestTools.UnitTesting;
using MOD_tzPClH.Object;
using System.Linq;

namespace UnitTests.MyriadRaces
{
    /// <summary>
    /// The website sync (docs/MyriadRaces/04-Website-Sync.md): the character code MR1, the journal hash chain, the
    /// answers of the website and how the journal follows them.
    /// </summary>
    [TestClass]
    public class WebsiteTests
    {
        private static CharacterJournal Journal(int n)
        {
            var j = new CharacterJournal();
            j.Add(1, 1, JournalEntry.BORN, string.Empty);
            for (var i = 1; i < n; i++) j.Add(1 + i / 12, 1 + i % 12, JournalEntry.REALM, CharacterCode.Realm(1, i));
            return j;
        }

        [TestMethod, Description("The hash of an entry: SHA-256 hex of Prev|Seq|Year|Month|Kind|Value|Nonce (the value the website computes too)")]
        public void Hash_KnownValue()
        {
            // sha256("|1|1|1|born||") - the first entry of a new character before the race is chosen
            Assert.AreEqual("11bc6cc1de880d4fed2840b91af06696433a184b7d0901e48b477ed71385f0e8", JournalEntry.HashOf("", 1, 1, 1, "born", "", ""));
            Assert.AreEqual(JournalEntry.HashOf("", 1, 1, 1, "born", "", ""), JournalEntry.HashOf(null, 1, 1, 1, "born", null, null));
            Assert.AreNotEqual(JournalEntry.HashOf("", 1, 1, 1, "born", "", ""), JournalEntry.HashOf("", 1, 1, 1, "born", "", "n"));
            Assert.IsTrue(JournalEntry.HashOf("", 1, 1, 1, "born", "", "").All(c => "0123456789abcdef".Contains(c)));
        }

        [TestMethod, Description("The journal is a chain: any change of an entry, a missing entry or time going back breaks it")]
        public void Journal_IsAChain()
        {
            var j = Journal(5);
            Assert.IsTrue(JournalEntry.IsChain(j.Entries, string.Empty));
            Assert.AreEqual(5, j.LastSeq);

            var changed = Journal(5);
            changed.Entries[2].Value = "9.9";
            Assert.IsFalse(JournalEntry.IsChain(changed.Entries, string.Empty), "a value changed");

            var gap = Journal(5);
            gap.Entries.RemoveAt(2);
            Assert.IsFalse(JournalEntry.IsChain(gap.Entries, string.Empty), "an entry missing");

            var back = new CharacterJournal();
            back.Add(5, 1, JournalEntry.LINKED, "3.1");
            back.Add(4, 12, JournalEntry.REALM, "3.2");
            Assert.IsFalse(JournalEntry.IsChain(back.Entries, string.Empty), "game time going back (an older save loaded)");
        }

        [TestMethod, Description("The code MR1: gzip + base64 of the JSON; read back the same; not a code: null")]
        public void Code_RoundTrip()
        {
            var j = Journal(3);
            var c = new CharacterCode
            {
                Mod = "0.2.0", SaveId = new string('a', 32), Linked = CharacterCode.LINKED_BIRTH, Name = "Lý Thanh Vân 李青云",
                Race = "dragon", Grade = 3, Phase = 7, Year = 12, Month = 4, Journal = j.Pending(), Nonce = "",
            };
            c.Mods.Add(new CharacterCode.ModRef { Id = "tzPClH", Workshop = "3849553033" });
            var code = c.Encode();
            StringAssert.StartsWith(code, CharacterCode.PREFIX);
            var back = CharacterCode.Decode(code);
            Assert.IsNotNull(back);
            Assert.AreEqual(c.Name, back.Name);
            Assert.AreEqual("dragon", back.Race);
            Assert.AreEqual(3, back.Journal.Count);
            Assert.IsTrue(JournalEntry.IsChain(back.Journal, string.Empty), "the chain survives the code");
            Assert.AreEqual("3849553033", back.Mods[0].Workshop);

            Assert.IsNull(CharacterCode.Decode("DOC1:abc"));
            Assert.IsNull(CharacterCode.Decode("MR1:not base64!"));
            Assert.IsNull(CharacterCode.Decode(null));
            Assert.AreEqual(CharacterCode.MAX_TEXT, CharacterCode.Cut(new string('x', 200)).Length);
        }

        [TestMethod, Description("A defeat by a visitor is an entry of the chain, its value only the id of the character")]
        public void Journal_DefeatedBy()
        {
            var j = new CharacterJournal();
            j.Add(1, 1, JournalEntry.BORN, string.Empty);
            j.Add(2, 3, JournalEntry.DEFEATED_BY, "42");
            Assert.IsTrue(JournalEntry.IsChain(j.Entries, string.Empty));
            StringAssert.Matches(j.Entries[1].Kind, new System.Text.RegularExpressions.Regex("^[a-z_]{1,24}$"), "a kind the website takes");
            Assert.AreEqual("42", j.Entries[1].Value);
        }

        [TestMethod, Description("The rebirth of Taoist and the checks of the signed mods go in the code: read back the same")]
        public void Code_RebirthAndSignatures()
        {
            var j = new CharacterJournal();
            j.Add(1, 1, JournalEntry.BORN, string.Empty);
            j.Add(30, 2, JournalEntry.REALM, "5.1");
            j.Add(31, 1, JournalEntry.REBIRTH, "1|5");
            j.Add(31, 1, JournalEntry.REALM, "1.1");
            Assert.IsTrue(JournalEntry.IsChain(j.Entries, string.Empty));
            var c = new CharacterCode
            {
                Mod = "1.0.0", SaveId = new string('b', 32), Linked = CharacterCode.LINKED_BIRTH, Name = "x",
                Race = "human", Grade = 1, Phase = 1, Year = 31, Month = 1, Journal = j.Pending(), Nonce = "",
                Signatures = new System.Collections.Generic.List<CharacterCode.SignatureRef>
                {
                    new CharacterCode.SignatureRef { Id = "tzPClH", Verdict = CharacterCode.VERDICT_CONFIRMED, Manifest = new string('a', 64) },
                    new CharacterCode.SignatureRef { Id = "flQrxq", Verdict = CharacterCode.VERDICT_WARNING },
                },
            };
            var back = CharacterCode.Decode(c.Encode());
            Assert.AreEqual("rebirth", back.Journal[2].Kind);
            Assert.AreEqual("1|5", back.Journal[2].Value);
            Assert.AreEqual(2, back.Signatures.Count);
            Assert.AreEqual("confirmed", back.Signatures[0].Verdict);
            Assert.AreEqual(new string('a', 64), back.Signatures[0].Manifest);
            Assert.AreEqual(string.Empty, back.Signatures[1].Manifest, "no manifest: empty");
            Assert.IsNull(CharacterCode.Decode(new CharacterCode { SaveId = new string('c', 32) }.Encode()).Signatures, "an older mod sends none");
        }

        [TestMethod, Description("The characters of the account (GET me/characters), and which one this save may replace")]
        public void AccountCharacters_ReadAndReplace()
        {
            var list = AccountCharacters.Read(200, "{\"slots\":{\"used\":3,\"max\":2},\"characters\":[" +
                "{\"id\":7,\"name\":\"Old\",\"race\":\"dragon\",\"grade\":3,\"phase\":2,\"year\":41,\"month\":5,\"verified\":true,\"lastSyncAt\":1767225600000,\"stopped\":false}," +
                "{\"id\":8,\"name\":\"Mine\",\"race\":\"\",\"lastSyncAt\":null},{\"id\":9,\"name\":\"Late\",\"stopped\":true},{\"id\":\"../x\"}]}");
            Assert.AreEqual(3, list.Items.Count, "an id that is not a number left out");
            Assert.AreEqual(2, list.Max);
            var old = list.Items[0];
            Assert.IsTrue(old.Id == "7" && old.Name == "Old" && old.Race == "dragon" && old.Grade == 3 && old.Phase == 2 && old.Year == 41 && old.Month == 5 && old.Verified);
            Assert.AreEqual(new System.DateTime(2026, 1, 1, 0, 0, 0, System.DateTimeKind.Utc), old.SyncedAt.Value.ToUniversalTime());
            Assert.IsNull(list.Items[1].SyncedAt);
            Assert.IsTrue(list.CanReplace(old, null), "a save not on the website takes the place of any");
            Assert.IsTrue(list.CanReplace(old, "123"), "a save whose character is not in the account too");
            Assert.IsFalse(list.CanReplace(old, "8"), "a save that syncs already replaces none");
            Assert.IsFalse(list.CanReplace(old, "7"), "never itself");
            Assert.IsTrue(list.CanReplace(old, "9"), "a save stopped (no slot left) may");
            Assert.IsNull(AccountCharacters.Read(500, "{}"));
            Assert.IsNull(AccountCharacters.Read(200, "<html>"));
        }

        [TestMethod, Description("The code tells whether the trainer of Taoist is on (never Verified); an older mod tells nothing")]
        public void Code_Trainer()
        {
            CharacterCode Back(bool? on) => CharacterCode.Decode(new CharacterCode { SaveId = new string('c', 32), Trainer = on }.Encode());
            Assert.AreEqual(true, Back(true).Trainer);
            Assert.AreEqual(false, Back(false).Trainer, "off is sent too");
            Assert.IsNull(Back(null).Trainer);
        }

        [TestMethod, Description("The manifests the website asks: 64 hex each, kept once")]
        public void Answer_Manifests()
        {
            var sha = new string('d', 64);
            var a = WebsiteAnswer.Read(200, "{\"acked\":1,\"nonce\":\"n\",\"manifests\":[\"" + sha + "\",\"" + sha + "\",\"short\"]}");
            Assert.AreEqual(WebsiteAnswer.OK, a.Result);
            CollectionAssert.AreEqual(new[] { sha }, a.Manifests);
            Assert.AreEqual(0, WebsiteAnswer.Read(200, "{\"acked\":1,\"nonce\":\"n\"}").Manifests.Count, "an older website asks none");
        }

        [TestMethod, Description("The answers of the website by status and body")]
        public void Answer_Read()
        {
            Assert.AreEqual(WebsiteAnswer.OK, WebsiteAnswer.Read(200, "{\"acked\":3,\"nonce\":\"n1\",\"url\":\"u\",\"verified\":true}").Result);
            Assert.AreEqual(WebsiteAnswer.ERROR, WebsiteAnswer.Read(200, "{\"acked\":3}").Result, "no nonce: not a good answer");
            Assert.AreEqual(WebsiteAnswer.JOURNAL_GAP, WebsiteAnswer.Read(409, "{\"error\":\"journal_gap\",\"acked\":2}").Result);
            Assert.AreEqual(WebsiteAnswer.SAVE_TAKEN, WebsiteAnswer.Read(409, "{\"error\":\"save_taken\"}").Result);
            Assert.AreEqual(WebsiteAnswer.INVALID_CODE, WebsiteAnswer.Read(400, "{\"error\":\"invalid_code\"}").Result);
            Assert.AreEqual(WebsiteAnswer.TOKEN, WebsiteAnswer.Read(401, "{\"error\":\"unauthorized\"}").Result);
            Assert.AreEqual(WebsiteAnswer.TOKEN, WebsiteAnswer.Read(403, "").Result);
            Assert.AreEqual(WebsiteAnswer.PERMISSION, WebsiteAnswer.Read(403, "{\"error\":\"forbidden\",\"reason\":\"client_scope\",\"needs\":\"characters:sync\"}").Result);
            Assert.AreEqual(WebsiteAnswer.OUTDATED, WebsiteAnswer.Read(426, "{\"error\":\"client_outdated\",\"minVersion\":\"0.2.0\"}").Result);
            Assert.AreEqual(WebsiteAnswer.BUSY, WebsiteAnswer.Read(429, "").Result);
            Assert.AreEqual(WebsiteAnswer.TOO_MANY, WebsiteAnswer.Read(409, "{\"error\":\"too_many_characters\",\"max\":200}").Result);
            Assert.AreEqual(5, WebsiteAnswer.Read(409, "{\"error\":\"too_many_characters\",\"max\":5}").Max, "the slots of the account");
            Assert.AreEqual("chain", WebsiteAnswer.Read(400, "{\"error\":\"invalid_code\",\"reason\":\"chain\"}").Reason, "why the code was refused");
            Assert.AreEqual(WebsiteAnswer.UNREACHABLE, WebsiteAnswer.Read(0, null).Result);
            Assert.AreEqual(WebsiteAnswer.ERROR, WebsiteAnswer.Read(500, "<html>").Result);
        }

        [TestMethod, Description("A sync answered: the acknowledged entries dropped, the next ones chained to them with the new nonce")]
        public void Journal_FollowsTheAnswers()
        {
            var j = Journal(4);
            Assert.IsTrue(j.Apply(WebsiteAnswer.Read(200, "{\"acked\":4,\"nonce\":\"n1\"}")));
            Assert.AreEqual(0, j.Entries.Count);
            Assert.AreEqual(4, j.Acked);
            Assert.AreEqual("n1", j.Nonce);

            var e = j.Add(2, 1, JournalEntry.REALM, "1.5");
            Assert.AreEqual(5, e.Seq);
            Assert.AreEqual(j.AckedHash, e.Prev, "chained to the last acknowledged entry");
            Assert.AreEqual("n1", e.Nonce, "written with the nonce of the last sync");
            Assert.IsTrue(JournalEntry.IsChain(j.Entries, j.AckedHash));

            // the website kept less than asked once (an entry lost on its side): sent again from what it keeps
            j.Add(2, 2, JournalEntry.REALM, "1.6");
            j.Add(2, 3, JournalEntry.REALM, "1.7");
            Assert.IsTrue(j.Apply(WebsiteAnswer.Read(200, "{\"acked\":5,\"nonce\":\"n2\"}")));
            Assert.AreEqual(2, j.Entries.Count);
            Assert.IsTrue(j.Apply(WebsiteAnswer.Read(409, "{\"error\":\"journal_gap\",\"acked\":6}")));
            Assert.AreEqual(1, j.Entries.Count);
            Assert.AreEqual(7, j.Entries[0].Seq);

            // the website lost entries the mod dropped already: out of step
            Assert.IsFalse(j.Apply(WebsiteAnswer.Read(409, "{\"error\":\"journal_gap\",\"acked\":2}")));

            // at most MAX_ENTRIES in a code
            var big = Journal(CharacterCode.MAX_ENTRIES + 20);
            Assert.AreEqual(CharacterCode.MAX_ENTRIES, big.Pending().Count);
            Assert.AreEqual(1, big.Pending()[0].Seq);
        }

        [TestMethod, Description("The choice of a save: asked once, sent only with the account chosen, never to another one")]
        public void Choice_Next()
        {
            Assert.AreEqual(SyncChoice.Next.Ask, SyncChoice.Of(null, null, null));
            Assert.AreEqual(SyncChoice.Next.Ask, SyncChoice.Of(null, null, "Fouru"));
            Assert.AreEqual(SyncChoice.Next.Nothing, SyncChoice.Of(SyncChoice.NO, null, "Fouru"), "no is kept");
            Assert.AreEqual(SyncChoice.Next.Nothing, SyncChoice.Of(SyncChoice.NO, null, null));
            Assert.AreEqual(SyncChoice.Next.Sync, SyncChoice.Of(SyncChoice.YES, "Fouru", "fouru"));
            Assert.AreEqual(SyncChoice.Next.AskOther, SyncChoice.Of(SyncChoice.YES, "Fouru", "Guest"));
            Assert.AreEqual(SyncChoice.Next.AskLost, SyncChoice.Of(SyncChoice.YES, "Fouru", null));
        }

        [TestMethod, Description("The failures of the monthly sync: quiet when they pass by themselves; calls tried again: not a refusal")]
        public void Choice_Failures()
        {
            foreach (var r in new[] { WebsiteAnswer.BUSY, WebsiteAnswer.UNREACHABLE, WebsiteAnswer.ERROR }) Assert.IsTrue(SyncChoice.IsQuiet(r), r);
            foreach (var r in new[] { WebsiteAnswer.SAVE_TAKEN, WebsiteAnswer.TOKEN, WebsiteAnswer.TOO_MANY, WebsiteAnswer.OUTDATED }) Assert.IsFalse(SyncChoice.IsQuiet(r), r);
            foreach (var s in new[] { 0, 429, 500, 503 }) Assert.IsTrue(SyncChoice.IsRetryable(s), s.ToString());
            foreach (var s in new[] { 400, 403, 404, 413 }) Assert.IsFalse(SyncChoice.IsRetryable(s), s.ToString());
        }

        [TestMethod, Description("A character deleted on the website: known by its answer, not mistaken for another refusal")]
        public void Choice_Gone()
        {
            var j = Journal(4);
            var nonce = WebsiteAnswer.Read(400, "{\"error\":\"invalid_code\",\"reason\":\"nonce\"}");
            var gap = WebsiteAnswer.Read(409, "{\"error\":\"journal_gap\",\"acked\":0}");
            Assert.IsFalse(SyncChoice.IsGone(nonce, j), "never synced: not deleted");
            Assert.IsFalse(SyncChoice.IsGone(gap, j), "never synced: not deleted");
            j.Apply(WebsiteAnswer.Read(200, "{\"acked\":4,\"nonce\":\"n1\"}"));
            Assert.IsTrue(SyncChoice.IsGone(nonce, j));
            Assert.IsTrue(SyncChoice.IsGone(gap, j));
            Assert.IsFalse(SyncChoice.IsGone(WebsiteAnswer.Read(409, "{\"error\":\"journal_gap\",\"acked\":2}"), j));
            Assert.IsFalse(SyncChoice.IsGone(WebsiteAnswer.Read(400, "{\"error\":\"invalid_code\",\"reason\":\"chain\"}"), j));
            Assert.IsFalse(SyncChoice.IsGone(WebsiteAnswer.Read(409, "{\"error\":\"save_taken\"}"), j));
        }
    }
}
