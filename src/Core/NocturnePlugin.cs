using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.Injection;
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
    private static readonly string SkipPath = Path.Combine(Paths.BepInExRootPath, "nocturne_skip.txt");

    private static readonly HashSet<string> SkipPatches = new HashSet<string>(StringComparer.Ordinal)
    {
        "Nocturne.Patches.ModProtocolVersionPatch",
        "Nocturne.Patches.ModProtocolHostPatch",
    };

    private static void LoadExtraSkips()
    {
        if (!File.Exists(SkipPath)) return;
        foreach (string raw in File.ReadAllLines(SkipPath))
        {
            string line = raw.Trim();
            if (line.Length > 0 && !line.StartsWith("#"))
                SkipPatches.Add(line);
        }
    }

    private static void Chk(string step)
    {
        File.AppendAllText(ChkPath, step + "\n");
    }

    private static bool HasHarmonyPatch(Type type)
    {
        if (type.GetCustomAttributes(typeof(HarmonyPatch), false).Length > 0)
            return true;

        var methods = type.GetMethods(
            BindingFlags.Static | BindingFlags.Instance |
            BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.DeclaredOnly);

        foreach (var m in methods)
        {
            if (m.GetCustomAttributes(typeof(HarmonyPatch), false).Length > 0)
                return true;
        }

        return false;
    }

    private void AddTracked<T>() where T : MonoBehaviour
    {
        string name = typeof(T).Name;
        if (SkipPatches.Contains(name))
        {
            Chk($"SKIP   AddTracked<{name}>");
            return;
        }

        Chk($"BEFORE AddTracked<{name}>");
        try
        {
            T comp = AddComponent<T>();
            if (comp != null)
                _components.Add(comp);
            Chk($"AFTER  AddTracked<{name}>");
        }
        catch (Exception ex)
        {
            Chk($"ERR    AddTracked<{name}>: {ex.GetType().Name} - {ex.Message}");
        }
    }

    public override void Load()
    {
        File.WriteAllText(ChkPath, "START\n");
        Chk("BEFORE Setup");
        NocturneDependencies.Setup();
        Logger = Log;
        NocturneDependencies.FlushLog();
        NocturneConfig.Bind(Config);
        Patches.ModRegistrationSpoof.Init();
        ErrLog.Start();

        // Desactivado temporalmente para no ocultar warnings de HarmonyX
        // InstallHarmonyXNoiseFilter();

        LoadExtraSkips();
        Chk("BEFORE PatchAll");
        foreach (var type in AccessTools.GetTypesFromAssembly(typeof(NocturnePlugin).Assembly))
        {
            if (type == null) continue;
            string key = type.FullName ?? type.Name;

            if (SkipPatches.Contains(key))
            {
                Chk($"SKIP   {key}");
                continue;
            }

            bool isPatch;
            try
            {
                isPatch = HasHarmonyPatch(type);
            }
            catch (Exception ex)
            {
                Chk($"ATTR_ERR {key}: {ex.GetType().Name} - {ex.Message}");
                continue;
            }

            if (!isPatch) continue;

            Chk($"BEFORE {key}");
            try
            {
                _harmony.CreateClassProcessor(type).Patch();
                Chk($"AFTER  {key}");
            }
            catch (Exception ex)
            {
                Chk($"ERR    {key}: {ex.GetType().Name} - {ex.Message}");
            }
        }
        _harmonyRef = _harmony;
        Chk("AFTER  PatchAll");

        bool registered = false;
        try
        {
            Chk("PROBE 1 BEFORE Register");
            ClassInjector.RegisterTypeInIl2Cpp<NocturneProbe>();
            registered = true;
            Chk("PROBE 1 OK");
        }
        catch (Exception ex)
        {
            Chk($"PROBE 1 ERR: {ex.GetType().Name} - {ex.Message}");
        }

        GameObject probeGo = null;
        try
        {
            Chk("PROBE 2 BEFORE GameObject");
            probeGo = new GameObject("NocturneProbeHost");
            probeGo.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(probeGo);
            Chk("PROBE 2 OK");
        }
        catch (Exception ex)
        {
            Chk($"PROBE 2 ERR: {ex.GetType().Name} - {ex.Message}");
        }

        try
        {
            Chk("PROBE 3 BEFORE go.AddComponent");
            if (registered && probeGo != null)
            {
                probeGo.AddComponent(Il2CppType.Of<NocturneProbe>());
                Chk("PROBE 3 OK");
            }
            else
            {
                Chk("PROBE 3 SKIP (sin registro o sin GameObject)");
            }
        }
        catch (Exception ex)
        {
            Chk($"PROBE 3 ERR: {ex.GetType().Name} - {ex.Message}");
        }

        try
        {
            Chk("PROBE 4 BEFORE BasePlugin.AddComponent");
            AddComponent<NocturneProbe>();
            Chk("PROBE 4 OK");
        }
        catch (Exception ex)
        {
            Chk($"PROBE 4 ERR: {ex.GetType().Name} - {ex.Message}");
        }

        // AddTracked<NocturneMusicPlayer>(); // Desactivado para Android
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
        // AddTracked<NocturneDiscordPresence>();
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

public sealed class NocturneProbe : MonoBehaviour
{
    public NocturneProbe(IntPtr ptr) : base(ptr) { }
}
