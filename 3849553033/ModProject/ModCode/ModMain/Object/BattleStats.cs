using System.Collections.Generic;
using System.Linq;

namespace MOD_tzPClH.Object
{
    /// <summary>
    /// The battles of the player counted in the save (BattleStatsEvent) and sent with the state of the character
    /// (CharacterState.Battle, Monsters; docs/MyriadRaces/04-Website-Sync.md). No game types: the unit tests read it.
    /// </summary>
    public class BattleStats
    {
        /// <summary>The keys of Totals, the ones the website knows (FPage packages/tol/src/character.ts BATTLE_TOTALS).</summary>
        public const string BATTLES = "battles", WINS = "wins", LOSSES = "losses",
            HITS = "hits", CRITS = "crits", MAX_HIT = "max_hit",
            HITS_TAKEN = "hits_taken", CRITS_TAKEN = "crits_taken", MAX_TAKEN = "max_taken",
            HP_LOST = "hp_lost", MP_LOST = "mp_lost", SP_LOST = "sp_lost", DP_LOST = "dp_lost", HP_GAINED = "hp_gained",
            SKILLS = "skills", STEPS = "steps", ITEMS = "items",
            KILLS_COMMON = "kills_common", KILLS_ELITE = "kills_elite", KILLS_BOSS = "kills_boss", KILLS_PEOPLE = "kills_people";

        /// <summary>The kinds of a monster for the website.</summary>
        public const string COMMON = "common", ELITE = "elite", BOSS = "boss";

        /// <summary>A kind of monster killed: its name and kind the last time, how many.</summary>
        public class Monster { public string Name { get; set; } public string Kind { get; set; } public int Count { get; set; } }

        /// <summary>The game time the counting started (0: not yet).</summary>
        public int SinceYear { get; set; }
        public int SinceMonth { get; set; }
        public Dictionary<string, long> Totals { get; set; } = new Dictionary<string, long>();
        /// <summary>The monsters killed: BattleUnitBase id -> how many.</summary>
        public Dictionary<int, Monster> Monsters { get; set; } = new Dictionary<int, Monster>();

        public long Get(string key) => Totals.TryGetValue(key, out var v) ? v : 0;

        public void Add(string key, long n = 1)
        {
            if (n > 0) Totals[key] = Get(key) + n;
        }

        /// <summary>The largest seen.</summary>
        public void Max(string key, long n)
        {
            if (n > Get(key)) Totals[key] = n;
        }

        /// <summary>A hit of the player (dealt) or on the player: counted when it does damage.</summary>
        public void Hit(bool dealt, long damage, bool crit)
        {
            if (damage < 0) damage = -damage;
            if (damage == 0) return;
            Add(dealt ? HITS : HITS_TAKEN);
            if (crit) Add(dealt ? CRITS : CRITS_TAKEN);
            Max(dealt ? MAX_HIT : MAX_TAKEN, damage);
        }

        /// <summary>A monster killed (<paramref name="monstType"/>: the game's MonstType name).</summary>
        public void Kill(int baseId, string name, string monstType)
        {
            var kind = KindOf(monstType);
            Add(kind == BOSS ? KILLS_BOSS : kind == ELITE ? KILLS_ELITE : KILLS_COMMON);
            if (baseId == 0) return;
            if (!Monsters.TryGetValue(baseId, out var m)) Monsters[baseId] = m = new Monster();
            m.Count++;
            m.Kind = kind;
            if (!string.IsNullOrWhiteSpace(name)) m.Name = CharacterState.Cut(name.Trim(), CharacterState.MAX_NAME);
        }

        public static string KindOf(string monstType)
        {
            switch (monstType)
            {
                case "BOSS": return BOSS;
                case "Elite": return ELITE;
                default: return COMMON;
            }
        }

        /// <summary>The vitals of the player at a moment of a battle.</summary>
        public struct Vitals { public int Hp, Mp, Sp, Dp; }

        /// <summary>What went down between two moments is lost (spent or taken), HP that went up is gained.</summary>
        public void Between(Vitals a, Vitals b)
        {
            Add(HP_LOST, (long)a.Hp - b.Hp);
            Add(HP_GAINED, (long)b.Hp - a.Hp);
            Add(MP_LOST, (long)a.Mp - b.Mp);
            Add(SP_LOST, (long)a.Sp - b.Sp);
            Add(DP_LOST, (long)a.Dp - b.Dp);
        }

        /// <summary>The monsters for the website: the bosses, the elites, then the most killed, at most MAX_MONSTERS.</summary>
        public List<CharacterState.MonsterItem> MonsterList() => Monsters
            .OrderBy(x => x.Value.Kind == BOSS ? 0 : x.Value.Kind == ELITE ? 1 : 2).ThenByDescending(x => x.Value.Count).ThenBy(x => x.Key)
            .Take(CharacterState.MAX_MONSTERS)
            .Select(x => new CharacterState.MonsterItem { Id = x.Key.ToString(), Name = x.Value.Name, Kind = x.Value.Kind, Count = x.Value.Count }).ToList();
    }
}
