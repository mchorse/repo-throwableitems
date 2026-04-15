using HarmonyLib;
using UnityEngine;

namespace ThrowableItems;

[HarmonyPatch(typeof(PhysGrabber), "StartGrabbingPhysObject")]
internal static class PhysGrabberStartGrabbingPhysObjectPatch
{
    [HarmonyPrefix]
    static bool Prefix(PhysGrabber __instance, PhysGrabObject _physGrabObject)
    {
        ThrowableItemsRuntime? runtime = ThrowableItems.Instance?.Runtime;

        if (runtime == null || _physGrabObject == null)
        {
            return true;
        }

        return runtime.CanStartGrabbingLocal(__instance, _physGrabObject);
    }
}

[HarmonyPatch(typeof(PhysGrabObject), "Throw")]
internal static class PhysGrabObjectThrowPatch
{
    [HarmonyPrefix]
    static bool Prefix(PhysGrabObject __instance)
    {
        ThrowableItemsRuntime? runtime = ThrowableItems.Instance?.Runtime;

        if (runtime == null || !runtime.TryConsumePendingThrow(__instance, out var throwData))
        {
            return true;
        }

        Vector3 torqueAxis = Camera.main != null ? Camera.main.transform.right : Vector3.right;

        __instance.rb.AddForce(throwData.direction * throwData.force, ForceMode.Impulse);
        __instance.rb.AddTorque(torqueAxis * 5f, ForceMode.Impulse);

        return false;
    }
}