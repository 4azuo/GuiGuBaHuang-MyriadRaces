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
    }
}
