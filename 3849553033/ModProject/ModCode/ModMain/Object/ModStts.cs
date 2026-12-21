namespace MOD_tzPClH.Object
{
    /// <summary>
    /// Myriad Races settings deserialized from ModConf/mod_configs.json.
    /// </summary>
    public class ModStts
    {
        /// <summary>
        /// General switches of the mod.
        /// </summary>
        public class _BaseConfigs
        {
            /// <summary>Writes more lines to the ModLib log (debug).</summary>
            public bool VerboseLog { get; set; }
        }

        /// <summary>General switches of the mod.</summary>
        public _BaseConfigs BaseConfigs { get; set; } = new _BaseConfigs();
        /// <summary>
        /// Options of the races a player may change (ModConf/mr_options.json: Taoist S&amp;M Configs, ModLib ModOptionsHelper):
        /// applied over races_configs.json at every world load (RaceEvent.LoadConf).
        /// </summary>
        public class _Races
        {
            /// <summary>The player chooses its race in a window (false: a random race, as an NPC).</summary>
            public bool AskPlayer { get; set; } = true;
            /// <summary>Share (weight) of each race among the new NPCs (races_configs.json NpcChance).</summary>
            public float ChanceHuman { get; set; } = 45f;
            public float ChanceDemon { get; set; } = 15f;
            public float ChanceDevil { get; set; } = 12f;
            public float ChanceSpirit { get; set; } = 12f;
            public float ChanceDragon { get; set; } = 5f;
            public float ChanceGhost { get; set; } = 11f;
            /// <summary>x the special stats of Taoist given by the races (TaoistStats).</summary>
            public float StatScale { get; set; } = 1f;
            /// <summary>x the resistances to the statuses of Dao of Creation (StatusResist).</summary>
            public float ResistScale { get; set; } = 1f;
            /// <summary>x the lifespan the races give or take for the realms (LifePerRealm).</summary>
            public float LifeScale { get; set; } = 1f;
            /// <summary>x the rates of intimacy / hatred of the races (IntimRate / HateRate).</summary>
            public float SocialScale { get; set; } = 1f;
            /// <summary>Weight of the starting relations against the intimacies of the units (Relations.PriorWeight): higher, the
            /// relations of the races move slower.</summary>
            public float RelationWeight { get; set; } = 50f;

            /// <summary>The chance of a race by its id (null: not an option).</summary>
            public float? ChanceOf(string raceId)
            {
                switch (raceId)
                {
                    case "human": return ChanceHuman;
                    case "demon": return ChanceDemon;
                    case "devil": return ChanceDevil;
                    case "spirit": return ChanceSpirit;
                    case "dragon": return ChanceDragon;
                    case "ghost": return ChanceGhost;
                    default: return null;
                }
            }
        }

        /// <summary>Options of the races.</summary>
        public _Races Races { get; set; } = new _Races();

        /// <summary>Options of the website (ModConf/mr_options.json).</summary>
        public class _Website
        {
            /// <summary>The character sent to the website once a game year, silently (a failure told); turning it on links the
            /// account in the browser when not linked yet. Off by default.</summary>
            public bool YearlySync { get; set; }
            /// <summary>The policies of the world (docs/MyriadRaces/06-Policies.md): 0 online (voted by the players on the
            /// website, the same for every world), 1 offline (voted by the NPCs of each world every 10 game years), 2 off (the
            /// configs of the mod as they are). PolicyHelper.MODE_*.</summary>
            public int PolicyMode { get; set; }
        }

        /// <summary>Options of the website.</summary>
        public _Website Website { get; set; } = new _Website();
    }
}
