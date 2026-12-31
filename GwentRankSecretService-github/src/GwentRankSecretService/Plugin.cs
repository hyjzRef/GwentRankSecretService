using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using BepInEx.Unity.IL2CPP.Configuration;
using HarmonyLib;
using UnityEngine;

namespace GwentRankSecretService;

[BepInPlugin(PluginInfo.Guid, PluginInfo.Name, PluginInfo.Version)]
[BepInProcess("Gwent.exe")]
public sealed class SecretServicePlugin : BasePlugin
{
    internal static ManualLogSource Logger = null!;
    internal static ConfigEntry<bool> Enabled = null!;
    internal static ConfigEntry<KeyboardShortcut> OpenHotkey = null!;
    internal static ConfigEntry<bool> KnownOpponentPrompt = null!;
    internal static ConfigEntry<float> OpenButtonX = null!;
    internal static ConfigEntry<float> OpenButtonY = null!;

    public override void Load()
    {
        Logger = Log;
        Enabled = Config.Bind("General", "Enabled", true,
            "Enable the Rank Secret Service plugin (UI, automatic records and updates).");
        OpenHotkey = Config.Bind("Hotkeys", "Open", new KeyboardShortcut(KeyCode.F8),
            "Open or close Rank Secret Service.");
        KnownOpponentPrompt = Config.Bind("General", "KnownOpponentPrompt", true,
            "Flash the floating button when an opponent has a saved deck with the same leader.");
        OpenButtonX = Config.Bind("Interface", "OpenButtonX", 1845f,
            "Saved horizontal center of the floating Intelligence button, drag it in game to change.");
        OpenButtonY = Config.Bind("Interface", "OpenButtonY", 117f,
            "Saved vertical center of the floating Intelligence button, drag it in game to change.");

        try
        {
            var harmony = new Harmony(PluginInfo.Guid);
            harmony.PatchAll(typeof(GameLoopPatch));
            harmony.PatchAll(typeof(CrimsonCursorEventGate));
            Logger.LogInfo($"Rank Secret Service {PluginInfo.Version} loaded.");
        }
        catch (Exception ex)
        {
            Logger.LogError($"Could not patch GwentApp.Update: {ex}");
        }
    }
}

internal static class PluginInfo
{
    public const string Guid = "com.dsh.gwent.ranksecretservice";
    public const string Name = "Rank Secret Service";
    public const string Version = "1.0.1";
}
