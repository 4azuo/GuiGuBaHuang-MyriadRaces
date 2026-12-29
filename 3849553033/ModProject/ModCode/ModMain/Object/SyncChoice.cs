using System;

namespace MOD_tzPClH.Object
{
    /// <summary>
    /// The answer of the player for a save: its character sent to the website every month or not, and with which account
    /// (kept in the save, WebsiteEvent.Choice / ChoiceUser), and what follows from it. Pure code: the unit tests read it.
    /// </summary>
    public static class SyncChoice
    {
        /// <summary>The answers kept (null: not asked yet).</summary>
        public const string YES = "yes", NO = "no";

        /// <summary>What to do now.</summary>
        public enum Next
        {
            /// <summary>The player said no: nothing, never asked again by itself.</summary>
            Nothing,
            /// <summary>No answer yet: ask.</summary>
            Ask,
            /// <summary>Yes, but another account is linked now: ask, never sent to the wrong account.</summary>
            AskOther,
            /// <summary>Yes, but no account is linked any more: ask.</summary>
            AskLost,
            /// <summary>Yes, and its account is the one linked: send.</summary>
            Sync,
        }

        /// <summary>What to do for the answer of a save (<paramref name="linkedUser"/>: the account linked now, null: none).</summary>
        public static Next Of(string choice, string choiceUser, string linkedUser)
        {
            if (choice == NO) return Next.Nothing;
            if (choice != YES) return Next.Ask;
            if (linkedUser == null) return Next.AskLost;
            return SameUser(choiceUser, linkedUser) ? Next.Sync : Next.AskOther;
        }

        /// <summary>The same account (usernames: the case does not count).</summary>
        public static bool SameUser(string a, string b) => string.Equals(a ?? string.Empty, b ?? string.Empty, StringComparison.OrdinalIgnoreCase);

        /// <summary>A failure that passes by itself: not told by a sync the player did not start.</summary>
        public static bool IsQuiet(string result) =>
            result == WebsiteAnswer.BUSY || result == WebsiteAnswer.UNREACHABLE || result == WebsiteAnswer.ERROR;

        /// <summary>
        /// The website does not know the character any more (deleted there), while the journal goes on from entries it had: it
        /// refuses the nonce, or asks the entries from the first one, dropped already. Only a new journal can be sent.
        /// Read before the answer is applied to the journal.
        /// </summary>
        public static bool IsGone(WebsiteAnswer a, CharacterJournal journal)
        {
            if (a == null || journal == null) return false;
            if (a.Result == WebsiteAnswer.INVALID_CODE) return a.Reason == "nonce" && !string.IsNullOrEmpty(journal.Nonce);
            return a.Result == WebsiteAnswer.JOURNAL_GAP && a.Acked == 0 && journal.Acked > 0;
        }

        /// <summary>A call worth trying again by itself: no answer, a server error, too many calls (not another 4xx).</summary>
        public static bool IsRetryable(int status) => status == 0 || status == 408 || status == 429 || status >= 500;
    }
}
