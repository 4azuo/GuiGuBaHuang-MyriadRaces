using MOD_tzPClH.Helper;
using ModLib.Helper;
using System;
using System.Collections.Generic;

namespace MOD_tzPClH.Mod
{
    /// <summary>
    /// The races in the towns (docs/MyriadRaces/00-Ideas.md 5.2): the relation between the race of a buyer and the race of
    /// the master of the town (the town masters of Taoist, TaoistApi 3) changes the prices of the town's shops (a price
    /// provider of Taoist, which owns the price pipeline) and the intimacy rate of the player while in the town. Without
    /// Taoist (or an older one): the towns are as in the game.
    /// </summary>
    public partial class RaceSocietyEvent
    {
        /// <summary>Source of the price provider in Taoist.</summary>
        public const string TAOIST_PRICE_SOURCE = "MyriadRaces.town";

        /// <summary>The race of the master of each town, read once a month (town id -> race id; null: no master / no race).</summary>
        private static readonly Dictionary<string, string> _masterRace = new Dictionary<string, string>();
        private static int _masterMonth = -1;

        /// <summary>Gives Taoist the price provider of the races (again at each load: replaced).</summary>
        public static void RegisterTowns()
        {
            _masterRace.Clear();
            _masterMonth = -1;
            if (TaoistBridge.RegisterPriceProvider(TAOIST_PRICE_SOURCE, PriceOf))
                DebugHelper.WriteLine("MyriadRaces-Towns: town prices by the race of the town master given to Taoist (TaoistApi " + TaoistBridge.ApiVersion + ")");
        }

        /// <summary>The race of the master of a town (null: none known). Kept for the month: the provider is called often.</summary>
        public static string MasterRaceOf(string townId)
        {
            if (townId == null) return null;
            var month = GameHelper.GetGameTotalMonth();
            if (month != _masterMonth) { _masterRace.Clear(); _masterMonth = month; }
            if (_masterRace.TryGetValue(townId, out var race)) return race;
            var masters = TaoistBridge.TownMastersOf(townId);
            var master = masters.Length > 0 ? g.world?.unit?.GetUnit(masters[0]) : null;
            race = master == null || master.isDie ? null : RaceEvent.GetRaceId(master);
            _masterRace[townId] = race;
            return race;
        }

        /// <summary>The relation of a unit's race to the race of the master of a town (null: no master, no race).</summary>
        public static float? TownRelation(string townId, string unitRace)
        {
            var master = MasterRaceOf(townId);
            return master == null || unitRace == null ? (float?)null : RaceEvent.RelationOf(unitRace, master);
        }

        /// <summary>The price provider of Taoist: (town id, buyer id) -> the multiplier of the buyer's prices (1: unchanged).</summary>
        public static double PriceOf(string townId, string buyerId)
        {
            try
            {
                if (Instance == null || RaceEvent.Instance == null || buyerId == null) return 1d;
                var race = RaceEvent.Instance.Races.TryGetValue(buyerId, out var r) ? r : null;
                var rel = TownRelation(townId, race);
                // a war of the two races: dearer; an alliance: cheaper (RaceConflictEvent)
                return rel == null ? 1d : Conf.TownPrice(rel.Value) * RaceConflictEvent.Conf.PriceOf(RaceConflictEvent.KindOf(race, MasterRaceOf(townId)));
            }
            catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Towns.PriceOf: {ex.Message}"); return 1d; }
        }

        /// <summary>The % of the intimacy rate of the player in the town they are in (0: not in a town, no master...).</summary>
        public static double TownIntimPct(WorldUnitBase player)
        {
            if (Instance == null || player == null) return 0d;
            var town = player.GetMapBuild<MapBuildTown>();
            if (town == null) return 0d;
            var rel = TownRelation(town.buildData.id, RaceEvent.GetRaceId(player));
            return rel == null ? 0d : Conf.TownIntim(rel.Value);
        }
    }
}
