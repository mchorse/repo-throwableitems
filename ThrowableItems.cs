using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using ExitGames.Client.Photon;
using HarmonyLib;
using Photon.Pun;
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

    internal static readonly Dictionary<PhysGrabObject, (Vector3 direction, float force)> PendingThrows = new();
    private Vector3 _lastCameraForward = Vector3.forward;
    private bool _hasLastCameraForward;

    private void Awake()
    {
        Instance = this;

        this.gameObject.transform.parent = null;
        this.gameObject.hideFlags = HideFlags.HideAndDontSave;

        ThrowKey = Config.Bind("General", "ThrowKey", KeyCode.V, "Key to press to throw a held object.");
        ThrowForce = Config.Bind("General", "ThrowForce", 18f, new ConfigDescription("Force with which objects will be thrown.", new AcceptableValueRange<float>(0f, 200f)));
        HostForce = Config.Bind("General", "HostDeterminesForce", true, "If enabled, the host's ThrowForce value is used for all players.");

        Patch();

        ThrowEvent = new NetworkedEvent("ThrowableItems Throw", OnThrowEvent);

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
        Camera? camera = Camera.main;
        if (camera == null)
            return;

        Vector3 currentForward = camera.transform.forward;
        Vector3 previousForward = _hasLastCameraForward ? _lastCameraForward : currentForward;
        _lastCameraForward = currentForward;
        _hasLastCameraForward = true;

        if (!Input.GetKeyDown(ThrowKey.Value))
            return;

        var grabber = PhysGrabber.instance;
        if (grabber == null || !grabber.isLocal || !grabber.grabbed)
            return;

        var grabbedObject = grabber.grabbedPhysGrabObject;
        if (grabbedObject == null)
            return;

        if (grabbedObject.hasHinge && grabbedObject.hinge != null
            && !grabbedObject.hinge.dead && !grabbedObject.hinge.broken)
            return;

        Vector3 cameraForward = currentForward;
        Vector3 directionVector = cameraForward - previousForward;

        if (directionVector.sqrMagnitude > 0.0001f)
            directionVector.Normalize();
        else
            directionVector = cameraForward;

        float dotClamped = Mathf.Clamp01(Vector3.Dot(cameraForward, directionVector));
        float blendFactor = 1f - dotClamped;
        Vector3 throwDirection = Vector3.Slerp(cameraForward, directionVector, blendFactor).normalized;

        float force = ThrowForce.Value;

        PendingThrows[grabbedObject] = (throwDirection, force);

        if (SemiFunc.IsMultiplayer() && !PhotonNetwork.IsMasterClient)
        {
            ThrowEvent?.RaiseEvent(
                new object[]
                {
                    grabbedObject.photonView.ViewID,
                    throwDirection.x,
                    throwDirection.y,
                    throwDirection.z,
                    force
                },
                NetworkingEvents.RaiseMasterClient,
                SendOptions.SendReliable);
        }

        grabber.ReleaseObject(-1, 0.1f);
    }

    private static void OnThrowEvent(EventData eventData)
    {
        if (!SemiFunc.IsMasterClientOrSingleplayer())
            return;

        if (eventData.CustomData is not object[] data || data.Length < 5)
            return;

        int viewID = (int)data[0];
        var direction = new Vector3((float)data[1], (float)data[2], (float)data[3]);
        float force = (float)data[4];

        PhotonView view = PhotonView.Find(viewID);
        if (view == null)
            return;

        var grabObject = view.GetComponent<PhysGrabObject>();
        if (grabObject == null)
            return;

        if (HostForce.Value)
            force = ThrowForce.Value;

        PendingThrows[grabObject] = (direction, force);
    }
}

[HarmonyPatch(typeof(PhysGrabObject), "Throw")]
internal static class PhysGrabObjectThrowPatch
{
    [HarmonyPrefix]
    static bool Prefix(PhysGrabObject __instance)
    {
        if (!ThrowableItems.PendingThrows.TryGetValue(__instance, out var throwData))
            return true;

        ThrowableItems.PendingThrows.Remove(__instance);

        __instance.rb.AddForce(throwData.direction * throwData.force, ForceMode.Impulse);
        __instance.rb.AddTorque(Camera.main.transform.right * 5f, ForceMode.Impulse);

        return false;
    }
}
