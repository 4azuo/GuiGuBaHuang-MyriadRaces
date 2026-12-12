using ModLib.AutoTest;
using ModLib.Enum;
using ModLib.Helper;
using ModLib.Mod;
using MOD_tzPClH.Mod;
using System;
using System.Linq;
using static ModLib.AutoTest.AutoTestHelper;
using static ModLib.AutoTest.TownTestHelper;

namespace MOD_tzPClH.AutoTest.Scenarios.Tool
{
    /// <summary>
    /// TR-01 (tool, GuiGuBaHuang-ModLib/scripts/game/run-promo.ps1): the Steam Workshop pictures of Myriad Races 0.1, as the
    /// promotion tools of Dao of Creation (TR01_Promo) and Taoist (TR_PromoShots): the choice window of the races (the list,
    /// the page of the dragons, the page of the ghosts, the race taken), an NPC dragon and its destiny, the sect window
    /// with the races of its members (the player joins the most mixed sect when they have none), a duel with a member of a
    /// hostile race (the battle, the spare-or-kill window), the website window. Each picture is a "promo-&lt;name&gt;"
    /// screenshot copied by collect-promo.ps1 ("promo" of TR-01 in tests/scenarios.json). Not a test: a feature that is
    /// missing only skips its picture; the save is restored after the run.
    /// </summary>
    public class TR01_Promo : IScenarioDefinition
    {
        /// <summary>Scenario id (see 3849553033/tests/scenarios.json).</summary>
        public string Id => "TR-01";

        /// <summary>Wait before a capture: the window opened is drawn (a drama writes its text letter by letter).</summary>
        private const int RENDER_MS = 2500;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetCursorPos(int x, int y);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);

        /// <summary>The mouse out of the game window: no hover tooltip in the picture.</summary>
        private static void MoveCursorAway()
        {
            try { SetCursorPos(GetSystemMetrics(0) - 1, GetSystemMetrics(1) - 1); }
            catch (Exception ex) { DebugHelper.WriteLine($"TR-01: cursor not moved: {ex.Message}"); }
        }

        /// <summary>
        /// A picture of a window, in one step (the runner closes the windows left open between two steps): opened, drawn,
        /// captured, closed; false from <paramref name="open"/> = no picture (nothing worth showing in this save).
        /// </summary>
        private static Scenario Shot(Scenario s, string name, Func<AutoTestContext, bool> open, Action close)
        {
            var opened = DateTime.MinValue;
            var ok = false;
            return s.Wait($"shot {name}", c =>
            {
                if (opened == DateTime.MinValue)
                {
                    MoveCursorAway();
                    try { ok = open(c); } catch (Exception ex) { ok = false; c.Info($"{name}: {ex.Message}"); }
                    if (!ok) { c.Info($"{name}: not available, no picture"); return true; }
                    opened = DateTime.Now;
                    return false;
                }
                if ((DateTime.Now - opened).TotalMilliseconds < RENDER_MS) return false;
                c.Snap($"promo-{name}");
                try { close(); } catch (Exception ex) { c.Info($"{name}: not closed: {ex.Message}"); }
                return true;
            }, 30000, 250, 800);
        }

        private static WorldUnitBase Rival(AutoTestContext c) => c.Bag.TryGetValue("rival", out var id) ? g.world.unit.GetUnit((string)id) : null;

        /// <summary>Hits a fighter of the duel down to 5 % of its HP (kept alive by the duel: NotDie), as TG-06.</summary>
        private static void HitDown(UnitCtrlBase target, UnitCtrlBase attacker)
        {
            var dmg = target.data.hp - (int)(target.data.maxHP.value * 0.05f);
            if (dmg > 0) BattleHelper.Hit(target, dmg, attacker);
            if (target.data.hp > target.data.maxHP.value * 0.1f) target.data.hp = (int)(target.data.maxHP.value * 0.05f);
        }

        /// <summary>Builds the scenario and its steps.</summary>
        public Scenario Create()
        {
            var s = new Scenario { Id = "TR-01", Feature = "Promo", Title = "Promotion pictures: Myriad Races 0.1", Kind = ScenarioKind.Tool, Overlay = false, SnapSteps = false }
                .Step("ask the race", c =>
                {
                    // the race of the player before the run, given back at the end
                    c.Bag["race"] = RaceEvent.GetRaceId(Player);
                    var race = RaceEvent.GetRace(Player);
                    if (race != null) Player.DelLuck(race.Destiny);
                    RaceEvent.Instance.Races.Remove(Player.GetUnitId());
                    DismissDramas();
                    MoveCursorAway();
                    RaceEvent.AskPlayer();
                    c.Bag["stage"] = 0;
                    c.Bag["since"] = DateTime.Now;
                }, 500)
                // one step for the whole way through the window: the runner closes the open dramas between two steps
                .Wait("race choice", c =>
                {
                    // stage: [the picture taken on that drama or null, the option clicked then]
                    var stages = new[]
                    {
                        new[] { "promo-race-choice", RaceEvent.RaceName("dragon") },
                        new[] { "promo-race-dragon", GameTool.LS("mr_race_back") },
                        new[] { null, RaceEvent.RaceName("ghost") },
                        new[] { "promo-race-ghost", LocalTextHelper.LSF("mr_race_confirm", RaceEvent.RaceName("ghost")) },
                        new[] { "promo-race-chosen", GameTool.LS("mr_race_ok") },
                    };
                    var stage = (int)c.Bag["stage"];
                    if (stage >= stages.Length) return true;
                    DramaHelper.OpenQueuedNow();
                    if (DramaHelper.GetOpenDrama() == null) return false;
                    if ((DateTime.Now - (DateTime)c.Bag["since"]).TotalMilliseconds < (stages[stage][0] == null ? 600 : RENDER_MS)) return false;
                    if (stages[stage][0] != null) c.Snap(stages[stage][0]);
                    if (!DramaHelper.ChooseDramaOption(stages[stage][1])) { c.Info($"race choice: no option '{stages[stage][1]}'"); return true; }
                    c.Bag["stage"] = stage + 1;
                    c.Bag["since"] = DateTime.Now;
                    MoveCursorAway();
                    return stage + 1 >= stages.Length;
                }, 60000, 250, 800);

            // an NPC dragon of the highest realm: the destiny of its race in its character window
            s = Shot(s, "npc-dragon", c =>
            {
                var dragon = Npcs.Where(x => RaceEvent.GetRaceId(x) == "dragon").OrderByDescending(x => x.GetGradeLvl()).FirstOrDefault();
                if (dragon == null) return false;
                g.ui.OpenUISafe<UINPCInfo>(UIType.NPCInfo).InitData(dragon, false);
                return true;
            }, () => CloseAll(UIType.NPCInfo));

            s = s.Step("join a sect", c =>
            {
                if (RaceSocietyEvent.SchoolOf(Player) != null) return;
                // the most mixed sect that takes the player (a closed sect refuses another race)
                var sects = RaceSocietyEvent.Sects();
                foreach (var sc in (ModMain.Store?.Schools ?? new MapBuildSchool[0]).Where(x => x != null)
                    .OrderByDescending(x => sects.TryGetValue(x.schoolNameID, out var m) ? m.Select(RaceEvent.GetRaceId).Distinct().Count() : 0))
                {
                    Player.CreateAction(new UnitActionSchoolJoin(sc.buildData.id, SchoolPostType.Out, SchoolDepartmentType.None));
                    if (Player.data.school?.schoolNameID == sc.schoolNameID) { c.Info($"the player joins {sc.name}"); break; }
                }
            }, 500);
            // the sect window: the races of the members, closed or open, the tension, the challenge button
            s = Shot(s, "sect", c =>
            {
                var school = RaceSocietyEvent.SchoolOf(Player);
                if (school == null) return false;
                OpenTownUI<UISchool>(UIType.School, ui => ui.InitData(school.buildData));
                return true;
            }, () => CloseAll(UIType.School));

            // a duel with a member of a hostile race, as TG-06: the battle, then the NPC down yields
            return s
                .Step("a rival of a hostile race", c =>
                {
                    RaceSocietyEvent.ResetDuel();
                    var mine = RaceEvent.GetRaceId(Player);
                    var rival = Npcs.Where(x => RaceEvent.GetRaceId(x) != null && RaceEvent.GetRaceId(x) != mine && x.GetGradeLvl() <= Player.GetGradeLvl())
                        .OrderBy(x => RaceEvent.RelationOf(mine, RaceEvent.GetRaceId(x))).ThenBy(x => Player.GetGradeLvl() - x.GetGradeLvl()).FirstOrDefault();
                    if (rival == null) { c.Info("duel: no NPC of another race, no picture"); return; }
                    c.Bag["rival"] = rival.GetUnitId();
                    RaceSocietyEvent.TestRoll = 0.999d;
                    RaceSocietyEvent.Begin(rival, null);
                })
                .Wait("duel loaded", c => { if (Rival(c) == null) return true; StartBattle(); ProtectPlayer(); return InBattle; }, 90000, 1000)
                .Wait("duel started", c => { if (Rival(c) == null) return true; ProtectPlayer(); return StartBattle(); }, 60000, 1000)
                .Wait("duel fighting", c =>
                {
                    if (Rival(c) == null) return true;
                    ProtectPlayer();
                    // the foe a few steps in front of the player: both in the picture
                    var foe = BattleUnitOf(Rival(c));
                    var me = ModBattleEvent.PlayerUnit;
                    if (foe == null || me == null) return false;
                    if (!c.Bag.ContainsKey("moved")) { foe.MoveUnit((UnityEngine.Vector2)me.transform.position + new UnityEngine.Vector2(4f, 0.5f)); c.Bag["moved"] = DateTime.Now; }
                    return (DateTime.Now - (DateTime)c.Bag["moved"]).TotalMilliseconds > 3000;
                }, 20000, 300)
                .Step("duel battle", c =>
                {
                    if (Rival(c) == null) return;
                    MoveCursorAway();
                    c.Snap("promo-duel-battle");
                    ProtectPlayer();
                    HitDown(BattleUnitOf(Rival(c)), ModBattleEvent.PlayerUnit);
                }, 1500)
                .Wait("back to the map", c => Rival(c) == null || LeaveBattle(), 90000, 2000)
                .Wait("spare or kill", c =>
                {
                    if (Rival(c) == null) return true;
                    if (!DramaOptions().Any(o => o.Item2 == GameTool.LS("mr_duel_spare"))) return false;
                    if (!c.Bag.ContainsKey("spareSince")) { MoveCursorAway(); c.Bag["spareSince"] = DateTime.Now; }
                    if ((DateTime.Now - (DateTime)c.Bag["spareSince"]).TotalMilliseconds < RENDER_MS) return false;
                    c.Snap("promo-duel-spare");
                    return ChooseOption(GameTool.LS("mr_duel_spare"));
                }, 30000, 300)
                .Step("duel over", c =>
                {
                    RaceSocietyEvent.TestRoll = null;
                    DismissDramas();
                }, 1000)
                // the website window: the code of the character, the address, the sync
                .Step("website", c =>
                {
                    MoveCursorAway();
                    WebsiteEvent.OpenWindow();
                    c.Bag["webSince"] = DateTime.Now;
                }, 0)
                .Wait("website window", c =>
                {
                    if (WebsiteEvent.Window == null) { c.Info("website: no window, no picture"); return true; }
                    if ((DateTime.Now - (DateTime)c.Bag["webSince"]).TotalMilliseconds < RENDER_MS) return false;
                    c.Snap("promo-website");
                    g.ui.CloseUI(UIType.TextInfoLong);
                    return true;
                }, 15000, 250, 800)
                .Step("restore", c =>
                {
                    DramaHelper.DismissDramas();
                    RaceSocietyEvent.TestRoll = null;
                    foreach (var r in RaceEvent.Conf.Races) if (Player.GetLuck(r.Destiny) != null) Player.DelLuck(r.Destiny);
                    RaceEvent.Instance.Races.Remove(Player.GetUnitId());
                    var before = c.Bag.TryGetValue("race", out var b) ? b as string : null;
                    if (before != null) RaceEvent.SetRace(Player, before);
                });
        }
    }
}
