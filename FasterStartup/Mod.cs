using System;
using System.Linq;

using Colossal.IO.AssetDatabase;
using Colossal.Logging;

using Game;
using Game.Modding;
using Game.SceneFlow;

using HarmonyLib;

namespace FasterStartup
{
    /// <summary>
    /// Shortens the start of the game with many mods. The game goes through every file of every mod again and again:
    /// once per mod while it registers the files, and once per referenced library while it works out what the code
    /// mods depend on. This mod gives the same answers from an index (LookupPatches).
    ///
    /// It has to be a local mod (the Mods folder): those are loaded before the game starts on the mods of the playset.
    /// </summary>
    public class Mod : IMod
    {
        public const string Version = "0.2.4";

        public static readonly ILog Log = LogManager.GetLogger(nameof(FasterStartup)).SetShowsErrorsInUI(false);

        public static FasterStartupSetting Setting { get; private set; }

        private Harmony m_Harmony;

        public void OnLoad(UpdateSystem updateSystem)
        {
            try
            {
                Setting = new FasterStartupSetting(this);
                Setting.RegisterInOptionsUI();
                GameManager.instance.localizationManager.AddSource("en-US", new LocaleEN(Setting));
                GameManager.instance.localizationManager.AddSource("ja-JP", new LocaleJA(Setting));
                AssetDatabase.global.LoadSettings(nameof(FasterStartup), Setting, new FasterStartupSetting(this));
                Log.Info($"OnLoad v{Version}, speed-up {(Setting.Enabled ? "on" : "off")}, detailed timing {(Setting.DetailedTiming ? "on" : "off")}");

                m_Harmony = new Harmony("nekonekoinu.FasterStartup");
                if (Setting.Enabled)
                {
                    LookupPatches.Apply(m_Harmony);
                }
                if (Setting.ShortenWaits)
                {
                    WaitPatches.Apply(m_Harmony);
                }
                TimingPatches.Apply(m_Harmony, Setting.DetailedTiming);
                if (AssetDatabase.global.databases.Contains(AssetDatabase<ParadoxMods>.instance))
                {
                    StartupTimer.TooLate();
                }
            }
            catch (Exception exception)
            {
                Log.Error(exception, "Failed to start; the game loads as usual");
            }
        }

        public void OnDispose()
        {
            m_Harmony?.UnpatchAll(m_Harmony.Id);
            Setting?.UnregisterInOptionsUI();
            Setting = null;
        }
    }
}
