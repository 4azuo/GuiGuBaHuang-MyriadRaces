using ModLib.AutoTest;
using ModLib.Enum;
using ModLib.Helper;
using ModLib.Mod;
using ModLib.Object;
using MOD_tzPClH.Helper;
using MOD_tzPClH.Mod;
using MOD_tzPClH.Object;
using System;
using System.Linq;
using static ModLib.AutoTest.AutoTestHelper;
using static ModLib.AutoTest.TownTestHelper;

namespace MOD_tzPClH.AutoTest.Scenarios.Tool
{
    /// <summary>
    /// TR-01 (tool, GuiGuBaHuang-ModLib/scripts/game/run-promo.ps1): the Steam Workshop pictures of Myriad Races 1.0, as the
    /// promotion tools of Dao of Creation (TR01_Promo) and Taoist (TR_PromoShots): the choice window of the races (the list,
    /// the page of the dragons, the page of the ghosts, the race taken), the character window of the player (the destiny of
    /// its race), an NPC dragon and an NPC devil and their destinies, the sect window with the races of its members (the
    /// player joins the most mixed sect when they have none), its rivals to challenge, a rival's challenge, a duel with a
    /// member of a hostile race (the battle, the spare-or-kill window), the website window; then the features shared with
    /// the required mods and those of 1.0: the special stats of the race and the resistances to the statuses of Dao of
    /// Creation in the Damage Calc window of Taoist, the bloodline window, a blood essence, an ambush in a war of the races, the inheritance of an elder
    /// (a copy of a forged art of Dao of Creation), the achievements window of ModLib. Each picture is a "promo-&lt;name&gt;"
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
                if (!Snapped(c, $"promo-{name}")) return false;
                try { close(); } catch (Exception ex) { c.Info($"{name}: not closed: {ex.Message}"); }
                return true;
            }, 30000, 250, 800);
        }

        private static readonly ModWindows Windows = new ModWindows();

        /// <summary>Time the screen is left as it is after a picture is asked: run-autotest.ps1 captures the game window
        /// from outside (AutoTestRunner.SHOT_WAIT_MS), a window closed in the same tick is not in the picture.</summary>
        private const int SNAP_HOLD_MS = AutoTestRunner.SHOT_WAIT_MS + 400;

        /// <summary>
        /// For a Wait: asks the picture <paramref name="name"/> the first time (false), then true once the screen was held
        /// SNAP_HOLD_MS for the capture: the window may be closed or changed.
        /// </summary>
        private static bool Snapped(AutoTestContext c, string name)
        {
            var key = "snap:" + name;
            if (!c.Bag.TryGetValue(key, out var t)) { c.Snap(name); c.Bag[key] = DateTime.Now; return false; }
            return (DateTime.Now - (DateTime)t).TotalMilliseconds >= SNAP_HOLD_MS;
        }

        /// <summary>A type of Taoist (its assembly is the one of TaoistApi; null: Taoist not loaded). A promotion picture of
        /// a window of Taoist only: the features of Myriad Races reach Taoist through TaoistApi.</summary>
        private static Type TaoistType(string name)
        {
            try { return TaoistBridge.Api?.Assembly.GetType(name, false); }
            catch { return null; }
        }

        /// <summary>Calls a public static method of a type of Taoist by name and argument count (failed: logged).</summary>
        private static void CallTaoist(string type, string method, params object[] args)
        {
            try
            {
                var m = TaoistType(type)?.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                    .FirstOrDefault(x => x.Name == method && x.GetParameters().Length == args.Length);
                m?.Invoke(null, args);
            }
            catch (Exception ex) { DebugHelper.WriteLine($"TR-01: {type}.{method}: {ex.Message}"); }
        }

        /// <summary>Sets a public static property of a type of Taoist (failed: logged).</summary>
        private static void SetTaoist(string type, string property, object value)
        {
            try { TaoistType(type)?.GetProperty(property, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)?.SetValue(null, value); }
            catch (Exception ex) { DebugHelper.WriteLine($"TR-01: {type}.{property}: {ex.Message}"); }
        }

        /// <summary>The window of an NPC as the player would see it close: Taoist hides what the player cannot perceive of a
        /// stranger (NpcConcealEvent), its test switch shows all for the picture.</summary>
        private static void FullView(bool on) => SetTaoist("MOD_nE7UL2.Mod.NpcConcealEvent", "TestFullView", on);

        /// <summary>
        /// A picture of a drama: opened by <paramref name="open"/> (false: nothing to show, no picture), drawn, captured,
        /// then its option <paramref name="choose"/> clicked (null or not found: the drama dismissed).
        /// </summary>
        private static Scenario DramaShot(Scenario s, string name, Func<AutoTestContext, bool> open, Func<string> choose = null)
        {
            var key = "drama:" + name;
            return s.Step($"open {name}", c =>
            {
                DismissDramas();
                MoveCursorAway();
                try { c.Bag[key] = open(c); } catch (Exception ex) { c.Bag[key] = false; c.Info($"{name}: {ex.Message}"); }
                if (!(bool)c.Bag[key]) c.Info($"{name}: not available, no picture");
                c.Bag[key + ":since"] = DateTime.Now;
            }, 300)
                .Wait(name, c =>
                {
                    if (!(bool)c.Bag[key]) return true;
                    DramaHelper.OpenQueuedNow();
                    if (DramaHelper.GetOpenDrama() == null) { c.Bag[key + ":since"] = DateTime.Now; return false; }
                    if ((DateTime.Now - (DateTime)c.Bag[key + ":since"]).TotalMilliseconds < RENDER_MS) return false;
                    if (!Snapped(c, "promo-" + name)) return false;
                    var option = choose?.Invoke();
                    if (option == null || !ChooseOption(option)) DismissDramas();
                    return true;
                }, 30000, 250, 800);
        }

        /// <summary>The members of the player's sect who may duel the player (a hostile race, near the player's realm).</summary>
        private static System.Collections.Generic.List<WorldUnitBase> SectRivals()
        {
            var school = RaceSocietyEvent.SchoolOf(Player);
            return school != null && RaceSocietyEvent.Sects().TryGetValue(school.schoolNameID, out var members)
                ? RaceSocietyEvent.Rivals(members) : new System.Collections.Generic.List<WorldUnitBase>();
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
            var s = new Scenario { Id = "TR-01", Feature = "Promo", Title = "Promotion pictures: Myriad Races 1.0", Kind = ScenarioKind.Tool, Overlay = false, SnapSteps = false }
                .Step("ask the race", c =>
                {
                    // a drama of the run stays open for its pictures (render + capture: more than the 5 s after which the
                    // runner closes a drama); put back at the end
                    c.Bag["dramaTimeout"] = AutoTestRunner.DramaTimeoutSec;
                    AutoTestRunner.DramaTimeoutSec = 60;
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
                        // every race in turn (back to the list after each), the ghost taken
                        new[] { "promo-race-choice", RaceEvent.RaceName("human") },
                        new[] { "promo-race-human", GameTool.LS("mr_race_back") },
                        new[] { null, RaceEvent.RaceName("demon") },
                        new[] { "promo-race-demon", GameTool.LS("mr_race_back") },
                        new[] { null, RaceEvent.RaceName("devil") },
                        new[] { "promo-race-devil", GameTool.LS("mr_race_back") },
                        new[] { null, RaceEvent.RaceName("spirit") },
                        new[] { "promo-race-spirit", GameTool.LS("mr_race_back") },
                        new[] { null, RaceEvent.RaceName("dragon") },
                        new[] { "promo-race-dragon", GameTool.LS("mr_race_back") },
                        new[] { null, RaceEvent.RaceName("ghost") },
                        new[] { "promo-race-ghost", LocalTextHelper.LSF("mr_race_confirm", RaceEvent.RaceName("ghost")) },
                        new[] { "promo-race-chosen", GameTool.LS("mr_race_ok") },
                    };
                    var stage = (int)c.Bag["stage"];
                    if (stage >= stages.Length) return true;
                    DramaHelper.OpenQueuedNow();
                    if (DramaHelper.GetOpenDrama() == null) return false;
                    // the page of a race types its text in: the picture once it is all there
                    if ((DateTime.Now - (DateTime)c.Bag["since"]).TotalMilliseconds < (stages[stage][0] == null ? 600 : RENDER_MS + 2500)) return false;
                    if (stages[stage][0] != null && !Snapped(c, stages[stage][0])) return false;
                    if (!DramaHelper.ChooseDramaOption(stages[stage][1])) { c.Info($"race choice: no option '{stages[stage][1]}'"); return true; }
                    c.Bag["stage"] = stage + 1;
                    c.Bag["since"] = DateTime.Now;
                    MoveCursorAway();
                    return stage + 1 >= stages.Length;
                }, 60000, 250, 800);

            // the character window of the player: the destiny of the race taken, the Bloodline button
            s = Shot(s, "player-race", c =>
            {
                g.ui.OpenUISafe<UIPlayerInfo>(UIType.PlayerInfo);
                return true;
            }, () => CloseAll(UIType.PlayerInfo));

            // NPCs of other races (a dragon, a devil) of the highest realm: the destiny of the race in their character window,
            // all of it shown (Taoist hides a stranger)
            foreach (var race in new[] { "dragon", "devil" })
                s = Shot(s, $"npc-{race}", c =>
                {
                    var npc = Npcs.Where(x => RaceEvent.GetRaceId(x) == race && !x.IsSpecialNpc()).OrderByDescending(x => x.GetGradeLvl()).FirstOrDefault();
                    if (npc == null) return false;
                    FullView(true);
                    g.ui.OpenUISafe<UINPCInfo>(UIType.NPCInfo).InitData(npc, false);
                    return true;
                }, () => { CloseAll(UIType.NPCInfo); FullView(false); });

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
            // a sect of the save may have no rival near the player's realm (Qi Refining): any realm for the pictures, and
            // the race of the members most unlike the player's made hostile (both put back at the end)
            s = s.Step("rivals in the sect", c =>
            {
                c.Bag["challengeGrades"] = RaceSocietyEvent.Conf.ChallengeGrades;
                RaceSocietyEvent.Conf.ChallengeGrades = 99;
                if (SectRivals().Count > 0) return;
                var mine = RaceEvent.GetRaceId(Player);
                var school = RaceSocietyEvent.SchoolOf(Player);
                if (mine == null || school == null || !RaceSocietyEvent.Sects().TryGetValue(school.schoolNameID, out var members)) return;
                var other = members.Select(RaceEvent.GetRaceId).Where(r => r != null && r != mine).OrderBy(r => RaceEvent.RelationOf(mine, r)).FirstOrDefault();
                if (other == null) { c.Info("rivals: no other race in the sect"); return; }
                c.Bag["rivalRace"] = other;
                c.Bag["rivalRelation"] = RaceEvent.RelationOf(mine, other);
                RaceEvent.ChangeRelation(mine, other, (int)Math.Round(-40f - RaceEvent.RelationOf(mine, other)));
            }, 300);
            // the challenge of the sect window: the rivals of hostile races to pick (back without a duel)
            s = DramaShot(s, "sect-rivals", c =>
            {
                if (SectRivals().Count == 0) return false;
                RaceSocietyEvent.ChooseRival();
                return true;
            }, () => GameTool.LS("mr_race_back"));
            // a rival of the sect challenges the player (dismissed: the duel below is the one in the pictures)
            s = DramaShot(s, "duel-challenged", c =>
            {
                var rival = SectRivals().FirstOrDefault();
                if (rival == null || RaceSocietyEvent.Instance == null) return false;
                RaceSocietyEvent.Instance.Challenged(rival);
                return true;
            });

            // the player as the master of the sect for three pictures (the post, the tension and the closing put back after):
            // the sect window of its master (the button to take only the player's race), a quarrel of two races to settle,
            // the sect closed to the other races
            s = s.Step("the player masters the sect", c =>
            {
                var school = RaceSocietyEvent.SchoolOf(Player);
                if (school == null || RaceSocietyEvent.Instance == null) return;
                var id = school.schoolNameID;
                c.Bag["oldPost"] = RaceSocietyEvent.PostOf(Player);
                var master = RaceSocietyEvent.Sects().TryGetValue(id, out var ms) ? RaceSocietyEvent.MasterOf(ms) : null;
                if (master != null && !master.IsPlayer()) c.Bag["oldMaster"] = master.GetUnitId();
                c.Bag["oldTension"] = RaceSocietyEvent.Instance.Tension.TryGetValue(id, out var t) ? t : 0f;
                school.buildData.SetPostType(SchoolPostType.SchoolMain, Player.GetUnitId());
                RaceSocietyEvent.Instance.Tension[id] = 45f;
                c.Bag["master"] = RaceSocietyEvent.PostOf(Player) == SchoolPostType.SchoolMain;
                if (!(bool)c.Bag["master"]) c.Info("sect master: the post was not given, no picture");
            }, 500);
            Func<AutoTestContext, bool> openSect = c =>
            {
                if (!c.Bag.TryGetValue("master", out var m) || !(bool)m) return false;
                var school = RaceSocietyEvent.SchoolOf(Player);
                OpenTownUI<UISchool>(UIType.School, ui => ui.InitData(school.buildData));
                return true;
            };
            s = Shot(s, "sect-master", openSect, () => CloseAll(UIType.School));
            // two members of different races fight: the master settles it (let it be)
            s = DramaShot(s, "sect-mediate", c =>
            {
                if (!c.Bag.TryGetValue("master", out var m) || !(bool)m) return false;
                var school = RaceSocietyEvent.SchoolOf(Player);
                if (!RaceSocietyEvent.Sects().TryGetValue(school.schoolNameID, out var members)) return false;
                var others = members.Where(x => !x.IsPlayer() && RaceEvent.GetRaceId(x) != null).ToList();
                var a = others.FirstOrDefault();
                var b = a == null ? null : others.FirstOrDefault(x => RaceEvent.GetRaceId(x) != RaceEvent.GetRaceId(a));
                if (b == null) return false;
                var ask = typeof(RaceSocietyEvent).GetMethod("AskPlayer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (ask == null) return false;
                // the autotests keep the dramas of the sects off (AutoTestEvent): on for this one, off again after
                c.Bag["noDrama"] = RaceSocietyEvent.NoDrama;
                RaceSocietyEvent.NoDrama = false;
                ask.Invoke(RaceSocietyEvent.Instance, new object[] { school.schoolNameID, members, RaceSociety.Friction.Duel, a, b });
                return true;
            }, () => GameTool.LS("mr_soc_let"));
            s = s.Step("the sect closed", c =>
            {
                if (c.Bag.TryGetValue("noDrama", out var nd)) RaceSocietyEvent.NoDrama = (bool)nd;
                if (c.Bag.TryGetValue("master", out var m) && (bool)m) RaceSocietyEvent.SetPlayerSectClosed(true);
            }, 500);
            s = Shot(s, "sect-closed", openSect, () => CloseAll(UIType.School));
            s = s.Step("the sect as before", c =>
            {
                if (!c.Bag.TryGetValue("master", out var m) || !(bool)m) return;
                RaceSocietyEvent.SetPlayerSectClosed(false);
                var school = RaceSocietyEvent.SchoolOf(Player);
                school.buildData.SetPostType((SchoolPostType)c.Bag["oldPost"], Player.GetUnitId());
                if (c.Bag.TryGetValue("oldMaster", out var om)) school.buildData.SetPostType(SchoolPostType.SchoolMain, (string)om);
                RaceSocietyEvent.Instance.Tension[school.schoolNameID] = (float)c.Bag["oldTension"];
                c.Bag["master"] = false;
            }, 500);

            // a duel with a member of a hostile race, as TG-06: the battle, then the NPC down yields
            s = s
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
                .Wait("duel battle", c =>
                {
                    if (Rival(c) == null) return true;
                    MoveCursorAway();
                    ProtectPlayer();
                    if (!Snapped(c, "promo-duel-battle")) return false;
                    HitDown(BattleUnitOf(Rival(c)), ModBattleEvent.PlayerUnit);
                    return true;
                }, 20000, 200)
                .Wait("back to the map", c => Rival(c) == null || LeaveBattle(), 90000, 2000)
                .Wait("spare or kill", c =>
                {
                    if (Rival(c) == null) return true;
                    if (!DramaOptions().Any(o => o.Item2 == GameTool.LS("mr_duel_spare"))) return false;
                    if (!c.Bag.ContainsKey("spareSince")) { MoveCursorAway(); c.Bag["spareSince"] = DateTime.Now; }
                    if ((DateTime.Now - (DateTime)c.Bag["spareSince"]).TotalMilliseconds < RENDER_MS) return false;
                    if (!Snapped(c, "promo-duel-spare")) return false;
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
                    if (!Snapped(c, "promo-website")) return false;
                    g.ui.CloseUI(UIType.TextInfo);
                    return true;
                }, 15000, 250, 800);

            // Taoist: the special stats of the player source by source (the race among them), the resistances to the
            // statuses of Dao of Creation: the third page of its Damage Calc window
            s = Shot(s, "taoist-stats", c =>
            {
                if (TaoistType("MOD_nE7UL2.Mod.DamageInfo") == null) return false;
                RaceEvent.Reapply(Player);
                CallTaoist("MOD_nE7UL2.Mod.DamageInfo", "Open", 2);
                return g.ui.HasUI(UIType.TextInfoLong);
            }, () => { CallTaoist("MOD_nE7UL2.Mod.DamageInfo", "Close"); CloseAll(UIType.TextInfoLong); });

            // the bloodline window: a bloodline past its second awakening, essences of three races in the bag, a foreign
            // blood of tier 2 and its impurity (the tips of the awakenings fade before the picture)
            s = s.Step("a grown bloodline", c =>
            {
                var mine = RaceEvent.GetRaceId(Player);
                if (mine == null || RaceBloodlineEvent.Instance == null) return;
                var conf = RaceBloodlineEvent.Conf;
                var me = Player.GetUnitId();
                var others = RaceEvent.Conf.Races.Select(r => r.Id).Where(r => r != mine)
                    .OrderBy(r => RaceEvent.RelationOf(mine, r)).ToList();
                var want = conf.LevelPoints[Math.Min(6, conf.MaxLevel)] + 60;
                var have = RaceBloodlineEvent.Of(me)?.Points ?? 0;
                if (have < want) RaceBloodlineEvent.AddPoints(Player, want - have, "promo");
                foreach (var r in new[] { mine }.Concat(others.Take(2)))
                    if (conf.EssenceItems.TryGetValue(r, out var item)) Player.AddUnitProp(item, 3);
                var foreign = others.LastOrDefault();
                if (foreign != null && conf.EssenceItems.ContainsKey(foreign))
                {
                    Player.AddUnitProp(conf.EssenceItems[foreign], 1);
                    RaceBloodlineEvent.Devour(Player, foreign);
                    var st = RaceBloodlineEvent.Of(me);
                    st.Foreign[foreign] = conf.ForeignTiers[Math.Min(1, conf.ForeignTiers.Count - 1)] + 40f;
                    st.Impurity = Math.Max(st.Impurity, conf.ImpurityMax * 0.35f);
                }
                RaceEvent.Reapply(Player);
            }, 6000);
            s = Shot(s, "bloodline", c =>
            {
                if (RaceEvent.GetRaceId(Player) == null) return false;
                RaceBloodlineEvent.OpenWindow();
                return true;
            }, () => CloseAll(UIType.TextInfoLong));
            // a blood essence in the bag (of the race most hostile to the player's): its item window
            s = Shot(s, "essence", c =>
            {
                var mine = RaceEvent.GetRaceId(Player);
                var conf = RaceBloodlineEvent.Conf;
                if (mine == null || conf == null) return false;
                var race = RaceEvent.Conf.Races.Select(r => r.Id).Where(r => r != mine).OrderBy(r => RaceEvent.RelationOf(mine, r)).FirstOrDefault();
                if (race == null || !conf.EssenceItems.TryGetValue(race, out var item)) return false;
                var prop = Player.GetUnitProps().FirstOrDefault(x => x.propsID == item);
                if (prop == null) return false;
                g.ui.OpenUISafe<UIPropInfo>(UIType.PropInfo).InitData(Player, prop, UnityEngine.Vector3.zero, false);
                return true;
            }, () => CloseAll(UIType.PropInfo));

            // a war of the player's race with the most hostile one: an NPC of that race ambushes the player (the drama
            // only, closed without the fight)
            s = s.Step("a war", c =>
            {
                var ev = RaceConflictEvent.Instance;
                var mine = RaceEvent.GetRaceId(Player);
                if (ev == null || mine == null) return;
                var foe = RaceEvent.Conf.Races.Select(r => r.Id).Where(r => r != mine).OrderBy(r => RaceEvent.RelationOf(mine, r)).FirstOrDefault();
                var npc = RaceConflictEvent.Ambushers(Npcs.Where(x => RaceEvent.GetRaceId(x) == foe), Player).FirstOrDefault();
                if (npc == null) { c.Info($"ambush: no {foe} NPC near the player's realm, no picture"); return; }
                c.Bag["noAmbush"] = RaceConflictEvent.NoAmbush;
                RaceConflictEvent.NoAmbush = true;
                c.Bag["ambusher"] = npc.GetUnitId();
                RaceEvent.ChangeRelation(mine, foe, (int)Math.Round(-90f - RaceEvent.RelationOf(mine, foe)));
                ev.Year(GameHelper.GetGameYear());
            }, 300)
                // an NPC of the enemy race ambushes the player
                .Step("the ambush", c =>
                {
                    var ev = RaceConflictEvent.Instance;
                    var npc = ev != null && c.Bag.TryGetValue("ambusher", out var id) ? g.world.unit.GetUnit((string)id) : null;
                    if (npc == null) { c.Bag.Remove("ambusher"); return; }
                    DismissDramas();
                    MoveCursorAway();
                    RaceConflictEvent.AmbushShown = null;
                    ev.Ambush(npc);
                    c.Bag["ambushSince"] = DateTime.Now;
                }, 500)
                .Wait("ambush", c =>
                {
                    if (!c.Bag.ContainsKey("ambusher")) return true;
                    DramaHelper.OpenQueuedNow();
                    if (RaceConflictEvent.AmbushShown != (string)c.Bag["ambusher"] || DramaHelper.GetOpenDrama() == null) { c.Bag["ambushSince"] = DateTime.Now; return false; }
                    if ((DateTime.Now - (DateTime)c.Bag["ambushSince"]).TotalMilliseconds < RENDER_MS) return false;
                    if (!Snapped(c, "promo-ambush")) return false;
                    DismissDramas();
                    return true;
                }, 30000, 250, 800);

            // an elder of the player's race offers an inheritance (the drama), accepted: a copy of one of the elder's
            // forged arts of Dao of Creation in the bag (its item window)
            s = s.Step("an elder", c =>
            {
                var mine = RaceEvent.GetRaceId(Player);
                if (mine == null || RaceBloodlineEvent.Instance == null) return;
                var elder = Npcs.Where(x => RaceEvent.GetRaceId(x) == mine && !x.IsSpecialNpc())
                    .OrderByDescending(x => RaceBloodlineEvent.ArtsOf(x).Length > 0).ThenByDescending(x => x.GetGradeLvl()).FirstOrDefault();
                if (elder == null) { c.Info($"inheritance: no NPC of {mine}, no picture"); return; }
                // an elder without a forged art makes one (Dao of Creation: what an NPC forges), the art passed down
                if (RaceBloodlineEvent.ArtsOf(elder).Length == 0 && DocBridge.IsLoaded)
                    c.Info($"inheritance: {elder.GetName()} forges {DocBridge.Call<string>("NpcForge", elder.GetUnitId()) ?? "nothing"}");
                DismissDramas();
                MoveCursorAway();
                c.Bag["elder"] = elder.GetUnitId();
                c.Bag["bagBefore"] = Player.GetUnitProps().Select(x => x.soleID).ToList();
                RaceBloodlineEvent.Instance.OfferInheritance(elder);
                c.Bag["elderSince"] = DateTime.Now;
            }, 500)
                .Wait("inheritance", c =>
                {
                    if (!c.Bag.ContainsKey("elder")) return true;
                    DramaHelper.OpenQueuedNow();
                    if (!DramaOptions().Any(o => o.Item2 == GameTool.LS("mr_blood_elder_accept"))) { c.Bag["elderSince"] = DateTime.Now; return false; }
                    if ((DateTime.Now - (DateTime)c.Bag["elderSince"]).TotalMilliseconds < RENDER_MS) return false;
                    if (!Snapped(c, "promo-inheritance")) return false;
                    return ChooseOption(GameTool.LS("mr_blood_elder_accept"));
                }, 30000, 250, 800)
                .Step("inheritance accepted", c => { DismissDramas(); MoveCursorAway(); }, 5000);
            // the art passed down: the martial art window of the elder's own forged art (the copy in the bag has the same
            // name); else the item window of the copy
            s = Shot(s, "inherited-art", c =>
            {
                if (!c.Bag.TryGetValue("bagBefore", out var b)) return false;
                var before = (System.Collections.Generic.List<string>)b;
                var arts = DocBridge.IsLoaded ? Player.GetUnitProps().Where(x => !before.Contains(x.soleID) && DocBridge.BookName(x.soleID) != null).ToList() : null;
                var copy = arts?.FirstOrDefault();
                if (copy == null) return false;
                var name = DocBridge.BookName(copy.soleID);
                var elder = c.Bag.TryGetValue("elder", out var e) ? g.world.unit.GetUnit((string)e) : null;
                DataUnit.ActionMartialData martial = null;
                if (elder != null)
                    foreach (var m in elder.GetActionMartials())
                        if (m.Value?.data != null && DocBridge.BookName(m.Value.data.soleID) == name) { martial = m.Value; break; }
                if (martial != null) g.ui.OpenUISafe<UIMartialInfo>(UIType.MartialInfo).InitData(elder, martial, UnityEngine.Vector2.zero);
                else g.ui.OpenUISafe<UIPropInfo>(UIType.PropInfo).InitData(Player, copy, UnityEngine.Vector3.zero, false);
                return true;
            }, () => CloseAll(UIType.MartialInfo, UIType.PropInfo));

            // the achievements of the run (duel, spared, bloodline, inheritance...) in the shared window of ModLib, on the
            // page of Myriad Races
            s = Shot(s, "achievements", c =>
            {
                AchievementHelper.CheckAll();
                var page = AchievementWindow.Pages(AchievementHelper.All()).IndexOf(RaceAchievements.MOD);
                if (page < 0) return false;
                Windows.Open1(() => AchievementWindow.Create(false, null, null, page));
                return true;
            }, () => Windows.CloseMine(true));

            return s
                .Step("restore", c =>
                {
                    DramaHelper.DismissDramas();
                    RaceSocietyEvent.TestRoll = null;
                    if (c.Bag.TryGetValue("noAmbush", out var na)) RaceConflictEvent.NoAmbush = (bool)na;
                    if (c.Bag.TryGetValue("dramaTimeout", out var dt)) AutoTestRunner.DramaTimeoutSec = (int)dt;
                    if (c.Bag.TryGetValue("challengeGrades", out var cg)) RaceSocietyEvent.Conf.ChallengeGrades = (int)cg;
                    if (c.Bag.TryGetValue("rivalRace", out var rr) && RaceEvent.GetRaceId(Player) is string pr)
                        RaceEvent.ChangeRelation(pr, (string)rr, (int)Math.Round((float)c.Bag["rivalRelation"] - RaceEvent.RelationOf(pr, (string)rr)));
                    foreach (var r in RaceEvent.Conf.Races) if (Player.GetLuck(r.Destiny) != null) Player.DelLuck(r.Destiny);
                    RaceEvent.Instance.Races.Remove(Player.GetUnitId());
                    var before = c.Bag.TryGetValue("race", out var b) ? b as string : null;
                    if (before != null) RaceEvent.SetRace(Player, before);
                });
        }
    }
}
