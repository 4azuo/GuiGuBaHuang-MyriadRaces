using MOD_tzPClH.Helper;
using MOD_tzPClH.Object;
using ModLib.Helper;
using System;
using System.Threading.Tasks;

namespace MOD_tzPClH.Mod
{
    /// <summary>
    /// The characters of the linked account, and this save put in the place of one of them. The old character is deleted
    /// (DELETE tol/v1/characters/{id}) only once the website took this save, or refused it for no other reason than the
    /// slots of the account (409 too_many_characters, checked after the code, the save and the account): a code it would
    /// refuse anyway never costs a character.
    /// </summary>
    public partial class WebsiteEvent
    {
        /// <summary>The characters of the account, and one of them.</summary>
        public const string MY_CHARACTERS_PATH = "tol/v1/me/characters", CHARACTER_PATH = "tol/v1/characters/{0}";

        private class ListReply { public string User; public AccountCharacters List; public int Status; }
        private class DeleteReply { public WebsiteEvent Owner; public AccountCharacters.Item Old; public bool ThenSync; public int Status; }

        private static AccountCharacters _characters;
        private static string _charactersOf;     // the account of the list
        private static bool _listing, _listAgain, _listFailed, _redraw;
        private static volatile ListReply _listArrived;
        private static volatile bool _deleting;
        private static volatile DeleteReply _deleted;

        //the character this save takes the place of, once the website agrees (null: none)
        private AccountCharacters.Item _replace;
        //its place was made: when the website lost the character of this save, it is sent as a new one without asking
        private bool _asNew;

        /// <summary>The characters of the account linked now (null: not read yet).</summary>
        public static AccountCharacters Characters => LinkedUser != null && SyncChoice.SameUser(_charactersOf, LinkedUser) ? _characters : null;

        /// <summary>A character replaced or a list on its way (tests).</summary>
        public static bool CharactersBusy => _listing || _deleting || (Instance?._replace != null);

        /// <summary>Asks the website the characters of the account (a thread; shown by the window when they come). Nothing while
        /// the window is closed: no request for a monthly sync. Asked while a list is on its way (made before the last change,
        /// maybe): asked again after it.</summary>
        public static void LoadCharacters()
        {
            if (!WindowOpen() || !FouruWebsite.Account.CanSync) return;
            if (_listing) { _listAgain = true; return; }
            _listing = true;
            _listFailed = false;
            var user = LinkedUser;
            Task.Run(() =>
            {
                var r = FouruWebsite.Account.GetJson(MY_CHARACTERS_PATH, WEBSITE_CLIENT);
                _listArrived = new ListReply { User = user, Status = r.Status, List = AccountCharacters.Read(r.Status, r.Body) };
            });
        }

        /// <summary>This save takes the place of a character of the account (the player confirmed it). False: not now.</summary>
        public bool Replace(AccountCharacters.Item old)
        {
            if (Characters == null || !Characters.CanReplace(old, WebsiteId) || Syncing || _deleting) return false;
            _replace = old;
            // the save was another account's: this one from now on
            if (NextStep == SyncChoice.Next.AskOther) Choose(SyncChoice.YES, LinkedUser);
            DebugHelper.WriteLine($"MyriadRaces-Website: this save in the place of the character {old.Id}");
            if (Sync()) return true;
            _replace = null;
            return false;
        }

        //too many characters: the one to replace deleted, then this save sent again (false: none to replace)
        private bool FreeSlot()
        {
            if (_replace == null || !SameSync()) return false;
            var old = _replace;
            _replace = null;
            _asNew = true;
            Delete(old, true);
            return true;
        }

        //the website took this save: the character it replaces deleted, when it was not already
        private void Replaced(string id)
        {
            var old = _replace;
            _replace = null;
            if (old != null && old.Id != id && SameSync()) Delete(old, false);
            else LoadCharacters();
        }

        private void Delete(AccountCharacters.Item old, bool thenSync)
        {
            _deleting = true;
            var path = string.Format(CHARACTER_PATH, Uri.EscapeDataString(old.Id));
            Task.Run(() =>
            {
                var r = FouruWebsite.Account.DeleteJson(path, WEBSITE_CLIENT);
                _deleted = new DeleteReply { Owner = this, Old = old, ThenSync = thenSync, Status = r.Status };
            });
        }

        //every 200 ms: the list and the deletion answered, the window drawn again
        private void TickCharacters()
        {
            var l = _listArrived;
            if (l != null)
            {
                _listArrived = null;
                _listing = false;
                _listFailed = l.List == null;
                if (l.List != null) { _characters = l.List; _charactersOf = l.User; }
                else DebugHelper.WriteLine($"MyriadRaces-Website: characters of the account not read (HTTP {l.Status})");
                _redraw = true;
                if (_listAgain) { _listAgain = false; LoadCharacters(); }
            }
            var x = _deleted;
            if (x != null)
            {
                _deleted = null;
                _deleting = false;
                // 404: already deleted
                var ok = x.Status == 200 || x.Status == 404;
                DebugHelper.WriteLine($"MyriadRaces-Website: character {x.Old.Id} deleted: HTTP {x.Status}");
                if (!ok) Tell(LocalTextHelper.LSF("mr_web_replace_failed", x.Old.Name));
                else if (x.ThenSync && ReferenceEquals(x.Owner, this) && SameSync()) Sync();
                LoadCharacters();
                _redraw = true;
            }
            if (_redraw)
            {
                _redraw = false;
                Refresh();
            }
        }
    }
}
