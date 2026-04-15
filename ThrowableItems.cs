using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using REPOLib.Modules;
using UnityEngine;

namespace ThrowableItems;

[BepInPlugin("McHorse.ThrowableItems", "ThrowableItems", "1.0")]
[BepInDependency("REPOLib", BepInDependency.DependencyFlags.HardDependency)]
public class ThrowableItems : BaseUnityPlugin
{
    internal static ThrowableItems Instance { get; private set; } = null!;
    internal new static ManualLogSource Logger => Instance._logger;
    private ManualLogSource _logger => base.Logger;
    internal Harmony? Harmony { get; set; }

    internal static ConfigEntry<KeyCode> ThrowKey { get; private set; } = null!;
    internal static ConfigEntry<float> ThrowForce { get; private set; } = null!;
    internal static ConfigEntry<bool> HostForce { get; private set; } = null!;

    internal static NetworkedEvent? ThrowEvent { get; private set; }
    internal ThrowableItemsRuntime Runtime { get; private set; } = null!;

    private void Awake()
    {
        Instance = this;

        this.gameObject.transform.parent = null;
        this.gameObject.hideFlags = HideFlags.HideAndDontSave;

        ThrowKey = Config.Bind("General", "ThrowKey", KeyCode.V, "Key to press to throw a held object.");
        ThrowForce = Config.Bind("General", "ThrowForce", 18f, new ConfigDescription("Force with which objects will be thrown.", new AcceptableValueRange<float>(0f, 200f)));
        HostForce = Config.Bind("General", "HostDeterminesForce", true, "If enabled, the host's ThrowForce value is used for all players.");

        Runtime = new ThrowableItemsRuntime();
        Patch();

        ThrowEvent = new NetworkedEvent("ThrowableItems Throw", Runtime.OnThrowEvent);

        Logger.LogInfo($"{Info.Metadata.GUID} v{Info.Metadata.Version} has loaded!");
    }

    internal void Patch()
    {
        Harmony ??= new Harmony(Info.Metadata.GUID);
        Harmony.PatchAll();
    }

    internal void Unpatch()
    {
        Harmony?.UnpatchSelf();
    }

    private void Update()
    {
        Runtime.Tick();
    }
}
