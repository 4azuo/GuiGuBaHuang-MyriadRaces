using MOD_tzPClH.Helper;
using MOD_tzPClH.Mod;
using MOD_tzPClH.Object;
using ModLib.AutoTest;
using ModLib.Enum;
using ModLib.Helper;
using System;
using System.Collections.Generic;
using System.Linq;
using static ModLib.AutoTest.AutoTestHelper;

namespace MOD_tzPClH.AutoTest.Scenarios.Unit
{
    /// <summary>
    /// TG-14 (VisitorEvent): a character of another player (made from the state of the player) comes as an NPC in a realm
    /// above the first one, is brought up to date the year after, and the switch of the Connect window with its warning.
    /// </summary>
    public class TG14_Visitors : IScenarioDefinition
    {
        public string Id => "TG-14";

        private const string TEST_ID = "990000001";

        private static WorldUnitBase _model;

        //the NPC with the most arts and equipment (the player of a new save has neither)
        private static WorldUnitBase Model() => _model ?? (_model = g.world.unit.GetUnits().ToArray()
            .Where(x => x != null && !x.isDie && !x.IsPlayer() && x.GetGradeLvl() >= 5)
            .OrderByDescending(x => x.GetEquippedItems().Count(i => i != null) * 3 + Math.Min(12, x.GetActionMartials().Count)).First());

        private static WorldVisitors.Item Character(int grade, int phase, long syncedAt)
        {
            // as the website gives it: through the code
            var made = WebsiteEvent.Instance.MakeCode();
            var look = made.State.Look;
            made.State = CharacterStateReader.Read(Model());
            made.State.Look = look;
            var code = CharacterCode.Decode(made.Encode());
            return new WorldVisitors.Item
            {
                Id = TEST_ID, Owner = "autotest", Name = "Visitor Test", Race = "dragon", Grade = grade, Phase = phase, SyncedAt = syncedAt,
                Mods = VisitorEvent.ModVersions(), State = code.State,
            };
        }

        private static WorldUnitBase Unit()
        {
            var id = VisitorEvent.Instance.Living.FirstOrDefault(x => x.Value.Id == TEST_ID).Key;
            return id == null ? null : g.world.unit.GetUnit(id);
        }

        private static void CheckStats(AutoTestContext c, WorldUnitBase u)
        {
            var conf = VisitorEvent.Conf;
            var npcs = g.world.unit.GetUnits().ToArray().Where(x => x != null && !x.isDie && !x.IsPlayer() && VisitorEvent.Of(x.GetUnitId()) == null).Select(VisitorBuilder.SampleOf).ToList();
            var avg = WorldVisitors.Averages.Of(npcs, conf).At(u.GetGradeLvl(), u.GetPhaseLvl());
            var mine = VisitorBuilder.SampleOf(u).Stats;
            foreach (var key in new[] { "hp", "attack", "defense" })
            {
                c.Info($"{key}: {mine[key]} (average {avg[key]:0})");
                c.Assert(mine[key] >= Math.Floor(avg[key] * conf.BandMin) - 1 && mine[key] <= Math.Ceiling(avg[key] * conf.BandMax) + 1, $"{key} within the band of the average");
            }
        }

        public Scenario Create()
        {
            var grade = 0;
            var units = 0;
            Dictionary<string, double> factors = null;
            string lost = null;
            var before = (enabled: false, year: -1, arrivals: 0, arrivalYear: -1);
            return new Scenario { Id = "TG-14", Feature = "VisitorEvent", Title = "Visitors: a character of another player as an NPC" }
                .Step("the character", c =>
                {
                    var ev = VisitorEvent.Instance;
                    c.Assert(ev != null, "the visitors event of the save");
                    VisitorEvent.NoAuto = true;
                    before = (ev.Enabled, ev.DoneYear, ev.Arrivals, ev.ArrivalYear);
                    ev.Arrivals = 0;
                    c.AssertEqual(0, WorldVisitors.Missing(VisitorEvent.ModVersions()).Count, "the four mods, their versions readable");
                    var look = Character(1, 1, 1).State.Look;
                    c.Assert(look?.Portrait != null && look.Portrait.Skip(5).Any(x => x > 0), "the looks are in the state");
                    var all = g.world.unit.GetUnits().ToArray().Where(x => x != null && !x.isDie && !x.IsPlayer()).ToList();
                    units = all.Count;
                    // the highest realm with enough NPCs, below the top one (the year after: one more)
                    var grades = all.GroupBy(x => x.GetGradeLvl()).Where(x => x.Count() >= 5).Select(x => x.Key).OrderBy(x => x).ToList();
                    grade = grades.Count > 1 ? grades[grades.Count - 2] : grades[0];
                    c.Info($"model: {Model().GetName()}, grade {Model().GetGradeLvl()}, {Character(1, 1, 1).State.Skills.Count(x => x.Slot != null)} arts equipped, {Character(1, 1, 1).State.Equipment.Count} pieces");
                    c.Info($"{units} NPCs, grades {string.Join(",", grades)}; the visitor in grade {grade}");
                    ev.StartWith(null, new List<WorldVisitors.Item> { Character(grade, 2, 1) });
                })
                .Wait("it comes", c => !VisitorEvent.Instance.Busy, 60000)
                .Step("the visitor", c =>
                {
                    var u = Unit();
                    c.Assert(u != null && !u.isDie, "an NPC of the world");
                    c.AssertEqual(units + 1, g.world.unit.GetUnits().ToArray().Count(x => x != null && !x.isDie && !x.IsPlayer()), "one NPC more");
                    c.AssertEqual(grade, u.GetGradeLvl(), "its grade");
                    c.AssertEqual(2, u.GetPhaseLvl(), "its phase");
                    c.AssertEqual("dragon", RaceEvent.GetRaceId(u), "its race");
                    c.Assert(u.GetName().Contains("Visitor"), $"its name ({u.GetName()})");
                    CheckStats(c, u);
                    c.AssertEqual(string.Join(",", VisitorBuilder.LookOf(Player).Portrait), string.Join(",", VisitorBuilder.LookOf(u).Portrait), "the looks of the character");
                    var gear = CharacterStateReader.Read(Model()).Equipment;
                    c.Assert(gear.Count == Model().GetEquippedProps().Count(x => x?.propsItem != null) && gear.Where(x => x.Slot == "ring" || x.Slot == "mount" || x.Slot == "outfit").GroupBy(x => x.Slot).All(x => x.Count() == 1),
                        $"each piece worn told once ({string.Join(", ", gear.Select(x => x.Slot + " " + x.Name))})");
                    var plain = Character(grade, 2, 1).State.Skills.Where(x => x.Slot != null && string.IsNullOrEmpty(x.Code)).ToList();
                    var known = CharacterStateReader.Read(u).Skills;
                    foreach (var s in plain)
                        {
                        var mine = known.FirstOrDefault(x => x.Id == s.Id && x.Kind == s.Kind);
                        c.Assert(mine != null, $"{s.Kind} {s.Name} ({s.Id}) learned");
                        // a heart method may ask for more than the averages give: learned, the game refuses to equip it
                        if (s.Kind == "ability") c.Info($"{s.Name}: slot {mine?.Slot?.ToString() ?? "none"} (the character: {s.Slot})");
                        else c.Assert(mine?.Slot != null, $"{s.Kind} {s.Name} ({s.Id}) equipped");
                    }
                    c.Assert(known.Any(x => x.Kind == "ability" && x.Slot != null) || plain.All(x => x.Kind != "ability"), "a heart method equipped");
                    var v = VisitorEvent.Of(u.GetUnitId());
                    c.Info($"{plain.Count} arts, {v.Gear.Count} pieces of equipment, {v.Lucks.Count} destinies, {VisitorEvent.SlowestMs:0} ms");
                    foreach (var kv in v.Gear) c.Assert(u.GetEquippedItems().Any(x => x?.soleID == kv.Value), $"item {kv.Key} worn");
                    factors = new Dictionary<string, double>(v.Factors);
                    // a piece robbed here
                    lost = v.Gear.Keys.FirstOrDefault();
                    if (lost != null) u.TryRemoveUnitProp(u.GetUnitProp(v.Gear[lost]));
                    VisitorEvent.Instance.StartWith(new List<WorldVisitors.Item> { Character(grade, 3, 2) }, null);
                })
                .Wait("the year after", c => !VisitorEvent.Instance.Busy, 60000)
                .Step("brought up to date", c =>
                {
                    var u = Unit();
                    c.Assert(u != null, "still here");
                    c.AssertEqual(3, u.GetPhaseLvl(), "its new phase");
                    CheckStats(c, u);
                    var v = VisitorEvent.Of(u.GetUnitId());
                    c.Assert(factors.All(x => v.Factors[x.Key] == x.Value), "the same factors");
                    c.AssertEqual(1, VisitorEvent.Instance.Seen.Count(x => x == TEST_ID), "seen once");
                    if (lost != null) c.AssertEqual(0, u.GetUnitProps(int.Parse(lost)).Count, "the piece lost is not given again");
                    g.ui.OpenUISafe<UINPCInfo>(UIType.NPCInfo).InitData(u, false);
                }, 1500)
                .Step("its info", c =>
                {
                    c.Assert(VisitorEvent.InfoText != null, "the line of the info window");
                    c.Snap("visitor-info");
                }, 1500)
                .Step("its info closed", c =>
                {
                    g.ui.CloseUI(UIType.NPCInfo);
                    CharacterStateReader.Read(Player);
                }, 1000)
                .Step("the Connect window", c =>
                {
                    VisitorEvent.Instance.Enabled = false;
                    WebsiteEvent.OpenWindow();
                }, 1500)
                .Step("its Visitors page", c =>
                {
                    c.Assert(WebsiteEvent.WindowOpen(), "the window");
                    WebsiteEvent.VisitorsButton.Item.onClick.Invoke();
                }, 1000)
                .Step("its help", c => WebsiteEvent.VisitorsHelp.Item.onClick.Invoke(), 1000)
                .Step("its help closed", c =>
                {
                    c.Snap("help-visitors");
                    c.Assert(WebsiteEvent.HelpBack != null, "the text of the \"?\"");
                    WebsiteEvent.HelpBack.Item.onClick.Invoke();
                }, 1000)
                .Step("the warning", c =>
                {
                    c.Assert(WebsiteEvent.VisitorsSwitch != null, "the switch");
                    c.Snap("visitors");
                    WebsiteEvent.VisitorsSwitch.Item.onClick.Invoke();
                    c.Assert(!VisitorEvent.Instance.Enabled, "not on before the warning is confirmed");
                }, 1000)
                .Step("confirmed", c =>
                {
                    c.Assert(WebsiteEvent.VisitorsConfirm != null, "the warning");
                    c.Snap("visitors-warning");
                    WebsiteEvent.VisitorsConfirm.Item.onClick.Invoke();
                    c.Assert(VisitorEvent.Instance.Enabled, "on");
                }, 1000)
                .Step("off", c =>
                {
                    WebsiteEvent.VisitorsSwitch.Item.onClick.Invoke();
                    c.Assert(!VisitorEvent.Instance.Enabled, "off");
                    WebsiteEvent.DataButton.Item.onClick.Invoke();
                }, 1000)
                .Step("the Data page", c =>
                {
                    // the list, with a request of this session
                    c.Assert(WebsiteEvent.DataNext != null && WebsiteEvent.DataHelp != null && WebsiteEvent.SyncHelp != null, "the list, the \"?\"");
                    WebTraffic.Add("GET", "tol/v1/autotest", null, 200, "{\"answer\":\"<color=red>as it is</color>\"}");
                    WebsiteEvent.DataNext.Item.onClick.Invoke();
                }, 1000)
                .Step("what a sync would send", c =>
                {
                    var shown = WebsiteEvent.DataShown ?? string.Empty;
                    c.Assert(shown.Contains(WebTraffic.ShortId(WebsiteEvent.Instance.SaveId)) && !shown.Contains(WebsiteEvent.Instance.SaveId) && shown.Contains("\"Bag\"") && shown.Contains("\"Mods\""), "the code unpacked: the save id shortened, the bag, the mods");
                    c.Snap("data-next-sync");
                    c.Assert(WebsiteEvent.DataRows.Count(x => x.Item.text.Length > 0) >= 20, "the lines are there");
                    c.Assert(WebsiteEvent.DataScroll.ContentHeight > WebsiteEvent.DataScroll.Height, "longer than the panel: scrolled");
                    WebsiteEvent.DataScroll.Scroll.verticalNormalizedPosition = 0f;
                }, 1000)
                .Step("scrolled to the end, drawn again", c =>
                {
                    c.Snap("data-next-sync-end");
                    c.Assert(WebsiteEvent.DataScroll.ScrolledShare > 0.99f, "at the end");
                    // the lines in view: those of the end of the content, in their order, none over another
                    var rows = WebsiteEvent.DataRows.Where(x => x.Item.text.Length > 0).ToList();
                    var all = WebTraffic.Lines(WebsiteEvent.DataShown, WebsiteEvent.CONTENT_WIDTH);
                    c.Assert(rows.Count >= 20, $"the lines are still there after a second ({rows.Count})");
                    c.Assert(rows.Select(x => x.Item.text).SequenceEqual(all.Skip(all.Count - rows.Count)), "the last lines, in order");
                    var ys = rows.Select(x => x.Item.rectTransform.anchoredPosition.y).ToList();
                    c.Assert(ys.Zip(ys.Skip(1), (a, b) => a - b).All(x => x >= rows[0].Item.rectTransform.rect.height - 0.1f), "no line over another");
                    WebsiteEvent.DataCopy.Item.onClick.Invoke();
                }, 1500)
                .Step("still at the end", c =>
                {
                    c.Assert(WebsiteEvent.DataScroll.ScrolledShare > 0.99f, $"the place kept after a copy ({WebsiteEvent.DataScroll.ScrolledShare:0.00})");
                    c.Assert(WebsiteEvent.DataRows.Count(x => x.Item.text.Length > 0) >= 20, "the lines are there after a copy");
                }, 500)
                .Step("the characters again", c =>
                {
                    WebsiteEvent.DataButton.Item.onClick.Invoke();
                }, 700)
                .Step("the list of the requests", c => WebsiteEvent.DataButton.Item.onClick.Invoke(), 1000)
                .Step("a request", c =>
                {
                    c.Snap("data-list");
                    c.Assert(WebsiteEvent.DataViews.Count > 0, "the request in the list");
                    WebsiteEvent.DataViews[0].Item.onClick.Invoke();
                }, 1000)
                .Step("its answer", c => WebsiteEvent.DataReceived.Item.onClick.Invoke(), 1000)
                .Step("the help", c =>
                {
                    c.Assert((WebsiteEvent.DataShown ?? string.Empty).Contains("<color=red>as it is</color>"), "the answer as it came");
                    c.Snap("data-received");
                    WebsiteEvent.SyncHelp.Item.onClick.Invoke();
                }, 1000)
                .Step("closed", c =>
                {
                    c.Snap("help-sync");
                    c.Assert(WebsiteEvent.HelpBack != null, "the text of the \"?\"");
                    WebsiteEvent.CloseButton.Item.onClick.Invoke();
                }, 700)
                .Step("put back", c =>
                {
                    var ev = VisitorEvent.Instance;
                    var u = Unit();
                    if (u != null)
                    {
                        ev.Living.Remove(u.GetUnitId());
                        RaceEvent.Instance.Races.Remove(u.GetUnitId());
                        g.world.unit.DelUnitSecret(u);
                    }
                    ev.Seen.Remove(TEST_ID);
                    (ev.Enabled, ev.DoneYear, ev.Arrivals, ev.ArrivalYear) = before;
                    VisitorEvent.NoAuto = false;
                });
        }
    }
}
