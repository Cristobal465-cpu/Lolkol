using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Analytics;
using UnityEngine.CrashReportHandler;

namespace Nocturne;

// [BepInProcess("Among Us.exe")] // Desactivado para Android
[BepInPlugin(PluginId, PluginName, PluginVersion)]
public sealed class NocturnePlugin : BasePlugin
{
    public const string PluginId = "nocturne.mod";
    public const string PluginName = "Nocturne";
    public const string PluginVersion = "1.4.2";

    internal static ManualLogSource Logger { get; private set; }

    private readonly Harmony _harmony = new Harmony(PluginId);
    private static Harmony _harmonyRef;
    private static readonly List<Behaviour> _components = new List<Behaviour>();

    internal static void Disable()
    {
        Patches.ModRegistrationSpoof.Restore();
        SpriteChat.Restore();
        ErrLog.Stop();
        {
            _harmonyRef?.UnpatchSelf();
        }

        foreach (Behaviour b in _components)
        {
            {
                if (b != null)
                    b.enabled = false;
            }
        }
    }

    private static readonly string ChkPath = Path.Combine(Paths.BepInExRootPath, "nocturne_chk.txt");

    private static void Chk(string step)
    {
        File.AppendAllText(ChkPath, step + "\n");
    }

private void AddTracked<T>() where T : MonoBehaviour
{
    Chk($"BEFORE AddTracked<{typeof(T).Name}>");
    T comp = AddComponent<T>();
    if (comp != null)
        _components.Add(comp);
    Chk($"AFTER  AddTracked<{typeof(T).Name}>");
}

    public override void Load()
    {
        NocturneDependencies.Setup();
        Logger = Log;
        NocturneDependencies.FlushLog();
        NocturneConfig.Bind(Config);
        Patches.ModRegistrationSpoof.Init();
        ErrLog.Start();

        InstallHarmonyXNoiseFilter();
        
        File.WriteAllText(ChkPath, "START\n");
Chk("BEFORE PatchAll");
foreach (var type in AccessTools.GetTypesFromAssembly(typeof(NocturnePlugin).Assembly))
{
    if (type == null) continue;
    Chk($"BEFORE {type.FullName}");
    _harmony.CreateClassProcessor(type).Patch();
    Chk($"AFTER  {type.FullName}");
}
_harmonyRef = _harmony;
Chk("AFTER  PatchAll");

        AddTracked<NocturneMenu>();
        AddTracked<DragPlayer>();
        AddTracked<Blackout>();
        AddTracked<NocturneHud>();
        AddTracked<NocturneSnow>();
        AddTracked<NocturneMenuButton>();
        AddTracked<NocturneAutoLobbyReturn>();
        AddTracked<Roster>();
        AddTracked<NocturneHistoryTracker>();
        AddTracked<NocturneTracers>();
        AddTracked<NocturneOverheadChat>();
        AddTracked<NocturneRadar>();
        AddTracked<NocturneMouseTools>();
        AddTracked<NocturneAutoVent>();
        AddTracked<NocturneColoredName>();
        AddTracked<NocturneColorSnipe>();
        AddTracked<NocturneOutfitApplier>();
        AddTracked<NocturneLobbyClones>();
        AddTracked<Patches.NocturneLobbyAnimDriver>();
        AddTracked<Patches.NocturneMainArtDriver>();
        AddTracked<Patches.NocturneStampDriver>();
        AddTracked<Patches.NocturneSpoofDriver>();
        AddTracked<Patches.NocturneAutoHost>();
        AddTracked<NocturneLobbySettings>();
        AddTracked<NocturneDummies>();
        AddTracked<Patches.NocturneAccessGuard>();
        AddTracked<AfkGuard>();
        AddTracked<Patches.NocturneModStampDriver>();
        AddTracked<NocturneLobbyPranks>();
        AddTracked<IntroRole>();
        AddTracked<EndRole>();
        AddTracked<NocturneGlichRooms>();
        // AddTracked<NocturneMusicPlayer>(); // Desactivado para Android
        AddTracked<NocturneDiscordPresence>();
        AddTracked<NocturneSabotage>();
        AddTracked<CameraJammer>();
        AddTracked<NocturneGodMode>();
        AddTracked<NocturneRoleBuffs>();
        AddTracked<NocturneSpeed>();
        AddTracked<NocturneChatSender>();
        AddTracked<NocturneRadial>();
        AddTracked<NocturneEventNotify>();
        AddTracked<NocturneEventLog>();
        AddTracked<NocturneReplay>();
        AddTracked<NocturneChatWindow>();
        AddTracked<NocturneFakeTasks>();
        AddTracked<NocturneAutoTasks>();
        AddTracked<NocturneTwins>();
        AddTracked<NocturneUpdateCheck>();
        AddTracked<NocturneGuiHost>();
        AddTracked<CompatAlert>();

        Chk("BEFORE NocturneGate.Init");
NocturneGate.Init();
Chk("AFTER  NocturneGate.Init");

        Logger.LogInfo($"{PluginName} {PluginVersion} loaded.");
    }

    private static void InstallHarmonyXNoiseFilter()
    {
        {
            var listeners = BepInEx.Logging.Logger.Listeners;
            var toWrap = new List<ILogListener>(listeners);
            var collection = listeners;
            foreach (var listener in toWrap)
            {
                collection.Remove(listener);
                collection.Add(new HarmonyXNoiseFilter(listener));
            }
        }
    }

    private sealed class HarmonyXNoiseFilter : ILogListener
    {
        private readonly ILogListener _inner;

        internal HarmonyXNoiseFilter(ILogListener inner) => _inner = inner;

        public LogLevel LogLevelFilter => _inner.LogLevelFilter;

        public void LogEvent(object sender, LogEventArgs eventArgs)
        {
            if (eventArgs.Level == LogLevel.Warning && eventArgs.Source?.SourceName == "HarmonyX")
            {
                return;
            }

            _inner.LogEvent(sender, eventArgs);
        }

        public void Dispose() => _inner.Dispose();
    }

    private static void ApplyTelemetryPreference()
    {
        if (!NocturneConfig.BlockTelemetry.Value || Application.platform == RuntimePlatform.Android)
        {
            return;
        }

        Analytics.enabled = false;
        Analytics.deviceStatsEnabled = false;
        Analytics.initializeOnStartup = false;
        Analytics.limitUserTracking = true;
        PerformanceReporting.enabled = false;
        CrashReportHandler.enableCaptureExceptions = false;
    }
}
