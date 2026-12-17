namespace MothUI
{
    public static class WorldSettings
    {
        static bool _subscribed;

        public static void Init()
        {
            if (_subscribed) return;
            _subscribed = true;
            ModEvents.WorldShuttingDown.RegisterHandler(OnWorldShuttingDown);
        }

        static void OnWorldShuttingDown(ref ModEvents.SWorldShuttingDownData data)
        {
            Config.ToolbeltSlots = 10;
            Apply(null);
            MothGears.ResetWorld();
        }

        public static void Apply(string source)
        {
            ToolbeltConfig c = ToolbeltConfig.GameConfig;
            switch (Config.ToolbeltSlots)
            {
                case 15: c.SlotsPerBar = 15; c.BarsPerPage = 1; break;
                case 20: c.SlotsPerBar = 10; c.BarsPerPage = 2; break;
                default: c.SlotsPerBar = 10; c.BarsPerPage = 1; break;
            }
            c.PageCount = 1;
            if (source != null)
                Log.Out("[MothUI] World settings (" + source + "): toolbelt " + c.TotalSlots + " slots (" + c.BarsPerPage + " x " + c.SlotsPerBar + ")");
        }
    }
}
