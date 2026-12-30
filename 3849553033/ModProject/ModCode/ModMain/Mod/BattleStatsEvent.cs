using EBattleTypeData;
using MOD_tzPClH.Const;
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
    /// The battles of the player counted for the page of the character on the website: battles, hits, the vitals lost, the
    /// monsters killed (BattleStats). Only counts: nothing of the game changes. The damage by type is ModLib's
    /// (ModBattleEvent.GameDmg, counted since the save has ModLib).
    /// </summary>
    [Cache(ModConst.BATTLE_STATS_EVENT, CacheType = CacheAttribute.CType.Local, WorkOn = CacheAttribute.WType.Local)]
    public class BattleStatsEvent : ModEvent
    {
        public static BattleStatsEvent Instance { get; set; }

        public BattleStats Stats { get; set; } = new BattleStats();

        //the vitals of the player at the last look (null: none yet in this battle)
        private static BattleStats.Vitals? _last;
        private static bool _inBattle;

        public override void OnLoadNewGame() { base.OnLoadNewGame(); Begin(); }
        public override void OnLoadGame() { base.OnLoadGame(); Begin(); }

        private void Begin()
        {
            _inBattle = false;
            _last = null;
            if (Stats.SinceYear > 0) return;
            Stats.SinceYear = GameHelper.GetGameYear();
            Stats.SinceMonth = GameHelper.GetGameMonth();
        }

        public override void OnBattleStart(ETypeData e)
        {
            base.OnBattleStart(e);
            _last = null;
            _inBattle = true;
        }

        public override void OnBattleEndHandler(BattleEndHandler e)
        {
            base.OnBattleEndHandler(e);
            if (!_inBattle) return;
            Look();
            _inBattle = false;
            _last = null;
            Stats.Add(BattleStats.BATTLES);
            Stats.Add(e.isWin ? BattleStats.WINS : BattleStats.LOSSES);
        }

        [ErrorIgnore]
        public override void OnTimeUpdate100ms()
        {
            base.OnTimeUpdate100ms();
            if (_inBattle) Look();
        }

        /// <summary>The vitals of the player read, what changed since the last look counted.</summary>
        private void Look()
        {
            var d = ModBattleEvent.PlayerUnit?.data;
            if (d == null) return;
            var now = new BattleStats.Vitals { Hp = Math.Max(0, d.hp), Mp = d.mp, Sp = d.sp, Dp = d.dp };
            if (_last != null) Stats.Between(_last.Value, now);
            _last = now;
        }

        public override void OnBattleUnitHit(UnitHit e)
        {
            base.OnBattleUnitHit(e);
            var hit = e?.hitData;
            if (hit == null) return;
            var dealt = hit.attackUnit != null && hit.attackUnit.IsPlayer();
            if (!dealt && !(e.hitUnit != null && e.hitUnit.IsPlayer())) return;
            Stats.Hit(dealt, hit.hitValue, hit.isCrit);
            if (_inBattle) Look();
        }

        public override void OnBattleUnitUseSkill(UnitUseSkill e)
        {
            base.OnBattleUnitUseSkill(e);
            if (e?.unit != null && e.unit.IsPlayer()) Stats.Add(BattleStats.SKILLS);
        }

        public override void OnBattleUnitUseStep(UnitUseStep e)
        {
            base.OnBattleUnitUseStep(e);
            if (e?.unit != null && e.unit.IsPlayer()) Stats.Add(BattleStats.STEPS);
        }

        public override void OnBattleUnitUseProp(UnitUseProp e)
        {
            base.OnBattleUnitUseProp(e);
            if (e?.unit != null && e.unit.IsPlayer()) Stats.Add(BattleStats.ITEMS);
        }

        /// <summary>A kill in a battle that counts: by the player (or what the player summoned); a boss by anyone, the player in the battle.</summary>
        public override void OnBattleUnitDie(UnitDie e)
        {
            base.OnBattleUnitDie(e);
            var dead = e?.unit;
            if (dead == null || dead.IsPlayer() || dead.IsSummoned() || !DungeonHelper.KillCounts(dead)) return;
            var killer = e.hitData?.attackUnit?.GetWorldUnit();
            var byPlayer = killer != null && killer.IsPlayer();
            if (dead.IsWorldUnit())
            {
                if (byPlayer) Stats.Add(BattleStats.KILLS_PEOPLE);
                return;
            }
            var monst = dead.IsMonster() ? dead.data?.TryCast<UnitDataMonst>() : null;
            if (monst == null || !(byPlayer || dead.IsBoss())) return;
            Stats.Kill(monst.unitBaseItem?.id ?? 0, NameOf(monst), monst.monstType.ToString());
        }

        //the names of the monsters by model, from the lines of the game's table that have one (made when first asked)
        private static Dictionary<string, string> _nameOfModel;

        /// <summary>The name of a monster; without one of its own, that of a monster with the same model (none: half of the game's monsters have no name).</summary>
        private static string NameOf(UnitDataMonst monst)
        {
            var name = WebsiteEvent.BossName(monst.name, monst.unitAttrItem?.name);
            var model = monst.unitBaseItem?.model;
            if (!string.IsNullOrWhiteSpace(name) || string.IsNullOrEmpty(model)) return name;
            if (_nameOfModel == null)
            {
                var names = new Dictionary<string, string>();
                foreach (var attr in g.conf.battleUnitAttr._allConfList.ToArray())
                {
                    var key = g.conf.battleUnitBase.GetItem(attr.baseID)?.model;
                    if (string.IsNullOrEmpty(key) || names.ContainsKey(key)) continue;
                    var known = WebsiteEvent.BossName(null, attr.name);
                    if (known.Length > 0) names[key] = known;
                }
                _nameOfModel = names;
            }
            return _nameOfModel.TryGetValue(model, out var other) ? other : name;
        }

        /// <summary>What the website gets (null: nothing counted).</summary>
        public static CharacterState.BattleInfo Info()
        {
            var s = Instance?.Stats;
            if (s == null) return null;
            return new CharacterState.BattleInfo
            {
                SinceYear = s.SinceYear,
                SinceMonth = s.SinceMonth,
                Totals = s.Totals.ToDictionary(x => x.Key, x => x.Value),
                Dealt = Damage(ModBattleEvent.DmgEnum.DmgDealt),
                Taken = Damage(ModBattleEvent.DmgEnum.DmgRecv),
            };
        }

        //the damage of the save by type ("damage": all of it), in lower case, the ones above 0
        private static Dictionary<string, long> Damage(ModBattleEvent.DmgEnum way)
        {
            var rs = new Dictionary<string, long>();
            if (ModBattleEvent.Instance == null) return rs;
            foreach (var type in (ModBattleEvent.DmgTypeEnum[])Enum.GetValues(typeof(ModBattleEvent.DmgTypeEnum)))
            {
                var v = ModBattleEvent.sGetDmg(ModBattleEvent.DmgSaveEnum.Global, ModBattleEvent.GetDmgKey(way, type));
                if (v > 0) rs[type.ToString().ToLowerInvariant()] = v;
            }
            return rs;
        }
    }
}
