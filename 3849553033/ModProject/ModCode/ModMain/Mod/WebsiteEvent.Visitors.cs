using MOD_tzPClH.Helper;
using MOD_tzPClH.Object;
using ModLib.Helper;
using ModLib.Object;
using System.Linq;
using UnityEngine;

namespace MOD_tzPClH.Mod
{
    /// <summary>
    /// The visitors in the Connect window (docs/MyriadRaces/11-Visitors.md), at the place of the list of characters: what they
    /// are, on or off in this save, those living here. Turned on only after the warning: they stay in the save for good.
    /// </summary>
    public partial class WebsiteEvent
    {
        private static bool _visitors;      // the page of the visitors is shown
        private static bool _visitorsAsk;   // its warning is shown

        /// <summary>The buttons of the page (tests): to it, the switch, the one that confirms the warning.</summary>
        public static UIItemButton VisitorsButton { get; private set; }
        public static UIItemButton VisitorsSwitch { get; private set; }
        public static UIItemButton VisitorsConfirm { get; private set; }

        private static void ToggleVisitors()
        {
            var on = !_visitors;
            ShowCharacters();
            _visitors = on;
        }

        private static void BuildVisitors(DuskScreen d)
        {
            VisitorsSwitch = VisitorsConfirm = null;
            var ev = VisitorEvent.Instance;
            d.Text(-174f, 326f, 870f, 30f, GameTool.LS("mr_vis_title"), d.Gold, 20, FontStyle.Bold);
            VisitorsHelp = Help(d, 676f, 311f, "mr_data_help_vis");
            if (_visitorsAsk)
            {
                d.Text(-150f, 200f, 822f, 220f, GameTool.LS("mr_vis_warn"), d.Rose, 20, FontStyle.Normal, TextAnchor.MiddleCenter);
                VisitorsConfirm = d.Button(110f, -100f, 280f, 50f, GameTool.LS("mr_vis_turn_on"), () => { _visitorsAsk = false; ev.Set(true); _redraw = true; });
                d.Button(412f, -100f, 280f, 50f, GameTool.LS("mr_web_cancel"), () => { _visitorsAsk = false; _redraw = true; });
                return;
            }
            d.Text(-174f, 288f, 870f, 110f, GameTool.LS("mr_vis_intro"), d.Ivory, 17);
            var missing = WorldVisitors.Missing(VisitorEvent.ModVersions());
            if (missing.Count > 0)
                d.Text(-174f, 164f, 870f, 50f, LocalTextHelper.LSF("mr_vis_missing", string.Join(", ", missing.Select(ModName))), d.Rose, 17);
            else
            {
                d.Text(-174f, 164f, 500f, 30f, GameTool.LS(ev.Enabled ? "mr_vis_on" : "mr_vis_off"), ev.Enabled ? d.Green : d.Dim, 18, FontStyle.Bold);
                VisitorsSwitch = d.Button(552f, 149f, 280f, 46f, GameTool.LS(ev.Enabled ? "mr_vis_turn_off" : "mr_vis_turn_on"), () =>
                {
                    if (ev.Enabled) ev.Set(false);
                    else _visitorsAsk = true;
                    _redraw = true;
                });
            }
            d.Text(-174f, 232f, 870f, 60f, GameTool.LS("mr_vis_own"), d.Dim, 15);
            var y = 96f;
            foreach (var kv in ev.Living.Take(10))
            {
                var u = g.world.unit.GetUnit(kv.Key);
                if (u == null || u.isDie) continue;
                d.Text(-174f, y, 870f, 26f, LocalTextHelper.LSF("mr_vis_row", NameOf(u), RealmName(u.GetGradeLvl(), u.GetPhaseLvl()), kv.Value.Owner), d.Ivory, 16);
                y -= 32f;
            }
        }

        private static string ModName(string id)
        {
            switch (id)
            {
                case "flQrxq": return "ModLib";
                case "nE7UL2": return "Taoist";
                case "rLvJjS": return "Dao of Creation";
                default: return "Myriad Races";
            }
        }
    }
}
