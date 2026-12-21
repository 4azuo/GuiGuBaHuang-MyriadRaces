using EBattleTypeData;
using MOD_tzPClH.Object;
using ModLib.Attributes;
using ModLib.Enum;
using ModLib.Helper;
using ModLib.Mod;
using System;
using System.Collections.Generic;
using System.Linq;

namespace MOD_tzPClH.Mod
{
    /// <summary>
    /// The duel of the player (docs/MyriadRaces/00-Ideas.md 5.2): a member of a race hostile to the player's challenges them
    /// (a duel friction of their sect, ChallengeChance), or the player challenges one (the sect window). A real battle
    /// (BattleHelper.StartRealDuel), both fighters kept alive (NotDie) until one is down (below YieldHp of its HP):
    /// the NPC down yields (the player spares or kills it) or fights on to the death by its character and its intimacy to
    /// the player; the player down yields (reputation lost) or fights on to the death.
    /// </summary>
    public partial class RaceSocietyEvent
    {
        /// <summary>The state of the duel of the player (runtime only).</summary>
        public enum DuelPhase { None, Fighting, ToDeath, NpcYielded, PlayerYielded }

        public static DuelPhase Phase { get; private set; }
        public static string DuelNpcId { get; private set; }
        public static string DuelSchoolId { get; private set; }
        /// <summary>The duel is an ambush of an enemy race (RaceConflictEvent.Ambush): its achievement when won.</summary>
        public static bool DuelIsAmbush { get; set; }
        /// <summary>A roll in [0, 1) for the NPC down (autotests; null: random).</summary>
        public static double? TestRoll { get; set; }
        /// <summary>The player down: the window of the player is open (since _askedAt).</summary>
        private static bool _asking;
        private static DateTime _askedAt;

        /// <summary>Proud traits (an NPC down fights on more often).</summary>
        private static readonly int[] ProudTraits =
        {
            (int)UnitTraitEnum.Wicked, (int)UnitTraitEnum.Evil, (int)UnitTraitEnum.Glory_Hound, (int)UnitTraitEnum.Power_hungry, (int)UnitTraitEnum.Vengeful,
        };

        /// <summary>A member of the player's sect of a race hostile to the player's, at most ChallengeGrades realms away.</summary>
        public static bool MayDuel(WorldUnitBase npc)
        {
            var p = g.world?.playerUnit;
            if (npc == null || p == null || npc.isDie || npc.IsPlayer() || SchoolOf(p) == null) return false;
            if (SchoolOf(npc)?.schoolNameID != SchoolOf(p).schoolNameID) return false;
            var mine = RaceEvent.GetRaceId(p);
            var theirs = RaceEvent.GetRaceId(npc);
            return mine != null && theirs != null && mine != theirs && RaceEvent.RelationOf(mine, theirs) < 0f
                && Math.Abs(npc.GetGradeLvl() - p.GetGradeLvl()) <= Math.Max(0, Conf.ChallengeGrades);
        }

        /// <summary>The members of the player's sect who may duel the player, the most hostile races first.</summary>
        public static List<WorldUnitBase> Rivals(IEnumerable<WorldUnitBase> members)
        {
            var mine = RaceEvent.GetRaceId(g.world?.playerUnit);
            return members.Where(MayDuel).OrderBy(m => RaceEvent.RelationOf(mine, RaceEvent.GetRaceId(m))).ThenBy(_ => Rnd.Next()).ToList();
        }

        /// <summary>A duel friction of the player's sect: maybe a challenge to the player (true: it was).</summary>
        private bool TryChallenge(string schoolId, List<WorldUnitBase> members)
        {
            if (NoDrama || Phase != DuelPhase.None || SchoolOf(g.world?.playerUnit)?.schoolNameID != schoolId || Rnd.NextDouble() >= Conf.ChallengeChance) return false;
            var rival = Rivals(members).FirstOrDefault();
            if (rival == null) return false;
            Challenged(rival);
            return true;
        }

        /// <summary>An NPC challenges the player: accept (a real duel) or refuse (reputation lost, the NPC dislikes the player).</summary>
        public void Challenged(WorldUnitBase npc)
        {
            ModDelayEvent.Instance.WhenMapIdle(this, () =>
            {
                if (!MayDuel(npc) || Phase != DuelPhase.None) return;
                var options = new List<string> { GameTool.LS("mr_duel_accept"), LocalTextHelper.LSF("mr_duel_refuse", Conf.RefuseReputation) };
                DramaHelper.OpenDrama1(LocalTextHelper.LSF("mr_duel_challenged", npc.GetName(), RaceEvent.RaceName(RaceEvent.GetRaceId(npc))), options, x =>
                {
                    if (x.id % 10 == 0) StartDuel(npc);
                    else Refuse(npc);
                }, npc, g.world.playerUnit, 1);
            });
        }

        /// <summary>The player refuses a challenge.</summary>
        public static void Refuse(WorldUnitBase npc)
        {
            var p = g.world.playerUnit;
            p.AddProperty<int>(UnitPropertyEnum.Reputation, -Conf.RefuseReputation);
            Intim(npc, p, -Conf.QuarrelIntim);
            UITipItem.AddTip(LocalTextHelper.LSF("mr_duel_refused", npc.GetName()));
        }

        /// <summary>The duel starts: a real battle with the NPC.</summary>
        public static void StartDuel(WorldUnitBase npc)
        {
            if (!MayDuel(npc) || Phase != DuelPhase.None) return;
            Begin(npc, SchoolOf(npc).schoolNameID);
        }

        /// <summary>A real duel with an NPC, without the checks of MayDuel (the autotests; schoolId: the sect whose tension
        /// it changes, null: none).</summary>
        public static void Begin(WorldUnitBase npc, string schoolId)
        {
            DuelNpcId = npc.GetUnitId();
            DuelSchoolId = schoolId;
            Phase = DuelPhase.Fighting;
            _asking = false;
            DebugHelper.WriteLine($"MyriadRaces-Duel: the player against {npc.GetName()} ({RaceEvent.GetRaceId(npc)})");
            BattleHelper.StartRealDuel(npc);
        }

        private static WorldUnitBase DuelNpc => DuelNpcId == null ? null : g.world?.unit?.GetUnit(DuelNpcId);

        private static void SetNotDie(UnitCtrlBase c, bool on)
        {
            if (c == null || c.isDie) return;
            if (on && !c.IsState(UnitStateType.NotDie)) c.AddState(UnitStateType.NotDie, float.MaxValue);
            else if (!on && c.IsState(UnitStateType.NotDie))
            {
                c.DelState(UnitStateType.NotDie);
                // NotDie keeps a unit at 0 hp: 1 hp left, the next hit decides
                if (c.data.hp < 1) c.data.hp = 1;
            }
        }

        /// <summary>Five times a second in the battle of the duel: both kept alive while fighting, one down decides.</summary>
        [ErrorIgnore]
        [EventCondition(IsInGame = HandleEnum.Ignore, IsInBattle = HandleEnum.True)]
        public override void OnTimeUpdate200ms()
        {
            base.OnTimeUpdate200ms();
            if (Phase != DuelPhase.Fighting || !BattleHelper.BattleStarted) return;
            // the window of the player closed without a choice: asked again
            if (_asking && DramaHelper.GetOpenDrama() == null && (DateTime.Now - _askedAt).TotalSeconds > 2) _asking = false;
            if (_asking) return;
            var me = ModBattleEvent.PlayerUnit;
            var foe = DuelNpc.GetBattleUnit();
            if (me == null || foe == null || me.isDie || foe.isDie) return;
            SetNotDie(me, true);
            SetNotDie(foe, true);
            if (Conf.IsDown(foe.data.hp, foe.data.maxHP.value)) NpcDown(foe);
            else if (Conf.IsDown(me.data.hp, me.data.maxHP.value)) PlayerDown(me, foe);
        }

        /// <summary>The NPC down: it fights on to the death, or yields (the battle won; the player decides after it).</summary>
        private static void NpcDown(UnitCtrlBase foe)
        {
            var npc = DuelNpc;
            var pd = npc.data.unitData.propertyData;
            var proud = new[] { pd.inTrait, pd.outTrait1, pd.outTrait2 }.Count(ProudTraits.Contains);
            // GetIntim: TryGetValue with an out float on the Il2Cpp dictionary throws
            var intim = npc.data.unitData.relationData.GetIntim(g.world.playerUnit);
            if ((TestRoll ?? Rnd.NextDouble()) < Conf.FightOnChance(proud, intim))
            {
                ToDeath(LocalTextHelper.LSF("mr_duel_npc_fights_on", npc.GetName()));
                return;
            }
            Phase = DuelPhase.NpcYielded;
            UITipItem.AddTip(LocalTextHelper.LSF("mr_duel_npc_yields", npc.GetName()));
            BattleHelper.EndBattle(true);
        }

        /// <summary>The player down: yield (the battle lost, alive) or fight on to the death.</summary>
        private static void PlayerDown(UnitCtrlBase me, UnitCtrlBase foe)
        {
            _asking = true;
            _askedAt = DateTime.Now;
            var npc = DuelNpc;
            var options = new List<string> { LocalTextHelper.LSF("mr_duel_yield", Conf.YieldReputation), GameTool.LS("mr_duel_fight_on") };
            DramaHelper.OpenDrama1(LocalTextHelper.LSF("mr_duel_player_down", npc.GetName()), options, x =>
            {
                _asking = false;
                if (x.id % 10 == 0)
                {
                    Phase = DuelPhase.PlayerYielded;
                    BattleHelper.EndBattle(false);
                }
                else ToDeath(GameTool.LS("mr_duel_to_death"));
            });
        }

        /// <summary>The duel goes on to the death: neither fighter is kept alive any more.</summary>
        private static void ToDeath(string tip)
        {
            Phase = DuelPhase.ToDeath;
            SetNotDie(ModBattleEvent.PlayerUnit, false);
            SetNotDie(DuelNpc.GetBattleUnit(), false);
            UITipItem.AddTip(tip);
            DebugHelper.WriteLine($"MyriadRaces-Duel: to the death");
        }

        /// <summary>The battle of the duel ended: what follows.</summary>
        public override void OnBattleEndHandler(BattleEndHandler e)
        {
            base.OnBattleEndHandler(e);
            if (Phase == DuelPhase.None) return;
            try
            {
                var npc = DuelNpc;
                var foe = npc.GetBattleUnit();
                var dead = npc == null || npc.isDie || (foe != null && foe.isDie);
                var phase = Phase;
                DebugHelper.WriteLine($"MyriadRaces-Duel: ended ({phase}, won {e.isWin}, the NPC dead {dead})");
                // won: the NPC dead or yielded (the achievements of the duels)
                var won = npc != null && (dead || phase == DuelPhase.NpcYielded) && phase != DuelPhase.PlayerYielded;
                if (won) RaceAchievementEvent.DuelWon(npc, phase == DuelPhase.ToDeath, DuelIsAmbush);
                // a kinslayer hunted by the player (an elder of its race, RaceFortuneEvent.Hunt)
                RaceFortuneEvent.DuelEnded(npc, won);
                if (npc != null && dead) Killed(npc, DuelSchoolId);
                else if (npc != null && phase == DuelPhase.NpcYielded) Instance?.AskSpare(npc, DuelSchoolId);
                else if (npc != null && (phase == DuelPhase.PlayerYielded || !e.isWin)) Yielded(npc);
            }
            catch (Exception ex) { DebugHelper.WriteLine(ex); }
            finally { ResetDuel(); }
        }

        /// <summary>No duel any more (a battle ended, a save loaded).</summary>
        public static void ResetDuel()
        {
            Phase = DuelPhase.None;
            DuelNpcId = null;
            DuelSchoolId = null;
            DuelIsAmbush = false;
            _asking = false;
        }

        /// <summary>The NPC yielded: the player spares it or kills it.</summary>
        private void AskSpare(WorldUnitBase npc, string schoolId)
        {
            ModDelayEvent.Instance.WhenMapIdle(this, () =>
            {
                if (npc.isDie) return;
                var options = new List<string> { GameTool.LS("mr_duel_spare"), GameTool.LS("mr_duel_kill") };
                DramaHelper.OpenDrama1(LocalTextHelper.LSF("mr_duel_yielded", npc.GetName()), options, x =>
                {
                    if (x.id % 10 == 0) Spare(npc, schoolId);
                    else
                    {
                        npc.Die();
                        Killed(npc, schoolId);
                    }
                }, npc, g.world.playerUnit, 1);
            });
        }

        /// <summary>The player spares the NPC: it likes the player more, the sect calms down.</summary>
        public static void Spare(WorldUnitBase npc, string schoolId)
        {
            Intim(npc, g.world.playerUnit, Conf.SpareIntim);
            if (Instance != null && schoolId != null)
                Instance.Tension[schoolId] = RaceSociety.NextTension(Instance.Tension.TryGetValue(schoolId, out var t) ? t : 0f, -Conf.SpareTension);
            UITipItem.AddTip(LocalTextHelper.LSF("mr_duel_spared", npc.GetName()));
            RaceAchievementEvent.Spared();
        }

        /// <summary>The player yielded (or fled): reputation lost, the friends of the NPC think less of the player.</summary>
        public static void Yielded(WorldUnitBase npc)
        {
            var p = g.world.playerUnit;
            p.AddProperty<int>(UnitPropertyEnum.Reputation, -Conf.YieldReputation);
            Friends(npc, p, -Conf.QuarrelIntim);
            UITipItem.AddTip(LocalTextHelper.LSF("mr_duel_lost", npc.GetName()));
        }

        /// <summary>The player killed the NPC: its friends hate the player, the members of its race in the sect dislike them,
        /// the sect is shaken.</summary>
        public static void Killed(WorldUnitBase npc, string schoolId)
        {
            var p = g.world.playerUnit;
            var race = RaceEvent.GetRaceId(npc);
            // one of the player's own race: kinslaying (once, the battle may have counted it)
            RaceFortuneEvent.Kinslaying(p.GetUnitId(), npc.GetUnitId(), true, "mr_coh_c_duel");
            Friends(npc, p, -Conf.DuelFriendsIntim * 2);
            if (schoolId != null && Sects().TryGetValue(schoolId, out var members))
                foreach (var m in members.Where(m => !m.IsPlayer() && m != npc && RaceEvent.GetRaceId(m) == race))
                    Intim(m, p, -Conf.KillRaceIntim);
            if (Instance != null && schoolId != null && Instance.Tension.ContainsKey(schoolId)) Instance.Tension[schoolId] *= Conf.AfterDeath;
            if (schoolId != null) Note(schoolId, "mr_soc_death", p.GetName(), npc.GetName());
        }

        /// <summary>The player challenges a rival of their sect (the sect window): the rivals, one page.</summary>
        public static void ChooseRival()
        {
            var p = g.world?.playerUnit;
            var mine = SchoolOf(p);
            if (mine == null || !Sects().TryGetValue(mine.schoolNameID, out var members)) return;
            var rivals = Rivals(members).Take(8).ToList();
            if (rivals.Count == 0) { UITipItem.AddTip(GameTool.LS("mr_duel_no_rival")); return; }
            var options = rivals.Select(m => $"{m.GetName()} ({RaceEvent.RaceName(RaceEvent.GetRaceId(m))})").ToList();
            options.Add(GameTool.LS("mr_race_back"));
            DramaHelper.OpenDrama1(GameTool.LS("mr_duel_choose"), options, x =>
            {
                var i = x.id % 10;
                if (i < rivals.Count) StartDuel(rivals[i]);
            });
        }
    }
}
